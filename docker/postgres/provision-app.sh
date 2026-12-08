#!/bin/sh
(
set -eu

app_user=${DB_APP_USER:-residency_app}
database=${POSTGRES_DB:?POSTGRES_DB requerido}
admin=${POSTGRES_USER:?POSTGRES_USER requerido}
export DB_APP_USER="$app_user"

case "$app_user" in
    ''|[!a-z_]*|*[!a-z0-9_]*) echo 'DB_APP_USER inválido.' >&2; exit 1 ;;
esac
case "$database" in
    ''|*[!a-zA-Z0-9_-]*) echo 'Nombre de base de datos inválido.' >&2; exit 1 ;;
esac
if [ "${#app_user}" -gt 63 ] || [ "${#database}" -gt 63 ] || [ "$app_user" = "$admin" ]; then
    echo 'La cuenta de la API debe ser distinta de la cuenta administradora.' >&2
    exit 1
fi

psql_admin() {
    psql -X -v ON_ERROR_STOP=1 -U "$admin" -d "$database" "$@"
}

if [ "${1:-}" != "--hba-only" ]; then
    : "${DB_APP_PASSWORD:?Configura DB_APP_PASSWORD}"
    case "$DB_APP_PASSWORD" in
        *'"'*) echo 'DB_APP_PASSWORD no puede incluir comillas dobles.' >&2; exit 1 ;;
    esac
    if [ "$DB_APP_PASSWORD" = "${POSTGRES_PASSWORD:-}" ]; then
        echo 'DB_APP_PASSWORD debe ser distinta de la clave administradora.' >&2
        exit 1
    fi
fi

# Put the application's rules before general rules without changing other roles.
cr="$(printf '\r')"
hba_file="$(psql_admin -Atc 'SHOW hba_file')"
hba_file="${hba_file%$cr}"
lock="${hba_file}.residencias.lock"
if ! mkdir -- "$lock"; then
    echo 'Otra operación administra las reglas de acceso PostgreSQL.' >&2
    exit 1
fi

temporary=""
backup=""
trap 'if [ -n "$temporary" ]; then rm -f -- "$temporary"; fi; if [ -n "$backup" ]; then rm -f -- "$backup"; fi; rmdir -- "$lock"' EXIT

known_role="$(psql_admin -At -v app_user="$app_user" <<'SQL'
SELECT NOT EXISTS (
    SELECT 1 FROM pg_roles WHERE rolname = :'app_user'
    AND shobj_description(oid, 'pg_authid') IS DISTINCT FROM
        ('Residencias application role for ' || current_database())
);
SQL
)"
if [ "${known_role%$cr}" != t ]; then
    echo 'La cuenta elegida ya existe y no pertenece a la API de esta base.' >&2
    exit 1
fi
block_start="# BEGIN Residencias API role $app_user"
block_end="# END Residencias API role $app_user"
temporary="$(mktemp "${hba_file}.residencias.XXXXXX")"

{
    printf '%s\n' "$block_start"
    printf 'local "%s" "%s" scram-sha-256\n' "$database" "$app_user"
    printf 'local all "%s" reject\n' "$app_user"
    printf 'host "%s" "%s" all scram-sha-256\n' "$database" "$app_user"
    printf 'host replication "%s" all reject\n' "$app_user"
    printf 'host all "%s" all reject\n' "$app_user"
    printf '%s\n' "$block_end"
    awk -v start="$block_start" -v end="$block_end" '
        $0 == start { managed = 1; next }
        $0 == end { managed = 0; next }
        !managed { print }
        END { if (managed) exit 1 }
    ' "$hba_file"
} > "$temporary"

if ! cmp -s -- "$temporary" "$hba_file"; then
    backup="$(mktemp "${hba_file}.previous.XXXXXX")"
    cp -p -- "$hba_file" "$backup"
    mv -f -- "$temporary" "$hba_file"
    if ! result="$(psql_admin -Atc 'SELECT NOT EXISTS (SELECT FROM pg_hba_file_rules WHERE error IS NOT NULL)')" ||
        [ "${result%$cr}" != t ] ||
        ! result="$(psql_admin -Atc 'SELECT pg_reload_conf()')" || [ "${result%$cr}" != t ]; then
        mv -f -- "$backup" "$hba_file"
        echo 'No se pudieron validar o recargar las reglas PostgreSQL de la cuenta de API.' >&2
        exit 1
    fi
fi

if [ "${1:-}" != "--hba-only" ]; then
    if [ -n "${APP_PROVISION_SQL:-}" ]; then
        printf '%s\n' "$APP_PROVISION_SQL" | psql_admin
    else
        psql_admin -f /database-security/provision-app.sql
    fi
fi
)
