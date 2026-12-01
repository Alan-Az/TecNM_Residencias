#!/usr/bin/env python3
"""Comprueba la selección de restaurador sin conectarse a PostgreSQL."""
import os
import gzip
from pathlib import Path
import shutil
import subprocess
import tempfile

root = Path(__file__).resolve().parent.parent
with tempfile.TemporaryDirectory() as directory:
    tmp = Path(directory)
    (tmp / 'database/scripts').mkdir(parents=True)
    (tmp / 'scripts/lib').mkdir(parents=True)
    shutil.copy(root / 'database/scripts/restore-db.sh', tmp / 'database/scripts')
    shutil.copy(root / 'scripts/lib/deps.sh', tmp / 'scripts/lib')
    (tmp / 'bin').mkdir()
    log = tmp / 'calls'
    for name in ('psql', 'pg_restore'):
        program = tmp / 'bin' / name
        program.write_text('#!/bin/bash\nprintf "%s\\n" "' + name + ' $*" >> "$TEST_LOG"\n'
                           'printf "%s\\n" "${PGPASSWORD-unset}" > "$TEST_PASSWORD_LOG"\n'
                           '[[ ${TEST_INVALID:-0} != 1 || $1 != --list ]]\n')
        program.chmod(0o755)
    env = dict(os.environ, PATH=f'{tmp}/bin:{os.environ["PATH"]}', TEST_LOG=str(log),
               TEST_PASSWORD_LOG=str(tmp / 'password'))
    env.pop('DB_PASSWORD', None)
    env.pop('PGPASSWORD', None)

    def run(file, *args):
        return subprocess.run(['bash', 'database/scripts/restore-db.sh', str(file), '--local', *args],
                              cwd=tmp, env=env, capture_output=True, text=True)

    custom = tmp / 'backup.dump'
    custom.write_bytes(b'PGDMPexample')
    assert run(custom, '-y').returncode == 0
    calls = log.read_text()
    assert 'pg_restore --list' in calls and 'pg_restore --clean' in calls and 'psql ' not in calls
    log.write_text('')
    sql = tmp / 'backup.sql'
    sql.write_text('SELECT 1;\n')
    assert run(sql, '-y').returncode == 0
    assert 'psql ' in log.read_text() and 'pg_restore' not in log.read_text()
    assert (tmp / 'password').read_text().strip() == 'unset'
    env['DB_PASSWORD'] = 'test-only-password'
    assert run(sql, '-y').returncode == 0
    assert (tmp / 'password').read_text().strip() == 'test-only-password'
    del env['DB_PASSWORD']
    log.write_text('')
    compressed = tmp / 'backup.sql.gz'
    with gzip.open(compressed, 'wt') as output:
        output.write('SELECT 1;\n')
    assert run(compressed, '-y').returncode == 0 and 'psql ' in log.read_text()
    log.write_text('')
    compressed.write_bytes(b'broken gzip')
    assert run(compressed, '-y').returncode != 0 and not log.read_text()
    assert run(sql).returncode != 0 and not log.read_text()
    invalid = tmp / 'invalid.dump'
    invalid.write_text('not an archive')
    assert run(invalid, '-y').returncode != 0 and not log.read_text()

print('OK: formatos y confirmación de restauración con comandos simulados.')
