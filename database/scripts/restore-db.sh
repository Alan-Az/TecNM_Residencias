#!/usr/bin/env bash
# ==============================================================================
# Script: database/scripts/restore-db.sh
# Descripción: Restauración controlada de respaldos (.sql o .sql.gz) para
#   recuperación ante desastres (Disaster Recovery). Soporta PostgreSQL nativo
#   y contenedor Docker.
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
if [ "$DB_HOST" = "host.docker.internal" ] || [ "$DB_HOST" = "postgres" ]; then
    DB_HOST="127.0.0.1"
    DB_PORT="${DB_EXTERNAL_PORT:-5439}"
fi
DB_CONTAINER="${DB_CONTAINER:-residencia-v2-db}"
MODE="${DB_MODE:-auto}"
SKIP_PROMPT=false
BACKUP_FILE=""

for arg in "$@"; do
    case "$arg" in
        -y|--yes) SKIP_PROMPT=true ;;
        --local) MODE="local" ;;
        --docker) MODE="docker" ;;
        *)
            if [ -z "$BACKUP_FILE" ]; then
                BACKUP_FILE="$arg"
            fi
            ;;
    esac
done
export SKIP_PROMPT

if [ -z "$BACKUP_FILE" ] || [ ! -f "$BACKUP_FILE" ]; then
    echo -e "${RED}❌ Uso: $0 <ruta_al_respaldo.sql[.gz]> [--local|--docker] [-y]${NC}"
    exit 1
fi

if [ "$MODE" = "auto" ]; then
    if command -v docker >/dev/null 2>&1 && docker ps --format '{{.Names}}' 2>/dev/null | grep -Eq "^${DB_CONTAINER}\$"; then
        MODE="docker"
    else
        MODE="local"
    fi
fi

echo -e "${CYAN}======================================================================${NC}"
echo -e "${CYAN}  ♻️  TecNM Residencias - Restauración de Base de Datos (${MODE})${NC}"
echo -e "${CYAN}======================================================================${NC}"
echo -e "   📄 Archivo : ${WHITE}${BACKUP_FILE}${NC}"
echo -e "   🎯 Destino : ${WHITE}${DB_NAME} (${MODE})${NC}"

if [ "$SKIP_PROMPT" = false ] && [ -t 0 ]; then
    echo -e "\n${YELLOW}⚠️  ADVERTENCIA: La restauración sobrescribirá los datos actuales en '${DB_NAME}'.${NC}"
    read -r -p "👉 ¿Confirmas restaurar este respaldo? [s/N]: " confirm
    case "$confirm" in
        [sS][iI]|[sS]) ;;
        *)
            echo -e "${YELLOW}🛑 Restauración cancelada por el usuario.${NC}"
            exit 0
            ;;
    esac
fi

restore_stream() {
    if [[ "$BACKUP_FILE" == *.gz ]]; then
        ensure_dependency "gzip" "gzip" "gzip"
        gzip -dc "$BACKUP_FILE"
    else
        cat "$BACKUP_FILE"
    fi
}

if [ "$MODE" = "docker" ]; then
    ensure_dependency "docker" "Docker" "docker"
    restore_stream | docker exec -i "$DB_CONTAINER" psql -U "$DB_USER" -d "$DB_NAME" -v ON_ERROR_STOP=1
else
    ensure_dependency "psql" "PostgreSQL Client (psql)" "postgresql"
    export PGPASSWORD="$DB_PASSWORD"
    restore_stream | psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -v ON_ERROR_STOP=1
    unset PGPASSWORD
fi

echo -e "\n${GREEN}✅ Base de datos restaurada correctamente desde ${BACKUP_FILE}.${NC}"
