#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"

if [ "$#" -lt 1 ]; then
    echo "Uso: $(basename "$0") <comando> [argumentos...]" >&2
    exit 2
fi

if [ -f "$REPO_ROOT/.env" ]; then
    set -a
    # .env es un archivo local, ignorado por Git y editable solo por el operador.
    source "$REPO_ROOT/.env"
    set +a
fi

exec "$@"
