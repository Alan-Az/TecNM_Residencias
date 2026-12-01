#!/usr/bin/env python3
"""Comprueba que el panel detiene las migraciones al fallar PostgreSQL."""
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parent.parent
source = (root / 'control.sh').read_text()
start = source.index('apply_migrations_docker() {')
end = source.index('\n# ------------------------------------------------------------------------------', start)
function = source[start:end]
with tempfile.TemporaryDirectory() as directory:
    tmp = Path(directory)
    migrations = tmp / 'docs/database/migrations'
    migrations.mkdir(parents=True)
    (migrations / 'first.sql').write_text('SELECT 1;\n')
    (migrations / 'second.sql').write_text('SELECT 2;\n')
    script = '''set -u
SCRIPT_DIR=$1
DB_CONTAINER=test
DB_USER=test
DB_NAME=test
CYAN='' GREEN='' NC=''
docker() {
  case " $* " in *' pg_isready '*) return 0;; esac
  cat >/dev/null
  return 1
}
''' + function + '\napply_migrations_docker\n'
    result = subprocess.run(['bash', '-c', script, 'test', str(tmp)], capture_output=True, text=True)
    assert result.returncode != 0
    assert 'first.sql' in result.stderr and 'second.sql' not in result.stdout
    assert 'Migraciones verificadas' not in result.stdout
print('OK: el fallo de una migración detiene las siguientes con recursos simulados.')
