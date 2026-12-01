#!/usr/bin/env python3
"""Mide una URL de solo lectura; no demuestra por sí sola el SLA del servicio."""
import argparse
import math
import time
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import Request, urlopen


def summarize(results):
    successes = sorted(duration for ok, duration in results if ok)
    percent = 100 * len(successes) / len(results)
    p95 = successes[math.ceil(len(successes) * 0.95) - 1] if successes else None
    return percent, p95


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
    parser.add_argument('--timeout', type=nonnegative_float, default=5, help='Segundos máximos por solicitud')
    args = parser.parse_args()
    url = urlsplit(args.url)
    if url.scheme not in ('http', 'https') or not url.hostname or url.username or url.password or url.query or url.fragment:
        parser.error('Usa una URL HTTP(S) sin credenciales, consulta ni fragmento.')
    if args.timeout == 0:
        parser.error('El tiempo de espera debe ser mayor que cero.')
    results = []
    for index in range(args.samples):
        started = time.monotonic()
        try:
            with urlopen(Request(args.url, method='GET'), timeout=args.timeout) as response:
                ok = 200 <= response.status < 300
        except (HTTPError, URLError, TimeoutError, OSError):
            ok = False
        results.append((ok, time.monotonic() - started))
        if index + 1 < args.samples:
            time.sleep(args.interval)
    availability, p95 = summarize(results)
    print(f'Muestras: {len(results)}; exitosas: {sum(ok for ok, _ in results)}; respuestas 2xx: {availability:.2f}%')
    print(f'Latencia p95 de respuestas exitosas: {p95:.3f} s' if p95 is not None else 'Sin respuestas exitosas para calcular p95.')
    print('Medición puntual de una URL, no disponibilidad mensual ni flujo completo.')
    return 0 if availability == 100 else 1


if __name__ == '__main__':
    raise SystemExit(main())
