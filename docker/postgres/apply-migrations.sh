#!/usr/bin/env bash
set -euo pipefail

# The same ordered list is used during a fresh init and for an existing aligned database.
migration_dir="${1:-/migrations}"
while IFS= read -r migration; do
    echo "Aplicando $migration..."
    if ! psql -X -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -f "$migration_dir/$migration"; then
        echo "Falló la migración $migration. No se aplicarán las siguientes." >&2
        exit 1
    fi
done < "$migration_dir/current.txt"
