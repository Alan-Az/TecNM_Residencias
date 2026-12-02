#!/usr/bin/env python3
"""Comprueba la publicación de puertos sin levantar contenedores."""
import json
import os
from pathlib import Path
import subprocess

root = Path(__file__).resolve().parent.parent
env = dict(os.environ, DB_PASSWORD='test-only-db', JWT_SECRET='test-only-jwt-0123456789abcdef0123456789')
result = subprocess.run(['docker', 'compose', '--env-file', '.env.example', 'config', '--format', 'json'],
                        cwd=root, env=env, check=True, capture_output=True, text=True)
compose = json.loads(result.stdout)
for service in ('postgres', 'postgres_replica', 'backend', 'backend-2', 'frontend', 'proxy'):
    ports = compose['services'][service].get('ports', [])
    assert ports and all(port.get('host_ip') == '127.0.0.1' for port in ports), service
assert compose['networks']['tecnm_internal']['internal'] is True
print('OK: puertos directos limitados al equipo local y red interna habilitada.')
