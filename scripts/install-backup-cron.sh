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

MARKER_BEGIN="# BEGIN TecNM_Residencias backup-cron"
MARKER_END="# END TecNM_Residencias backup-cron"

DRY_RUN=false

usage() {
    cat <<EOF
Uso: $(basename "$0") [--dry-run] [-h|--help]

Opciones:
  --dry-run   Muestra las entradas cron que se instalarían sin modificar el crontab real.
  -h, --help  Muestra esta ayuda y termina.
EOF
}

for arg in "$@"; do
    case "$arg" in
        --dry-run)
            DRY_RUN=true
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

for script_path in "$FULL_BACKUP_SCRIPT" "$INC_BACKUP_SCRIPT"; do
    if [ ! -f "$script_path" ]; then
        echo "No se encontró el script requerido: $script_path" >&2
        exit 1
    fi
done

CRON_BLOCK=$(cat <<EOF
$MARKER_BEGIN
0 2 * * 0 $FULL_BACKUP_SCRIPT --docker -y
0 2 * * 1-6 $INC_BACKUP_SCRIPT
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
' | grep -Fv "$FULL_BACKUP_SCRIPT" | grep -Fv "$INC_BACKUP_SCRIPT" || true)"

{
    if [ -n "$CLEANED_CRONTAB" ]; then
        printf '%s\n' "$CLEANED_CRONTAB"
    fi
    printf '%s\n' "$CRON_BLOCK"
} | crontab -

echo "Entradas cron de respaldo instaladas de forma idempotente en crontab:"
echo "$CRON_BLOCK"
