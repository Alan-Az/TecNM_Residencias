#!/usr/bin/env bash
set -euo pipefail

usage() {
    printf '%s\n' \
        'Uso: deploy-server.sh [-y|--yes] [--help]' \
        'Inicia Residencias con un volumen PostgreSQL nuevo.' \
        'Para una instalación existente, usa update-server.sh.'
}

SKIP_PROMPT=false
for arg in "$@"; do
    case "$arg" in
        -y|--yes) SKIP_PROMPT=true ;;
        -h|--help) usage; exit 0 ;;
        *)
            printf 'Opción desconocida: %s\n' "$arg" >&2
            usage >&2
            exit 2
            ;;
    esac
done
export SKIP_PROMPT

SCRIPT_DIR="$(cd "$(dirname "$BASH_SOURCE")" && pwd)"
cd "$SCRIPT_DIR"
source "$SCRIPT_DIR/scripts/lib/server-ops.sh"

server_preflight
server_require_fresh_primary
if [[ "$SKIP_PROMPT" == false && -t 0 ]]; then
    if ! read -r -p '¿Iniciar Residencias en un volumen nuevo? [s/N]: ' answer ||
        [[ ! "$answer" =~ ^[sS]([iI])?$ ]]; then
        printf '%s\n' 'Despliegue cancelado.'
        exit 0
    fi
fi

server_build
server_start_primary
server_start_stack
server_verify
printf '%s\n' 'Residencias inició y pasó la verificación HTTPS.'
