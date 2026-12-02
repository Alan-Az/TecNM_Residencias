#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
CERT_DIR="${ROOT_DIR}/docker/nginx/certs"

mkdir -p "${CERT_DIR}"

openssl req -x509 -nodes -days 365 -newkey rsa:2048 \
  -keyout "${CERT_DIR}/residencias.key" \
  -out "${CERT_DIR}/residencias.crt" \
  -subj "/C=MX/ST=Coahuila/L=Monclova/O=TecNM Campus Monclova/OU=Residencias Profesionales/CN=residencias.tecnm-monclova.local" \
  -addext "subjectAltName=DNS:residencias.tecnm-monclova.local,DNS:localhost,IP:127.0.0.1"

chmod 600 "${CERT_DIR}/residencias.key"
chmod 644 "${CERT_DIR}/residencias.crt"

echo "Certificados TLS generados en ${CERT_DIR} (residencias.crt / residencias.key)."
