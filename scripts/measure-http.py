#!/usr/bin/env python3
"""Mide respuestas HTTP completas de solo lectura; no demuestra el SLA mensual."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timezone
import json
import math
import ssl
import time
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import Request, urlopen


def summarize(results):
    successes = sorted(duration for ok, duration in results if ok)
    def percentile(p):
        return successes[math.ceil(len(successes) * p) - 1] if successes else None
    return {
        'total': len(results),
        'successful': len(successes),
        'availability_pct': 100 * len(successes) / len(results),
        'p50_s': percentile(0.50),
        'p95_s': percentile(0.95),
        'p99_s': percentile(0.99),
        'max_s': successes[-1] if successes else None,
    }


def positive_int(value):
    number = int(value)
    if number < 1:
        raise argparse.ArgumentTypeError('Debe ser mayor que cero.')
    return number


def nonnegative_float(value):
    number = float(value)
    if not math.isfinite(number) or number < 0:
        raise argparse.ArgumentTypeError('Debe ser un número finito igual o mayor a cero.')
    return number


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--url', default='http://127.0.0.1:8080/', help='URL GET sin credenciales ni parámetros sensibles')
    parser.add_argument('--samples', type=positive_int, default=20)
    parser.add_argument('--interval', type=nonnegative_float, default=1, help='Segundos entre solicitudes')
    parser.add_argument('--workers', type=positive_int, default=1, help='Solicitudes concurrentes; usar --interval 0')
    parser.add_argument('--timeout', type=nonnegative_float, default=5, help='Segundos máximos por solicitud')
    parser.add_argument('--insecure-local', action='store_true', help='Aceptar certificado local autofirmado; solo localhost')
    parser.add_argument('--json', action='store_true', help='Emitir resultados estructurados')
    args = parser.parse_args()
    url = urlsplit(args.url)
    if url.scheme not in ('http', 'https') or not url.hostname or url.username or url.password or url.query or url.fragment:
        parser.error('Usa una URL HTTP(S) sin credenciales, consulta ni fragmento.')
    if args.timeout == 0:
        parser.error('El tiempo de espera debe ser mayor que cero.')
    if args.workers > 1 and args.interval:
        parser.error('Para pruebas concurrentes usa --interval 0.')
    if args.insecure_local and (url.scheme != 'https' or url.hostname not in ('localhost', '127.0.0.1', '::1')):
        parser.error('--insecure-local solo acepta HTTPS en localhost.')
    context = ssl._create_unverified_context() if args.insecure_local else None

    def measure(_):
        started = time.monotonic()
        try:
            with urlopen(Request(args.url, method='GET'), timeout=args.timeout, context=context) as response:
                ok = 200 <= response.status < 300
                response.read()
        except (HTTPError, URLError, TimeoutError, OSError):
            ok = False
        return ok, time.monotonic() - started

    if args.workers > 1:
        with ThreadPoolExecutor(max_workers=args.workers) as pool:
            results = list(pool.map(measure, range(args.samples)))
    else:
        results = []
        for index in range(args.samples):
            results.append(measure(index))
            if index + 1 < args.samples:
                time.sleep(args.interval)
    summary = summarize(results)
    summary.update(url=args.url, measured_at=datetime.now(timezone.utc).isoformat(), workers=args.workers)
    if args.json:
        print(json.dumps(summary, indent=2))
    else:
        print(f"Muestras: {summary['total']}; exitosas: {summary['successful']}; respuestas 2xx: {summary['availability_pct']:.2f}%")
        if summary['p95_s'] is not None:
            print(f"Latencia de respuesta completa: p50={summary['p50_s']:.3f} s, p95={summary['p95_s']:.3f} s, p99={summary['p99_s']:.3f} s, máximo={summary['max_s']:.3f} s")
        print('Medición puntual de una URL, no disponibilidad mensual ni flujo autenticado completo.')
    return 0 if summary['successful'] == summary['total'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
