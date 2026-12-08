#!/usr/bin/env python3
"""Test runtime grants against a disposable PostgreSQL cluster."""
import os
from pathlib import Path
import shutil
import socket
import subprocess
import tempfile
import time
import uuid

ROOT = Path(__file__).resolve().parents[1]
SQL = ROOT / "docs/database"
APP_ROLE = "residencias_app"
APP_PASSWORD = "isolated-'password;" + uuid.uuid4().hex
DATABASE = "residencias_test"
CREATE_NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)


def run(*args, env=None):
    return subprocess.run(args, env=env, capture_output=True, encoding="utf-8", errors="replace",
                          timeout=40, creationflags=CREATE_NO_WINDOW)


def expect_success(result):
    assert result.returncode == 0, (result.returncode, result.stderr)


def test_cluster(directory):
    path = Path(directory)
    data = path / "data"
    log = path / "postgres.log"
    with socket.socket() as port_probe:
        port_probe.bind(("127.0.0.1", 0))
        port = port_probe.getsockname()[1]

    expect_success(run("initdb", "-D", str(data), "-U", "postgres", "-A", "trust", "--no-locale", "-E", "UTF8"))
    with log.open("wb") as output:
        server = subprocess.Popen(
            ("postgres", "-D", str(data), "-h", "127.0.0.1", "-p", str(port)),
            stdout=output, stderr=subprocess.STDOUT, creationflags=CREATE_NO_WINDOW,
        )
    try:
        for _ in range(60):
            if server.poll() is not None:
                raise RuntimeError(log.read_text(encoding="utf-8", errors="replace"))
            if run("pg_isready", "-h", "127.0.0.1", "-p", str(port)).returncode == 0:
                break
            time.sleep(0.1)
        else:
            raise RuntimeError("Isolated PostgreSQL did not become ready.")

        def psql(*args, database=DATABASE, role="postgres", config=None):
            env = {k: v for k, v in os.environ.items() if k not in
                   {"DB_APP_USER", "DB_APP_PASSWORD", "PGPASSWORD"}}
            if config:
                env.update(config)
            return run("psql", "-X", "-h", "127.0.0.1", "-p", str(port), "-U", role,
                       "-d", database, "-v", "ON_ERROR_STOP=1", *args, env=env)

        expect_success(psql("-c", f"CREATE DATABASE {DATABASE}", database="postgres"))
        for name in ("01_schema_and_essential_seeds.sql", "02_views_and_triggers.sql"):
            expect_success(psql("-f", str(SQL / name)))
        migrations = SQL / "migrations"
        for name in (migrations / "current.txt").read_text(encoding="utf-8").splitlines():
            expect_success(psql("-f", str(migrations / name)))

        script = str(SQL / "security/provision-app.sql")
        config = {"DB_APP_USER": APP_ROLE, "DB_APP_PASSWORD": APP_PASSWORD}
        hba_script = ROOT / "docker/postgres/provision-app.sh"
        hba_env = dict(os.environ, POSTGRES_USER="postgres", POSTGRES_DB=DATABASE,
                       PGHOST="127.0.0.1", PGPORT=str(port))
        hba_env.update(config)
        hba_env["APP_PROVISION_SQL"] = Path(script).read_text(encoding="utf-8")
        provision_cli = os.environ.get("BASH", "sh")
        result = run(provision_cli, str(hba_script), env=hba_env)
        assert APP_PASSWORD not in result.stdout + result.stderr
        expect_success(result)

        result = psql("-f", script, config=config)
        assert APP_PASSWORD not in result.stdout + result.stderr
        expect_success(result)
        for _ in range(2):
            expect_success(run(provision_cli, str(hba_script), "--hba-only", env=hba_env))
        assert (data / "pg_hba.conf").read_text(encoding="utf-8").count("BEGIN Residencias API role") == 1

        denied = psql("-Atc", "SELECT 1", database="postgres", role=APP_ROLE,
                      config={"PGPASSWORD": APP_PASSWORD})
        assert denied.returncode != 0 and "pg_hba.conf rejects connection" in denied.stderr, denied.stderr
        expect_success(psql("-Atc", "SELECT 1", database="postgres"))

        def as_app(statement, password=APP_PASSWORD):
            return psql("-Atc", statement, role=APP_ROLE, config={"PGPASSWORD": password})

        result = as_app("SELECT current_user")
        expect_success(result)
        assert result.stdout.strip() == APP_ROLE
        assert as_app("SELECT 1", password="wrong-password").returncode != 0

        expected = psql("-Atc", f"SELECT rolcanlogin, rolsuper, rolcreatedb, rolcreaterole, rolreplication, "
                               f"rolbypassrls FROM pg_roles WHERE rolname = '{APP_ROLE}'")
        expect_success(expected)
        assert expected.stdout.strip() == "t|f|f|f|f|f"

        result = as_app("INSERT INTO companies (name, contact_name, contact_email) VALUES ('Fixture', 'Fixture', 'test@example.invalid') RETURNING id")
        expect_success(result)
        company_id = int(result.stdout.splitlines()[0])
        expect_success(as_app(f"UPDATE companies SET name = 'Updated' WHERE id = {company_id}"))
        expect_success(as_app("SELECT count(*) FROM vw_search_careers"))
        expect_success(as_app(f"DELETE FROM companies WHERE id = {company_id}"))
        audit = psql("-Atc", f"SELECT count(*) FROM audit_logs WHERE db_user = '{APP_ROLE}'")
        expect_success(audit)
        assert int(audit.stdout.strip()) == 3

        for statement in (
            "CREATE TABLE public.forbidden(id int)",
            "CREATE DATABASE forbidden",
            "CREATE ROLE forbidden",
            "TRUNCATE careers",
            "DELETE FROM audit_logs",
            "SELECT * FROM pg_authid",
            "DELETE FROM modules",
        ):
            denied = as_app(statement)
            assert denied.returncode != 0, statement

        for invalid in ("postgres", 'invalid;role'):
            bad = psql("-f", script, config=dict(config, DB_APP_USER=invalid))
            assert bad.returncode != 0 and APP_PASSWORD not in bad.stdout + bad.stderr
        expect_success(psql("-c", "SELECT current_user"))
    finally:
        if server.poll() is None:
            stop = run("pg_ctl", "-D", str(data), "-w", "stop", "-m", "fast")
            if stop.returncode:
                server.terminate()
            server.wait(timeout=15)


if any(shutil.which(tool) is None for tool in ("initdb", "pg_ctl", "pg_isready", "postgres", "psql")):
    raise SystemExit("Provide PostgreSQL binaries in PATH.")
with tempfile.TemporaryDirectory(prefix="residencias-role-", dir=os.environ.get("TEST_TMPDIR")) as directory:
    test_cluster(directory)
print("OK: separate SCRAM identity, database isolation, application CRUD and audit, privilege denials and idempotent provisioning.")
