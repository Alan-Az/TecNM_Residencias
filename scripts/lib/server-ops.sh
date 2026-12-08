#!/usr/bin/env bash
# Shared lifecycle for fresh deployment and in-place update.

if [[ -f "$SCRIPT_DIR/scripts/lib/deps.sh" ]]; then
    source "$SCRIPT_DIR/scripts/lib/deps.sh"
fi

server_compose() {
    docker compose -f "$SCRIPT_DIR/docker-compose.yml" "$@"
}

server_preflight() {
    local tool
    if declare -F ensure_dependency >/dev/null; then
        for tool in docker python3 curl; do
            ensure_dependency "$tool" "$tool" || return 1
        done
        ensure_docker_compose true || return 1
        ensure_env_credentials "$SCRIPT_DIR/.env" "$SCRIPT_DIR/.env.example" || return 1
    else
        for tool in docker python3 curl; do
            command -v "$tool" >/dev/null 2>&1 || {
                printf 'Falta la herramienta requerida: %s.\n' "$tool" >&2
                return 1
            }
        done
    fi

    docker info --format '{{.ServerVersion}}' >/dev/null || return 1
    server_compose config --quiet || return 1

    SERVER_CERT="$SCRIPT_DIR/docker/nginx/certs/residencias.crt"
    local server_key="$SCRIPT_DIR/docker/nginx/certs/residencias.key"
    if [[ ! -e "$SERVER_CERT" && ! -e "$server_key" && -f "$SCRIPT_DIR/scripts/generate-tls-certs.sh" ]]; then
        if declare -F ensure_dependency >/dev/null; then
            ensure_dependency openssl OpenSSL || return 1
        fi
        MSYS2_ARG_CONV_EXCL='/C=' bash "$SCRIPT_DIR/scripts/generate-tls-certs.sh" || return 1
    fi
    if [[ ! -f "$SERVER_CERT" || ! -r "$SERVER_CERT" || ! -s "$SERVER_CERT" ||
          ! -f "$server_key" || ! -s "$server_key" ]]; then
        printf 'Faltan el certificado o la clave TLS. Prepara ambos antes de iniciar.\n' >&2
        return 1
    fi
}

server_require_fresh_primary() {
    local containers configuration volumes existing_volumes volume
    containers="$(server_compose ps --all --quiet postgres postgres_replica)" || return 1
    configuration="$(server_compose config --format json)" || return 1
    volumes="$(python3 -c '
import json
import sys

volumes = json.load(sys.stdin)["volumes"]
for key in ("postgres_v2_data", "postgres_v2_replica_data"):
    print(volumes[key]["name"])
' <<< "$configuration")" || return 1
    existing_volumes="$(docker volume ls --format '{{.Name}}')" || return 1
    existing_volumes="${existing_volumes//$'\r'/}"
    if [[ -z "$containers" ]]; then
        while IFS= read -r volume; do
            volume="${volume%$'\r'}"
            if [[ $'\n'"$existing_volumes"$'\n' == *$'\n'"$volume"$'\n'* ]]; then
                containers=existing
                break
            fi
        done <<< "$volumes"
    fi
    if [[ -n "$containers" ]]; then
        printf 'Ya hay contenedores o volúmenes de PostgreSQL. Usa update-server.sh.\n' >&2
        return 1
    fi
}

server_build() {
    server_compose build backend frontend
}

server_start_primary() {
    server_compose up -d --no-recreate --wait --wait-timeout 180 postgres
}

server_migrate() {
    local directory="$SCRIPT_DIR/docs/database/migrations"
    if [[ -f "$SCRIPT_DIR/docs/database/01_schema_and_essential_seeds.sql" ]]; then
        local has_roles
        has_roles="$(server_compose exec -T postgres sh -ec \
            'exec psql -X -At -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"' \
            <<< "SELECT to_regclass('public.roles') IS NOT NULL;")" || return 1
        has_roles="${has_roles%$'\r'}"
        if [[ "$has_roles" != "t" ]]; then
            printf 'Base de datos sin esquema inicial: aplicando 01_schema_and_essential_seeds.sql y 02_views_and_triggers.sql...\n'
            server_compose exec -T postgres sh -ec \
                'exec psql -X -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"' \
                < "$SCRIPT_DIR/docs/database/01_schema_and_essential_seeds.sql" || return 1
            server_compose exec -T postgres sh -ec \
                'exec psql -X -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"' \
                < "$SCRIPT_DIR/docs/database/02_views_and_triggers.sql" || return 1
        fi
    fi
    local migration
    while IFS= read -r migration || [[ -n "$migration" ]]; do
        migration="${migration%$'\r'}"
        printf 'Aplicando %s...\n' "$migration"
        if ! server_compose exec -T postgres sh -ec \
            'exec psql -X -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"' < "$directory/$migration"; then
            printf 'Falló %s. Se detuvo la actualización.\n' "$migration" >&2
            return 1
        fi
    done < "$directory/current.txt"
}

server_provision_app() {
    local service="$1"
    local credentials key value sql provision
    local app_user=residency_app app_password= admin_password=
    credentials="$(server_compose config --environment)" || return 1
    while IFS='=' read -r key value; do
        case "$key" in
            DB_APP_USER) app_user="${value:-residency_app}" ;;
            DB_APP_PASSWORD) app_password="$value" ;;
            DB_PASSWORD) admin_password="$value" ;;
        esac
    done <<< "$credentials"
    if [[ -z "$app_password" || "$app_password" == "$admin_password" || "$app_password" == *'"'* ]]; then
        printf 'Configura DB_APP_PASSWORD como una clave distinta de DB_PASSWORD, sin comillas dobles.\n' >&2
        return 1
    fi

    if [[ "$service" == postgres ]]; then
        local -x DB_APP_USER="$app_user" DB_APP_PASSWORD="$app_password"
        sql="$(< "$SCRIPT_DIR/docs/database/security/provision-app.sql")" || return 1
        provision="$(< "$SCRIPT_DIR/docker/postgres/provision-app.sh")" || return 1
        {
            printf "APP_PROVISION_SQL=\$(awk 1 <<'RESIDENCIAS_SQL'\n"
            printf '%s\n' "$sql"
            printf '\nRESIDENCIAS_SQL\n)\n'
            printf '%s\n' "$provision"
        } | server_compose exec -T -u postgres -e DB_APP_USER -e DB_APP_PASSWORD postgres sh -s
    else
        local -x DB_APP_USER="$app_user"
        server_compose exec -T -u postgres -e DB_APP_USER postgres_replica sh -s -- --hba-only \
            < "$SCRIPT_DIR/docker/postgres/provision-app.sh"
    fi
}

server_start_stack() {
    server_compose up -d --no-recreate --wait --wait-timeout 180 postgres_replica || return 1
    server_provision_app postgres_replica || return 1
    server_compose up -d --no-deps --no-build --wait --wait-timeout 180 backend backend-2 frontend || return 1
    # Reload upstream DNS and config after Compose replaces the backend containers.
    server_compose up -d --no-deps --force-recreate --wait --wait-timeout 180 proxy
}

server_https_origin() {
    local address
    address="$(server_compose port "$1" "$2")" || return 1
    if [[ "$address" =~ ^127\.0\.0\.1:([0-9]+)$ ]]; then
        printf 'https://localhost:%s\n' "${BASH_REMATCH[1]}"
    else
        printf 'Publicación HTTPS loopback inválida para %s.\n' "$1" >&2
        return 1
    fi
}

server_wait_replica() {
    local attempt replica_status
    for ((attempt=1; attempt<=15; attempt++)); do
        replica_status="$(server_compose exec -T postgres_replica sh -ec '
        exec psql -X -At -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" \
            -c "SELECT pg_is_in_recovery() AND EXISTS (SELECT FROM pg_stat_wal_receiver WHERE status = '\''streaming'\'');"
    ')" || return 1
        [[ "$replica_status" == t ]] && return 0
        if (( attempt < 15 )); then sleep 2; fi
    done
    printf 'La réplica PostgreSQL no está recibiendo WAL.\n' >&2
    return 1
}

server_verify_home() {
    local status
    status="$(curl --fail --silent --show-error --max-time 10 --retry 5 \
        --retry-connrefused --retry-max-time 30 --cacert "$SERVER_CERT" \
        --output /dev/null --write-out '%{http_code}' "$1/")" || return 1
    if [[ "$status" != 200 ]]; then
        printf '%s devolvió HTTP %s.\n' "$1" "$status" >&2
        return 1
    fi
}

server_verify() {
    local service origin
    server_wait_replica || return 1

    for service in backend backend-2; do
        origin="$(server_https_origin "$service" 5185)" || return 1
        python3 "$SCRIPT_DIR/scripts/smoke-residencias.py" --cert "$SERVER_CERT" \
            --url "$origin" --require-replica || return 1
    done

    origin="$(server_https_origin frontend 443)" || return 1
    server_verify_home "$origin" || return 1

    origin="$(server_https_origin proxy 443)" || return 1
    server_verify_home "$origin" || return 1
    python3 "$SCRIPT_DIR/scripts/smoke-residencias.py" --cert "$SERVER_CERT" \
            --url "$origin" --require-replica || return 1
    printf 'Aplicación disponible en %s\n' "$origin"
}
