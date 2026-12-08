#!/usr/bin/env bash
# ==============================================================================
# Script: scripts/lib/deps.sh
# Descripción: Verificación interactiva e instalación bajo demanda de dependencias.
#   Nunca asume que las herramientas están instaladas. Si falta alguna, informa
#   al usuario y pregunta si desea instalarla; si rechaza, sale limpiamente.
# ==============================================================================

# Colores (si no fueron definidos por el script padre)
CYAN="${CYAN:-\033[0;36m}"
GREEN="${GREEN:-\033[0;32m}"
YELLOW="${YELLOW:-\033[1;33m}"
RED="${RED:-\033[0;31m}"
WHITE="${WHITE:-\033[1;37m}"
NC="${NC:-\033[0m}"

# Detectar gestor de paquetes del sistema
detect_pkg_manager() {
    if command -v apt-get >/dev/null 2>&1; then
        echo "apt"
    elif command -v pacman >/dev/null 2>&1; then
        echo "pacman"
    elif command -v dnf >/dev/null 2>&1; then
        echo "dnf"
    else
        echo "unknown"
    fi
}

# Ejecutar comando con privilegios (sudo si no es root)
run_privileged() {
    if [ "$(id -u)" -eq 0 ]; then
        "$@"
    elif command -v sudo >/dev/null 2>&1; then
        sudo "$@"
    else
        echo -e "${RED}❌ Se requieren privilegios de administrador (root o sudo) para instalar paquetes.${NC}"
        return 1
    fi
}

# Mapear nombre lógico de herramienta a paquete según gestor
resolve_package_name() {
    local tool="$1"
    local mgr="$2"

    case "$mgr" in
        apt)
            case "$tool" in
                psql|pg_dump|pg_basebackup|pg_isready|postgres|postgresql) echo "postgresql postgresql-contrib" ;;
                docker) echo "docker.io" ;;
                docker-compose) echo "docker-compose-v2" ;;
                lsof) echo "lsof" ;;
                curl) echo "curl" ;;
                gzip) echo "gzip" ;;
                dotnet) echo "dotnet-sdk-10.0" ;;
                node) echo "nodejs" ;;
                pnpm) echo "pnpm" ;;
                *) echo "$tool" ;;
            esac
            ;;
        pacman)
            case "$tool" in
                psql|pg_dump|pg_basebackup|pg_isready|postgres|postgresql) echo "postgresql" ;;
                docker) echo "docker" ;;
                docker-compose) echo "docker-compose" ;;
                lsof) echo "lsof" ;;
                curl) echo "curl" ;;
                gzip) echo "gzip" ;;
                dotnet) echo "dotnet-sdk" ;;
                node) echo "nodejs" ;;
                python3) echo "python" ;;
                pnpm) echo "pnpm" ;;
                *) echo "$tool" ;;
            esac
            ;;
        dnf)
            case "$tool" in
                psql|pg_dump|pg_basebackup|pg_isready|postgres|postgresql) echo "postgresql-server postgresql" ;;
                docker) echo "docker" ;;
                docker-compose) echo "docker-compose-plugin" ;;
                lsof) echo "lsof" ;;
                curl) echo "curl" ;;
                gzip) echo "gzip" ;;
                dotnet) echo "dotnet-sdk-10.0" ;;
                node) echo "nodejs" ;;
                pnpm) echo "pnpm" ;;
                *) echo "$tool" ;;
            esac
            ;;
        *)
            echo "$tool"
            ;;
    esac
}

# Instalar paquete usando el gestor detectado
install_system_package() {
    local pkgs="$1"
    local mgr
    mgr="$(detect_pkg_manager)"

    case "$mgr" in
        apt)
            echo -e "   ${CYAN}📦 Ejecutando: apt-get update && apt-get install -y $pkgs${NC}"
            run_privileged apt-get update && run_privileged apt-get install -y $pkgs
            ;;
        pacman)
            echo -e "   ${CYAN}📦 Ejecutando: pacman -Sy --noconfirm $pkgs${NC}"
            run_privileged pacman -Sy --noconfirm $pkgs
            ;;
        dnf)
            echo -e "   ${CYAN}📦 Ejecutando: dnf install -y $pkgs${NC}"
            run_privileged dnf install -y $pkgs
            ;;
        *)
            echo -e "${RED}❌ No se detectó un gestor de paquetes compatible (apt, pacman, dnf).${NC}"
            echo -e "${YELLOW}💡 Instala manualmente: $pkgs${NC}"
            return 1
            ;;
    esac
}

# Verificar una dependencia:
#   ensure_dependency <comando_a_verificar> <nombre_amigable> [nombre_paquete_logico]
# Si falta, pregunta al usuario si desea instalarla.
# Si el usuario acepta, la descarga/instala y continúa.
# Si el usuario rechaza (o no hay terminal sin -y), sale del script.
ensure_dependency() {
    local cmd="$1"
    local label="${2:-$1}"
    local pkg_key="${3:-$1}"
    local skip_prompt="${SKIP_PROMPT:-false}"

    if command -v "$cmd" >/dev/null 2>&1; then
        return 0
    fi

    local mgr
    mgr="$(detect_pkg_manager)"
    local pkg_name
    pkg_name="$(resolve_package_name "$pkg_key" "$mgr")"

    echo -e "\n${YELLOW}⚠️  Falta una dependencia requerida: ${WHITE}${label}${NC} (comando '${cmd}')."

    local should_install="no"
    if [ "$skip_prompt" = true ]; then
        echo -e "   ${CYAN}🔄 Modo automático (-y): instalando ${pkg_name}...${NC}"
        should_install="yes"
    elif [ -t 0 ]; then
        read -r -p "👉 Falta '${label}' (${pkg_name}). ¿Deseas que lo instale ahora para continuar? [S/n]: " answer
        case "$answer" in
            [nN][oO]|[nN])
                should_install="no"
                ;;
            *)
                should_install="yes"
                ;;
        esac
    else
        echo -e "${RED}❌ No hay terminal interactiva para confirmar la instalación de '${label}'.${NC}"
        echo -e "${YELLOW}💡 Instálalo manualmente (${pkg_name}) o ejecuta el script con -y.${NC}"
        exit 1
    fi

    if [ "$should_install" = "no" ]; then
        echo -e "${RED}🛑 Instalación rechazada por el usuario. Saliendo del script.${NC}"
        exit 1
    fi

    # Caso especial: pnpm vía corepack/npm si no está en repo o falla
    if ! install_system_package "$pkg_name"; then
        echo -e "${RED}❌ Error al instalar '${label}' (${pkg_name}). Saliendo del script.${NC}"
        exit 1
    fi

    if ! command -v "$cmd" >/dev/null 2>&1; then
        echo -e "${RED}❌ '${cmd}' sigue sin estar disponible en el PATH después de la instalación.${NC}"
        exit 1
    fi

    echo -e "   ${GREEN}✅ ${label} instalado correctamente.${NC}"
    return 0
}

# Verificar Docker Compose plugin (v2) o docker-compose
ensure_docker_compose() {
    local skip_prompt="${SKIP_PROMPT:-false}"
    local require_plugin="${1:-false}"

    if docker compose version >/dev/null 2>&1 ||
        { [ "$require_plugin" != true ] && command -v docker-compose >/dev/null 2>&1; }; then
        return 0
    fi

    local mgr
    mgr="$(detect_pkg_manager)"
    local pkg_name
    pkg_name="$(resolve_package_name "docker-compose" "$mgr")"

    echo -e "\n${YELLOW}⚠️  Falta una dependencia requerida: ${WHITE}Docker Compose${NC}."

    local should_install="no"
    if [ "$skip_prompt" = true ]; then
        should_install="yes"
    elif [ -t 0 ]; then
        read -r -p "👉 Falta 'Docker Compose' (${pkg_name}). ¿Deseas que lo instale ahora? [S/n]: " answer
        case "$answer" in
            [nN][oO]|[nN]) should_install="no" ;;
            *) should_install="yes" ;;
        esac
    else
        echo -e "${RED}❌ No hay terminal interactiva. Instala '${pkg_name}' o ejecuta con -y.${NC}"
        exit 1
    fi

    if [ "$should_install" = "no" ]; then
        echo -e "${RED}🛑 Instalación rechazada por el usuario. Saliendo del script.${NC}"
        exit 1
    fi

    if ! install_system_package "$pkg_name"; then
        echo -e "${RED}❌ Error al instalar Docker Compose. Saliendo del script.${NC}"
        exit 1
    fi

    if ! docker compose version >/dev/null 2>&1 &&
        { [ "$require_plugin" = true ] || ! command -v docker-compose >/dev/null 2>&1; }; then
        echo -e "${RED}❌ Docker Compose no quedó disponible tras la instalación.${NC}"
        exit 1
    fi

    echo -e "   ${GREEN}✅ Docker Compose instalado correctamente.${NC}"
    return 0
}

_read_env_value() {
    local env_file="$1" key="$2" line val
    [ -f "$env_file" ] || return 0
    while IFS= read -r line || [ -n "$line" ]; do
        line="${line%$'\r'}"
        if [[ "$line" =~ ^[[:space:]]*${key}=(.*)$ ]]; then
            val="${BASH_REMATCH[1]}"
            val="${val#\"}" ; val="${val%\"}"
            val="${val#\'}" ; val="${val%\'}"
            printf '%s' "$val"
            return 0
        fi
    done < "$env_file"
}

_upsert_env_value() {
    local env_file="$1" key="$2" val="$3"
    local tmp="${env_file}.tmp.$$" updated=false line
    touch "$env_file"
    while IFS= read -r line || [ -n "$line" ]; do
        line="${line%$'\r'}"
        if [[ "$line" =~ ^[[:space:]]*${key}= ]]; then
            printf '%s=%s\n' "$key" "$val" >> "$tmp"
            updated=true
        else
            printf '%s\n' "$line" >> "$tmp"
        fi
    done < "$env_file"
    if [ "$updated" = false ]; then
        printf '%s=%s\n' "$key" "$val" >> "$tmp"
    fi
    mv "$tmp" "$env_file"
    chmod 600 "$env_file" 2>/dev/null || true
}

_generate_random_secret() {
    local bytes="${1:-24}"
    if command -v openssl >/dev/null 2>&1; then
        openssl rand -hex "$bytes"
    elif command -v python3 >/dev/null 2>&1; then
        python3 -c "import secrets; print(secrets.token_hex($bytes))"
    else
        LC_ALL=C tr -dc 'a-f0-9' < /dev/urandom | head -c "$((bytes * 2))"
        printf '\n'
    fi
}

# Garantizar .env, DB_USER/DB_PASSWORD (admin), DB_APP_USER/DB_APP_PASSWORD y JWT_SECRET
ensure_env_credentials() {
    local env_file="${1:-.env}"
    local example_file="${2:-${env_file}.example}"
    ENV_CREDENTIALS_CREATED="${ENV_CREDENTIALS_CREATED:-false}"
    if [ ! -f "$env_file" ]; then
        if [ -f "$example_file" ]; then
            cp "$example_file" "$env_file"
            chmod 600 "$env_file" 2>/dev/null || true
            echo -e "   ${GREEN}📄 Archivo ${env_file} creado desde ${example_file}.${NC}"
        else
            touch "$env_file"
            chmod 600 "$env_file" 2>/dev/null || true
        fi
    fi

    local db_user db_app_user db_pass db_app_pass input_user
    db_user="$(_read_env_value "$env_file" "DB_USER")"
    db_user="${db_user:-residency_user}"
    db_app_user="$(_read_env_value "$env_file" "DB_APP_USER")"
    db_app_user="${db_app_user:-residency_app}"

    db_pass="$(_read_env_value "$env_file" "DB_PASSWORD")"
    if [ -z "$db_pass" ]; then
        if [ -t 0 ]; then
            echo -e "\n${CYAN}🔑 Configuración inicial de PostgreSQL (se guarda una sola vez en ${env_file})${NC}"
            read -r -p "👉 Usuario ADMIN PostgreSQL [${db_user}]: " input_user
            if [ -n "$input_user" ]; then
                db_user="$input_user"
                _upsert_env_value "$env_file" "DB_USER" "$db_user"
            fi
            read -r -s -p "👉 Contraseña ADMIN PostgreSQL (${db_user}) [Enter = generar para BD nueva]: " db_pass
            echo ""
        fi
        if [ -z "$db_pass" ]; then
            if [ -t 0 ]; then
                db_pass="$(_generate_random_secret 24)"
                echo -e "   ${GREEN}🔐 DB_PASSWORD generado para BD nueva en ${env_file}.${NC}"
            else
                echo -e "${RED}❌ Falta DB_PASSWORD en ${env_file} (requiere contraseña admin PostgreSQL).${NC}" >&2
                return 1
            fi
        fi
        _upsert_env_value "$env_file" "DB_PASSWORD" "$db_pass"
        ENV_CREDENTIALS_CREATED=true
    fi
    export DB_USER="$db_user"
    export DB_PASSWORD="$db_pass"

    db_app_pass="$(_read_env_value "$env_file" "DB_APP_PASSWORD")"
    if [ -z "$db_app_pass" ] || [ "$db_app_pass" = "$db_pass" ]; then
        if [ -t 0 ]; then
            read -r -p "👉 Usuario de API para la BD [${db_app_user}] (distinto a ${db_user}): " input_user
            if [ -n "$input_user" ] && [ "$input_user" != "$db_user" ]; then
                db_app_user="$input_user"
                _upsert_env_value "$env_file" "DB_APP_USER" "$db_app_user"
            fi
            read -r -s -p "👉 Contraseña de API PostgreSQL (${db_app_user}, distinta a la admin) [Enter = generar]: " db_app_pass
            echo ""
        fi
        if [ -z "$db_app_pass" ] || [ "$db_app_pass" = "$db_pass" ]; then
            db_app_pass="$(_generate_random_secret 24)"
            echo -e "   ${GREEN}🔐 DB_APP_PASSWORD generado en ${env_file}.${NC}"
        fi
        _upsert_env_value "$env_file" "DB_APP_PASSWORD" "$db_app_pass"
        ENV_CREDENTIALS_CREATED=true
    fi
    export DB_APP_USER="$db_app_user"
    export DB_APP_PASSWORD="$db_app_pass"
    export ENV_CREDENTIALS_CREATED

    ensure_jwt_secret "$env_file"
}

print_db_credentials_summary() {
    echo -e "\n${CYAN}📋 Credenciales PostgreSQL para '${DB_NAME:-postgre_recidencias}':${NC}"
    echo -e "   • Admin BD : usuario ${WHITE}${DB_USER:-residency_user}${NC} | contraseña ${WHITE}${DB_PASSWORD:-}${NC}"
    echo -e "   • API App  : usuario ${WHITE}${DB_APP_USER:-residency_app}${NC} | contraseña ${WHITE}${DB_APP_PASSWORD:-}${NC}"
}

# Garantizar JWT_SECRET válido (>= 32 bytes y no valor de ejemplo) en .env
ensure_jwt_secret() {
    local env_file="${1:-.env}"
    [ -f "$env_file" ] || return 0
    local current=""
    current="$(_read_env_value "$env_file" "JWT_SECRET")"
    case "$current" in
        ""|"CHANGE_ME_VIA_ENV_MIN_32_CHARACTERS_LONG"|"CAMBIA_ESTE_SECRETO_JWT_MINIMO_32_CARACTERES_2026"|"super_secret_jwt_key_min_32_chars_long_2026_tecnm"|"dev_local_jwt_secret_key_min_32_chars_long_2026_tecnm"|"dev_local_jwt_secret_min_32_chars_long_2026")
            current=""
            ;;
    esac
    if [ "${#current}" -ge 32 ]; then
        export JWT_SECRET="$current"
        return 0
    fi
    local generated
    generated="$(_generate_random_secret 32)"
    _upsert_env_value "$env_file" "JWT_SECRET" "$generated"
    export JWT_SECRET="$generated"
    echo -e "   ${GREEN}🔐 JWT_SECRET generado automáticamente en ${env_file}.${NC}"
}
