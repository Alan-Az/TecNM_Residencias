#!/usr/bin/env python3
"""Ensaya respaldos de adjuntos con archivos y destinos temporales."""
from io import BytesIO
from pathlib import Path
import subprocess
import sys
import tarfile
import tempfile

script = Path(__file__).resolve().parent.parent / "database/scripts/attachments-backup.py"
with tempfile.TemporaryDirectory(prefix="residencias-attachments-") as temporary:
    base = Path(temporary)
    source = base / "uploads"
    (source / "documents").mkdir(parents=True)
    (source / "documents" / "ejemplo.pdf").write_bytes(b"ejemplo\x00adjunto")
    output = base / "copia.tar.gz"

    def run(*args):
        return subprocess.run([sys.executable, str(script), *map(str, args)], capture_output=True, text=True)

    assert run("crear", source, output).returncode == 0
    assert output.stat().st_mode & 0o077 == 0
    original = output.read_bytes()
    assert run("crear", source, output).returncode != 0
    assert output.read_bytes() == original
    recovered = base / "restaurado"
    assert run("restaurar", output, recovered).returncode == 0
    assert (recovered / "documents" / "ejemplo.pdf").read_bytes() == b"ejemplo\x00adjunto"
    assert run("restaurar", output, recovered).returncode != 0
    corrupt = base / "truncado.tar.gz"
    corrupt.write_bytes(original[:-5])
    assert run("restaurar", corrupt, base / "truncado").returncode != 0
    assert not (base / "truncado").exists()
    (source / "enlace").symlink_to(source / "documents")
    assert run("crear", source, base / "fallo.tar.gz").returncode != 0
    assert not (base / "fallo.tar.gz").exists()
    for name, link in (("../escape", False), ("enlace", True)):
        malicious = base / "malicioso.tar.gz"
        with tarfile.open(malicious, "w:gz") as archive:
            entry = tarfile.TarInfo(name)
            if link:
                entry.type = tarfile.SYMTYPE
                entry.linkname = "../fuera"
                archive.addfile(entry)
            else:
                entry.size = 1
                archive.addfile(entry, BytesIO(b"x"))
        target = base / "destino-malicioso"
        assert run("restaurar", malicious, target).returncode != 0
        assert not target.exists() and not (base / "escape").exists()
print("OK: adjuntos recuperados en aislamiento; colisiones y archivos inseguros rechazados.")
