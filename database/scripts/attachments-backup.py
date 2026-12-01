#!/usr/bin/env python3
"""Copia y restaura adjuntos en un destino nuevo, sin modificar datos existentes."""
import argparse
import gzip
import os
from pathlib import Path, PurePosixPath
import shutil
import tarfile
import tempfile


def validate_gzip(path):
    with gzip.open(path, "rb") as source:
        while source.read(1024 * 1024):
            pass


def validate(archive):
    names = set()
    for member in archive:
        path = PurePosixPath(member.name)
        if (path.is_absolute() or not path.parts or ".." in path.parts
                or member.name in names or not (member.isdir() or member.isfile())):
            raise ValueError(f"Entrada no permitida en el archivo: {member.name}")
        names.add(member.name)
        if member.isfile():
            source = archive.extractfile(member)
            if source is None:
                raise ValueError(f"No se pudo leer: {member.name}")
            while source.read(1024 * 1024):
                pass


def create(source, destination):
    if not source.is_dir() or source.is_symlink():
        raise ValueError("La carpeta de adjuntos debe existir y no ser un enlace simbólico.")
    destination.parent.mkdir(parents=True, exist_ok=True)
    if destination.resolve().is_relative_to(source.resolve()):
        raise ValueError("El respaldo no puede estar dentro de la carpeta de adjuntos.")
    fd, temporary = tempfile.mkstemp(prefix=".adjuntos-", suffix=".tmp", dir=destination.parent)
    os.close(fd)
    try:
        with tarfile.open(temporary, "w:gz", dereference=True) as archive:
            for path in sorted(source.rglob("*")):
                if path.is_symlink() or not (path.is_file() or path.is_dir()):
                    raise ValueError(f"Tipo de archivo no admitido: {path}")
                archive.add(path, arcname=path.relative_to(source).as_posix(), recursive=False)
        validate_gzip(temporary)
        with tarfile.open(temporary, "r:gz") as archive:
            validate(archive)
        os.link(temporary, destination)
    finally:
        os.unlink(temporary)


def restore(source, destination):
    validate_gzip(source)
    with tarfile.open(source, "r:gz") as archive:
        validate(archive)
        destination.mkdir(mode=0o700)
        try:
            archive.extractall(destination, filter="data")
        except BaseException:
            shutil.rmtree(destination)
            raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    subcommands = parser.add_subparsers(dest="command", required=True)
    copy = subcommands.add_parser("crear")
    copy.add_argument("carpeta", type=Path)
    copy.add_argument("archivo", type=Path)
    recover = subcommands.add_parser("restaurar")
    recover.add_argument("archivo", type=Path)
    recover.add_argument("carpeta_nueva", type=Path)
    args = parser.parse_args()
    try:
        if args.command == "crear":
            create(args.carpeta, args.archivo)
        else:
            restore(args.archivo, args.carpeta_nueva)
    except (OSError, ValueError, EOFError, tarfile.TarError) as error:
        parser.exit(1, f"No se completó la operación: {error}\n")
    print("Operación completada.")


if __name__ == "__main__":
    main()
