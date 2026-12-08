#!/usr/bin/env python3
"""Comprueba el rechazo temprano sin iniciar servicios ni acceder a PostgreSQL."""
import os
from pathlib import Path
import subprocess

root = Path(__file__).resolve().parent.parent
bash = os.environ.get("BASH", "bash")
env = dict(os.environ, DB_PASSWORD="fixture-admin", DB_APP_PASSWORD="fixture-app", REPL_PASSWORD="fixture-repl")
for variable, script in [("DB_PASSWORD", "setup-local-postgres.sh"),
                         ("DB_APP_PASSWORD", "setup-local-postgres.sh"),
                         ("REPL_PASSWORD", "setup-replication.sh")]:
    scenario = dict(env)
    scenario.pop(variable)
    result = subprocess.run([bash, (root / "database/scripts" / script).as_posix(), "-y"],
                            env=scenario, capture_output=True, text=True, encoding="utf-8")
    assert result.returncode != 0 and variable in result.stderr, result.stderr
    assert "Configuración de PostgreSQL" not in result.stdout

source = (root / 'database/scripts/setup-local-postgres.sh').read_text(encoding="utf-8")
role_block = source[source.index('# 6. Crear rol'):source.index('# 7. Inicializar esquema')]
shell = '''set -eu
DB_USER=test DB_NAME=test DB_PORT=5439 DB_PASSWORD=test
CYAN='' GREEN='' NC=''
run_privileged() { printf '%s\\n' "$*" >> "$CALL_LOG"; printf '1\\n'; }
''' + role_block
import tempfile
with tempfile.TemporaryDirectory() as directory:
    log = Path(directory) / 'calls'
    result = subprocess.run([bash, '-c', shell], env=dict(env, CALL_LOG=str(log)),
                            capture_output=True, text=True, encoding="utf-8")
    assert result.returncode == 0, result.stderr
    assert 'ALTER ROLE' not in log.read_text(encoding="utf-8")
    assert 'CREATE ROLE' not in log.read_text(encoding="utf-8")
    assert 'conserva su contraseña' in result.stdout

print('OK: secretos obligatorios y conservación de contraseña de un rol existente.')
