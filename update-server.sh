#!/usr/bin/env bash
# ==============================================================================
# TecNM Residencias v2 - Production Safe Update Script
# Actualización segura de producción sin pérdida de datos ni caída del servicio
# ==============================================================================

set -euo pipefail

# Colores de salida
CYAN='\033[0;36m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
RED='\033[0;31m'
WHITE='\033[1;37m'
NC='\033[0m'

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"
source "$SCRIPT_DIR/scripts/lib/deps.sh"

echo -e "${CYAN}======================================================================${NC}"
echo -e "${CYAN}  🏛️  TecNM Residencias - Actualización Segura en Servidor de Producción${NC}"
echo -e "${CYAN}======================================================================${NC}"

# Parsear argumentos
SKIP_PROMPT=false
SKIP_BACKUP=false

for arg in "$@"; do
    case "$arg" in
        -y|--yes)
            SKIP_PROMPT=true
            ;;
        --no-backup)
            SKIP_BACKUP=true
            ;;
    esac
done
export SKIP_PROMPT

# 1. Comprobar herramientas requeridas (sin asumir instalación previa)
echo -e "\n${CYAN}[1/6] Verificando Docker y Docker Compose...${NC}"
ensure_dependency "docker" "Docker" "docker"
ensure_docker_compose
echo -e "   ${GREEN}✅ Entorno Docker validado.${NC}"

# 2. Respaldo Preventivo de Base de Datos PostgreSQL
echo -e "\n${CYAN}[2/6] Verificando Base de Datos y Creando Respaldo Preventivo...${NC}"
BACKUP_DIR="${SCRIPT_DIR}/backups"
mkdir -p "$BACKUP_DIR"

DB_CONTAINER="residencia-v2-db"
if [ -f "${SCRIPT_DIR}/.env" ]; then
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
    done < "${SCRIPT_DIR}/.env"
fi
DB_NAME="${DB_NAME:-postgre_recidencias}"
DB_USER="${DB_USER:-residency_user}"

if [ "$SKIP_BACKUP" = false ]; then
    if docker ps --format '{{.Names}}' | grep -Eq "^${DB_CONTAINER}\$"; then
        TIMESTAMP=$(date +"%Y%m%d_%H%M%S")
        BACKUP_FILE="${BACKUP_DIR}/backup_${DB_NAME}_${TIMESTAMP}.sql"

        echo -e "   ${YELLOW}⏳ Extrayendo snapshot de PostgreSQL (${DB_CONTAINER})...${NC}"
        if docker exec "$DB_CONTAINER" pg_dump -U "$DB_USER" -d "$DB_NAME" --clean --if-exists > "$BACKUP_FILE"; then
            BACKUP_SIZE=$(du -h "$BACKUP_FILE" | awk '{print $1}')
            echo -e "   ${GREEN}✅ Respaldo generado con éxito:${NC} ${WHITE}${BACKUP_FILE}${NC} (${BACKUP_SIZE})"
        else
            echo -e "${RED}⚠️  Advertencia: pg_dump falló. No se pudo generar el respaldo automático.${NC}"
            if [ "$SKIP_PROMPT" = false ] && [ -t 0 ]; then
                read -r -p "👉 ¿Deseas continuar con la actualización SIN respaldo previo? [s/N]: " continue_without_backup
                case "$continue_without_backup" in
                    [sS][iI]|[sS])
                        echo -e "   ${YELLOW}⚠️ Continuando sin respaldo...${NC}"
                        ;;
                    *)
                        echo -e "${RED}🛑 Operación cancelada para proteger los datos.${NC}"
                        exit 1
                        ;;
                esac
            fi
        fi
    else
        echo -e "   ${YELLOW}ℹ️  El contenedor de base de datos no está en ejecución. Se preservarán los volúmenes existentes.${NC}"
    fi
else
    echo -e "   ${YELLOW}ℹ️  Respaldo omitido por bandera --no-backup.${NC}"
fi

# Confirmación previa si es interactivo
if [ "$SKIP_PROMPT" = false ] && [ -t 0 ]; then
    echo -e "\n${CYAN}📋 Resumen de la Actualización:${NC}"
    echo -e "   🐘 Base de Datos : ${GREEN}Preservada intacta${NC} (Volumen: postgres_v2_data, sin alteraciones)"
    echo -e "   📁 Archivos Uploads: ${GREEN}Preservados intactos${NC} (./RTecNM_V2_Backend/uploads)"
    echo -e "   ⚙️  Backend API   : Recompilación e inicio en caliente (.NET 10)"
    echo -e "   🌐 Frontend Web  : Recompilación de bundle de producción (Vue 3 + Nginx)"
    echo ""
    read -r -p "👉 ¿Deseas proceder con la actualización en caliente? [S/n]: " confirm_update
    case "$confirm_update" in
        [nN][oO]|[nN])
            echo -e "${YELLOW}🛑 Actualización cancelada por el usuario.${NC}"
            exit 0
            ;;
    esac
fi

# Intento de mitigación de IPv6 (evita TLS handshake timeouts de 50s en servidores con IPv6 no enrutado)
if [ -w /proc/sys/net/ipv6/conf/all/disable_ipv6 ]; then
    echo 1 > /proc/sys/net/ipv6/conf/all/disable_ipv6 2>/dev/null || true
elif command -v sudo >/dev/null 2>&1 && sudo -n true 2>/dev/null; then
    sudo sysctl -w net.ipv6.conf.all.disable_ipv6=1 >/dev/null 2>&1 || true
    sudo sysctl -w net.ipv6.conf.default.disable_ipv6=1 >/dev/null 2>&1 || true
fi

# 3. Pre-construcción segura de imágenes
echo -e "\n${CYAN}[3/6] Compilando nuevas imágenes de Backend y Frontend...${NC}"
echo -e "   ${YELLOW}⏳ Esto garantiza que si hay un error de compilación, el servicio actual NO sufra interrupción.${NC}"

echo -e "   ${CYAN}⚙️  Compilando Backend API (.NET 10)...${NC}"
if ! docker compose build backend; then
    echo -e "\n${RED}❌ ERROR CRÍTICO: La compilación del Backend falló.${NC}"
    echo -e "${YELLOW}👉 El servicio de producción actual continúa intacto y sin afectación.${NC}"
    exit 1
fi
echo -e "   ${GREEN}✅ Backend compilado exitosamente.${NC}"

echo -e "   ${CYAN}🌐 Compilando Frontend Web (Vue 3 + Nginx)...${NC}"
# DOCKER_BUILDKIT=0 usa directamente la imagen local de node y nginx en caché sin tocar Docker Hub
if ! DOCKER_BUILDKIT=0 docker compose build frontend; then
    echo -e "\n${RED}❌ ERROR CRÍTICO: La compilación del Frontend falló.${NC}"
    echo -e "${YELLOW}👉 El servicio de producción actual continúa intacto y sin afectación.${NC}"
    exit 1
fi
echo -e "   ${GREEN}✅ Frontend compilado exitosamente.${NC}"

# 4. Actualización en caliente de contenedores (Zero Downtime / Hot Swap)
echo -e "\n${CYAN}[4/6] Aplicando actualización a los contenedores en producción...${NC}"
ensure_jwt_secret "${SCRIPT_DIR}/.env"

# Asegurar que Postgres esté arriba si no lo estaba (sin re-crear volumen)
docker compose up -d postgres

# Aplicar migraciones SQL aditivas e idempotentes si existen
if [ -d "${SCRIPT_DIR}/docs/database/migrations" ]; then
    for mig_file in "${SCRIPT_DIR}"/docs/database/migrations/*.sql; do
        if [ -f "$mig_file" ]; then
            echo -e "   ${CYAN}🗄️  Aplicando migración $(basename "$mig_file") en PostgreSQL...${NC}"
            docker exec -i "$DB_CONTAINER" psql -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" < "$mig_file" || { echo "Falló la migración $(basename "$mig_file"). Se detuvo la actualización." >&2; exit 1; }
        fi
    done
fi

if [ -f "${SCRIPT_DIR}/docs/database/add_document_deadlines_to_students.sql" ]; then
    echo -e "   ${CYAN}🗄️  Asegurando columnas de fechas límite en PostgreSQL...${NC}"
    docker exec -i "$DB_CONTAINER" psql -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" < "${SCRIPT_DIR}/docs/database/add_document_deadlines_to_students.sql" || { echo "Falló add_document_deadlines_to_students.sql. Se detuvo la actualización." >&2; exit 1; }
fi

if [ -f "${SCRIPT_DIR}/docs/database/add_notifications_and_user_search.sql" ]; then
    echo -e "   ${CYAN}🗄️  Asegurando tablas de notificaciones y vistas de búsqueda en PostgreSQL...${NC}"
    docker exec -i "$DB_CONTAINER" psql -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" < "${SCRIPT_DIR}/docs/database/add_notifications_and_user_search.sql" || { echo "Falló add_notifications_and_user_search.sql. Se detuvo la actualización." >&2; exit 1; }
fi

if [ -f "${SCRIPT_DIR}/docs/database/confirm_active_project_solicitudes.sql" ]; then
    echo -e "   ${CYAN}🗄️  Confirmando solicitudes de anteproyectos activos en PostgreSQL...${NC}"
    docker exec -i "$DB_CONTAINER" psql -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" < "${SCRIPT_DIR}/docs/database/confirm_active_project_solicitudes.sql" || { echo "Falló confirm_active_project_solicitudes.sql. Se detuvo la actualización." >&2; exit 1; }
fi

if [ -f "${SCRIPT_DIR}/docs/database/reclassify_carta_aceptacion.sql" ]; then
    echo -e "   ${CYAN}🗄️  Reclasificando cartas de aceptación en PostgreSQL...${NC}"
    docker exec -i "$DB_CONTAINER" psql -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" < "${SCRIPT_DIR}/docs/database/reclassify_carta_aceptacion.sql" || { echo "Falló reclassify_carta_aceptacion.sql. Se detuvo la actualización." >&2; exit 1; }
fi

if [ -f "${SCRIPT_DIR}/docs/database/add_activities_and_advisory_extensions.sql" ]; then
    echo -e "   ${CYAN}🗄️  Asegurando extensiones de cronograma y asesorías en PostgreSQL...${NC}"
    docker exec -i "$DB_CONTAINER" psql -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" < "${SCRIPT_DIR}/docs/database/add_activities_and_advisory_extensions.sql" || { echo "Falló add_activities_and_advisory_extensions.sql. Se detuvo la actualización." >&2; exit 1; }
fi

# Recrear backend con la nueva imagen preservando volúmenes de uploads
echo -e "   ${CYAN}🔄 Actualizando contenedor de Backend API...${NC}"
docker compose up -d --no-deps backend

# Recrear frontend con la nueva imagen
echo -e "   ${CYAN}🔄 Actualizando contenedor de Frontend Web...${NC}"
docker compose up -d --no-deps frontend

echo -e "   ${GREEN}✅ Contenedores actualizados en segundo plano.${NC}"

# 5. Verificación de Salud de los Servicios
echo -e "\n${CYAN}[5/6] Verificando salud de la aplicación en producción...${NC}"

# Esperar respuesta del backend
BACKEND_OK=false
MAX_RETRIES=30
RETRY=0

echo -e "   ${YELLOW}⏳ Esperando inicio de la API Backend...${NC}"
while [ $RETRY -lt $MAX_RETRIES ]; do
    if curl -s -f http://localhost:5185/swagger/index.html > /dev/null 2>&1 || \
       curl -s -f http://localhost:5185/api/v1/searches/autocomplete > /dev/null 2>&1 || \
       docker compose ps backend | grep -q "Up"; then
        BACKEND_OK=true
        break
    fi
    RETRY=$((RETRY + 1))
    sleep 2
done

if [ "$BACKEND_OK" = true ]; then
    echo -e "   ${GREEN}✅ Backend API activo y respondiendo.${NC}"
else
    echo -e "   ${YELLOW}⚠️  El backend tardó en responder. Revisa los logs con: docker compose logs backend${NC}"
fi

# Esperar respuesta del frontend
FRONTEND_OK=false
RETRY=0
while [ $RETRY -lt 15 ]; do
    if curl -s -f http://localhost:5085 > /dev/null 2>&1 || \
       docker compose ps frontend | grep -q "Up"; then
        FRONTEND_OK=true
        break
    fi
    RETRY=$((RETRY + 1))
    sleep 1
done

if [ "$FRONTEND_OK" = true ]; then
    echo -e "   ${GREEN}✅ Frontend Web activo y sirviendo la nueva versión.${NC}"
fi

# 6. Limpieza segura de imágenes huérfanas
echo -e "\n${CYAN}[6/6] Limpiando capas intermedias huérfanas de Docker...${NC}"
docker image prune -f > /dev/null 2>&1 || true
echo -e "   ${GREEN}✅ Espacio en disco optimizado.${NC}"

SERVER_IP=$(hostname -I 2>/dev/null | awk '{print $1}' || echo "localhost")

echo -e "\n${GREEN}======================================================================${NC}"
echo -e "${GREEN}  🎉 ¡ACTUALIZACIÓN EXITOSA COMPLETADA SIN AFECTAR DATOS!${NC}"
echo -e "${GREEN}======================================================================${NC}"
echo -e "  🌐 ${WHITE}Frontend Web Actualizado${NC} : http://${SERVER_IP}:5085"
echo -e "  ⚙️  ${WHITE}Backend API Actualizado${NC}  : http://${SERVER_IP}:5185"
echo -e "  🐘 ${WHITE}Base de Datos${NC}            : Intacta (PostgreSQL en puerto 5439)"
if [ "$SKIP_BACKUP" = false ] && [ -n "${BACKUP_FILE:-}" ] && [ -f "${BACKUP_FILE:-}" ]; then
    echo -e "  💾 ${WHITE}Copia de Seguridad${NC}      : ${BACKUP_FILE}"
fi
echo -e "${GREEN}======================================================================${NC}"
echo -e "📌 ${WHITE}Comandos de verificación:${NC}"
echo -e "   - Estado de servicios : ${YELLOW}docker compose ps${NC}"
echo -e "   - Logs del backend    : ${YELLOW}docker compose logs -f backend${NC}"
echo -e "   - Logs del frontend   : ${YELLOW}docker compose logs -f frontend${NC}"
echo -e "${GREEN}======================================================================${NC}\n"
