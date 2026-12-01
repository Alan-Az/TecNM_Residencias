#!/usr/bin/env python3
"""Ensaya SET LOCAL y triggers con una sola sesión PostgreSQL efímera."""
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parent.parent
migration = (root / 'docs/database/migrations/06_audit_and_federated_identity.sql').read_text()
sql = """
CREATE TABLE users (id bigint PRIMARY KEY, display_name text);
""" + migration + """
-- Cada transacción representa un actor distinto usando el mismo backend.
BEGIN;
SELECT set_config('app.current_user_id', '101', true);
INSERT INTO users VALUES (1, 'primero');
COMMIT;
BEGIN;
DO $$ BEGIN
  IF NULLIF(current_setting('app.current_user_id', true), '') IS NOT NULL THEN
    RAISE EXCEPTION 'La identidad anterior sigue presente';
  END IF;
END $$;
SELECT set_config('app.current_user_id', '202', true);
INSERT INTO users VALUES (2, 'segundo');
SAVEPOINT inner_work;
SELECT set_config('app.current_user_id', '999', true);
INSERT INTO users VALUES (3, 'revertido');
ROLLBACK TO SAVEPOINT inner_work;
INSERT INTO users VALUES (4, 'tras savepoint');
COMMIT;
BEGIN;
SELECT set_config('app.current_user_id', '303', true);
INSERT INTO users VALUES (5, 'rollback');
ROLLBACK;
BEGIN;
DO $$ BEGIN
  IF NULLIF(current_setting('app.current_user_id', true), '') IS NOT NULL THEN
    RAISE EXCEPTION 'La identidad sobrevivió a rollback';
  END IF;
END $$;
INSERT INTO users VALUES (6, 'sin actor');
COMMIT;
-- Simula comandos en transacciones separadas: el actor no cruza entre ellas.
BEGIN;
SELECT set_config('app.current_user_id', '404', true);
COMMIT;
INSERT INTO users VALUES (7, 'sin transacción');
DO $$ BEGIN
  IF NOT EXISTS (SELECT 1 FROM audit_logs WHERE record_id = '1' AND app_user_id = '101') OR
     NOT EXISTS (SELECT 1 FROM audit_logs WHERE record_id = '2' AND app_user_id = '202') OR
     NOT EXISTS (SELECT 1 FROM audit_logs WHERE record_id = '4' AND app_user_id = '202') OR
     NOT EXISTS (SELECT 1 FROM audit_logs WHERE record_id = '6' AND app_user_id IS NULL) OR
     NOT EXISTS (SELECT 1 FROM audit_logs WHERE record_id = '7' AND app_user_id IS NULL) OR
     EXISTS (SELECT 1 FROM audit_logs WHERE record_id IN ('3', '5')) THEN
      RAISE EXCEPTION 'Atribución o rollback incorrectos';
  END IF;
END $$;
"""
with tempfile.TemporaryDirectory(prefix='residencias-audit-scope-') as directory:
    data = str(Path(directory) / 'data')
    subprocess.run(['initdb', '-D', data, '-A', 'trust', '--no-instructions'], check=True, capture_output=True, text=True)
    result = subprocess.run(['postgres', '--single', '-D', data, '-j', 'postgres'],
                            input='\n'.join(line for line in sql.splitlines() if line.strip()) + '\n\n',
                            capture_output=True, text=True)
    output = result.stdout + result.stderr
    if result.returncode or 'ERROR:' in output or 'FATAL:' in output:
        raise SystemExit(output)
print('OK: actor local, commit, rollback, savepoint y transacciones separadas en una sesión PostgreSQL aislada.')
