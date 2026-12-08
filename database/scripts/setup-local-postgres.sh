#!/usr/bin/env bash
# ==============================================================================
# Script: database/scripts/setup-local-postgres.sh
# Descripción: Configura PostgreSQL nativo (sin contenedor) en Debian/Ubuntu/Arch
#   con el puerto, usuario, base de datos y migraciones requeridas por TecNM
#   Residencias. Verifica dependencias antes de usarlas y protege datos previos.
# ==============================================================================

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"

# Cargar helper de dependencias
source "$REPO_ROOT/scripts/lib/deps.sh"

DB_NAME="${DB_NAME:-postgre_recidencias}"
DB_USER="${DB_USER:-residency_user}"
DB_PASSWORD="${DB_PASSWORD:-}"
DB_PORT="${DB_EXTERNAL_PORT:-${DB_PORT:-5439}}"
DB_HOST="${DB_HOST:-127.0.0.1}"
if [ "$DB_HOST" = "host.docker.internal" ] || [ "$DB_HOST" = "postgres" ]; then
    DB_HOST="127.0.0.1"
fi

SKIP_PROMPT=false
WITH_DEMO=false

for arg in "$@"; do
    case "$arg" in
        -y|--yes) SKIP_PROMPT=true ;;
        --with-demo) WITH_DEMO=true ;;
    esac
done
export SKIP_PROMPT

if [ -z "$DB_PASSWORD" ]; then
    echo 'Configura DB_PASSWORD antes de preparar PostgreSQL.' >&2
    exit 1
fi

export DB_APP_USER="${DB_APP_USER:-residency_app}"
: "${DB_APP_PASSWORD:?Configura DB_APP_PASSWORD}"
if [[ ! "$DB_APP_USER" =~ ^[a-z_][a-z0-9_]*$ ||
      ! "$DB_NAME" =~ ^[a-zA-Z0-9_-]+$ ||
      ! "$DB_PORT" =~ ^[0-9]+$ ]]; then
    echo "Identidad o puerto PostgreSQL inválidos." >&2
    exit 1
fi
if [[ "$DB_APP_USER" == "$DB_USER" || "$DB_APP_PASSWORD" == "$DB_PASSWORD" || "$DB_APP_PASSWORD" == *'"'* ]]; then
    echo "La cuenta de API y su contraseña deben ser distintas de las administrativas." >&2
    exit 1
fi

echo -e "${CYAN}======================================================================${NC}"
echo -e "${CYAN}  🐘 TecNM Residencias - Configuración de PostgreSQL Nativo (Local)${NC}"
echo -e "${CYAN}======================================================================${NC}"

# 1. Verificar dependencias sin asumir que están instaladas
ensure_dependency "psql" "PostgreSQL Client (psql)" "postgresql"
ensure_dependency "postgres" "PostgreSQL Server" "postgresql"

# 2. Inicializar clúster si es Arch/CachyOS y aún no existe PG_VERSION (verificado con privilegios porque data/ es 0700)
if [ -d "/var/lib/postgres" ] && [ ! -d "/etc/postgresql" ]; then
    if ! run_privileged test -f "/var/lib/postgres/data/PG_VERSION"; then
        DATA_CONTENT="$(run_privileged ls -A /var/lib/postgres/data 2>/dev/null || true)"
        if [ -z "$DATA_CONTENT" ]; then
            echo -e "\n${YELLOW}⚙️  El clúster de PostgreSQL aún no ha sido inicializado en /var/lib/postgres/data.${NC}"
            if [ "$SKIP_PROMPT" = false ] && [ -t 0 ]; then
                read -r -p "👉 ¿Deseas inicializar el clúster de PostgreSQL ahora? [S/n]: " init_ans
                case "$init_ans" in
                    [nN][oO]|[nN])
                        echo -e "${RED}🛑 Operación cancelada por el usuario.${NC}"
                        exit 1
                        ;;
                esac
            fi
            run_privileged su - postgres -c "initdb --locale=C.UTF-8 --encoding=UTF8 -D /var/lib/postgres/data"
            echo -e "   ${GREEN}✅ Clúster inicializado.${NC}"
        else
            echo -e "   ${YELLOW}ℹ️  /var/lib/postgres/data ya contiene archivos (se omite initdb).${NC}"
        fi
    fi
fi

# 3. Iniciar servicio postgresql si no está activo
if command -v systemctl >/dev/null 2>&1; then
    if ! systemctl is-active --quiet postgresql; then
        echo -e "\n${YELLOW}🔄 El servicio 'postgresql' no está activo. Iniciando...${NC}"
        run_privileged systemctl enable --now postgresql
    fi
    echo -e "   ${GREEN}✅ Servicio PostgreSQL activo.${NC}"
elif command -v service >/dev/null 2>&1; then
    run_privileged service postgresql start || true
fi

# 4. Detectar puerto actual del PostgreSQL NATIVO (vía socket local, sin confundir con Docker)
detect_native_pg_port() {
    if run_privileged su - postgres -c "pg_isready -p ${DB_PORT}" >/dev/null 2>&1; then
        echo "$DB_PORT"
    elif run_privileged su - postgres -c "pg_isready -p 5432" >/dev/null 2>&1; then
        echo "5432"
    else
        echo ""
    fi
}

ACTIVE_PORT="$(detect_native_pg_port)"
if [ -z "$ACTIVE_PORT" ]; then
    echo -e "${RED}❌ El PostgreSQL nativo no responde por socket local en el puerto ${DB_PORT} ni en el 5432.${NC}"
    exit 1
fi
echo -e "   ${CYAN}ℹ️  PostgreSQL nativo detectado en puerto ${ACTIVE_PORT}.${NC}"

SERVER_VERSION_NUM="$(run_privileged su - postgres -c "psql -p ${ACTIVE_PORT} -tAc 'SHOW server_version_num;'" | tr -d '[:space:]')"
if [[ ! "$SERVER_VERSION_NUM" =~ ^[0-9]+$ ]] || (( SERVER_VERSION_NUM < 190000 || SERVER_VERSION_NUM >= 200000 )); then
    echo "Se requiere PostgreSQL 19 nativo (server_version_num 190000–199999); encontrado: ${SERVER_VERSION_NUM:-desconocido}." >&2
    exit 1
fi
echo -e "   ${GREEN}✅ PostgreSQL 19 verificado.${NC}"

if [ "$ACTIVE_PORT" != "$DB_PORT" ]; then
    echo -e "${RED}❌ PostgreSQL ya usa el puerto ${ACTIVE_PORT}. No se cambiará su configuración porque podría afectar otras aplicaciones.${NC}"
    echo -e "   Para usar esta instancia con Residencias, configura DB_EXTERNAL_PORT=${ACTIVE_PORT} en .env y vuelve a ejecutar el panel."
    exit 1
fi

# 5. Configurar puerto objetivo (5439) y autenticación local si es necesario
PG_CONF="$(run_privileged su - postgres -c "psql -p ${ACTIVE_PORT} -tAc \"SHOW config_file;\"" | tr -d '[:space:]')"
PG_HBA="$(run_privileged su - postgres -c "psql -p ${ACTIVE_PORT} -tAc \"SHOW hba_file;\"" | tr -d '[:space:]')"

NEEDS_RESTART=false

if [ -n "$PG_CONF" ] && run_privileged test -f "$PG_CONF"; then
    # Permitir conexiones desde Docker bridge (host.docker.internal) además de localhost
    if ! run_privileged grep -Eq "^listen_addresses\s*=\s*'\*'" "$PG_CONF"; then
        if run_privileged grep -Eq "^#?listen_addresses\s*=" "$PG_CONF"; then
            run_privileged sed -i -E "s/^#?listen_addresses\s*=.*/listen_addresses = '*'/" "$PG_CONF"
        else
            echo "listen_addresses = '*'" | run_privileged tee -a "$PG_CONF" >/dev/null
        fi
        NEEDS_RESTART=true
    fi
fi

if [ -n "$PG_HBA" ] && run_privileged test -f "$PG_HBA"; then
    # Asegurar autenticación por contraseña (scram-sha-256 / md5) en localhost y subredes Docker
    if ! run_privileged grep -Eq "^host\s+all\s+all\s+127\.0\.0\.1/32\s+(scram-sha-256|md5)" "$PG_HBA"; then
        echo "host    all             all             127.0.0.1/32            scram-sha-256" | run_privileged tee -a "$PG_HBA" >/dev/null
        NEEDS_RESTART=true
    fi
    if ! run_privileged grep -Eq "^host\s+all\s+all\s+172\.16\.0\.0/12" "$PG_HBA"; then
        echo "host    all             all             172.16.0.0/12           scram-sha-256" | run_privileged tee -a "$PG_HBA" >/dev/null
        NEEDS_RESTART=true
    fi
    if ! run_privileged grep -Eq "^host\s+all\s+all\s+192\.168\.0\.0/16" "$PG_HBA"; then
        echo "host    all             all             192.168.0.0/16          scram-sha-256" | run_privileged tee -a "$PG_HBA" >/dev/null
        NEEDS_RESTART=true
    fi
fi

if [ "$NEEDS_RESTART" = true ] && command -v systemctl >/dev/null 2>&1; then
    # Verificar si un contenedor Docker está ocupando el puerto objetivo antes de reiniciar PostgreSQL nativo
    if [ "$ACTIVE_PORT" != "$DB_PORT" ] && command -v docker >/dev/null 2>&1; then
        if docker ps --filter "name=residencia-v2-db" --filter "status=running" --format "{{.Names}}" 2>/dev/null | grep -q "residencia-v2-db"; then
            echo -e "\n${YELLOW}⚠️  El contenedor 'residencia-v2-db' está ocupando el puerto ${DB_PORT}.${NC}"
            if [ "$SKIP_PROMPT" = true ] || [ ! -t 0 ]; then
                docker stop residencia-v2-db >/dev/null
            else
                read -r -p "👉 ¿Deseas detener el contenedor 'residencia-v2-db' para usar PostgreSQL nativo en el puerto ${DB_PORT}? [S/n]: " stop_docker
                case "$stop_docker" in
                    [nN][oO]|[nN])
                        echo -e "${RED}🛑 Operación cancelada. El puerto ${DB_PORT} sigue ocupado por Docker.${NC}"
                        exit 1
                        ;;
                    *)
                        docker stop residencia-v2-db >/dev/null
                        echo -e "   ${GREEN}✅ Contenedor detenido.${NC}"
                        ;;
                esac
            fi
        fi
    fi

    echo -e "   ${CYAN}🔄 Reiniciando PostgreSQL para aplicar puerto ${DB_PORT} y pg_hba.conf...${NC}"
    run_privileged systemctl restart postgresql
    for _ in {1..15}; do
        if run_privileged su - postgres -c "pg_isready -p ${DB_PORT}" >/dev/null 2>&1; then
            break
        fi
        sleep 1
    done
fi

# 6. Crear rol y base de datos si no existen
echo -e "\n${CYAN}🔧 Verificando rol '${DB_USER}' y base de datos '${DB_NAME}'...${NC}"
ROLE_EXISTS="$(run_privileged env DB_PORT="$DB_PORT" DB_USER="$DB_USER" su -m postgres -c 'printf "%s\n" "SELECT 1 FROM pg_roles WHERE rolname = :'\''db_user'\'';" | psql -p "$DB_PORT" -tA -v db_user="$DB_USER"' | tr -d '[:space:]')"
if [ "$ROLE_EXISTS" != "1" ]; then
    run_privileged env DB_PORT="$DB_PORT" DB_USER="$DB_USER" DB_PASSWORD="$DB_PASSWORD" su -m postgres -c 'printf "%s\n" "CREATE ROLE :\"db_user\" WITH LOGIN PASSWORD :'\''db_pass'\'';" | psql -p "$DB_PORT" -v ON_ERROR_STOP=1 -v db_user="$DB_USER" -v db_pass="$DB_PASSWORD"'
    echo -e "   ${GREEN}✅ Rol '${DB_USER}' creado.${NC}"
else
    echo -e "   ${GREEN}✅ Rol '${DB_USER}' existente; se conserva su contraseña.${NC}"
fi

DB_EXISTS="$(run_privileged env DB_PORT="$DB_PORT" DB_NAME="$DB_NAME" su -m postgres -c 'printf "%s\n" "SELECT 1 FROM pg_database WHERE datname = :'\''db_name'\'';" | psql -p "$DB_PORT" -tA -v db_name="$DB_NAME"' | tr -d '[:space:]')"
if [ "$DB_EXISTS" != "1" ]; then
    run_privileged env DB_PORT="$DB_PORT" DB_NAME="$DB_NAME" DB_USER="$DB_USER" su -m postgres -c 'printf "%s\n" "CREATE DATABASE :\"db_name\" OWNER :\"db_user\";" | psql -p "$DB_PORT" -v ON_ERROR_STOP=1 -v db_name="$DB_NAME" -v db_user="$DB_USER"'
    echo -e "   ${GREEN}✅ Base de datos '${DB_NAME}' creada.${NC}"
else
    echo -e "   ${GREEN}✅ Base de datos '${DB_NAME}' ya existe (datos preservados).${NC}"
fi

# 7. Inicializar esquema base SOLO si la BD está vacía (seguro para producción/caliente)
export PGPASSWORD="$DB_PASSWORD"
SCHEMA_EXISTS="$(psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -tAc "SELECT 1 FROM information_schema.tables WHERE table_schema='public' AND table_name='roles';" | tr -d '[:space:]')"

if [ "$SCHEMA_EXISTS" != "1" ]; then
    echo -e "\n${CYAN}📥 Base de datos vacía: aplicando esquema inicial y semillas esenciales...${NC}"
    psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -v ON_ERROR_STOP=1 \
        -f "$REPO_ROOT/docs/database/01_schema_and_essential_seeds.sql"
    echo -e "   ${GREEN}✅ Esquema inicial aplicado.${NC}"

    echo -e "\n${CYAN}🔎 Aplicando índices, las 10 vistas de búsqueda y triggers de auditoría...${NC}"
    psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -v ON_ERROR_STOP=1 \
        -f "$REPO_ROOT/docs/database/02_views_and_triggers.sql"
    echo -e "   ${GREEN}✅ Vistas, índices y triggers aplicados.${NC}"
else
    echo -e "\n${GREEN}✅ Esquema existente detectado: se omitió 01_schema_and_essential_seeds.sql para preservar datos.${NC}"

    legacy_users="$(psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -tAc "SELECT to_regclass('public.users') IS NOT NULL")"
    if [ "$legacy_users" = "t" ]; then
        echo "El esquema legado necesita una ruta de actualización validada antes de aplicar current.txt." >&2
        exit 1
    fi

    echo -e "\n${CYAN}🔎 Verificando índices, vistas de búsqueda y triggers centralizados...${NC}"
    psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -v ON_ERROR_STOP=1 \
        -f "$REPO_ROOT/docs/database/02_views_and_triggers.sql"
    echo -e "   ${GREEN}✅ Vistas, índices y triggers verificados correctamente.${NC}"
fi

PGHOST="$DB_HOST" PGPORT="$DB_PORT" POSTGRES_USER="$DB_USER" POSTGRES_DB="$DB_NAME" \
    bash "$REPO_ROOT/docker/postgres/apply-migrations.sh" "$REPO_ROOT/docs/database/migrations"

# Provision and restrict the API role as the native PostgreSQL administrator.
{
    printf 'POSTGRES_USER=postgres\nPOSTGRES_DB=%q\nPGPORT=%q\nDB_APP_USER=%q\nDB_APP_PASSWORD=%q\n' \
        "$DB_NAME" "$DB_PORT" "$DB_APP_USER" "$DB_APP_PASSWORD"
    printf 'export POSTGRES_USER POSTGRES_DB PGPORT DB_APP_USER DB_APP_PASSWORD\n'
    printf "APP_PROVISION_SQL=\$(awk 1 <<'RESIDENCIAS_SQL'\n"
    while IFS= read -r line || [[ -n "$line" ]]; do printf '%s\n' "$line"; done \
        < "$REPO_ROOT/docs/database/security/provision-app.sql"
    printf '\nRESIDENCIAS_SQL\n)\n'
    while IFS= read -r line || [[ -n "$line" ]]; do printf '%s\n' "$line"; done \
        < "$REPO_ROOT/docker/postgres/provision-app.sh"
} | run_privileged su - postgres -c 'bash -s'

# 9. Datos demo opcionales (solo si se solicita explícitamente)
if [ "$WITH_DEMO" = true ] && [ -f "$REPO_ROOT/docs/database/02_demo_data.sql" ]; then
    echo -e "\n${YELLOW}🧪 Cargando datos de demostración (--with-demo)...${NC}"
    psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -f "$REPO_ROOT/docs/database/02_demo_data.sql" >/dev/null 2>&1 || true
fi

unset PGPASSWORD
echo -e "\n${GREEN}======================================================================${NC}"
echo -e "${GREEN}  ✅ PostgreSQL Nativo listo en ${DB_HOST}:${DB_PORT} (BD: ${DB_NAME})${NC}"
echo -e "${GREEN}======================================================================${NC}"
