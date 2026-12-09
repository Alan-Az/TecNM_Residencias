#!/usr/bin/env python3
"""Ensaya restauración de BD y adjuntos en un PostgreSQL temporal sin red."""
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import time

ROOT = Path(__file__).resolve().parent.parent
SOURCE = 'residencia-v2-db'
DATABASE = 'postgre_recidencias'
USER = 'residency_user'
UPLOADS = ROOT / 'src/backend/uploads'


def command(*args, input_file=None):
    with (open(input_file, 'rb') if input_file else open('/dev/null', 'rb')) as stream:
        result = subprocess.run(args, stdin=stream, capture_output=True, text=True)
    if result.returncode:
        raise RuntimeError(f'{args[0]} falló: {result.stderr[-500:]}')
    return result.stdout.strip()


def query(container, database, user, sql):
    return command('docker', 'exec', container, 'psql', '-X', '-A', '-t', '-v', 'ON_ERROR_STOP=1',
                   '-U', user, '-d', database, '-c', sql)


def hashes(directory):
    result = {}
    if not directory.exists():
        return result
    for path in directory.rglob('*'):
        if path.is_symlink():
            raise RuntimeError('Hay un enlace simbólico en adjuntos; se cancela la copia temporal.')
        if path.is_file():
            result[str(path.relative_to(directory))] = hashlib.sha256(path.read_bytes()).hexdigest()
    return result


def main():
    container = f'residencias-drill-{int(time.time())}'
    with tempfile.TemporaryDirectory(prefix='residencias-recovery-') as directory:
        temp = Path(directory)
        dump = temp / 'database.dump'
        uploads_copy = temp / 'uploads'
        started_at = datetime.now(timezone.utc)
        lsn_before = query(SOURCE, DATABASE, USER, 'SELECT pg_current_wal_lsn();')
        files_before = hashes(UPLOADS)

        with dump.open('wb') as output:
            backup = subprocess.run(['docker', 'exec', SOURCE, 'pg_dump', '-Fc', '--no-owner',
                                     '--no-acl', '-U', USER, '-d', DATABASE], stdout=output,
                                    stderr=subprocess.PIPE, text=False)
        if backup.returncode or dump.stat().st_size == 0:
            raise RuntimeError(f'No se creó el respaldo SQL: {backup.stderr[-500:]}')
        shutil.copytree(UPLOADS, uploads_copy) if UPLOADS.exists() else uploads_copy.mkdir()
        files_after = hashes(UPLOADS)
        lsn_after = query(SOURCE, DATABASE, USER, 'SELECT pg_current_wal_lsn();')
        incident_at = datetime.now(timezone.utc)
        stable_source = lsn_before == lsn_after and files_before == files_after
        source_rows = int(query(SOURCE, DATABASE, USER, 'SELECT count(*) FROM eligibility_requirements;'))
        source_tables = int(query(SOURCE, DATABASE, USER,
                                  "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public';"))

        recovery_started = time.monotonic()
        try:
            command('docker', 'run', '--detach', '--rm', '--network', 'none', '--memory', '512m',
                    '--name', container, '--env', 'POSTGRES_HOST_AUTH_METHOD=trust',
                    '--tmpfs', '/var/lib/postgresql:size=256m', 'postgres:19-alpine')
            for _ in range(100):
                ready = subprocess.run(['docker', 'exec', container, 'pg_isready', '-U', 'postgres'],
                                       stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
                if ready.returncode == 0:
                    break
                time.sleep(0.2)
            else:
                raise RuntimeError('PostgreSQL temporal no inició en 20 segundos.')
            command('docker', 'exec', container, 'createdb', '-U', 'postgres', 'residencias_drill')
            command('docker', 'exec', '-i', container, 'pg_restore', '--no-owner', '--no-acl',
                    '--exit-on-error', '-U', 'postgres', '-d', 'residencias_drill', input_file=dump)
            restored_rows = int(query(container, 'residencias_drill', 'postgres',
                                      'SELECT count(*) FROM eligibility_requirements;'))
            restored_tables = int(query(container, 'residencias_drill', 'postgres',
                                        "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public';"))
            restored_files = hashes(uploads_copy)
            if (restored_rows, restored_tables, restored_files) != (source_rows, source_tables, files_before):
                raise RuntimeError('La BD o los adjuntos restaurados no coinciden con el origen.')
            recovered_at = datetime.now(timezone.utc)
            data_recovery_seconds = time.monotonic() - recovery_started
        finally:
            subprocess.run(['docker', 'stop', '--time', '1', container],
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)

        print(json.dumps({
            'backup_started_at': started_at.isoformat(),
            'simulated_incident_at': incident_at.isoformat(),
            'data_verified_at': recovered_at.isoformat(),
            'database_tables_verified': restored_tables,
            'requirement_rows_verified': restored_rows,
            'attachments_verified': len(restored_files),
            'backup_bytes': dump.stat().st_size,
            'source_unchanged_during_backup': stable_source,
            'drill_rpo_seconds': round((incident_at - started_at).total_seconds(), 3) if stable_source else None,
            'data_recovery_seconds': round(data_recovery_seconds, 3),
            'scope': 'Restauración aislada de datos; no mide el RTO del servicio completo ni el RPO mensual.',
        }, indent=2))


if __name__ == '__main__':
    main()
