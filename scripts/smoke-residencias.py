#!/usr/bin/env python3
"""Check HTTPS, liveness, readiness, and API route absence without signing in."""
import argparse
import json
from pathlib import Path
import ssl
from urllib.error import HTTPError
from urllib.request import build_opener, HTTPSHandler, HTTPRedirectHandler

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--url", default="https://localhost:8443")
parser.add_argument("--cert", default=ROOT / "docker/nginx/certs/residencias.crt", type=Path)
parser.add_argument("--readiness", choices=("healthy", "unhealthy"), default="healthy")
parser.add_argument("--require-replica", action="store_true")
args = parser.parse_args()

if not args.url.startswith("https://"):
    parser.error("--url debe usar HTTPS")
context = ssl.create_default_context(cafile=str(args.cert))


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


opener = build_opener(HTTPSHandler(context=context), NoRedirect())


def get(path):
    try:
        with opener.open(args.url.rstrip("/") + path, timeout=10) as response:
            return response.status, response.read()
    except HTTPError as exc:
        with exc:
            return exc.code, exc.read()


code, body = get("/api/health")
if code != 200 or json.loads(body) != {"status": "ok"}:
    raise SystemExit(f"Liveness inválido: HTTP {code}.")

code, body = get("/api/v1/health")
expected_healthy = args.readiness == "healthy"
if code != (200 if expected_healthy else 503):
    raise SystemExit(f"Readiness inválido: HTTP {code}.")
readiness = json.loads(body)
if readiness.get("status") != args.readiness or readiness.get("primaryDb") is not expected_healthy:
    raise SystemExit("Estado de PostgreSQL inesperado.")
if args.require_replica and readiness.get("readReplica") is not True:
    raise SystemExit("Réplica de lectura no disponible.")
if get("/api/__missing_smoke_route__")[0] != 404:
    raise SystemExit("La ruta API desconocida no devolvió 404.")
print(f"OK: HTTPS verificado, liveness 200, readiness {code} y ruta desconocida 404.")
