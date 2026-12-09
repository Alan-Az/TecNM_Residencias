#!/usr/bin/env python3
"""Comprueba el cálculo sin tráfico de red."""
import importlib.util
from pathlib import Path

spec = importlib.util.spec_from_file_location('measure_http', Path(__file__).with_name('measure-http.py'))
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)
summary = module.summarize([(True, value) for value in range(1, 21)] + [(False, 50)])
assert abs(summary['availability_pct'] - 2000 / 21) < 1e-9
assert (summary['p50_s'], summary['p95_s'], summary['p99_s'], summary['max_s']) == (10, 19, 20, 20)
assert summary['successful'] == 20 and summary['total'] == 21
empty = module.summarize([(False, 5)])
assert empty['availability_pct'] == 0 and empty['p95_s'] is None and empty['max_s'] is None
print('OK: disponibilidad y p50/p95/p99/máximo excluyen respuestas fallidas.')
