#!/usr/bin/env bash
# Actualiza el stack existente; verifica el resultado con el contrato HTTPS de Compose.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

skip_prompt=false
skip_backup=false
for argument in "$@"; do
    case "$argument" in
        -y|--yes) skip_prompt=true ;;
        --no-backup) skip_backup=true ;;
        -h|--help)
            printf '%s\n' 'Uso: ./update-server.sh [-y|--yes] [--no-backup]'
            printf '%s\n' 'Actualiza el stack existente. Conserva los volúmenes y respalda PostgreSQL por defecto.'
            exit 0
            ;;
        *)
            printf 'Opción desconocida: %s\n' "$argument" >&2
            exit 2
            ;;
    esac
done

source "$SCRIPT_DIR/scripts/lib/server-ops.sh"

backup_database() (
    umask 077
    local backup_dir="$SCRIPT_DIR/backups"
    local partial backup
    mkdir -p -- "$backup_dir"
    partial="$(mktemp "${backup_dir}/postgres-$(date +%Y%m%d-%H%M%S)-XXXXXX")"
    backup="${partial}.sql"
    trap 'rm -f -- "$partial"' EXIT

    if ! server_compose exec -T postgres sh -ec \
        'exec pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" --clean --if-exists' \
        > "$partial" || [[ ! -s "$partial" ]]; then
        printf '%s\n' 'No se pudo generar un respaldo válido. Se detuvo la actualización antes de aplicar migraciones.' >&2
        return 1
    fi

    mv -- "$partial" "$backup"
    printf 'Respaldo de PostgreSQL guardado en %s\n' "$backup"
)

server_preflight
primary_container="$(server_compose ps --all --quiet postgres)"
if [[ -z "$primary_container" ]]; then
    printf '%s\n' 'No existe un contenedor PostgreSQL primario para actualizar. Usa ./deploy-server.sh para un arranque inicial.' >&2
    exit 1
fi

if [[ "$skip_prompt" == false && -t 0 ]]; then
    read -r -p '¿Actualizar el stack existente? [S/n] ' confirmation
    if [[ "$confirmation" =~ ^[nN]([oO])?$ ]]; then
        printf '%s\n' 'Actualización cancelada.'
        exit 0
    fi
fi

server_build
server_start_primary
if [[ "$skip_backup" == false ]]; then
    backup_database
else
    printf '%s\n' 'Respaldo omitido mediante --no-backup.'
fi
server_migrate
server_provision_app postgres
server_start_stack
server_verify
printf '%s\n' 'Actualización completada. Los servicios pasaron la verificación HTTPS.'
