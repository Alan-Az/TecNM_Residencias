#!/usr/bin/env python3
"""Verify that the operational migration runner stops at the first SQL error."""
from pathlib import Path
import os
import subprocess
import tempfile

root = Path(__file__).resolve().parents[1]
runner = root / "docker/postgres/apply-migrations.sh"
with tempfile.TemporaryDirectory() as directory:
    tmp = Path(directory)
    (tmp / "current.txt").write_text("first.sql\nsecond.sql\n", encoding="utf-8")
    script = """
psql() {
    case "$*" in
        *first.sql*) return 1;;
        *) echo "Unexpected migration"; return 0;;
    esac
}
export -f psql
bash "$1" "$2"
"""
    env = dict(os.environ, POSTGRES_USER="test", POSTGRES_DB="test")
    result = subprocess.run([os.environ.get("BASH", "bash"), "-c", script, "test", runner.as_posix(),
                             tmp.as_posix()], env=env, capture_output=True, text=True, encoding="utf-8")
    assert result.returncode == 1, result.stderr
    assert "first.sql" in result.stderr and "second.sql" not in result.stdout
    assert "Unexpected migration" not in result.stdout
print("OK: el primer fallo detiene las siguientes migraciones.")