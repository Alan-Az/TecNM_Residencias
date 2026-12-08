#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
source "$REPO_ROOT/scripts/lib/deps.sh"

DB_NAME="${DB_NAME:-postgre_recidencias}"
DB_USER="${DB_USER:-residency_user}"
DB_HOST="${DB_HOST:-127.0.0.1}"
DB_PORT="${DB_PORT:-5439}"
DB_CONTAINER="${DB_CONTAINER:-residencia-v2-db}"
DB_MODE="${DB_MODE:-auto}"
MONTHS_AHEAD="${AUDIT_PARTITION_MONTHS_AHEAD:-12}"
DRY_RUN=false

for arg in "$@"; do
    case "$arg" in
        --dry-run) DRY_RUN=true ;;
        --docker) DB_MODE=docker ;;
        --local) DB_MODE=local ;;
        *) echo "Opción no reconocida: $arg" >&2; exit 1 ;;
    esac
done

if [[ ! "$MONTHS_AHEAD" =~ ^[0-9]+$ ]] || (( MONTHS_AHEAD > 24 )); then
    echo 'AUDIT_PARTITION_MONTHS_AHEAD debe estar entre 0 y 24.' >&2
    exit 1
fi

if [ "$DB_MODE" = auto ]; then
    if command -v docker >/dev/null 2>&1 && docker ps --format '{{.Names}}' 2>/dev/null | grep -Fxq "$DB_CONTAINER"; then
        DB_MODE=docker
    else
        DB_MODE=local
    fi
fi

if [ "$DB_MODE" = docker ]; then
    ensure_dependency docker 'Docker' docker
    if [ "$DRY_RUN" = true ]; then
        echo "[dry-run] docker exec $DB_CONTAINER psql -U $DB_USER -d $DB_NAME -c 'SELECT ensure_audit_log_partitions($MONTHS_AHEAD)'"
        exit 0
    fi
    docker exec "$DB_CONTAINER" psql -X -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" \
        -c "SELECT public.ensure_audit_log_partitions($MONTHS_AHEAD);"
else
    ensure_dependency psql 'PostgreSQL client' postgresql
    if [ "$DRY_RUN" = true ]; then
        echo "[dry-run] psql -h $DB_HOST -p $DB_PORT -U $DB_USER -d $DB_NAME -c 'SELECT ensure_audit_log_partitions($MONTHS_AHEAD)'"
        exit 0
    fi
    if [ -n "${DB_PASSWORD:-}" ]; then export PGPASSWORD="$DB_PASSWORD"; fi
    psql -X -v ON_ERROR_STOP=1 -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" \
        -c "SELECT public.ensure_audit_log_partitions($MONTHS_AHEAD);"
    unset PGPASSWORD || true
fi
