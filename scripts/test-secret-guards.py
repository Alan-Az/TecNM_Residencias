#!/usr/bin/env python3
"""Comprueba el rechazo temprano sin iniciar servicios ni acceder a PostgreSQL."""
import os
from pathlib import Path
import subprocess

root = Path(__file__).resolve().parent.parent
env = dict(os.environ)
for variable, script in [('DB_PASSWORD', 'setup-local-postgres.sh'),
                         ('REPL_PASSWORD', 'setup-replication.sh')]:
    env.pop(variable, None)
    result = subprocess.run(['bash', str(root / 'database/scripts' / script), '-y'],
                            env=env, capture_output=True, text=True)
    assert result.returncode != 0 and variable in result.stderr
    assert 'Configuración de PostgreSQL' not in result.stdout

source = (root / 'database/scripts/setup-local-postgres.sh').read_text()
role_block = source[source.index('# 6. Crear rol'):source.index('# 7. Inicializar esquema')]
shell = '''set -eu
DB_USER=test DB_NAME=test DB_PORT=5439 DB_PASSWORD=test
CYAN='' GREEN='' NC=''
run_privileged() { printf '%s\\n' "$*" >> "$CALL_LOG"; printf '1\\n'; }
''' + role_block
import tempfile
with tempfile.TemporaryDirectory() as directory:
    log = Path(directory) / 'calls'
    result = subprocess.run(['bash', '-c', shell], env=dict(env, CALL_LOG=str(log)),
                            capture_output=True, text=True)
    assert result.returncode == 0, result.stderr
    assert 'ALTER ROLE' not in log.read_text()
    assert 'CREATE ROLE' not in log.read_text()
    assert 'conserva su contraseña' in result.stdout

print('OK: secretos obligatorios y conservación de contraseña de un rol existente.')
