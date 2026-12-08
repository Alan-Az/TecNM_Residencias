#!/usr/bin/env python3
"""Check Compose network isolation and optionally check available loopback ports."""
import argparse
import json
import os
from pathlib import Path
import socket
import subprocess

ROOT = Path(__file__).resolve().parents[1]
DATABASES = ("postgres", "postgres_replica")
APPLICATION = ("backend", "backend-2", "frontend", "proxy")


def render(dev=False, *, use_local_env=False):
    command = ["docker", "compose", "-f", "docker-compose.yml"]
    if dev:
        command += ["-f", "docker-compose.dev.yml"]
    env = None
    if not use_local_env:
        env = dict(os.environ, DB_PASSWORD="test-only-db", DB_APP_USER="residency_app",
                   DB_APP_PASSWORD="test-only-app-db", JWT_SECRET="test-only-jwt-0123456789abcdef0123456789")
        command += ["--env-file", ".env.example"]
    result = subprocess.run(command + ["config", "--format", "json"], cwd=ROOT, env=env,
                            check=True, capture_output=True, text=True, encoding="utf-8")
    return json.loads(result.stdout)


def published(compose, services):
    ports = []
    for name in services:
        bindings = compose["services"][name].get("ports", [])
        assert bindings and all(binding.get("host_ip") == "127.0.0.1" for binding in bindings), name
        ports.extend(int(binding["published"]) for binding in bindings)
    assert len(ports) == len(set(ports)), "Puertos publicados duplicados."
    return ports


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check-ports", action="store_true", help="Comprueba disponibilidad antes de iniciar.")
    parser.add_argument("--dev", action="store_true", help="Incluye el override explícito de desarrollo.")
    args = parser.parse_args()

    if args.check_ports:
        services = APPLICATION + DATABASES if args.dev else APPLICATION
        for port in published(render(args.dev, use_local_env=True), services):
            with socket.socket() as listener:
                try:
                    if hasattr(socket, "SO_EXCLUSIVEADDRUSE"):
                        listener.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
                    listener.bind(("127.0.0.1", port))
                except OSError:
                    parser.exit(2, f"Puerto 127.0.0.1:{port} ocupado. Ajusta el puerto en .env.\n")
        print("OK: puertos loopback disponibles.")
        return

    base = render()
    assert base["networks"]["tecnm_internal"]["internal"] is True
    for name in DATABASES:
        service = base["services"][name]
        assert not service.get("ports"), name
        assert set(service["networks"]) == {"tecnm_internal"}, name
    backend = base["services"]["backend"]
    replica_image = base["services"]["backend-2"]
    assert backend["pull_policy"] == "build" and backend.get("build"), backend["pull_policy"]
    assert replica_image["pull_policy"] == "never", replica_image["pull_policy"]
    assert backend["image"] == replica_image["image"]

    for replica in ("backend", "backend-2"):
        environment = base["services"][replica]["environment"]
        for key in ("ConnectionStrings__DefaultConnection", "ConnectionStrings__ReadReplicaConnection"):
            value = environment[key]
            assert "Username=residency_app;" in value and 'Password="test-only-app-db"' in value
            assert "test-only-db" not in value, (replica, key)
    published(base, APPLICATION)
    published(render(dev=True), APPLICATION + DATABASES)
    print("OK: PostgreSQL privado por defecto y puertos loopback con override explícito.")


if __name__ == "__main__":
    main()
