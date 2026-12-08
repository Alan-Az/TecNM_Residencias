#!/usr/bin/env bash
# ==============================================================================
# Script: scripts/install-backup-cron.sh
# Descripción: Instala de forma idempotente las tareas cron de respaldo completo
#   semanal y respaldo incremental WAL diario para TecNM_Residencias.
# Uso:
#   ./scripts/install-backup-cron.sh [--dry-run] [-h|--help]
# ==============================================================================

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"

FULL_BACKUP_SCRIPT="$REPO_ROOT/database/scripts/backup-db.sh"
INC_BACKUP_SCRIPT="$REPO_ROOT/database/scripts/backup-incremental.sh"
AUDIT_PARTITION_SCRIPT="$REPO_ROOT/database/scripts/ensure-audit-partitions.sh"
ENV_WRAPPER="$REPO_ROOT/scripts/run-with-env.sh"
MODE="auto"

MARKER_BEGIN="# BEGIN TecNM_Residencias backup-cron"
MARKER_END="# END TecNM_Residencias backup-cron"

DRY_RUN=false

usage() {
    cat <<EOF
Uso: $(basename "$0") [--dry-run] [-h|--help]

Opciones:
  --dry-run   Muestra las entradas cron que se instalarían sin modificar el crontab real.
  --mode      Modo de base de datos: auto, docker o local (predeterminado: auto).
  -h, --help  Muestra esta ayuda y termina.
EOF
}

while [ "$#" -gt 0 ]; do
    arg="$1"
    case "$arg" in
        --dry-run)
            DRY_RUN=true
            shift
            ;;
        --mode)
            [ "$#" -ge 2 ] || { echo '--mode requiere auto, docker o local.' >&2; exit 1; }
            MODE="$2"
            shift 2
            ;;
        -h|--help)
            usage
            exit 0
            ;;
        *)
            echo "Opción no reconocida: $arg" >&2
            usage >&2
            exit 1
            ;;
    esac
done

case "$MODE" in auto|docker|local) ;; *) echo 'Modo inválido; usa auto, docker o local.' >&2; exit 1 ;; esac

case "$MODE" in
    docker)
        FULL_MODE='--docker'
        INC_MODE='--docker'
        PARTITION_MODE='--docker'
        ;;
    local)
        FULL_MODE='--local'
        INC_MODE='--local'
        PARTITION_MODE='--local'
        ;;
    auto)
        FULL_MODE=''
        INC_MODE=''
        PARTITION_MODE=''
        ;;
esac

for script_path in "$FULL_BACKUP_SCRIPT" "$INC_BACKUP_SCRIPT" "$AUDIT_PARTITION_SCRIPT" "$ENV_WRAPPER"; do
    if [ ! -f "$script_path" ]; then
        echo "No se encontró el script requerido: $script_path" >&2
        exit 1
    fi
done

CRON_BLOCK=$(cat <<EOF
$MARKER_BEGIN
0 2 * * 0 $ENV_WRAPPER $FULL_BACKUP_SCRIPT $FULL_MODE -y
0 2 * * 1-6 $ENV_WRAPPER $INC_BACKUP_SCRIPT $INC_MODE
5 0 1 * * $ENV_WRAPPER $AUDIT_PARTITION_SCRIPT $PARTITION_MODE
$MARKER_END
EOF
)

if [ "$DRY_RUN" = true ]; then
    echo "[dry-run] Entradas cron a instalar (sin modificar crontab):"
    echo "$CRON_BLOCK"
    exit 0
fi

if ! command -v crontab >/dev/null 2>&1; then
    echo "El comando 'crontab' no está disponible en este sistema." >&2
    exit 1
fi

EXISTING_CRONTAB="$(crontab -l 2>/dev/null || true)"

CLEANED_CRONTAB="$(printf '%s\n' "$EXISTING_CRONTAB" | awk -v begin="$MARKER_BEGIN" -v end="$MARKER_END" '
    $0 == begin { in_block = 1; next }
    $0 == end { in_block = 0; next }
    !in_block { print }
' | grep -Fv "$FULL_BACKUP_SCRIPT" | grep -Fv "$INC_BACKUP_SCRIPT" | grep -Fv "$AUDIT_PARTITION_SCRIPT" || true)"

{
    if [ -n "$CLEANED_CRONTAB" ]; then
        printf '%s\n' "$CLEANED_CRONTAB"
    fi
    printf '%s\n' "$CRON_BLOCK"
} | crontab -

echo "Entradas cron de respaldo instaladas de forma idempotente en crontab:"
echo "$CRON_BLOCK"
