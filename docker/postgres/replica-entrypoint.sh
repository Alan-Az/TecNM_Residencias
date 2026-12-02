#!/usr/bin/env bash
set -euo pipefail

PGDATA="${PGDATA:-/var/lib/postgresql/18/docker}"
PRIMARY_HOST="${PRIMARY_HOST:-postgres}"
PRIMARY_PORT="${PRIMARY_PORT:-5432}"
REPL_USER="${POSTGRES_USER:-residency_user}"

export PGPASSWORD="${POSTGRES_PASSWORD:?POSTGRES_PASSWORD requerido}"

if [ ! -s "${PGDATA}/PG_VERSION" ]; then
    echo "[replica-entrypoint] Esperando al maestro ${PRIMARY_HOST}:${PRIMARY_PORT}..."
    until pg_isready -h "${PRIMARY_HOST}" -p "${PRIMARY_PORT}" -U "${REPL_USER}" >/dev/null 2>&1; do
        sleep 2
    done

    echo "[replica-entrypoint] Clonando base inicial desde maestro con pg_basebackup..."
    mkdir -p "${PGDATA}"
    rm -rf "${PGDATA:?}"/*
    pg_basebackup -h "${PRIMARY_HOST}" -p "${PRIMARY_PORT}" -U "${REPL_USER}" -D "${PGDATA}" -Fp -Xs -P -R
    chown -R postgres:postgres /var/lib/postgresql
    chmod 700 "${PGDATA}"
fi

unset PGPASSWORD
exec docker-entrypoint.sh postgres -c hot_standby=on
