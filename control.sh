#!/usr/bin/env bash
# ==============================================================================
# Script: control.sh
# Descripción: Panel unificado de control (Linux) para TecNM Residencias.
#   Reemplaza start-all.sh, start-backend.sh y start-frontend.sh.
#   Soporta modo Contenerizado (Docker) y Local/Nativo, verificación de
#   dependencias bajo demanda, y recreación de BD (con o sin respaldo).
# ==============================================================================

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"
source "$SCRIPT_DIR/scripts/lib/deps.sh"

# Cargar variables de .env de forma segura (soporta valores con espacios sin comillas)
if [ -f "$SCRIPT_DIR/.env" ]; then
    while IFS= read -r line || [ -n "$line" ]; do
        line="${line%$'\r'}"
        [[ -z "$line" || "$line" =~ ^[[:space:]]*# ]] && continue
        if [[ "$line" =~ ^[[:space:]]*([A-Za-z_][A-Za-z0-9_]*)=(.*)$ ]]; then
            key="${BASH_REMATCH[1]}"
            val="${BASH_REMATCH[2]}"
            val="${val#\"}" ; val="${val%\"}"
            val="${val#\'}" ; val="${val%\'}"
            export "${key}=${val}"
        fi
    done < "$SCRIPT_DIR/.env"
fi

DB_NAME="${DB_NAME:-postgre_recidencias}"
DB_USER="${DB_USER:-residency_user}"
DB_PASSWORD="${DB_PASSWORD:-}"
DB_EXTERNAL_PORT="${DB_EXTERNAL_PORT:-5439}"
DB_REPLICA_EXTERNAL_PORT="${DB_REPLICA_EXTERNAL_PORT:-5440}"
BACKEND_PORT="${BACKEND_PORT:-5185}"
BACKEND_2_PORT="${BACKEND_2_PORT:-5186}"
FRONTEND_PORT="${FRONTEND_PORT:-5085}"
PROXY_PORT="${PROXY_PORT:-8080}"
DB_CONTAINER="residencia-v2-db"
DB_REPLICA_CONTAINER="residencia-v2-db-replica"
BACKEND_CONTAINER="residencia-v2-backend"
BACKEND_2_CONTAINER="residencia-v2-backend-2"
FRONTEND_CONTAINER="residencia-v2-frontend"
PROXY_CONTAINER="residencia-v2-proxy"

MAGENTA='\033[0;35m'
BOLD='\033[1m'
GRAY='\033[0;90m'

PID_DIR="$SCRIPT_DIR/.run"
mkdir -p "$PID_DIR"

SKIP_PROMPT=false
for arg in "$@"; do
    case "$arg" in
        -y|--yes) SKIP_PROMPT=true ;;
    esac
done
export SKIP_PROMPT

# ------------------------------------------------------------------------------
# Utilidades de detección de estado y puertos
# ------------------------------------------------------------------------------
is_port_listening() {
    local port="$1"
    if command -v ss >/dev/null 2>&1; then
        ss -tln 2>/dev/null | grep -qE ":${port}\b"
    elif command -v lsof >/dev/null 2>&1; then
        lsof -i :"$port" -sTCP:LISTEN >/dev/null 2>&1
    else
        (exec 3<>"/dev/tcp/127.0.0.1/${port}") 2>/dev/null
    fi
}

is_container_running() {
    local name="$1"
    command -v docker >/dev/null 2>&1 && \
        docker ps --filter "name=^${name}$" --filter "status=running" --format "{{.Names}}" 2>/dev/null | grep -qx "$name"
}

get_service_status_line() {
    local port="$1"
    local container="$2"
    local pid_file="$3"

    if is_container_running "$container"; then
        echo -e "${GREEN}● ACTIVO${NC} ${CYAN}[Docker]${NC}"
    elif [ -n "$pid_file" ] && [ -f "$pid_file" ] && kill -0 "$(cat "$pid_file" 2>/dev/null)" 2>/dev/null; then
        echo -e "${GREEN}● ACTIVO${NC} ${MAGENTA}[Local PID $(cat "$pid_file")]${NC}"
    elif is_port_listening "$port"; then
        echo -e "${GREEN}● ACTIVO${NC} ${YELLOW}[Nativo/Puerto ${port}]${NC}"
    else
        echo -e "${RED}○ DETENIDO${NC}"
    fi
}

print_header() {
    clear 2>/dev/null || true
    echo -e "${CYAN}${BOLD}========================================================================${NC}"
    echo -e "${CYAN}${BOLD}   🏛️  TecNM Campus Monclova — Panel de Control (Residencias V2)       ${NC}"
    echo -e "${CYAN}${BOLD}========================================================================${NC}"
    printf "  ${WHITE}%-22s${NC} | ${YELLOW}%-12s${NC} | %s\n" "Servicio" "Puerto" "Estado"
    echo -e "  ${GRAY}-----------------------+--------------+-------------------------------${NC}"
    printf "  %-22s | %-12s | %b\n" "🐘 PostgreSQL (BD)"     "$DB_EXTERNAL_PORT" "$(get_service_status_line "$DB_EXTERNAL_PORT" "$DB_CONTAINER" "")"
    printf "  %-22s | %-12s | %b\n" "🐘 PostgreSQL (Réplica)" "$DB_REPLICA_EXTERNAL_PORT" "$(get_service_status_line "$DB_REPLICA_EXTERNAL_PORT" "$DB_REPLICA_CONTAINER" "")"
    printf "  %-22s | %-12s | %b\n" "⚙️  Backend (.NET 10)"  "$BACKEND_PORT"     "$(get_service_status_line "$BACKEND_PORT" "$BACKEND_CONTAINER" "$PID_DIR/backend.pid")"
    printf "  %-22s | %-12s | %b\n" "⚙️  Backend HA (.NET 10)" "$BACKEND_2_PORT"  "$(get_service_status_line "$BACKEND_2_PORT" "$BACKEND_2_CONTAINER" "")"
    printf "  %-22s | %-12s | %b\n" "🌐 Frontend (Vue 3)"   "$FRONTEND_PORT"    "$(get_service_status_line "$FRONTEND_PORT" "$FRONTEND_CONTAINER" "$PID_DIR/frontend.pid")"
    printf "  %-22s | %-12s | %b\n" "🛡️  Nginx Proxy"        "$PROXY_PORT"       "$(get_service_status_line "$PROXY_PORT" "$PROXY_CONTAINER" "")"
    echo -e "${CYAN}${BOLD}========================================================================${NC}\n"
}

dc_cmd() {
    if docker compose version >/dev/null 2>&1; then
        docker compose "$@"
    else
        docker-compose "$@"
    fi
}

ask_target_scope() {
    local action_label="$1"
    local include_db="${2:-false}"
    echo -e "\n${CYAN}📌 ¿Qué deseas ${action_label}?${NC}" >&2
    echo -e "   ${WHITE}1)${NC} Solo Backend (.NET API)" >&2
    echo -e "   ${WHITE}2)${NC} Solo Frontend (Vue 3)" >&2
    echo -e "   ${WHITE}3)${NC} Ambos (Backend + Frontend)" >&2
    if [ "$include_db" = true ]; then
        echo -e "   ${WHITE}4)${NC} Base de Datos (PostgreSQL)" >&2
        echo -e "   ${WHITE}5)${NC} Todo el Stack (BD + Backend + Frontend + Proxy)" >&2
    else
        echo -e "   ${WHITE}4)${NC} Todo el Stack (BD + Backend + Frontend + Proxy)" >&2
    fi
    echo -e "   ${WHITE}0)${NC} Volver" >&2
    read -r -p "👉 Elige una opción: " scope_choice
    echo "$scope_choice"
}

ask_service_mode() {
    local service_label="$1"
    local default_opt="${2:-1}"
    echo -e "\n${CYAN}🔀 ¿Dónde deseas ejecutar ${WHITE}${service_label}${CYAN}?${NC}" >&2
    echo -e "   ${WHITE}1)${NC} Contenerizado (Docker)" >&2
    echo -e "   ${WHITE}2)${NC} Local / Nativo (sin contenedor)" >&2
    read -r -p "👉 Elige una opción [1/2] (por defecto ${default_opt}): " mode_choice
    mode_choice="${mode_choice:-$default_opt}"
    case "$mode_choice" in
        2) echo "local" ;;
        *) echo "docker" ;;
    esac
}

stop_conflicting_db() {
    local target_mode="$1"
    if [ "$target_mode" != "docker" ]; then
        if is_container_running "$DB_CONTAINER" || is_container_running "$DB_REPLICA_CONTAINER"; then
            echo -e "   ${YELLOW}🔄 Deteniendo contenedores de BD Docker para usar PostgreSQL local en puerto ${DB_EXTERNAL_PORT}...${NC}"
            dc_cmd stop postgres postgres_replica 2>/dev/null || true
        fi
    fi
}

sync_env_db_target() {
    local db_mode="$1"
    local new_host="host.docker.internal"
    local new_port="$DB_EXTERNAL_PORT"
    if [ "$db_mode" = "docker" ]; then
        new_host="postgres"
        new_port="5432"
    fi
    export DB_HOST="$new_host"
    export DB_PORT="$new_port"

    local env_file="$SCRIPT_DIR/.env"
    if [ -f "$env_file" ]; then
        if grep -qE "^DB_HOST=" "$env_file"; then
            sed -i -E "s|^DB_HOST=.*|DB_HOST=${new_host}|" "$env_file"
        else
            echo "DB_HOST=${new_host}" >> "$env_file"
        fi
        if grep -qE "^DB_PORT=" "$env_file"; then
            sed -i -E "s|^DB_PORT=.*|DB_PORT=${new_port}|" "$env_file"
        else
            echo "DB_PORT=${new_port}" >> "$env_file"
        fi
    fi
}

start_db_in_mode() {
    local db_mode="$1"
    [[ -n "$DB_PASSWORD" ]] || { echo 'Configura DB_PASSWORD en .env antes de iniciar la base.' >&2; return 1; }
    stop_conflicting_db "$db_mode"
    sync_env_db_target "$db_mode"
    if [ "$db_mode" = "docker" ]; then
        ensure_dependency "docker" "Docker" "docker"
        ensure_docker_compose
        echo -e "\n${YELLOW}[BD]${NC} ${CYAN}Levantando PostgreSQL (primario + réplica) en Docker...${NC}"
        dc_cmd up -d postgres postgres_replica
        apply_migrations_docker
    else
        echo -e "\n${YELLOW}[BD]${NC} ${CYAN}Verificando PostgreSQL nativo en el SO (puerto ${DB_EXTERNAL_PORT})...${NC}"
        bash "$SCRIPT_DIR/database/scripts/setup-local-postgres.sh"
    fi
}

start_backend_in_mode() {
    local be_mode="$1"
    local db_mode="$2"
    ensure_jwt_secret "$SCRIPT_DIR/.env"
    [[ -n "$DB_PASSWORD" && -n "${JWT_SECRET:-}" ]] || { echo 'Configura DB_PASSWORD y JWT_SECRET en .env antes de iniciar el backend.' >&2; return 1; }
    sync_env_db_target "$db_mode"
    if [ "$be_mode" = "docker" ]; then
        ensure_dependency "docker" "Docker" "docker"
        ensure_docker_compose
        if [ "$db_mode" = "local" ]; then
            echo -e "\n${YELLOW}[Backend]${NC} ${CYAN}Levantando Backend + Backend-2 en Docker → conectado a BD Nativa (host.docker.internal:${DB_EXTERNAL_PORT})...${NC}"
            DB_HOST="host.docker.internal" DB_PORT="$DB_EXTERNAL_PORT" dc_cmd up -d --build --no-deps --force-recreate backend backend-2
        else
            echo -e "\n${YELLOW}[Backend]${NC} ${CYAN}Levantando Backend + Backend-2 en Docker → conectado a BD Docker (postgres:5432)...${NC}"
            DB_HOST="postgres" DB_PORT="5432" dc_cmd up -d --build --no-deps --force-recreate backend backend-2
        fi
        echo -e "   ${GREEN}✅ Backend Docker iniciado.${NC}"
    else
        echo -e "\n${YELLOW}[Backend]${NC} ${CYAN}Iniciando Backend .NET local → conectado a PostgreSQL en 127.0.0.1:${DB_EXTERNAL_PORT} (${db_mode})...${NC}"
        ensure_dependency "dotnet" ".NET SDK" "dotnet"
        stop_local_pid "$PID_DIR/backend.pid" "Backend"
        DOTNET_ROLL_FORWARD=Major \
        ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=${DB_EXTERNAL_PORT};Database=${DB_NAME};Username=${DB_USER};Password=${DB_PASSWORD}" \
        Jwt__Secret="$JWT_SECRET" \
        nohup dotnet run --project "$SCRIPT_DIR/backend/TecNM.Residency.csproj" --launch-profile http \
            > "$PID_DIR/backend.log" 2>&1 &
        echo $! > "$PID_DIR/backend.pid"
        echo -e "   ${GREEN}✅ Backend local iniciado (PID $(cat "$PID_DIR/backend.pid"), log: .run/backend.log).${NC}"
    fi
}

start_frontend_in_mode() {
    local fe_mode="$1"
    if [ "$fe_mode" = "docker" ]; then
        ensure_dependency "docker" "Docker" "docker"
        ensure_docker_compose
        echo -e "\n${YELLOW}[Frontend]${NC} ${CYAN}Levantando Frontend en Docker...${NC}"
        dc_cmd up -d --no-deps frontend
        echo -e "   ${GREEN}✅ Frontend Docker iniciado.${NC}"
    else
        echo -e "\n${YELLOW}[Frontend]${NC} ${CYAN}Verificando Node.js / pnpm e iniciando Frontend local...${NC}"
        ensure_dependency "node" "Node.js" "node"
        stop_local_pid "$PID_DIR/frontend.pid" "Frontend"
        local pkg="pnpm"
        if ! command -v pnpm >/dev/null 2>&1; then
            if command -v npm >/dev/null 2>&1; then pkg="npm"; else ensure_dependency "pnpm" "pnpm" "pnpm"; fi
        fi
        (
            cd "$SCRIPT_DIR/frontend"
            [ ! -d "node_modules" ] && $pkg install
            if [ -d "$SCRIPT_DIR/tests/frontend" ] && [ ! -d "$SCRIPT_DIR/tests/frontend/node_modules" ]; then
                (cd "$SCRIPT_DIR/tests/frontend" && $pkg install)
            fi
            if [ "$pkg" = "pnpm" ]; then
                nohup pnpm dev > "$PID_DIR/frontend.log" 2>&1 &
            else
                nohup npm run dev > "$PID_DIR/frontend.log" 2>&1 &
            fi
            echo $! > "$PID_DIR/frontend.pid"
        )
        echo -e "   ${GREEN}✅ Frontend local iniciado (PID $(cat "$PID_DIR/frontend.pid"), log: .run/frontend.log).${NC}"
    fi
}

apply_migrations_docker() {
    echo -e "   ${CYAN}🔄 Verificando migraciones SQL en contenedor PostgreSQL...${NC}"
    for _ in {1..15}; do
        if docker exec "$DB_CONTAINER" pg_isready -U "$DB_USER" -d "$DB_NAME" >/dev/null 2>&1; then
            break
        fi
        sleep 1
    done
    local has_legacy_users
    has_legacy_users="$(docker exec "$DB_CONTAINER" psql -tAc "SELECT 1 FROM information_schema.tables WHERE table_schema='public' AND table_name='users';" -U "$DB_USER" -d "$DB_NAME" 2>/dev/null || echo "")"
    if [ "$has_legacy_users" = "1" ] && [ -d "$SCRIPT_DIR/docs/database/migrations" ]; then
        for mig_file in "$SCRIPT_DIR"/docs/database/migrations/*.sql; do
            if [ -f "$mig_file" ]; then
                echo "Aplicando $(basename "$mig_file")..."
                if ! docker exec -i "$DB_CONTAINER" psql -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" < "$mig_file"; then
                    echo "Falló la migración $(basename "$mig_file"). Se detuvo el proceso; revisa el estado de la base." >&2
                    return 1
                fi
            fi
        done
    else
        echo -e "   ${GRAY}Esquema federado detectado; omitiendo migraciones legacy de tabla 'users'.${NC}"
    fi
    if [ -f "$SCRIPT_DIR/docs/database/02_views_and_triggers.sql" ]; then
        echo "Aplicando 02_views_and_triggers.sql..."
        if ! docker exec -i "$DB_CONTAINER" psql -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" < "$SCRIPT_DIR/docs/database/02_views_and_triggers.sql"; then
            echo "Falló 02_views_and_triggers.sql. Se detuvo el proceso; revisa el estado de la base." >&2
            return 1
        fi
    fi
    echo -e "   ${GREEN}✅ Migraciones verificadas.${NC}"
}

# ------------------------------------------------------------------------------
# Acciones principales
# ------------------------------------------------------------------------------
action_start() {
    local scope
    scope="$(ask_target_scope "iniciar" false)"
    [ "$scope" = "0" ] && return 0

    local db_mode="local"
    local be_mode="docker"
    local fe_mode="docker"

    if [ "$scope" = "1" ] || [ "$scope" = "3" ] || [ "$scope" = "4" ]; then
        db_mode="$(ask_service_mode "Base de Datos (PostgreSQL)" 2)"
        start_db_in_mode "$db_mode"
        be_mode="$(ask_service_mode "Backend (.NET 10)" 1)"
        start_backend_in_mode "$be_mode" "$db_mode"
    fi

    if [ "$scope" = "2" ] || [ "$scope" = "3" ] || [ "$scope" = "4" ]; then
        fe_mode="$(ask_service_mode "Frontend (Vue 3)" 1)"
        start_frontend_in_mode "$fe_mode"
    fi

    if [ "$scope" = "4" ] && [ "$be_mode" = "docker" ] && [ "$fe_mode" = "docker" ]; then
        echo -e "\n${YELLOW}[Proxy]${NC} ${CYAN}Levantando Nginx Proxy inverso en Docker (puerto ${PROXY_PORT})...${NC}"
        dc_cmd up -d --no-deps proxy
    fi

    echo -e "\n${GREEN}✅ Operación de inicio completada (modo mixto soportado).${NC}"
}

action_status() {
    echo -e "\n${CYAN}${BOLD}📊 Estatus Detallado del Sistema:${NC}"
    if command -v docker >/dev/null 2>&1; then
        echo -e "\n${YELLOW}🐳 Contenedores Docker:${NC}"
        dc_cmd ps || true
        echo -e "\n${YELLOW}📈 Consumo de Recursos (RAM / CPU):${NC}"
        docker stats --no-stream --format "table {{.Name}}\t{{.CPUPerc}}\t{{.MemUsage}}\t{{.NetIO}}" 2>/dev/null || true
    fi
    if command -v systemctl >/dev/null 2>&1; then
        echo -e "\n${YELLOW}🐘 Servicio PostgreSQL Nativo:${NC}"
        systemctl is-active postgresql 2>/dev/null && echo -e "   ${GREEN}Activo${NC}" || echo -e "   ${GRAY}Inactivo${NC}"
    fi
}

stop_local_pid() {
    local pid_file="$1"
    local name="$2"
    if [ -f "$pid_file" ]; then
        local pid
        pid="$(cat "$pid_file" 2>/dev/null || true)"
        if [ -n "$pid" ] && kill -0 "$pid" 2>/dev/null; then
            kill "$pid" 2>/dev/null || true
            sleep 1
            kill -9 "$pid" 2>/dev/null || true
            echo -e "   ${GREEN}✅ ${name} local (PID ${pid}) detenido.${NC}"
        fi
        rm -f "$pid_file"
    fi
}

action_stop() {
    local scope
    scope="$(ask_target_scope "detener" true)"
    [ "$scope" = "0" ] && return 0

    echo -e "\n${YELLOW}🛑 Deteniendo servicios seleccionados...${NC}"
    case "$scope" in
        1)
            stop_local_pid "$PID_DIR/backend.pid" "Backend"
            (is_container_running "$BACKEND_CONTAINER" || is_container_running "$BACKEND_2_CONTAINER") && dc_cmd stop backend backend-2
            ;;
        2)
            stop_local_pid "$PID_DIR/frontend.pid" "Frontend"
            is_container_running "$FRONTEND_CONTAINER" && dc_cmd stop frontend
            ;;
        3)
            stop_local_pid "$PID_DIR/backend.pid" "Backend"
            stop_local_pid "$PID_DIR/frontend.pid" "Frontend"
            command -v docker >/dev/null 2>&1 && dc_cmd stop backend backend-2 frontend 2>/dev/null || true
            ;;
        4)
            (is_container_running "$DB_CONTAINER" || is_container_running "$DB_REPLICA_CONTAINER") && dc_cmd stop postgres postgres_replica
            if command -v systemctl >/dev/null 2>&1 && systemctl is-active --quiet postgresql 2>/dev/null; then
                read -r -p "👉 ¿Detener también el servicio PostgreSQL nativo del SO? [s/N]: " stop_pg
                [[ "$stop_pg" =~ ^[sS] ]] && run_privileged systemctl stop postgresql
            fi
            ;;
        5)
            stop_local_pid "$PID_DIR/backend.pid" "Backend"
            stop_local_pid "$PID_DIR/frontend.pid" "Frontend"
            command -v docker >/dev/null 2>&1 && dc_cmd down 2>/dev/null || true
            ;;
        *) echo -e "${RED}❌ Opción inválida.${NC}" ;;
    esac
    echo -e "${GREEN}✅ Operación de detención finalizada.${NC}"
}

restart_backend_auto() {
    if is_container_running "$BACKEND_CONTAINER" || is_container_running "$BACKEND_2_CONTAINER"; then
        dc_cmd restart backend backend-2
    else
        local active_db="local"
        is_container_running "$DB_CONTAINER" && active_db="docker"
        start_backend_in_mode "local" "$active_db"
    fi
}

restart_frontend_auto() {
    if is_container_running "$FRONTEND_CONTAINER"; then
        dc_cmd restart frontend
    else
        start_frontend_in_mode "local"
    fi
}

action_restart() {
    local scope
    scope="$(ask_target_scope "reiniciar" false)"
    [ "$scope" = "0" ] && return 0

    case "$scope" in
        1) restart_backend_auto ;;
        2) restart_frontend_auto ;;
        3) restart_backend_auto; restart_frontend_auto ;;
        4)
            is_container_running "$DB_CONTAINER" && dc_cmd restart postgres
            is_container_running "$DB_REPLICA_CONTAINER" && dc_cmd restart postgres_replica
            restart_backend_auto
            restart_frontend_auto
            is_container_running "$PROXY_CONTAINER" && dc_cmd restart proxy
            ;;
        *) echo -e "${RED}❌ Opción inválida.${NC}"; return 1 ;;
    esac
    echo -e "${GREEN}✅ Servicios reiniciados correctamente.${NC}"
}

action_recreate_services() {
    local scope
    scope="$(ask_target_scope "recrear (rebuild sin perder datos)" false)"
    [ "$scope" = "0" ] && return 0

    ensure_dependency "docker" "Docker" "docker"
    ensure_docker_compose

    if is_container_running "$DB_CONTAINER"; then
        sync_env_db_target "docker"
    else
        sync_env_db_target "local"
    fi

    echo -e "\n${CYAN}🔨 Reconstruyendo y recreando contenedores seleccionados (BD: ${DB_HOST}:${DB_PORT})...${NC}"
    case "$scope" in
        1) dc_cmd up -d --build --force-recreate --no-deps backend backend-2 ;;
        2) dc_cmd up -d --build --force-recreate --no-deps frontend ;;
        3) dc_cmd up -d --build --force-recreate --no-deps backend backend-2 frontend ;;
        4) dc_cmd up -d --build --force-recreate --no-deps backend backend-2 frontend proxy ;;
        *) echo -e "${RED}❌ Opción inválida.${NC}"; return 1 ;;
    esac
    echo -e "${GREEN}✅ Servicios recreados correctamente.${NC}"
}

action_recreate_all_nocache() {
    echo -e "\n${MAGENTA}${BOLD}🧹 Recrear TODO el Stack sin caché (Pull + Build --no-cache + Force Recreate)${NC}"
    echo -e "   ${GRAY}• Descargará imágenes base actualizadas (ej. PostgreSQL 19, Nginx, .NET, Node)${NC}"
    echo -e "   ${GRAY}• Reconstruirá Backend, Backend-2 y Frontend sin usar caché de Docker${NC}"
    echo -e "   ${GRAY}• Recreará todos los contenedores preservando los volúmenes de datos${NC}"

    if [ "$SKIP_PROMPT" != true ]; then
        read -r -p "👉 ¿Continuar con la reconstrucción total sin caché? [s/N]: " confirm
        [[ "$confirm" =~ ^[sS]$ ]] || { echo -e "   Operación cancelada."; return 0; }
    fi

    ensure_dependency "docker" "Docker" "docker"
    ensure_docker_compose
    sync_env_db_target "docker"

    echo -e "\n${CYAN}[1/3] Actualizando imágenes base remotas (PostgreSQL y Proxy)...${NC}"
    dc_cmd pull postgres postgres_replica proxy

    echo -e "\n${CYAN}[2/3] Reconstruyendo servicios sin caché (--no-cache --pull)...${NC}"
    dc_cmd build --no-cache --pull

    echo -e "\n${CYAN}[3/3] Recreando todo el stack (--force-recreate --remove-orphans)...${NC}"
    dc_cmd up -d --force-recreate --remove-orphans

    echo -e "${GREEN}✅ Todo el stack fue reconstruido y recreado sin caché.${NC}"
}

action_recreate_db() {
    echo -e "\n${CYAN}${BOLD}🗄️  Recrear Base de Datos PostgreSQL${NC}"
    echo -e "   ${WHITE}1)${NC} Base de Datos Contenerizada (Docker)"
    echo -e "   ${WHITE}2)${NC} Base de Datos Local (PostgreSQL Nativo en el SO)"
    echo -e "   ${WHITE}0)${NC} Volver"
    read -r -p "👉 Elige el entorno de la BD: " db_env
    [ "$db_env" = "0" ] && return 0

    echo -e "\n${CYAN}📌 ¿Cómo deseas recrear la Base de Datos?${NC}"
    echo -e "   ${GREEN}1)${NC} Recrear ${BOLD}MANTENIENDO la información existente${NC} (respaldo automático + reconstrucción + restauración + migraciones)"
    echo -e "   ${RED}2)${NC} ${BOLD}BORRAR TODA${NC} la base de datos y recrearla desde 0 (pérdida total de datos)"
    echo -e "   ${WHITE}0)${NC} Cancelar"
    read -r -p "👉 Elige una opción: " db_action
    [ "$db_action" = "0" ] && return 0

    local mode_flag="--local"
    local target_db_mode="local"
    if [ "$db_env" = "1" ]; then
        mode_flag="--docker"
        target_db_mode="docker"
    fi

    if [ "$db_action" = "1" ]; then
        if [ "$db_env" = "2" ] && command -v systemctl >/dev/null 2>&1; then
            if ! systemctl is-active --quiet postgresql 2>/dev/null; then
                echo -e "\n${YELLOW}🔄 Iniciando servicio PostgreSQL nativo para respaldar los datos...${NC}"
                run_privileged systemctl start postgresql
                sleep 2
            fi
        fi
        echo -e "\n${YELLOW}[Paso 1/4]${NC} ${CYAN}Creando respaldo de seguridad de los datos actuales...${NC}"
        bash "$SCRIPT_DIR/database/scripts/backup-db.sh" "$mode_flag" -y
        local latest_backup
        latest_backup="$(ls -t "$SCRIPT_DIR"/backups/backup_"${DB_NAME}"_*.sql.gz | head -n 1)"
        echo -e "   ${GREEN}✅ Respaldo guardado en: ${latest_backup}${NC}"

        stop_conflicting_db "$target_db_mode"

        if [ "$db_env" = "1" ]; then
            ensure_dependency "docker" "Docker" "docker"
            ensure_docker_compose
            echo -e "\n${YELLOW}[Paso 2/4]${NC} ${CYAN}Recreando contenedores y volúmenes de PostgreSQL (primario + réplica)...${NC}"
            dc_cmd stop postgres postgres_replica || true
            dc_cmd rm -f postgres postgres_replica || true
            docker volume rm residenciastecnm-v2_postgres_v2_data residenciastecnm-v2_postgres_v2_replica_data 2>/dev/null || true
            dc_cmd up -d postgres postgres_replica
            for _ in {1..20}; do
                docker exec "$DB_CONTAINER" pg_isready -U "$DB_USER" -d "$DB_NAME" >/dev/null 2>&1 && break
                sleep 1
            done
            docker exec "$DB_CONTAINER" psql -U "$DB_USER" -d "$DB_NAME" -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;" >/dev/null
        else
            echo -e "\n${YELLOW}[Paso 2/4]${NC} ${CYAN}Limpiando esquema 'public' y recreando estructura local...${NC}"
            export PGPASSWORD="$DB_PASSWORD"
            psql -h 127.0.0.1 -p "$DB_EXTERNAL_PORT" -U "$DB_USER" -d "$DB_NAME" -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;"
            unset PGPASSWORD
        fi

        echo -e "\n${YELLOW}[Paso 3/4]${NC} ${CYAN}Restaurando la información respaldada...${NC}"
        bash "$SCRIPT_DIR/database/scripts/restore-db.sh" "$latest_backup" "$mode_flag" -y

        echo -e "\n${YELLOW}[Paso 4/4]${NC} ${CYAN}Aplicando migraciones idempotentes...${NC}"
        if [ "$db_env" = "1" ]; then
            apply_migrations_docker
        else
            bash "$SCRIPT_DIR/database/scripts/setup-local-postgres.sh" -y
        fi
        echo -e "\n${GREEN}✅ Base de datos recreada conservando toda la información.${NC}"

    elif [ "$db_action" = "2" ]; then
        echo -e "\n${RED}${BOLD}⚠️  PELIGRO: Esto eliminará TODOS los datos, usuarios, proyectos y documentos de '${DB_NAME}'.${NC}"
        read -r -p "👉 Escribe 'CONFIRMAR' en mayúsculas para continuar: " confirm_wipe
        if [ "$confirm_wipe" != "CONFIRMAR" ]; then
            echo -e "${YELLOW}🛑 Operación cancelada. No se borró nada.${NC}"
            return 0
        fi

        stop_conflicting_db "$target_db_mode"

        if [ "$db_env" = "1" ]; then
            ensure_dependency "docker" "Docker" "docker"
            ensure_docker_compose
            echo -e "\n${YELLOW}[Paso 1/2]${NC} ${CYAN}Eliminando volúmenes y recreando PostgreSQL (primario + réplica) desde 0...${NC}"
            dc_cmd stop postgres postgres_replica || true
            dc_cmd rm -f postgres postgres_replica || true
            docker volume rm residenciastecnm-v2_postgres_v2_data residenciastecnm-v2_postgres_v2_replica_data 2>/dev/null || true
            dc_cmd up -d postgres postgres_replica
            echo -e "\n${YELLOW}[Paso 2/2]${NC} ${CYAN}Aplicando migraciones iniciales...${NC}"
            apply_migrations_docker
        else
            ensure_dependency "psql" "PostgreSQL Client (psql)" "postgresql"
            echo -e "\n${YELLOW}[Paso 1/2]${NC} ${CYAN}Eliminando y recreando BD local '${DB_NAME}' desde 0...${NC}"
            run_privileged su - postgres -c "psql -p ${DB_EXTERNAL_PORT} -c \"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname='${DB_NAME}' AND pid <> pg_backend_pid();\"" >/dev/null 2>&1 || true
            run_privileged su - postgres -c "psql -p ${DB_EXTERNAL_PORT} -c \"DROP DATABASE IF EXISTS ${DB_NAME};\""
            echo -e "\n${YELLOW}[Paso 2/2]${NC} ${CYAN}Inicializando esquema desde 0 con setup-local-postgres.sh...${NC}"
            bash "$SCRIPT_DIR/database/scripts/setup-local-postgres.sh" -y
        fi
        echo -e "\n${GREEN}✅ Base de datos borrada y recreada desde 0 correctamente.${NC}"
    else
        echo -e "${RED}❌ Opción inválida.${NC}"
    fi
}

action_switch_db() {
    local current_mode="local"
    if is_container_running "$DB_CONTAINER"; then
        current_mode="docker"
    fi

    echo -e "\n${CYAN}${BOLD}🔀 Cambiar de Base de Datos (Docker ↔ Local)${NC}"
    echo -e "   Estado actual detectado: ${WHITE}${current_mode}${NC} (.env: ${DB_HOST:-?}:${DB_PORT:-?})"
    echo -e "   ${WHITE}1)${NC} Usar PostgreSQL Contenerizado (Docker)"
    echo -e "   ${WHITE}2)${NC} Usar PostgreSQL Local / Nativo (SO)"
    echo -e "   ${WHITE}0)${NC} Volver"
    read -r -p "👉 ¿A qué base de datos deseas moverte?: " sw_choice
    [ "$sw_choice" = "0" ] && return 0

    local target_mode="local"
    [ "$sw_choice" = "1" ] && target_mode="docker"

    read -r -p "👉 ¿Deseas copiar los datos actuales hacia la BD destino (${target_mode}) antes de cambiar? [s/N]: " copy_data
    local backup_file=""
    if [[ "$copy_data" =~ ^[sS] ]]; then
        local src_flag="--local"
        [ "$current_mode" = "docker" ] && src_flag="--docker"
        echo -e "\n${YELLOW}[1/3]${NC} ${CYAN}Respaldando datos desde la BD actual (${current_mode})...${NC}"
        bash "$SCRIPT_DIR/database/scripts/backup-db.sh" "$src_flag" -y
        backup_file="$(ls -t "$SCRIPT_DIR"/backups/backup_"${DB_NAME}"_*.sql.gz | head -n 1)"
    fi

    echo -e "\n${YELLOW}[2/3]${NC} ${CYAN}Cambiando a PostgreSQL ${target_mode} y sincronizando .env...${NC}"
    start_db_in_mode "$target_mode"

    if [ -n "$backup_file" ] && [ -f "$backup_file" ]; then
        echo -e "\n${YELLOW}[2b/3]${NC} ${CYAN}Migrando datos respaldados hacia la BD ${target_mode}...${NC}"
        if [ "$target_mode" = "docker" ]; then
            docker exec "$DB_CONTAINER" psql -U "$DB_USER" -d "$DB_NAME" -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;" >/dev/null
            bash "$SCRIPT_DIR/database/scripts/restore-db.sh" "$backup_file" --docker -y
            apply_migrations_docker
        else
            export PGPASSWORD="$DB_PASSWORD"
            psql -h 127.0.0.1 -p "$DB_EXTERNAL_PORT" -U "$DB_USER" -d "$DB_NAME" -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;" >/dev/null
            unset PGPASSWORD
            bash "$SCRIPT_DIR/database/scripts/restore-db.sh" "$backup_file" --local -y
            bash "$SCRIPT_DIR/database/scripts/setup-local-postgres.sh" -y
        fi
    fi

    echo -e "\n${YELLOW}[3/3]${NC} ${CYAN}Reconectando Backend si está en ejecución...${NC}"
    if is_container_running "$BACKEND_CONTAINER"; then
        start_backend_in_mode "docker" "$target_mode"
    elif [ -f "$PID_DIR/backend.pid" ] && kill -0 "$(cat "$PID_DIR/backend.pid" 2>/dev/null)" 2>/dev/null; then
        start_backend_in_mode "local" "$target_mode"
    else
        echo -e "   ${GRAY}ℹ️  Backend detenido. Cuando lo inicies usará la BD ${target_mode} automáticamente.${NC}"
    fi

    echo -e "\n${GREEN}✅ Cambio de base de datos completado (activo: ${target_mode}).${NC}"
}

# ------------------------------------------------------------------------------
# Bucle principal del menú
# ------------------------------------------------------------------------------
main_menu() {
    while true; do
        print_header
        echo -e "${WHITE}${BOLD}Selecciona una acción:${NC}"
        echo -e "  ${GREEN}1)${NC} 🚀 Iniciar / Levantar servicios (Backend / Frontend / Ambos / Todo)"
        echo -e "  ${CYAN}2)${NC} 📊 Ver estatus detallado y recursos"
        echo -e "  ${YELLOW}3)${NC} 🛑 Detener servicios"
        echo -e "  ${BLUE:-'\033[0;34m'}4)${NC} 🔄 Reiniciar servicios"
        echo -e "  ${MAGENTA}5)${NC} 🔨 Recrear servicios (Rebuild sin perder datos)"
        echo -e "  ${RED}6)${NC} 🗄️  Recrear Base de Datos (Contenerizada o Local | Con o sin datos)"
        echo -e "  ${CYAN}7)${NC} 🔀 Cambiar de Base de Datos (Docker ↔ Local, con migración opcional)"
        echo -e "  ${MAGENTA}8)${NC} 🧹 Recrear TODO sin caché (Pull + Build --no-cache + Force Recreate)"
        echo -e "  ${GRAY}0)${NC} 👋 Salir"
        echo ""
        read -r -p "👉 Opción: " opt

        case "$opt" in
            1) action_start ;;
            2) action_status ;;
            3) action_stop ;;
            4) action_restart ;;
            5) action_recreate_services ;;
            6) action_recreate_db ;;
            7) action_switch_db ;;
            8) action_recreate_all_nocache ;;
            0)
                echo -e "${CYAN}👋 Saliendo del panel de control.${NC}"
                exit 0
                ;;
            *)
                echo -e "${RED}❌ Opción no válida.${NC}"
                ;;
        esac
        echo ""
        read -r -p "Presiona [Enter] para continuar..." _pause
    done
}

# Permitir invocación directa con subcomando (ej. ./control.sh status | recreate-all)
case "${1:-}" in
    status) print_header; action_status ;;
    recreate-all) action_recreate_all_nocache ;;
    *) main_menu ;;
esac
