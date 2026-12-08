#!/usr/bin/env bash
# ==============================================================================
# Script: database/scripts/backup-incremental.sh
# Descripción: Respaldo físico completo diario de PostgreSQL con WAL incluido.
#   Conserva el nombre histórico del script; no genera deltas --incremental.
# Cron recomendado (Debian/Linux):
#   0 2 * * 0 /ruta/repo/database/scripts/backup-db.sh --docker -y
#   0 2 * * 1-6 /ruta/repo/database/scripts/backup-incremental.sh --docker
# ==============================================================================

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
source "$REPO_ROOT/scripts/lib/deps.sh"

DB_USER="${DB_USER:-residency_user}"
DB_NAME="${DB_NAME:-postgre_recidencias}"
DB_PASSWORD="${DB_PASSWORD:-}"
DB_CONTAINER="${DB_CONTAINER:-residencia-v2-db}"
DB_HOST="${DB_HOST:-127.0.0.1}"
DB_PORT="${DB_PORT:-${DB_EXTERNAL_PORT:-5439}}"
REPL_USER="${REPL_USER:-$DB_USER}"
REPL_PASSWORD="${REPL_PASSWORD:-${DB_PASSWORD:-}}"
BACKUP_DIR="${BACKUP_DIR:-$REPO_ROOT/backups/incremental}"
RETENTION_DAYS="${RETENTION_DAYS:-14}"
MODE="${DB_MODE:-auto}"

for arg in "$@"; do
    case "$arg" in
        --docker) MODE=docker ;;
        --local) MODE=local ;;
        *) echo "Opción no reconocida: $arg" >&2; exit 1 ;;
    esac
done

if [ "$MODE" = auto ]; then
    if command -v docker >/dev/null 2>&1 && docker ps --format '{{.Names}}' 2>/dev/null | grep -Fxq "$DB_CONTAINER"; then
        MODE=docker
    else
        MODE=local
    fi
fi

mkdir -p "$BACKUP_DIR"
TIMESTAMP="$(date +"%Y%m%d_%H%M%S")"
OUT_FILE="${BACKUP_DIR}/wal_incremental_${DB_NAME}_${TIMESTAMP}.tar.gz"
TMP_DIR="$(mktemp -d "${BACKUP_DIR}/.inc_XXXXXXXX")"
trap 'rm -rf -- "$TMP_DIR"' EXIT

echo "Forzando cambio de segmento WAL y generando respaldo físico completo (${MODE})..."
if [ "$MODE" = docker ]; then
    if ! docker ps --format '{{.Names}}' | grep -Fxq "$DB_CONTAINER"; then
        echo "Contenedor ${DB_CONTAINER} no está en ejecución." >&2
        exit 1
    fi
    docker exec "$DB_CONTAINER" psql -U "$DB_USER" -d "$DB_NAME" -c "SELECT pg_switch_wal();" >/dev/null
    docker exec "$DB_CONTAINER" pg_basebackup -U "$DB_USER" -D /tmp/inc_wal_snap -Ft -z -Xs -P >/dev/null
    docker cp "${DB_CONTAINER}:/tmp/inc_wal_snap" "$TMP_DIR/snapshot"
    docker exec "$DB_CONTAINER" rm -rf /tmp/inc_wal_snap
else
    ensure_dependency pg_basebackup 'PostgreSQL pg_basebackup' postgresql
    if [ "$DB_HOST" = postgres ] || [ "$DB_HOST" = host.docker.internal ]; then
        DB_HOST=127.0.0.1
        DB_PORT="${DB_EXTERNAL_PORT:-5439}"
    fi
    : "${REPL_PASSWORD:?Configura REPL_PASSWORD para el respaldo físico nativo}"
    export PGPASSWORD="$REPL_PASSWORD"
    psql -X -v ON_ERROR_STOP=1 -h "$DB_HOST" -p "$DB_PORT" -U "$REPL_USER" -d "$DB_NAME" \
        -c "SELECT pg_switch_wal();" >/dev/null
    pg_basebackup -h "$DB_HOST" -p "$DB_PORT" -U "$REPL_USER" \
        -D "$TMP_DIR/snapshot" -Ft -z -Xs -P >/dev/null
    unset PGPASSWORD
fi

tar -czf "$OUT_FILE" -C "$TMP_DIR" snapshot
gzip -t "$OUT_FILE"
find "$BACKUP_DIR" -type f -name "wal_incremental_*.tar.gz" -mtime +"$RETENTION_DAYS" -delete

echo "Respaldo físico completo con WAL generado y verificado: $OUT_FILE ($(du -h "$OUT_FILE" | cut -f1))"
