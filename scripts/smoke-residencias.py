#!/usr/bin/env python3
"""Check HTTPS, liveness, readiness, and API route absence without signing in."""
import argparse
import json
from pathlib import Path
import ssl
from urllib.error import HTTPError
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--url", default="https://localhost:8443")
parser.add_argument("--cert", default=ROOT / "docker/nginx/certs/residencias.crt", type=Path)
parser.add_argument("--readiness", choices=("healthy", "unhealthy"), default="healthy")
args = parser.parse_args()

if not args.url.startswith("https://"):
    parser.error("--url debe usar HTTPS")
context = ssl.create_default_context(cafile=str(args.cert))


def get(path):
    try:
        with urlopen(args.url.rstrip("/") + path, context=context, timeout=10) as response:
            return response.status, response.read()
    except HTTPError as exc:
        with exc:
            return exc.code, exc.read()


code, body = get("/api/health")
assert code == 200 and json.loads(body) == {"status": "ok"}, "/api/health"
code, body = get("/api/v1/health")
readiness = json.loads(body)
expected_healthy = args.readiness == "healthy"
assert code == (200 if expected_healthy else 503), "/api/v1/health"
assert readiness["status"] == args.readiness and readiness["primaryDb"] is expected_healthy
assert get("/api/__missing_smoke_route__")[0] == 404, "Ruta API desconocida"
print(f"OK: HTTPS verificado, liveness 200, readiness {code} y ruta desconocida 404.")
