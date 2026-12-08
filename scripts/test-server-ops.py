#!/usr/bin/env python3
"""Verify entry points and shared orchestration with disposable Docker/TLS stubs."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[1]
BASH = os.environ.get("BASH", "bash")
STUBS = r"""
docker() {
    if [[ "$1" == compose ]]; then
        shift 3  # compose -f <file>
    fi
    printf 'docker %s\n' "$*" >> "$TRACE"
    case "$*" in
        'info '*) [[ "$SCENARIO" != engine-failed ]];;
        'config --environment')
            printf 'DB_APP_USER=%s\nDB_APP_PASSWORD=%s\nDB_PASSWORD=%s\n' "$DB_APP_USER" "$DB_APP_PASSWORD" "$DB_PASSWORD";;
        'config --format json')
            echo '{"volumes":{"postgres_v2_data":{"name":"primary-data"},"postgres_v2_replica_data":{"name":"replica-data"}}}';;
        'volume ls '*)
            if [[ "$SCENARIO" == old-volume ]]; then echo primary-data; fi;;
        'ps --all --quiet postgres')
            if [[ "$SCENARIO" != missing-primary ]]; then echo existing-primary; fi;;
        *pg_dump*)
            echo dump
            [[ "$SCENARIO" != backup-failed ]];;
        *'postgres sh -s'|*'postgres_replica sh -s -- --hba-only')
            while IFS= read -r line; do :; done
            [[ "$SCENARIO" != provision-failed ]];;
        *pg_stat_wal_receiver*)
            if [[ "$SCENARIO" == replica-failed ]]; then echo f; else echo t; fi;;
        *psql*)
            local sql
            IFS= read -r sql || return 1
            printf 'sql %s\n' "$sql" >> "$TRACE"
            [[ "$SCENARIO" != migration-failed ]];;
        'port backend 5185') echo 127.0.0.1:15185;;
        'port backend-2 5185') echo 127.0.0.1:15186;;
        'port frontend 443') echo 127.0.0.1:15085;;
        'port proxy 443') echo 127.0.0.1:18443;;
    esac
}
python3() {
    if [[ "$1" == -c ]]; then "$TEST_PYTHON" "$@"; return; fi
    printf 'smoke %s\n' "$*" >> "$TRACE"
    [[ "$SCENARIO" != https-failed ]]
}
curl() {
    printf 'curl %s\n' "$*" >> "$TRACE"
    if [[ "$SCENARIO" == frontend-redirect ]]; then echo 302; else echo 200; fi
}
sleep() { :; }
export -f docker python3 curl sleep
bash "$1" "${@:2}"
"""


def exercise(entry, scenario="", *args):
    with TemporaryDirectory() as directory:
        root = Path(directory)
        for item in (entry, "scripts/lib/server-ops.sh", "docker/postgres/provision-app.sh"):
            target = root / item
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(ROOT / item, target)
        # The parser checks the presence of TLS material. HTTPS is simulated.
        certs = root / "docker/nginx/certs"
        certs.mkdir(parents=True)
        for f in ("residencias.crt", "residencias.key"):
            (certs / f).write_text("fixture", encoding="utf-8")
        sql = root / "docs/database/security/provision-app.sql"
        sql.parent.mkdir(parents=True)
        sql.write_text("SELECT 1;\n", encoding="utf-8")
        migrations = root / "docs/database/migrations"
        migrations.mkdir(parents=True)
        (migrations / "current.txt").write_text("current.sql\n", encoding="utf-8")
        (migrations / "current.sql").write_text("SELECT 'post-baseline';\n", encoding="utf-8")
        (migrations / "obsolete.sql").write_text("SELECT 'historical';\n", encoding="utf-8")

        trace = root / "trace.txt"
        env = dict(os.environ, SCENARIO=scenario, TEST_PYTHON=Path(sys.executable).as_posix(),
                   TRACE=trace.as_posix(), DB_APP_USER="residency_app",
                   DB_APP_PASSWORD="test-app-db", DB_PASSWORD="test-admin-db")
        result = subprocess.run([BASH, "-c", STUBS, "test", (root / entry).as_posix(), "--yes", *args],
                                env=env, capture_output=True, text=True, encoding="utf-8", timeout=20)
        backups = [f.read_text(encoding="utf-8") for f in (root / "backups").glob("*")]
        return result, trace.read_text(encoding="utf-8") if trace.exists() else "", backups


def require_success(result):
    assert result.returncode == 0, result.stderr or result.stdout


deploy = "deploy-server.sh"
update = "update-server.sh"
run, calls, _ = exercise(deploy)
require_success(run)
assert "build backend frontend" in calls
assert "backend backend-2 frontend" in calls
assert all(f"https://localhost:{port}" in calls for port in (15185, 15186, 15085, 18443))
assert "pg_stat_wal_receiver" in calls
assert "sql SELECT" not in calls  # Fresh initialization applies mounted manifest.

for scenario in ("old-volume", "engine-failed", "replica-failed", "https-failed", "frontend-redirect"):
    run, calls, _ = exercise(deploy, scenario)
    assert run.returncode != 0 and "Aplicación disponible" not in run.stdout, (scenario, run.returncode, run.stdout, run.stderr, calls)
    if scenario in {"old-volume", "engine-failed"}:
        assert "build backend" not in calls

run, calls, backups = exercise(update)
require_success(run)
assert backups == ["dump\n"], backups
assert calls.index("pg_dump") < calls.index("sql SELECT 'post-baseline';") < calls.index("backend backend-2 frontend")
assert "historical" not in calls
assert calls.index("sql SELECT 'post-baseline';") < calls.index("postgres sh -s") < calls.index("backend backend-2 frontend")
assert "postgres_replica sh -s -- --hba-only" in calls
assert "test-app-db" not in calls and "test-admin-db" not in calls

for scenario in ("missing-primary", "backup-failed", "migration-failed", "provision-failed"):
    run, calls, backups = exercise(update, scenario)
    assert run.returncode != 0 and "Aplicación disponible" not in run.stdout, (scenario, run.returncode, run.stdout, run.stderr, calls)
    assert "backend backend-2 frontend" not in calls
    if scenario in {"missing-primary", "backup-failed"}:
        assert "sql SELECT" not in calls and not backups
    if scenario == "missing-primary":
        assert "build backend" not in calls

run, calls, backups = exercise(update, "backup-failed", "--no-backup")
require_success(run)
assert "pg_dump" not in calls and not backups
assert "sql SELECT 'post-baseline';" in calls
print("OK: despliegue y actualización verificados con comandos simulados.")
