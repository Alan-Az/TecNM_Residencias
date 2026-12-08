#!/usr/bin/env python3
"""Exercise replica lifecycle commands without Docker or local service changes."""
import os
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[1]
source = (ROOT / "control.sh").read_text(encoding="utf-8")
functions = (
    "control_require_app_credentials",
    "control_prepare_dependencies",
    "stop_conflicting_db",
    "start_db_in_mode",
    "start_backend_in_mode",
    "start_frontend_in_mode",
    "start_proxy_in_docker",
    "action_start",
    "restart_backend_auto",
    "action_stop",
    "action_recreate_services",
    "action_recreate_all_nocache",
    "action_recreate_db",
)
definitions = "\n".join(
    re.search(rf"(?ms)^{name}\(\) \{{.*?^\}}", source).group() for name in functions
)
fixture = """
set -euo pipefail
CYAN='' GREEN='' YELLOW='' RED='' GRAY='' NC='' BOLD='' MAGENTA='' WHITE=''
SKIP_PROMPT=true
SCRIPT_DIR=fixture PID_DIR=fixture
DB_NAME=residencias DB_USER=admin DB_PASSWORD=admin-password DB_APP_USER=runtime DB_APP_PASSWORD=runtime-password
JWT_SECRET=test DB_EXTERNAL_PORT=5439 DB_HOST=postgres DB_PORT=5432 PROXY_PORT=8080
DB_CONTAINER=residencia-v2-db DB_REPLICA_CONTAINER=residencia-v2-db-replica
BACKEND_CONTAINER=residencia-v2-backend BACKEND_2_CONTAINER=residencia-v2-backend-2
ensure_dependency(){ :; }
ensure_env_credentials(){ :; }
run_privileged(){ echo "privileged $*"; }
ensure_docker_compose(){ :; }
control_compose_ready(){ :; }
control_require_tls(){ :; }
control_ensure_dependency(){ :; }
control_native_postgres_tools(){ :; }
control_prepare_native_backend(){ :; }
control_prepare_native_frontend(){ :; }
server_provision_app(){ echo "provision $*"; }
server_verify(){ echo "verify https"; }
ask_service_mode(){ echo docker; }
ensure_jwt_secret(){ :; }
sync_env_db_target(){ :; }
stop_local_pid(){ :; }
apply_migrations_docker(){ echo 'migrate'; }
is_container_running(){ [[ "$1" == "$BACKEND_2_CONTAINER" ]]; }
ask_target_scope(){ echo "$TEST_SCOPE"; }
dc_cmd(){ echo "compose $*"; }
"""


def exercise(action, scope="1"):
    run = subprocess.run(
        [os.environ.get("BASH", "bash"), "-s"],
        input=f"{fixture}\n{definitions}\nTEST_SCOPE={scope}\n{action}\n",
        env=os.environ,
        encoding="utf-8",
        capture_output=True,
    )
    if run.returncode != 0:
        raise RuntimeError(f"bash exited {run.returncode}: {run.stderr}\nstdout: {run.stdout}")
    return run.stdout.splitlines()



frontend = exercise("start_frontend_in_mode docker")
assert "compose build frontend" in frontend, frontend
assert "compose up -d --no-deps --no-build --wait --wait-timeout 180 frontend" in frontend, frontend
failed = exercise(
    "dc_cmd(){ echo \"compose $*\"; case $* in \"build frontend\") return 1;; esac; }; "
    "if start_frontend_in_mode docker; then exit 99; fi"
)
assert "compose build frontend" in failed, failed
assert not any("--wait" in line for line in failed), failed

db = exercise("start_db_in_mode docker")
replica = "compose up -d --pull missing --no-recreate --wait --wait-timeout 180 postgres_replica"
assert "migrate" in db and replica in db, db
assert db.index("migrate") < db.index(replica) < db.index("provision postgres_replica"), db
failed = exercise(
    "apply_migrations_docker(){ return 1; }; "
    "if start_db_in_mode docker; then exit 99; fi"
)
assert replica not in failed, failed
failed_stop = exercise(
    "is_container_running(){ [[ $1 == \"$DB_REPLICA_CONTAINER\" ]]; }; "
    "dc_cmd(){ echo \"compose $*\"; return 1; }; "
    "bash(){ echo native-setup-invoked; }; "
    "if start_db_in_mode local; then exit 99; fi"
)
assert "compose stop postgres postgres_replica" in failed_stop, failed_stop
assert "native-setup-invoked" not in failed_stop, failed_stop
backend = "compose up -d --no-build --no-deps --wait --wait-timeout 180 backend backend-2"
backend_calls = exercise("start_backend_in_mode docker docker")
assert backend_calls.index("compose build backend") < backend_calls.index(backend), backend_calls
full = exercise("action_start", "4")
assert full.index(replica) < full.index(backend) < full.index("verify https"), full
first_service = next(i for i, line in enumerate(full) if line.startswith("compose up "))
assert full.index("compose pull --policy missing postgres postgres_replica proxy") < first_service, full
assert full.index("compose build backend frontend") < first_service, full
assert sum(line.startswith("compose build ") for line in full) == 1, full
failed_pull = exercise(
    'dc_cmd(){ echo "compose $*"; [[ "$1" != pull ]]; }; '
    'if action_start; then exit 99; fi', "4",
)
assert not any(line.startswith(("compose build ", "compose up ")) for line in failed_pull), failed_pull
failed_build = exercise(
    'dc_cmd(){ echo "compose $*"; [[ "$1" != build ]]; }; '
    'if action_recreate_services; then exit 99; fi', "4",
)
assert not any(line.startswith("compose up ") for line in failed_build), failed_build


failed_docker = exercise(
    "control_compose_ready(){ return 1; }; if action_start; then exit 99; fi", "4"
)
assert not any(line.startswith("compose ") for line in failed_docker), failed_docker
failed_port = exercise("if start_backend_in_mode local docker; then exit 99; fi")
assert not any("Backend local solicitado" in line for line in failed_port), failed_port
failed_credentials = exercise(
    "DB_APP_PASSWORD=$DB_PASSWORD; if start_backend_in_mode docker docker; then exit 99; fi"
)
assert not any(line.startswith("compose ") for line in failed_credentials), failed_credentials
assert "compose restart backend backend-2" in exercise("restart_backend_auto")
assert "compose stop backend backend-2" in exercise("action_stop")
recreate = exercise("action_recreate_services", "4")
applications = "compose up -d --no-build --no-deps --force-recreate --wait --wait-timeout 180 backend backend-2 frontend"
assert recreate.index(replica) < recreate.index(applications) < recreate.index("verify https"), recreate
rebuild = exercise("action_recreate_all_nocache")
pull = "compose pull postgres postgres_replica proxy"
assert rebuild.index(pull) < rebuild.index("compose build --no-cache --pull backend frontend"), rebuild
assert rebuild.index(replica) < rebuild.index(applications) < rebuild.index("verify https"), rebuild

# Verify action_recreate_db runs dependency preflight before backup/destructive steps
recreate_db_docker = exercise(
    "read_inputs=(1 1); read_idx=0; "
    "read(){ printf -v \"${!#}\" '%s' \"${read_inputs[$read_idx]}\"; read_idx=$((read_idx+1)); }; "
    "bash(){ echo \"bash $*\"; }; "
    "docker(){ echo \"docker $*\"; }; "
    "ls(){ echo 'fixture/backup_test.sql.gz'; }; "
    "action_recreate_db"
)
assert recreate_db_docker.index("compose pull --policy missing postgres postgres_replica") < recreate_db_docker.index("bash fixture/database/scripts/backup-db.sh --docker -y"), recreate_db_docker

failed_recreate_db = exercise(
    "read_inputs=(1 2 CONFIRMAR); read_idx=0; "
    "read(){ printf -v \"${!#}\" '%s' \"${read_inputs[$read_idx]}\"; read_idx=$((read_idx+1)); }; "
    "control_compose_ready(){ return 1; }; "
    "docker(){ echo \"docker $*\"; }; "
    "if action_recreate_db; then exit 99; fi"
)
assert not any(line.startswith(("compose ", "docker ")) for line in failed_recreate_db), failed_recreate_db

recreate_db_local = exercise(
    "read_inputs=(2 1); read_idx=0; "
    "read(){ printf -v \"${!#}\" '%s' \"${read_inputs[$read_idx]}\"; read_idx=$((read_idx+1)); }; "
    "control_native_postgres_tools(){ echo 'native_pg_tools'; }; "
    "control_ensure_dependency(){ echo \"ensure $*\"; }; "
    "bash(){ echo \"bash $*\"; }; "
    "psql(){ echo \"psql $*\"; }; "
    "ls(){ echo 'fixture/backup_test.sql.gz'; }; "
    "action_recreate_db"
)
assert recreate_db_local.index("native_pg_tools") < recreate_db_local.index("bash fixture/database/scripts/backup-db.sh --local -y"), recreate_db_local
assert "ensure gzip gzip" in recreate_db_local and "ensure pg_dump PostgreSQL Client (pg_dump) postgresql" in recreate_db_local, recreate_db_local

local_start = exercise(
    "ask_service_mode(){ echo local; }; "
    "control_native_postgres_tools(){ echo 'native_pg_tools'; }; "
    "control_prepare_native_backend(){ echo 'native_be_tools'; }; "
    "control_prepare_native_frontend(){ echo 'native_fe_tools'; }; "
    "start_db_in_mode(){ echo \"start_db $*\"; }; "
    "start_backend_in_mode(){ echo \"start_be $*\"; }; "
    "start_frontend_in_mode(){ echo \"start_fe $*\"; }; "
    "action_start",
    "4",
)
assert local_start[:6] == [
    "native_pg_tools",
    "native_be_tools",
    "native_fe_tools",
    "start_db local",
    "start_be local local",
    "start_fe local",
], local_start

print("OK: ambas API administradas y migraciones antes de levantar la réplica PostgreSQL.")
