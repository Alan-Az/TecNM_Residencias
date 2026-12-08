#!/usr/bin/env bash
# ==============================================================================
# Script: database/scripts/setup-replication.sh
# Descripción: Configura replicación Streaming (Maestro-Esclavo) en PostgreSQL
#   nativo para consultas de reportes en solo lectura sin afectar transacciones.
#   Requerimiento: Tópicos de Base de Datos (IFF-1026) - Proyecto Integrador VII
# ==============================================================================

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
source "$REPO_ROOT/scripts/lib/deps.sh"

PRIMARY_HOST="${PRIMARY_HOST:-127.0.0.1}"
PRIMARY_PORT="${PRIMARY_PORT:-5439}"
REPLICA_PORT="${REPLICA_PORT:-5440}"
REPL_USER="${REPL_USER:-replicator}"
REPL_PASSWORD="${REPL_PASSWORD:-}"
REPLICA_DATA_DIR="${REPLICA_DATA_DIR:-/var/lib/postgresql/replica_data}"
SKIP_PROMPT=false
INIT_REPLICA=false

for arg in "$@"; do
    case "$arg" in
        -y|--yes) SKIP_PROMPT=true ;;
        --init-replica) INIT_REPLICA=true ;;
    esac
done
export SKIP_PROMPT

if [ -z "$REPL_PASSWORD" ]; then
    echo 'Configura REPL_PASSWORD antes de preparar la replicación.' >&2
    exit 1
fi

echo -e "${CYAN}======================================================================${NC}"
echo -e "${CYAN}  🔁 TecNM Residencias - Configuración de Replicación Maestro-Esclavo${NC}"
echo -e "${CYAN}======================================================================${NC}"

ensure_dependency "psql" "PostgreSQL Client (psql)" "postgresql"
ensure_dependency "pg_basebackup" "PostgreSQL pg_basebackup" "postgresql"

SERVER_VERSION_NUM="$(run_privileged su - postgres -c "psql -p ${PRIMARY_PORT} -tAc 'SHOW server_version_num;'" | tr -d '[:space:]')"
BASEBACKUP_VERSION="$(pg_basebackup --version | awk '{print $NF}')"
if [[ ! "$SERVER_VERSION_NUM" =~ ^19[0-9]{4}$ || "$BASEBACKUP_VERSION" != 19.* ]]; then
    echo "La replicación nativa requiere servidor y pg_basebackup PostgreSQL 19; servidor=${SERVER_VERSION_NUM:-desconocido}, cliente=${BASEBACKUP_VERSION:-desconocido}." >&2
    exit 1
fi

# 1. Crear rol de replicación en el nodo Maestro
echo -e "\n${CYAN}[1/3] Configurando rol de replicación '${REPL_USER}' en Maestro (${PRIMARY_PORT})...${NC}"
REPL_EXISTS="$(run_privileged env PRIMARY_PORT="$PRIMARY_PORT" REPL_USER="$REPL_USER" su -m postgres -c 'printf "%s\n" "SELECT 1 FROM pg_roles WHERE rolname = :'\''repl_user'\'';" | psql -p "$PRIMARY_PORT" -tA -v repl_user="$REPL_USER"' | tr -d '[:space:]')"
if [ "$REPL_EXISTS" != "1" ]; then
    run_privileged env PRIMARY_PORT="$PRIMARY_PORT" REPL_USER="$REPL_USER" REPL_PASSWORD="$REPL_PASSWORD" su -m postgres -c 'printf "%s\n" "CREATE ROLE :\"repl_user\" WITH REPLICATION LOGIN PASSWORD :'\''repl_pass'\'';" | psql -p "$PRIMARY_PORT" -v ON_ERROR_STOP=1 -v repl_user="$REPL_USER" -v repl_pass="$REPL_PASSWORD"'
    echo -e "   ${GREEN}✅ Rol '${REPL_USER}' creado.${NC}"
else
    echo -e "   ${GREEN}✅ Rol '${REPL_USER}' ya existe.${NC}"
fi

# 2. Ajustar postgresql.conf y pg_hba.conf en el Maestro para Streaming Replication
echo -e "\n${CYAN}[2/3] Verificando parámetros WAL en Maestro...${NC}"
PG_CONF="$(run_privileged su - postgres -c "psql -p ${PRIMARY_PORT} -tAc \"SHOW config_file;\"" | tr -d '[:space:]')"
PG_HBA="$(run_privileged su - postgres -c "psql -p ${PRIMARY_PORT} -tAc \"SHOW hba_file;\"" | tr -d '[:space:]')"

NEEDS_RELOAD=false
if [ -n "$PG_CONF" ] && run_privileged test -f "$PG_CONF"; then
    if ! run_privileged grep -Eq "^wal_level\s*=\s*replica" "$PG_CONF"; then
        echo "wal_level = replica" | run_privileged tee -a "$PG_CONF" >/dev/null
        echo "max_wal_senders = 5" | run_privileged tee -a "$PG_CONF" >/dev/null
        echo "wal_keep_size = 256MB" | run_privileged tee -a "$PG_CONF" >/dev/null
        NEEDS_RELOAD=true
    fi
fi

if [ -n "$PG_HBA" ] && run_privileged test -f "$PG_HBA"; then
    if ! run_privileged grep -Eq "^host\s+replication\s+${REPL_USER}" "$PG_HBA"; then
        echo "host    replication     ${REPL_USER}    127.0.0.1/32            scram-sha-256" | run_privileged tee -a "$PG_HBA" >/dev/null
        echo "host    replication     ${REPL_USER}    10.0.0.0/8              scram-sha-256" | run_privileged tee -a "$PG_HBA" >/dev/null
        echo "host    replication     ${REPL_USER}    172.16.0.0/12           scram-sha-256" | run_privileged tee -a "$PG_HBA" >/dev/null
        NEEDS_RELOAD=true
    fi
fi

if [ "$NEEDS_RELOAD" = true ] && command -v systemctl >/dev/null 2>&1; then
    echo -e "   ${YELLOW}🔄 Reiniciando Maestro para habilitar wal_level=replica...${NC}"
    run_privileged systemctl restart postgresql
fi
echo -e "   ${GREEN}✅ Maestro preparado para replicación streaming.${NC}"

# 3. Inicializar réplica local opcionalmente con pg_basebackup
if [ "$INIT_REPLICA" = true ]; then
    echo -e "\n${CYAN}[3/3] Inicializando nodo Réplica en ${REPLICA_DATA_DIR} (puerto ${REPLICA_PORT})...${NC}"
    if [ -d "$REPLICA_DATA_DIR" ] && [ "$(ls -A "$REPLICA_DATA_DIR" 2>/dev/null)" ]; then
        echo -e "   ${YELLOW}⚠️  ${REPLICA_DATA_DIR} ya contiene datos. No se sobrescribirá.${NC}"
        exit 0
    fi

    run_privileged mkdir -p "$REPLICA_DATA_DIR"
    run_privileged chown -R postgres:postgres "$REPLICA_DATA_DIR"
    run_privileged chmod 700 "$REPLICA_DATA_DIR"

    run_privileged env PGPASSWORD="$REPL_PASSWORD" PRIMARY_HOST="$PRIMARY_HOST" PRIMARY_PORT="$PRIMARY_PORT" REPL_USER="$REPL_USER" REPLICA_DATA_DIR="$REPLICA_DATA_DIR" su -m postgres -c 'pg_basebackup -h "$PRIMARY_HOST" -p "$PRIMARY_PORT" -U "$REPL_USER" -D "$REPLICA_DATA_DIR" -Fp -Xs -P -R'

    echo "port = ${REPLICA_PORT}" | run_privileged tee -a "${REPLICA_DATA_DIR}/postgresql.conf" >/dev/null
    echo "hot_standby = on" | run_privileged tee -a "${REPLICA_DATA_DIR}/postgresql.conf" >/dev/null

    echo -e "   ${GREEN}✅ Réplica inicializada en ${REPLICA_DATA_DIR}.${NC}"
    echo -e "   ${CYAN}💡 Para iniciar la réplica en puerto ${REPLICA_PORT}:${NC}"
    echo -e "      sudo -u postgres pg_ctl -D ${REPLICA_DATA_DIR} start"
else
    echo -e "\n${CYAN}[3/3] Maestro listo. Ejecuta con ${WHITE}--init-replica${CYAN} si deseas clonar una réplica local en puerto ${REPLICA_PORT}.${NC}"
fi
