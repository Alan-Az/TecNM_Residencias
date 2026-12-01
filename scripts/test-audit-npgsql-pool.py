#!/usr/bin/env python3
"""Prueba AuditSessionInterceptor con Npgsql (Maximum Pool Size=1) en PostgreSQL 18 aislado."""
import os
import socket
import subprocess
import tempfile
from pathlib import Path

root = Path(__file__).resolve().parent.parent
migration_sql = (root / 'docs/database/migrations/06_audit_and_federated_identity.sql').read_text()
redact_sql = (root / 'docs/database/migrations/20261202_redact_audit_secrets.sql').read_text()

with socket.socket() as s:
    s.bind(('127.0.0.1', 0))
    port = s.getsockname()[1]

with tempfile.TemporaryDirectory(prefix='residencias-audit-npgsql-') as tmpdir:
    tmp = Path(tmpdir)
    data = tmp / 'data'
    sock = tmp / 'sock'
    sock.mkdir()
    log = tmp / 'pg.log'

    subprocess.run(
        ['initdb', '-D', str(data), '-U', 'postgres', '-A', 'trust', '--no-instructions'],
        check=True, capture_output=True, text=True,
    )
    (data / 'postgresql.conf').write_text(
        f"listen_addresses = '127.0.0.1'\n"
        f"port = {port}\n"
        f"unix_socket_directories = '{sock}'\n"
    )
    subprocess.run(
        ['pg_ctl', '-D', str(data), '-l', str(log), '-w', 'start'],
        check=True, capture_output=True, text=True,
    )
    try:
        setup_sql = (
            "CREATE TABLE users (id bigint PRIMARY KEY, display_name text);\n"
            "CREATE TABLE audit_targets (id bigint PRIMARY KEY, name text NOT NULL);\n"
            + migration_sql
            + "\n"
            + redact_sql
            + "\nCREATE TRIGGER trg_audit_targets AFTER INSERT OR UPDATE OR DELETE ON public.audit_targets "
              "FOR EACH ROW EXECUTE FUNCTION fn_audit_trigger();\n"
        )
        subprocess.run(
            ['psql', '-h', '127.0.0.1', '-p', str(port), '-U', 'postgres', '-d', 'postgres', '-v', 'ON_ERROR_STOP=1'],
            input=setup_sql, check=True, capture_output=True, text=True,
        )

        env = os.environ.copy()
        env['DOTNET_ROLL_FORWARD'] = 'Major'
        env['AUDIT_TEST_CONN'] = (
            f"Host=127.0.0.1;Port={port};Database=postgres;Username=postgres;"
            "Maximum Pool Size=1;Minimum Pool Size=0;Pooling=true;"
        )
        res = subprocess.run(
            [
                'dotnet', 'test',
                str(root / 'RTecNM_V2_Backend.Tests/RTecNM_V2_Backend.Tests.csproj'),
                '--no-restore',
                '--filter', 'AuditSessionInterceptorTests',
            ],
            env=env, capture_output=True, text=True,
        )
        if res.returncode != 0:
            raise SystemExit(res.stdout + '\n' + res.stderr)
        print(res.stdout.strip().splitlines()[-1])
    finally:
        subprocess.run(['pg_ctl', '-D', str(data), '-m', 'immediate', '-w', 'stop'], capture_output=True, text=True)

print('OK: AuditSessionInterceptor verificado con Npgsql pool=1 en PostgreSQL 18 aislado.')
