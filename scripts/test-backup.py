#!/usr/bin/env python3
"""Verifica la publicación de respaldos con pg_dump simulado, sin tocar bases reales."""
import gzip
import os
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parent.parent
with tempfile.TemporaryDirectory(prefix="residencias-backup-") as temporary:
    base = Path(temporary)
    binaries = base / "bin"
    backups = base / "backups"
    binaries.mkdir()
    dump = binaries / "pg_dump"
    dump.write_text('#!/bin/sh\ncase "$DUMP_CASE" in\n'
                    'fail) echo parcial; exit 1;;\n'
                    'empty) exit 0;;\n'
                    '*) echo "SELECT 123;";;\nesac\n')
    dump.chmod(0o755)
    date = binaries / "date"
    date.write_text('#!/bin/sh\necho 20000101_010101\n')
    date.chmod(0o755)
    env = os.environ.copy()
    env.update(PATH=f"{binaries}:{env['PATH']}", BACKUP_DIR=str(backups),
               RETENTION_DAYS="0")

    def run(case):
        return subprocess.run([str(root / "database/scripts/backup-db.sh"), "--local", "-y"],
                              env={**env, "DUMP_CASE": case}, capture_output=True, text=True)

    for case in ("fail", "empty"):
        result = run(case)
        assert result.returncode != 0, result.stdout + result.stderr
        assert list(backups.iterdir()) == [], list(backups.iterdir())
    result = run("success")
    assert result.returncode == 0, result.stdout + result.stderr
    files = list(backups.iterdir())
    assert len(files) == 1 and files[0].name.endswith(".sql.gz"), files
    assert gzip.decompress(files[0].read_bytes()) == b"SELECT 123;\n"
    assert files[0].stat().st_mode & 0o077 == 0
    old = files[0].read_bytes()
    result = run("success")
    assert result.returncode != 0 and files[0].read_bytes() == old
    assert list(backups.iterdir()) == files
print("OK: respaldos fallidos y vacíos descartados; éxito privado y sin sobrescritura.")
