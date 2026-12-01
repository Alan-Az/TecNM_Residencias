#!/usr/bin/env python3
"""Prueba la migración en un clúster temporal usando PostgreSQL en modo monousuario."""
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parent.parent
original = (root / 'docs/database/migrations/06_audit_and_federated_identity.sql').read_text()
migration = (root / 'docs/database/migrations/20261202_redact_audit_secrets.sql').read_text()
legacy_start = original.index('    -- Mantener los nombres de campos modificados')
legacy_end = original.index('    INSERT INTO audit_logs (', legacy_start)
legacy = original[:legacy_start] + original[legacy_end:]
schema = '''
CREATE TABLE users (id bigint PRIMARY KEY, password_hash text, api_key text, display_name text);
'''
checks = '''
INSERT INTO users (id, password_hash, api_key, display_name) VALUES (1, 'hash-private', 'key-private', 'Ana');
UPDATE users SET password_hash = 'new-private', display_name = 'Rosa' WHERE id = 1;
DELETE FROM users WHERE id = 1;
DO $$ BEGIN
  IF (SELECT count(*) FROM audit_logs WHERE record_id = '1') <> 3 THEN RAISE EXCEPTION 'Faltan eventos'; END IF;
  IF NOT EXISTS (SELECT 1 FROM audit_logs WHERE record_id = '2' AND new_data->>'password_hash' = 'previous-secret') THEN RAISE EXCEPTION 'Se modificó el historial'; END IF;
  IF EXISTS (SELECT 1 FROM audit_logs WHERE record_id = '1' AND (old_data::text ~ 'hash-private|new-private|key-private' OR new_data::text ~ 'hash-private|new-private|key-private')) THEN
    RAISE EXCEPTION 'Se filtró un secreto';
  END IF;
  IF NOT EXISTS (SELECT 1 FROM audit_logs WHERE operation = 'UPDATE' AND old_data->>'password_hash' = '[REDACTADO]' AND new_data->>'password_hash' = '[REDACTADO]' AND new_data->>'display_name' = 'Rosa' AND 'password_hash' = ANY(changed_fields)) THEN
    RAISE EXCEPTION 'No se conservaron los cambios esperados';
  END IF;
END $$;
'''
with tempfile.TemporaryDirectory(prefix='residencias-audit-pg-') as directory:
    data = str(Path(directory) / 'data')
    subprocess.run(['initdb', '-D', data, '-A', 'trust', '--no-instructions'], check=True, capture_output=True, text=True)
    historical = "INSERT INTO users (id, password_hash) VALUES (2, 'previous-secret');\n"
    sql = schema + legacy + historical + migration + migration + checks
    sql = '\n'.join(line for line in sql.splitlines() if line.strip()) + '\n\n'
    result = subprocess.run(['postgres', '--single', '-D', data, '-j', 'postgres'],
                            input=sql,
                            capture_output=True, text=True)
    output = result.stdout + result.stderr
    if result.returncode or 'ERROR:' in output or 'FATAL:' in output:
        raise SystemExit(output)
print('OK: migración repetible y datos sensibles redactados en INSERT, UPDATE y DELETE en PostgreSQL aislado.')
