#!/usr/bin/env bash
# ==============================================================================
# Script: database/scripts/backup-db.sh
# Descripción: Respaldo automatizado completo (y WAL/incremental opcional) de
#   PostgreSQL (soporta instancia nativa en SO o contenedor Docker).
# ==============================================================================

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
source "$REPO_ROOT/scripts/lib/deps.sh"

DB_NAME="${DB_NAME:-postgre_recidencias}"
DB_USER="${DB_USER:-residency_user}"
DB_PASSWORD="${DB_PASSWORD:-SecurePassword2026!}"
DB_HOST="${DB_HOST:-127.0.0.1}"
DB_PORT="${DB_PORT:-5439}"
# Los nombres internos de Docker no resuelven en el host local
if [ "$DB_HOST" = "host.docker.internal" ] || [ "$DB_HOST" = "postgres" ]; then
    DB_HOST="127.0.0.1"
    DB_PORT="${DB_EXTERNAL_PORT:-5439}"
fi
DB_CONTAINER="${DB_CONTAINER:-residencia-v2-db}"
BACKUP_DIR="${BACKUP_DIR:-$REPO_ROOT/backups}"
RETENTION_DAYS="${RETENTION_DAYS:-14}"
MODE="${DB_MODE:-auto}" # auto | local | docker
SKIP_PROMPT=false

for arg in "$@"; do
    case "$arg" in
        -y|--yes) SKIP_PROMPT=true ;;
        --local) MODE="local" ;;
        --docker) MODE="docker" ;;
    esac
done
export SKIP_PROMPT

mkdir -p "$BACKUP_DIR"
TIMESTAMP="$(date +"%Y%m%d_%H%M%S")"
BACKUP_FILE="${BACKUP_DIR}/backup_${DB_NAME}_${TIMESTAMP}.sql.gz"

ensure_dependency "gzip" "gzip" "gzip"

# Detectar modo automáticamente si es 'auto'
if [ "$MODE" = "auto" ]; then
    if command -v docker >/dev/null 2>&1 && docker ps --format '{{.Names}}' 2>/dev/null | grep -Eq "^${DB_CONTAINER}\$"; then
        MODE="docker"
    else
        MODE="local"
    fi
fi

echo -e "${CYAN}======================================================================${NC}"
echo -e "${CYAN}  💾 TecNM Residencias - Respaldo de Base de Datos (${MODE})${NC}"
echo -e "${CYAN}======================================================================${NC}"

if [ "$MODE" = "docker" ]; then
    ensure_dependency "docker" "Docker" "docker"
    if ! docker ps --format '{{.Names}}' | grep -Eq "^${DB_CONTAINER}\$"; then
        echo -e "${RED}❌ El contenedor '${DB_CONTAINER}' no está en ejecución.${NC}"
        exit 1
    fi
    echo -e "   ${YELLOW}⏳ Generando respaldo comprimido desde contenedor ${DB_CONTAINER}...${NC}"
    docker exec "$DB_CONTAINER" pg_dump -U "$DB_USER" -d "$DB_NAME" --clean --if-exists | gzip > "$BACKUP_FILE"
else
    ensure_dependency "pg_dump" "PostgreSQL Client (pg_dump)" "postgresql"
    export PGPASSWORD="$DB_PASSWORD"
    echo -e "   ${YELLOW}⏳ Generando respaldo comprimido desde PostgreSQL local (${DB_HOST}:${DB_PORT})...${NC}"
    pg_dump -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" --clean --if-exists | gzip > "$BACKUP_FILE"
    unset PGPASSWORD
fi

BACKUP_SIZE="$(du -h "$BACKUP_FILE" | awk '{print $1}')"
echo -e "   ${GREEN}✅ Respaldo creado:${NC} ${WHITE}${BACKUP_FILE}${NC} (${BACKUP_SIZE})"

# Política de retención
if [ "$RETENTION_DAYS" -gt 0 ] 2>/dev/null; then
    DELETED_COUNT="$(find "$BACKUP_DIR" -name "backup_${DB_NAME}_*.sql*" -type f -mtime +"$RETENTION_DAYS" -print -delete | wc -l)"
    if [ "$DELETED_COUNT" -gt 0 ]; then
        echo -e "   ${YELLOW}🧹 Limpieza: ${DELETED_COUNT} respaldo(s) antiguos (> ${RETENTION_DAYS} días) eliminados.${NC}"
    fi
fi
