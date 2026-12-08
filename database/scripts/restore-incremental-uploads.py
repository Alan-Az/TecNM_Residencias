#!/usr/bin/env python3
"""Reconstruye uploads desde directorios extraídos de una cadena de respaldo físico."""

import hashlib
import json
import shutil
import sys
from pathlib import Path, PurePosixPath


def safe_relative(value: str) -> Path:
    path = PurePosixPath(value)
    if path.is_absolute() or not path.parts or any(part in {"", ".", ".."} for part in path.parts):
        raise ValueError(f"Ruta de adjunto no permitida: {value!r}")
    return Path(*path.parts)


def load_json(path: Path):
    with path.open("r", encoding="utf-8") as handle:
        return json.load(handle)


def copy_tree_files(source: Path, destination: Path) -> None:
    if not source.is_dir():
        raise ValueError(f"Falta directorio de adjuntos en {source}")
    for path in source.rglob("*"):
        if path.is_symlink():
            raise ValueError(f"Se rechazó enlace simbólico: {path}")
        if not path.is_file():
            continue
        relative = path.relative_to(source).as_posix()
        target = destination / safe_relative(relative)
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(path, target)


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for block in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def main() -> int:
    if len(sys.argv) < 4:
        print("Uso: restore-incremental-uploads.py <destino-vacio> <full-extraido> <incremental-extraido> [...]", file=sys.stderr)
        return 2

    destination = Path(sys.argv[1]).resolve()
    chain = [Path(value).resolve() for value in sys.argv[2:]]
    if destination.exists() and any(destination.iterdir()):
        print("El destino debe estar vacío.", file=sys.stderr)
        return 2
    destination.mkdir(parents=True, exist_ok=True)

    try:
        for index, part in enumerate(chain):
            state_path = part / "uploads-state.json"
            state = load_json(state_path)
            deleted_path = part / "uploads-deleted.json"
            if index == 0 and deleted_path.exists():
                raise ValueError("La primera parte debe ser un respaldo completo.")
            if deleted_path.exists():
                for relative in load_json(deleted_path):
                    target = destination / safe_relative(relative)
                    if target.is_symlink():
                        raise ValueError(f"Se rechazó enlace simbólico en destino: {target}")
                    target.unlink(missing_ok=True)
            copy_tree_files(part / "uploads", destination)

            for relative, expected_hash in state.items():
                target = destination / safe_relative(relative)
                if not target.is_file() or target.is_symlink() or sha256(target) != expected_hash:
                    raise ValueError(f"El adjunto reconstruido no coincide con el manifiesto: {relative}")

        final_state = load_json(chain[-1] / "uploads-state.json")
        actual_paths = {
            path.relative_to(destination).as_posix()
            for path in destination.rglob("*")
            if path.is_file()
        }
        if actual_paths != set(final_state):
            raise ValueError("El conjunto final de adjuntos no coincide con el manifiesto de la cadena.")
    except (OSError, ValueError, json.JSONDecodeError) as error:
        print(f"No se pudo reconstruir uploads: {error}", file=sys.stderr)
        return 1

    print(f"Adjuntos restaurados y verificados: {len(final_state)} archivos en {destination}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
