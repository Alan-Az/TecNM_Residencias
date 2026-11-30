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

    if docker compose version >/dev/null 2>&1 || command -v docker-compose >/dev/null 2>&1; then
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

    if ! docker compose version >/dev/null 2>&1 && ! command -v docker-compose >/dev/null 2>&1; then
        echo -e "${RED}❌ Docker Compose no quedó disponible tras la instalación.${NC}"
        exit 1
    fi

    echo -e "   ${GREEN}✅ Docker Compose instalado correctamente.${NC}"
    return 0
}
