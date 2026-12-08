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
source "$SCRIPT_DIR/scripts/lib/server-ops.sh"

export COMPOSE_FILE="${COMPOSE_FILE:-$SCRIPT_DIR/docker-compose.yml}"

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
export DB_APP_USER="${DB_APP_USER:-residency_app}"
export DB_APP_PASSWORD="${DB_APP_PASSWORD:-}"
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
    docker compose "$@"
}

server_compose() {
    dc_cmd "$@"
}

control_compose_ready() {
    control_ensure_dependency docker Docker || return 1
    if ! dc_cmd version >/dev/null 2>&1; then
        (SKIP_PROMPT=true ensure_docker_compose true) || return 1
    fi
    if ! dc_cmd version >/dev/null 2>&1; then
        printf '%s\n' 'Docker Compose v2 es necesario para iniciar y verificar los servicios.' >&2
        return 1
    fi
    if ! docker info --format '{{.ServerVersion}}' >/dev/null; then
        printf '%s\n' 'Docker no responde. Inicia el servicio o Docker Desktop y verifica el acceso.' >&2
        return 1
    fi
    if [[ -z "${JWT_SECRET:-}" ]]; then
        control_ensure_dependency python3 "Python 3" || return 1
        ensure_jwt_secret "$SCRIPT_DIR/.env" || return 1
    fi
    dc_cmd config --quiet
}

control_ensure_dependency() {
    (SKIP_PROMPT=true ensure_dependency "$@")
}

control_require_tls() {
    SERVER_CERT="$SCRIPT_DIR/docker/nginx/certs/residencias.crt"
    local key="$SCRIPT_DIR/docker/nginx/certs/residencias.key"
    if [[ ! -s "$SERVER_CERT" || ! -s "$key" ]]; then
        if [[ -e "$SERVER_CERT" || -L "$SERVER_CERT" || -e "$key" || -L "$key" ]]; then
            printf '%s\n' 'El par TLS est? incompleto. Revisa los archivos existentes; el panel no los sobrescribe.' >&2
            return 1
        fi
        control_ensure_dependency openssl OpenSSL || return 1
        MSYS2_ARG_CONV_EXCL='/C=' bash "$SCRIPT_DIR/scripts/generate-tls-certs.sh" || return 1
    else
        control_ensure_dependency openssl OpenSSL || return 1
    fi
    local certificate_key private_key
    certificate_key="$(openssl x509 -in "$SERVER_CERT" -pubkey -noout)" || return 1
    private_key="$(openssl pkey -in "$key" -pubout)" || return 1
    if [[ -z "$certificate_key" || "$certificate_key" != "$private_key" ]] ||
        ! openssl x509 -in "$SERVER_CERT" -checkend 0 -noout >/dev/null; then
        printf '%s\n' 'El certificado TLS venci? o su clave no coincide.' >&2
        return 1
    fi
}

control_find_native_postgres() {
    if command -v postgres >/dev/null 2>&1; then return 0; fi
    local server
    for server in /usr/lib/postgresql/*/bin/postgres; do
        if [[ -x "$server" ]]; then
            export PATH="${server%/*}:$PATH"
            return 0
        fi
    done
    return 1
}

control_native_postgres_tools() {
    control_ensure_dependency psql "Cliente PostgreSQL" postgresql || return 1
    control_ensure_dependency pg_isready "Herramientas PostgreSQL" postgresql || return 1
    if ! control_find_native_postgres; then
        local package
        package="$(resolve_package_name postgresql "$(detect_pkg_manager)")" || return 1
        install_system_package "$package" || return 1
        if ! control_find_native_postgres; then
            printf '%s\n' 'El servidor PostgreSQL sigue sin estar disponible.' >&2
            return 1
        fi
    fi
}

control_prepare_native_backend() {
    control_ensure_dependency dotnet ".NET SDK 10" || return 1
    if ! dotnet --list-sdks | grep -E '^10\.' >/dev/null; then
        local package
        package="$(resolve_package_name dotnet "$(detect_pkg_manager)")" || return 1
        install_system_package "$package" || return 1
        if ! dotnet --list-sdks | grep -E '^10\.' >/dev/null; then
            printf '%s\n' 'El SDK .NET 10 sigue sin estar disponible.' >&2
            return 1
        fi
    fi
    control_ensure_dependency python3 "Python 3" || return 1
    ensure_jwt_secret "$SCRIPT_DIR/.env" || return 1
    if [[ -z "${JWT_SECRET:-}" ]]; then
        printf '%s\n' 'Configura JWT_SECRET en .env antes de iniciar el backend.' >&2
        return 1
    fi
    dotnet restore "$SCRIPT_DIR/src/backend/TecNM.Residency.csproj"
}

control_prepare_native_frontend() {
    control_ensure_dependency node "Node.js" || return 1
    control_ensure_dependency npm npm || return 1
    if ! node -e 'const [major, minor] = process.versions.node.split(".").map(Number); process.exit((major === 20 && minor >= 19) || (major === 22 && minor >= 12) || major > 22 ? 0 : 1)'; then
        printf '%s\n' 'Vite requiere Node.js 20.19+ en la rama 20 o Node.js 22.12+.' >&2
        return 1
    fi
    (
        cd "$SCRIPT_DIR/src/frontend" || exit 1
        if [[ ! -f package-lock.json ]]; then
            printf '%s\n' 'Falta src/frontend/package-lock.json para instalar las dependencias.' >&2
            exit 1
        fi
        if [[ ! -f node_modules/vite/bin/vite.js || ! -f node_modules/vue-tsc/bin/vue-tsc.js ]] ||
            ! npm ls --depth=0 --include=dev >/dev/null 2>&1; then
            npm ci --include=dev --engine-strict
        fi
        if [[ -d node_modules/vite ]]; then
            node scripts/check-layout.mjs
        fi
    )
}

control_prepare_dependencies() {
    local db_mode="$1" backend_mode="$2" frontend_mode="$3" proxy_mode="$4" rebuild="${5:-missing}"
    local -a images=() builds=()
    if [[ -n "$db_mode" || -n "$backend_mode" ]]; then
        ensure_env_credentials "$SCRIPT_DIR/.env" "$SCRIPT_DIR/.env.example" || return 1
    fi
    if [[ -n "$db_mode" ]]; then
        [[ -n "$DB_PASSWORD" ]] || { printf '%s\n' 'Configura DB_PASSWORD en .env.' >&2; return 1; }
        control_require_app_credentials || return 1
    elif [[ -n "$backend_mode" ]]; then
        control_require_app_credentials || return 1
    fi
    if [[ "$db_mode" == docker && "$backend_mode" == local && "${COMPOSE_FILE:-}" != *docker-compose.dev.yml* ]]; then
        printf '%s\n' 'Selecciona expl?citamente docker-compose.dev.yml en COMPOSE_FILE para usar la base Docker desde el host.' >&2
        return 1
    fi
    if [[ "$db_mode" == docker ]]; then images+=(postgres postgres_replica); fi
    if [[ "$backend_mode" == docker ]]; then builds+=(backend); fi
    if [[ "$frontend_mode" == docker ]]; then builds+=(frontend); fi
    if [[ "$proxy_mode" == docker ]]; then images+=(proxy); fi

    if (( ${#images[@]} || ${#builds[@]} )); then
        control_compose_ready || return 1
        if (( ${#builds[@]} )) || [[ "$proxy_mode" == docker ]]; then
            control_require_tls || return 1
        fi
        if [[ "$proxy_mode" == docker && "$db_mode" == docker ]]; then
            control_ensure_dependency python3 "Python 3" || return 1
            control_ensure_dependency curl curl || return 1
        fi
    fi

    if [[ "$db_mode" == local ]]; then control_native_postgres_tools || return 1; fi
    if [[ "$backend_mode" == local ]]; then control_prepare_native_backend || return 1; fi
    if [[ "$frontend_mode" == local ]]; then control_prepare_native_frontend || return 1; fi
    if [[ "$rebuild" == refresh ]]; then
        dc_cmd pull "${images[@]}" || return 1
        dc_cmd build --no-cache --pull "${builds[@]}" || return 1
    else
        if (( ${#images[@]} )); then dc_cmd pull --policy missing "${images[@]}" || return 1; fi
        if (( ${#builds[@]} )); then dc_cmd build "${builds[@]}" || return 1; fi
    fi
}

control_require_app_credentials() {
    if [[ ! "$DB_APP_USER" =~ ^[a-z_][a-z0-9_]{0,62}$ ||
          -z "$DB_APP_PASSWORD" || "$DB_APP_PASSWORD" == *'"'* ||
          "$DB_APP_USER" == "$DB_USER" || "$DB_APP_PASSWORD" == "$DB_PASSWORD" ]]; then
        printf '%s\n' 'Configura DB_APP_USER y DB_APP_PASSWORD en .env con una cuenta distinta de administración.' >&2
        return 1
    fi
}

control_docker_database_port() {
    local address
    address="$(dc_cmd port postgres 5432)" || return 1
    address="${address%$'\r'}"
    if [[ "$address" =~ ^127\.0\.0\.1:([0-9]+)$ ]]; then
        printf '%s\n' "${BASH_REMATCH[1]}"
    else
        return 1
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
            dc_cmd stop postgres postgres_replica 2>/dev/null || return 1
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
    if [[ "${control_dependencies_prepared:-false}" != true ]]; then
        control_prepare_dependencies "$db_mode" "" "" "" || return 1
    fi
    stop_conflicting_db "$db_mode" || return 1
    sync_env_db_target "$db_mode" || return 1
    if [ "$db_mode" = "docker" ]; then
        echo -e "\n${YELLOW}[BD]${NC} ${CYAN}Levantando PostgreSQL (primario + réplica) en Docker...${NC}"
        apply_migrations_docker || return 1
        dc_cmd up -d --pull missing --no-recreate --wait --wait-timeout 180 postgres_replica || return 1
        server_provision_app postgres_replica || return 1
    else
        echo -e "\n${YELLOW}[BD]${NC} ${CYAN}Verificando PostgreSQL nativo en el SO (puerto ${DB_EXTERNAL_PORT})...${NC}"
        bash "$SCRIPT_DIR/database/scripts/setup-local-postgres.sh"
    fi
    if [[ "${ENV_CREDENTIALS_CREATED:-false}" == true ]]; then
        print_db_credentials_summary
        ENV_CREDENTIALS_CREATED=false
    fi
}

start_backend_in_mode() {
    local be_mode="$1" db_mode="$2"
    if [[ "${control_dependencies_prepared:-false}" != true ]]; then
        control_prepare_dependencies "" "$be_mode" "" "" || return 1
    fi
    sync_env_db_target "$db_mode" || return 1
    if [ "$be_mode" = "docker" ]; then
        if [ "$db_mode" = "local" ]; then
            local -x DB_REPLICA_HOST="$DB_HOST" DB_REPLICA_PORT="$DB_PORT"
        fi
        dc_cmd up -d --no-build --no-deps --wait --wait-timeout 180 backend backend-2 || return 1
        echo -e "   ${GREEN}✅ Ambas API de Docker están listas.${NC}"
    else
        local db_port="$DB_EXTERNAL_PORT" password connection
        if [ "$db_mode" = "docker" ]; then
            if [[ "${COMPOSE_FILE:-}" != *docker-compose.dev.yml* ]] ||
                ! db_port="$(control_docker_database_port)"; then
                printf '%s\n' 'Selecciona explícitamente docker-compose.dev.yml en COMPOSE_FILE para usar la base Docker desde el host.' >&2
                return 1
            fi
        fi
        password="${DB_APP_PASSWORD//\"/\"\"}"
        echo -e "\n${YELLOW}[Backend]${NC} ${CYAN}Iniciando Backend .NET local → conectado a PostgreSQL en 127.0.0.1:${db_port} (${db_mode})...${NC}"
        stop_local_pid "$PID_DIR/backend.pid" "Backend" || return 1
        connection="Host=127.0.0.1;Port=${db_port};Database=${DB_NAME};Username=${DB_APP_USER};Password=\"$password\""
        DOTNET_ROLL_FORWARD=Major \
        ConnectionStrings__DefaultConnection="$connection" \
        ConnectionStrings__ReadReplicaConnection="$connection" \
        Jwt__Secret="$JWT_SECRET" \
        nohup dotnet run --no-restore --project "$SCRIPT_DIR/src/backend/TecNM.Residency.csproj" --launch-profile http \
            > "$PID_DIR/backend.log" 2>&1 &
        echo $! > "$PID_DIR/backend.pid"
        echo -e "   ${GREEN}Backend local solicitado (PID $(cat "$PID_DIR/backend.pid"), log: .run/backend.log).${NC}"
    fi
}

start_frontend_in_mode() {
    local fe_mode="$1"
    if [[ "${control_dependencies_prepared:-false}" != true ]]; then
        control_prepare_dependencies "" "" "$fe_mode" "" || return 1
    fi
    if [ "$fe_mode" = "docker" ]; then
        dc_cmd up -d --no-deps --no-build --wait --wait-timeout 180 frontend || return 1
        echo -e "   ${GREEN}? Frontend Docker iniciado.${NC}"
    else
        stop_local_pid "$PID_DIR/frontend.pid" "Frontend" || return 1
        (
            cd "$SCRIPT_DIR/src/frontend" || exit 1
            nohup npm run dev > "$PID_DIR/frontend.log" 2>&1 &
            echo $! > "$PID_DIR/frontend.pid"
        ) || return 1
        echo -e "   ${GREEN}Frontend local solicitado (PID $(< "$PID_DIR/frontend.pid"), log: .run/frontend.log).${NC}"
    fi
}

apply_migrations_docker() {
    echo "Aplicando migraciones posteriores al esquema base..."
    dc_cmd up -d --pull missing --no-recreate --wait --wait-timeout 180 postgres || return 1
    server_migrate || return 1
    server_provision_app postgres || return 1
    echo "Migraciones verificadas."
}

# ------------------------------------------------------------------------------
# Acciones principales
# ------------------------------------------------------------------------------
start_proxy_in_docker() {
    local db_mode="$1"
    echo -e "\n${YELLOW}[Proxy]${NC} ${CYAN}Levantando Nginx Proxy inverso en Docker (puerto ${PROXY_PORT})...${NC}"
    dc_cmd up -d --pull missing --no-deps --force-recreate --wait --wait-timeout 180 proxy || return 1
    if [ "$db_mode" = "docker" ]; then
        server_verify || return 1
    fi
}

action_start() {
    local scope
    scope="$(ask_target_scope "iniciar" false)" || return 1
    case "$scope" in
        0) return 0 ;;
        1|2|3|4) ;;
        *) printf '%s\n' 'Opción inválida.' >&2; return 1 ;;
    esac

    local db_mode="" be_mode="" fe_mode="" proxy_mode=""
    if [ "$scope" = "1" ] || [ "$scope" = "3" ] || [ "$scope" = "4" ]; then
        db_mode="$(ask_service_mode "Base de Datos (PostgreSQL)" 1)" || return 1
        be_mode="$(ask_service_mode "Backend (.NET 10)" 1)" || return 1
    fi
    if [ "$scope" = "2" ] || [ "$scope" = "3" ] || [ "$scope" = "4" ]; then
        fe_mode="$(ask_service_mode "Frontend (Vue 3)" 1)" || return 1
    fi
    if [[ "$scope" == 4 && "$be_mode" == docker && "$fe_mode" == docker ]]; then
        proxy_mode=docker
    fi

    control_prepare_dependencies "$db_mode" "$be_mode" "$fe_mode" "$proxy_mode" || return 1
    local control_dependencies_prepared=true
    if [[ -n "$db_mode" ]]; then
        start_db_in_mode "$db_mode" || return 1
        start_backend_in_mode "$be_mode" "$db_mode" || return 1
    fi
    if [[ -n "$fe_mode" ]]; then start_frontend_in_mode "$fe_mode" || return 1; fi
    if [[ -n "$proxy_mode" ]]; then start_proxy_in_docker "$db_mode" || return 1; fi

    echo -e "\n${GREEN}? Operaci?n de inicio completada.${NC}"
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
    scope="$(ask_target_scope "recrear (rebuild sin perder datos)" false)" || return 1
    [ "$scope" = "0" ] && return 0

    local -a start_services
    local db_mode="" backend_mode="" frontend_mode="" proxy_mode=""
    case "$scope" in
        1) backend_mode=docker; start_services=(backend backend-2) ;;
        2) frontend_mode=docker; start_services=(frontend) ;;
        3|4) backend_mode=docker; frontend_mode=docker; start_services=(backend backend-2 frontend) ;;
        *) printf '%s\n' 'Opci?n inv?lida.' >&2; return 1 ;;
    esac
    if [[ "$scope" == 4 ]]; then proxy_mode=docker; fi
    if [[ -n "$backend_mode" && "${DB_HOST:-postgres}" != host.docker.internal ]]; then
        db_mode=docker
    fi

    control_prepare_dependencies "$db_mode" "$backend_mode" "$frontend_mode" "$proxy_mode" || return 1
    local control_dependencies_prepared=true
    if [[ "$db_mode" == docker ]]; then
        start_db_in_mode docker || return 1
    elif [[ -n "$backend_mode" ]]; then
        db_mode=local
        local -x DB_REPLICA_HOST="$DB_HOST" DB_REPLICA_PORT="${DB_PORT:-$DB_EXTERNAL_PORT}"
    fi

    dc_cmd up -d --no-build --no-deps --force-recreate --wait --wait-timeout 180 "${start_services[@]}" || return 1
    if [ "$scope" = "4" ]; then
        start_proxy_in_docker "$db_mode" || return 1
    fi
    echo -e "${GREEN}✅ Servicios recreados correctamente.${NC}"
}

action_recreate_all_nocache() {
    echo -e "\n${MAGENTA}${BOLD}🧹 Recrear TODO el Stack sin caché (Pull + Build --no-cache + Force Recreate)${NC}"
    echo -e "   ${GRAY}• Descargará imágenes base actualizadas (ej. PostgreSQL 19, Nginx, .NET, Node)${NC}"
    echo -e "   ${GRAY}• Reconstruirá Backend, Backend-2 y Frontend sin usar caché de Docker${NC}"
    echo -e "   ${GRAY}• Recreará las aplicaciones y el proxy, conservando los contenedores y volúmenes de base de datos${NC}"

    if [ "$SKIP_PROMPT" != true ]; then
        read -r -p "👉 ¿Continuar con la reconstrucción total sin caché? [s/N]: " confirm
        [[ "$confirm" =~ ^[sS]$ ]] || { echo -e "   Operación cancelada."; return 0; }
    fi

    control_prepare_dependencies docker docker docker docker refresh || return 1
    local control_dependencies_prepared=true

    echo -e "\n${CYAN}Recreando las aplicaciones y conservando la base de datos...${NC}"
    start_db_in_mode docker || return 1
    dc_cmd up -d --no-build --no-deps --force-recreate --wait --wait-timeout 180 backend backend-2 frontend || return 1
    start_proxy_in_docker docker || return 1

    echo -e "${GREEN}✅ Imágenes actualizadas y aplicaciones reconstruidas sin caché.${NC}"
    if [[ "${ENV_CREDENTIALS_CREATED:-false}" == true ]]; then
        print_db_credentials_summary
    fi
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
        control_prepare_dependencies "$target_db_mode" "" "" "" || return 1
        local control_dependencies_prepared=true
        control_ensure_dependency gzip gzip || return 1
        if [ "$target_db_mode" = "local" ]; then
            control_ensure_dependency pg_dump "PostgreSQL Client (pg_dump)" postgresql || return 1
        fi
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
            echo -e "\n${YELLOW}[Paso 2/4]${NC} ${CYAN}Recreando contenedor y volumen de PostgreSQL...${NC}"
            dc_cmd stop postgres_replica postgres || true
            dc_cmd rm -f postgres_replica postgres || true
            docker volume rm residenciastecnm-v2_postgres_v2_replica_data residenciastecnm-v2_postgres_v2_data 2>/dev/null || true
            dc_cmd up -d postgres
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

        control_prepare_dependencies "$target_db_mode" "" "" "" || return 1
        local control_dependencies_prepared=true
        stop_conflicting_db "$target_db_mode"

        if [ "$db_env" = "1" ]; then
            echo -e "\n${YELLOW}[Paso 1/2]${NC} ${CYAN}Eliminando volumen y recreando contenedor PostgreSQL desde 0...${NC}"
            dc_cmd stop postgres_replica postgres || true
            dc_cmd rm -f postgres_replica postgres || true
            docker volume rm residenciastecnm-v2_postgres_v2_replica_data residenciastecnm-v2_postgres_v2_data 2>/dev/null || true
            dc_cmd up -d postgres
            echo -e "\n${YELLOW}[Paso 2/2]${NC} ${CYAN}Aplicando migraciones iniciales...${NC}"
            apply_migrations_docker
        else
            echo -e "\n${YELLOW}[Paso 1/2]${NC} ${CYAN}Eliminando y recreando BD local '${DB_NAME}' desde 0...${NC}"
            run_privileged su - postgres -c "psql -p ${DB_EXTERNAL_PORT} -c \"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname='${DB_NAME}' AND pid <> pg_backend_pid();\"" >/dev/null 2>&1 || true
            run_privileged su - postgres -c "psql -p ${DB_EXTERNAL_PORT} -c \"DROP DATABASE IF EXISTS ${DB_NAME};\""
            echo -e "\n${YELLOW}[Paso 2/2]${NC} ${CYAN}Inicializando esquema desde 0 con setup-local-postgres.sh...${NC}"
            bash "$SCRIPT_DIR/database/scripts/setup-local-postgres.sh" -y
        fi
        echo -e "\n${GREEN}✅ Base de datos borrada y recreada desde 0 correctamente.${NC}"
        print_db_credentials_summary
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
        control_ensure_dependency gzip gzip || return 1
        if [ "$current_mode" = "docker" ]; then
            control_compose_ready || return 1
        else
            control_ensure_dependency pg_dump "PostgreSQL Client (pg_dump)" postgresql || return 1
            control_ensure_dependency psql "Cliente PostgreSQL" postgresql || return 1
        fi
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
        read -r -p "👉 Opción: " opt || return 0

        case "$opt" in
            1)
                if ! action_start; then
                    printf '%s\n' 'El arranque no se completó. Revisa el error y los logs del servicio.' >&2
                fi
                ;;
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
