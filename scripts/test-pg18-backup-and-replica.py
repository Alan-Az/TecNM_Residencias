#!/usr/bin/env python3
"""Prueba en PostgreSQL 18 aislado: respaldo físico incremental, pg_combinebackup, arranque y réplica streaming."""
import socket
import subprocess
import tempfile
import time
from pathlib import Path


def free_port() -> int:
    with socket.socket() as s:
        s.bind(('127.0.0.1', 0))
        return s.getsockname()[1]


def psql(port: int, sql: str) -> str:
    res = subprocess.run(
        ['psql', '-h', '127.0.0.1', '-p', str(port), '-U', 'postgres', '-d', 'postgres', '-At', '-v', 'ON_ERROR_STOP=1', '-c', sql],
        capture_output=True, text=True,
    )
    if res.returncode != 0:
        raise RuntimeError(f"psql failed on port {port}: {res.stderr or res.stdout}")
    return res.stdout.strip()


def run_checked(cmd: list[str]) -> None:
    res = subprocess.run(cmd, capture_output=True, text=True)
    if res.returncode != 0:
        raise RuntimeError(f"Command failed: {' '.join(cmd)}\n{res.stderr or res.stdout}")


primary_port = free_port()
restored_port = free_port()
replica_port = free_port()

with tempfile.TemporaryDirectory(prefix='residencias-pg18-lab-') as tmpdir:
    tmp = Path(tmpdir)
    primary = tmp / 'primary'
    sock = tmp / 'sock'
    backups = tmp / 'backups'
    replica = tmp / 'replica'
    sock.mkdir()
    backups.mkdir()

    run_checked(['initdb', '-D', str(primary), '-U', 'postgres', '-A', 'trust', '--no-instructions'])
    (primary / 'postgresql.conf').write_text(
        f"listen_addresses = '127.0.0.1'\n"
        f"port = {primary_port}\n"
        f"unix_socket_directories = '{sock}'\n"
        "wal_level = replica\n"
        "summarize_wal = on\n"
        "max_wal_senders = 5\n"
        "wal_keep_size = 64MB\n"
    )
    with (primary / 'pg_hba.conf').open('a') as f:
        f.write("host replication postgres 127.0.0.1/32 trust\n")
        f.write("host all all 127.0.0.1/32 trust\n")

    run_checked(['pg_ctl', '-D', str(primary), '-l', str(tmp / 'primary.log'), '-w', 'start'])
    try:
        assert psql(primary_port, 'SHOW summarize_wal;') == 'on'
        psql(primary_port, 'CREATE TABLE residencias_test (id int PRIMARY KEY, label text NOT NULL);')
        psql(primary_port, "INSERT INTO residencias_test VALUES (1, 'before-full');")

        # 1. Respaldo físico completo + verificación
        full_dir = backups / 'full'
        run_checked([
            'pg_basebackup', '-h', '127.0.0.1', '-p', str(primary_port), '-U', 'postgres',
            '--format=plain', '--wal-method=stream', '-D', str(full_dir),
        ])
        run_checked(['pg_verifybackup', str(full_dir)])

        # 2. Mutación posterior + respaldo incremental + verificación
        psql(primary_port, "INSERT INTO residencias_test VALUES (2, 'after-full-inc1');")
        psql(primary_port, 'SELECT pg_switch_wal();')

        inc1_dir = backups / 'inc1'
        run_checked([
            'pg_basebackup', '-h', '127.0.0.1', '-p', str(primary_port), '-U', 'postgres',
            '--format=plain', '--wal-method=stream',
            f'--incremental={full_dir / "backup_manifest"}',
            '-D', str(inc1_dir),
        ])
        run_checked(['pg_verifybackup', str(inc1_dir)])

        # 3. Reconstrucción con pg_combinebackup + arranque real + validación de datos
        restored_dir = backups / 'restored'
        run_checked(['pg_combinebackup', '-o', str(restored_dir), str(full_dir), str(inc1_dir)])
        run_checked(['pg_verifybackup', str(restored_dir)])

        with (restored_dir / 'postgresql.conf').open('a') as f:
            f.write(f"\nport = {restored_port}\nunix_socket_directories = '{sock}'\n")
        run_checked(['pg_ctl', '-D', str(restored_dir), '-l', str(tmp / 'restored.log'), '-w', 'start'])
        try:
            rows = psql(restored_port, 'SELECT id || \':\' || label FROM residencias_test ORDER BY id;')
            assert rows.splitlines() == ['1:before-full', '2:after-full-inc1'], f"Unexpected restored rows: {rows}"
        finally:
            subprocess.run(['pg_ctl', '-D', str(restored_dir), '-m', 'immediate', '-w', 'stop'], capture_output=True)

        # 4. Réplica streaming hot_standby + propagación en vivo + solo lectura
        run_checked([
            'pg_basebackup', '-h', '127.0.0.1', '-p', str(primary_port), '-U', 'postgres',
            '-D', str(replica), '-Fp', '-Xs', '-R',
        ])
        with (replica / 'postgresql.conf').open('a') as f:
            f.write(f"\nport = {replica_port}\nhot_standby = on\nunix_socket_directories = '{sock}'\n")
        run_checked(['pg_ctl', '-D', str(replica), '-l', str(tmp / 'replica.log'), '-w', 'start'])
        try:
            assert psql(replica_port, 'SELECT pg_is_in_recovery();') == 't'
            psql(primary_port, "INSERT INTO residencias_test VALUES (3, 'replicated-live');")

            replicated = ''
            for _ in range(50):
                replicated = psql(replica_port, 'SELECT label FROM residencias_test WHERE id = 3;')
                if replicated == 'replicated-live':
                    break
                time.sleep(0.1)
            assert replicated == 'replicated-live', f"Replica did not receive row 3 in time: {replicated!r}"

            # Confirmar que la réplica rechaza escrituras
            ro_check = subprocess.run(
                ['psql', '-h', '127.0.0.1', '-p', str(replica_port), '-U', 'postgres', '-d', 'postgres',
                 '-c', "INSERT INTO residencias_test VALUES (4, 'should-fail');"],
                capture_output=True, text=True,
            )
            ro_err = ro_check.stderr.lower()
            assert ro_check.returncode != 0 and any(k in ro_err for k in ('read-only', 'solo lectura', 'sólo lectura')), ro_check.stderr

            repl_count = psql(primary_port, "SELECT count(*) FROM pg_stat_replication WHERE state = 'streaming';")
            assert int(repl_count) >= 1, f"Expected active streaming replica, got {repl_count}"
        finally:
            subprocess.run(['pg_ctl', '-D', str(replica), '-m', 'immediate', '-w', 'stop'], capture_output=True)
    finally:
        subprocess.run(['pg_ctl', '-D', str(primary), '-m', 'immediate', '-w', 'stop'], capture_output=True)

print('OK: PostgreSQL 18 incremental backup (full + inc1 + pg_combinebackup + arranque) y réplica streaming verificados.')
