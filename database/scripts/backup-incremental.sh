#!/usr/bin/env bash
# ==============================================================================
# Script: database/scripts/backup-incremental.sh
# Descripción: Respaldo incremental/WAL de PostgreSQL (IFF-1026) mediante
#   pg_basebackup / rotación WAL y empaquetado verificado.
# Cron recomendado (Debian/Linux):
#   0 2 * * 0 /ruta/repo/database/scripts/backup-db.sh --docker -y
#   0 2 * * 1-6 /ruta/repo/database/scripts/backup-incremental.sh --docker
# ==============================================================================

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"

DB_USER="${DB_USER:-residency_user}"
DB_NAME="${DB_NAME:-postgre_recidencias}"
DB_CONTAINER="${DB_CONTAINER:-residencia-v2-db}"
BACKUP_DIR="${BACKUP_DIR:-$REPO_ROOT/backups/incremental}"
RETENTION_DAYS="${RETENTION_DAYS:-14}"

mkdir -p "$BACKUP_DIR"
TIMESTAMP="$(date +"%Y%m%d_%H%M%S")"
OUT_FILE="${BACKUP_DIR}/wal_incremental_${DB_NAME}_${TIMESTAMP}.tar.gz"
TMP_DIR="$(mktemp -d "${BACKUP_DIR}/.inc_XXXXXXXX")"
trap 'rm -rf -- "$TMP_DIR"' EXIT

if ! docker ps --format '{{.Names}}' | grep -Eq "^${DB_CONTAINER}\$"; then
    echo "Contenedor ${DB_CONTAINER} no está en ejecución." >&2
    exit 1
fi

echo "Forzando cambio de segmento WAL y generando respaldo incremental..."
docker exec "$DB_CONTAINER" psql -U "$DB_USER" -d "$DB_NAME" -c "SELECT pg_switch_wal();" >/dev/null
docker exec "$DB_CONTAINER" pg_basebackup -U "$DB_USER" -D /tmp/inc_wal_snap -Ft -z -Xs -P >/dev/null
docker cp "${DB_CONTAINER}:/tmp/inc_wal_snap" "$TMP_DIR/snapshot"
docker exec "$DB_CONTAINER" rm -rf /tmp/inc_wal_snap

tar -czf "$OUT_FILE" -C "$TMP_DIR" snapshot
gzip -t "$OUT_FILE"
find "$BACKUP_DIR" -type f -name "wal_incremental_*.tar.gz" -mtime +"$RETENTION_DAYS" -delete

echo "Respaldo incremental generado y verificado: $OUT_FILE ($(du -h "$OUT_FILE" | cut -f1))"
