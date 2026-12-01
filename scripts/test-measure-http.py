#!/usr/bin/env python3
"""Comprueba el cálculo sin tráfico de red."""
import importlib.util
from pathlib import Path

spec = importlib.util.spec_from_file_location('measure_http', Path(__file__).with_name('measure-http.py'))
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)
availability, p95 = module.summarize([(True, value) for value in range(1, 21)] + [(False, 50)])
assert abs(availability - 2000 / 21) < 1e-9
assert p95 == 19
assert module.summarize([(False, 5)]) == (0, None)
print('OK: cálculo de porcentaje y p95 excluye respuestas fallidas.')
