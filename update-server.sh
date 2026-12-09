#!/usr/bin/env bash
# ==============================================================================
# TecNM Residencias v2 - Production Safe Update Script
# Actualización de producción con respaldo y comprobaciones de errores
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
        *)
            echo "Argumento desconocido: $arg" >&2
            exit 2
            ;;
    esac
done

# 1. Comprobar herramientas requeridas
echo -e "\n${CYAN}[1/5] Verificando Docker y Docker Compose...${NC}"
if ! command -v docker &> /dev/null; then
    echo -e "${RED}❌ Docker no está instalado o no está en el PATH.${NC}"
    exit 1
fi

if ! docker compose version &> /dev/null; then
    echo -e "${RED}❌ Docker Compose plugin no está disponible.${NC}"
    exit 1
fi
if ! command -v curl &> /dev/null; then
    echo -e "${RED}❌ curl es necesario para verificar los servicios.${NC}"
    exit 1
fi
if ! docker info >/dev/null 2>&1; then
    echo -e "${RED}❌ No se puede acceder al servicio Docker.${NC}"
    exit 1
fi
echo -e "   ${GREEN}✅ Entorno Docker validado.${NC}"

# 2. Respaldo Preventivo de Base de Datos PostgreSQL
echo -e "\n${CYAN}[2/5] Verificando Base de Datos y Creando Respaldo Preventivo...${NC}"
BACKUP_DIR="${TECNM_BACKUP_DIR:-${XDG_STATE_HOME:-$HOME/.local/state}/tecnm-residencias/backups}"

DB_CONTAINER="residencia-v2-db"
DB_NAME="postgre_recidencias"
DB_USER="residency_user"

if [ "$SKIP_BACKUP" = false ]; then
    if docker ps --format '{{.Names}}' | grep -Eq "^${DB_CONTAINER}\$"; then
        mkdir -p "$BACKUP_DIR"
        TIMESTAMP=$(date +"%Y%m%d_%H%M%S")
        BACKUP_FILE=$(mktemp "${BACKUP_DIR}/backup_${DB_NAME}_${TIMESTAMP}_XXXXXX.sql")

        echo -e "   ${YELLOW}⏳ Extrayendo snapshot de PostgreSQL (${DB_CONTAINER})...${NC}"
        if docker exec "$DB_CONTAINER" pg_dump -U "$DB_USER" -d "$DB_NAME" --clean --if-exists > "$BACKUP_FILE"; then
            BACKUP_SIZE=$(du -h "$BACKUP_FILE" | awk '{print $1}')
            echo -e "   ${GREEN}✅ Respaldo generado con éxito:${NC} ${WHITE}${BACKUP_FILE}${NC} (${BACKUP_SIZE})"
        else
            rm -f "$BACKUP_FILE"
            echo -e "${RED}❌ El respaldo falló. Actualización cancelada; revise PostgreSQL y el espacio disponible.${NC}" >&2
            exit 1
        fi
    else
        echo -e "${RED}❌ La base de datos no está en ejecución; no se puede generar el respaldo. Actualización cancelada.${NC}" >&2
        exit 1
    fi
else
    echo -e "   ${YELLOW}ℹ️  Respaldo omitido por bandera --no-backup.${NC}"
fi

# Inspección de solo lectura antes de construir imágenes o recrear servicios.
if ! docker compose exec -T postgres pg_isready -U "$DB_USER" -d "$DB_NAME" >/dev/null; then
    echo -e "${RED}❌ PostgreSQL no está listo. Actualización cancelada.${NC}" >&2
    exit 1
fi

if ! command -v python3 >/dev/null 2>&1; then
    echo -e "${RED}❌ Se necesita Python 3 para comprobar la configuración de Compose.${NC}" >&2
    exit 1
fi
if ! docker compose config --format json | python3 -c 'import json,sys; c=json.load(sys.stdin); v=c["services"]["backend"].get("environment",{}).get("StartupMaintenance__Enabled"); sys.exit(0 if str(v).lower()=="false" else 1)' 2>/dev/null; then
    echo -e "${RED}❌ El mantenimiento automático del backend no está deshabilitado; podría modificar datos al iniciar. Actualización cancelada.${NC}" >&2
    exit 1
fi

# Solo se validan requisitos conocidos de este flujo, no todo el esquema de la aplicación.
missing_schema=$(docker compose exec -T postgres psql -X -qAt -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" -c "
BEGIN READ ONLY;
WITH required(table_name, column_name) AS (VALUES
  ('users','id'), ('users','role'), ('students','id'), ('students','user_id'),
  ('students','formato_29_deadline'), ('students','formato_30_deadline'),
  ('advisors','id'), ('projects','id'), ('projects','student_id'), ('projects','status'),
  ('documents','id'), ('documents','project_id'), ('documents','document_type'),
  ('documents','status'), ('documents','score'), ('documents','is_active'),
  ('documents','file_path'), ('advisory_sessions','id'), ('advisory_sessions','project_id'),
  ('careers','id'), ('notifications','id'), ('system_settings','key')
)
SELECT r.table_name || '.' || r.column_name FROM required r
WHERE NOT EXISTS (SELECT 1 FROM information_schema.columns c
  WHERE c.table_schema='public' AND c.table_name=r.table_name AND c.column_name=r.column_name)
ORDER BY 1;
COMMIT;") || {
    echo -e "${RED}❌ No se pudo comprobar el esquema. Actualización cancelada.${NC}" >&2
    exit 1
}
if [ -n "$missing_schema" ]; then
    echo -e "${RED}❌ Faltan columnas necesarias para el flujo de documentos:${NC}" >&2
    printf '%s\n' "$missing_schema" >&2
    echo -e "${RED}Actualización cancelada. Se requiere revisar una migración que conserve los registros; este script no modifica el esquema.${NC}" >&2
    exit 1
fi

legacy_columns=$(docker compose exec -T postgres psql -X -qAt -v ON_ERROR_STOP=1 -U "$DB_USER" -d "$DB_NAME" -c "
BEGIN READ ONLY;
SELECT column_name FROM information_schema.columns
WHERE table_schema='public' AND table_name='company_agreements' AND column_name IN ('company_id','status') ORDER BY column_name;
COMMIT;") || {
    echo -e "${RED}❌ No se pudo comprobar el esquema de convenios. Actualización cancelada.${NC}" >&2
    exit 1
}
if [ -n "$legacy_columns" ]; then
    echo -e "${YELLOW}⚠️  Se encontraron columnas antiguas en convenios; la actualización no las modificará ni eliminará:${NC}"
    printf '%s\n' "$legacy_columns"
    if [ "$SKIP_PROMPT" = false ]; then
        if [ ! -t 0 ]; then
            echo -e "${RED}❌ Se requiere confirmación interactiva o --yes. Actualización cancelada.${NC}" >&2
            exit 1
        fi
        read -r -p "👉 ¿Continuar conservando estas columnas y registros? [s/N]: " continue_with_legacy
        case "$continue_with_legacy" in
            [sS]|[sS][iI]) ;;
            *) echo -e "${YELLOW}🛑 Actualización cancelada.${NC}"; exit 1 ;;
        esac
    fi
fi

# Confirmación previa si es interactivo
if [ "$SKIP_PROMPT" = false ] && [ -t 0 ]; then
    echo -e "\n${CYAN}📋 Resumen de la Actualización:${NC}"
    echo -e "   🐘 Base de Datos : Respaldo previo; no se ejecutan migraciones"
    echo -e "   📁 Archivos Uploads: ${GREEN}Volumen conservado${NC} (./RTecNM_V2_Backend/uploads)"
    echo -e "   ⚙️  Backend API   : Recompilación y recreación (.NET 10)"
    echo -e "   🌐 Frontend Web  : Recompilación de bundle de producción (Vue 3 + Nginx)"
    echo ""
    read -r -p "👉 ¿Deseas proceder con la actualización? [S/n]: " confirm_update
    case "$confirm_update" in
        [nN][oO]|[nN])
            echo -e "${YELLOW}🛑 Actualización cancelada por el usuario.${NC}"
            exit 0
            ;;
    esac
fi

# 3. Pre-construcción segura de imágenes
echo -e "\n${CYAN}[3/5] Compilando nuevas imágenes de Backend y Frontend...${NC}"
echo -e "   ${YELLOW}⏳ Esto garantiza que si hay un error de compilación, el servicio actual NO sufra interrupción.${NC}"

echo -e "   ${CYAN}⚙️  Compilando Backend API (.NET 10)...${NC}"
if ! docker compose build backend; then
    echo -e "\n${RED}❌ ERROR CRÍTICO: La compilación del Backend falló.${NC}"
    echo -e "${YELLOW}👉 El servicio de producción actual continúa intacto y sin afectación.${NC}"
    exit 1
fi
echo -e "   ${GREEN}✅ Backend compilado exitosamente.${NC}"

echo -e "   ${CYAN}🌐 Compilando Frontend Web (Vue 3 + Nginx)...${NC}"
if ! docker compose build frontend; then
    echo -e "\n${RED}❌ ERROR CRÍTICO: La compilación del Frontend falló.${NC}"
    echo -e "${YELLOW}👉 El servicio de producción actual continúa intacto y sin afectación.${NC}"
    exit 1
fi
echo -e "   ${GREEN}✅ Frontend compilado exitosamente.${NC}"

# 4. Actualización de contenedores
echo -e "\n${CYAN}[4/5] Aplicando actualización a los contenedores en producción...${NC}"

# Comprobar PostgreSQL sin recrear el contenedor ni ejecutar migraciones.
if ! docker compose exec -T postgres pg_isready -U "$DB_USER" -d "$DB_NAME" >/dev/null; then
    echo -e "${RED}❌ PostgreSQL no está listo. Actualización cancelada.${NC}" >&2
    exit 1
fi

# Recrear backend con la nueva imagen preservando volúmenes de uploads
echo -e "   ${CYAN}🔄 Actualizando contenedor de Backend API...${NC}"
docker compose up -d --no-deps backend

# Recrear frontend con la nueva imagen
echo -e "   ${CYAN}🔄 Actualizando contenedor de Frontend Web...${NC}"
docker compose up -d --no-deps frontend

echo -e "   ${GREEN}✅ Contenedores actualizados en segundo plano.${NC}"

# 5. Verificación de Salud de los Servicios
echo -e "\n${CYAN}[5/5] Verificando salud de la aplicación en producción...${NC}"

# Una respuesta HTTP de la ruta protegida demuestra que ASP.NET atiende solicitudes.
BACKEND_OK=false
for ((retry = 0; retry < 30; retry++)); do
    status=$(curl -sS -o /dev/null -w '%{http_code}' --max-time 3 http://localhost:5185/api/v1/roles 2>/dev/null || true)
    if [ "$status" = 401 ] || [ "$status" = 403 ] || [ "$status" = 200 ]; then
        BACKEND_OK=true
        break
    fi
    sleep 2
done
if [ "$BACKEND_OK" != true ]; then
    echo -e "${RED}❌ La API no respondió correctamente. Consulte: docker compose logs backend${NC}" >&2
    exit 1
fi

FRONTEND_OK=false
for ((retry = 0; retry < 15; retry++)); do
    if curl -fsS --max-time 3 http://localhost:5085/ >/dev/null 2>&1; then
        FRONTEND_OK=true
        break
    fi
    sleep 1
done
if [ "$FRONTEND_OK" != true ]; then
    echo -e "${RED}❌ El frontend no respondió correctamente. Consulte: docker compose logs frontend${NC}" >&2
    exit 1
fi

SERVER_IP=$(hostname -I 2>/dev/null | awk '{print $1}' || echo "localhost")

echo -e "\n${GREEN}======================================================================${NC}"
echo -e "${GREEN}  🎉 ¡ACTUALIZACIÓN COMPLETADA Y SERVICIOS RESPONDIENDO!${NC}"
echo -e "${GREEN}======================================================================${NC}"
echo -e "  🌐 ${WHITE}Frontend Web Actualizado${NC} : http://${SERVER_IP}:5085"
echo -e "  ⚙️  ${WHITE}Backend API Actualizado${NC}  : http://${SERVER_IP}:5185"
echo -e "  🐘 ${WHITE}Base de Datos${NC}            : En ejecución (PostgreSQL en puerto 5439)"
if [ "$SKIP_BACKUP" = false ] && [ -n "${BACKUP_FILE:-}" ] && [ -f "${BACKUP_FILE:-}" ]; then
    echo -e "  💾 ${WHITE}Copia de Seguridad${NC}      : ${BACKUP_FILE}"
fi
echo -e "${GREEN}======================================================================${NC}"
echo -e "📌 ${WHITE}Comandos de verificación:${NC}"
echo -e "   - Estado de servicios : ${YELLOW}docker compose ps${NC}"
echo -e "   - Logs del backend    : ${YELLOW}docker compose logs -f backend${NC}"
echo -e "   - Logs del frontend   : ${YELLOW}docker compose logs -f frontend${NC}"
echo -e "${GREEN}======================================================================${NC}\n"
