#!/usr/bin/env bash
set -euo pipefail

# Permitir replicación streaming desde la red interna Docker
cat >> "${PGDATA}/pg_hba.conf" <<'EOF'
host    replication     all             127.0.0.1/32            scram-sha-256
host    replication     all             10.0.0.0/8              scram-sha-256
host    replication     all             172.16.0.0/12           scram-sha-256
host    replication     all             192.168.0.0/16          scram-sha-256
EOF
