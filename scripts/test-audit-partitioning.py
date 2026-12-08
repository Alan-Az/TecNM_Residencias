#!/usr/bin/env python3
"""Exercises the audit partition migration only in a temporary PostgreSQL cluster."""
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parent.parent
migrations = root / 'docs/database/migrations'
sql_files = [
    migrations / '06_audit_and_federated_identity.sql',
    migrations / '20261202_redact_audit_secrets.sql',
    migrations / '20261212_01_audit_partitioning.sql',
]

with tempfile.TemporaryDirectory(prefix='residencias-audit-partition-') as temp:
    data = Path(temp) / 'data'
    subprocess.run(
        ['initdb', '-D', str(data), '-U', 'postgres', '-A', 'trust', '--no-instructions'],
        check=True, capture_output=True, text=True,
    )
    sql = "CREATE TABLE users (id bigint PRIMARY KEY, password_hash text);\n"
    sql += "\n".join(migration.read_text() for migration in sql_files[:2])
    sql += """
            INSERT INTO audit_logs (table_name, operation, record_id, executed_at)
            VALUES ('users','INSERT','old-1','2026-01-31 23:59:59+00'),
                   ('users','UPDATE','old-2','2026-02-01 00:00:00+00');
            CREATE TABLE audit_logs_before AS
            SELECT id, table_name, operation, record_id, db_user, app_user_id, old_data, new_data, changed_fields, executed_at
            FROM audit_logs;
        """
    sql += sql_files[2].read_text()
    sql += """
            DO $$
            DECLARE plan json;
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM pg_partitioned_table p JOIN pg_class c ON c.oid=p.partrelid WHERE c.relname='audit_logs') THEN
                    RAISE EXCEPTION 'audit_logs no está particionada';
                END IF;
                IF EXISTS (
                    (SELECT id, table_name, operation, record_id, db_user, app_user_id, old_data, new_data, changed_fields, executed_at FROM audit_logs_before
                     EXCEPT SELECT id, table_name, operation, record_id, db_user, app_user_id, old_data, new_data, changed_fields, executed_at FROM audit_logs)
                    UNION ALL
                    (SELECT id, table_name, operation, record_id, db_user, app_user_id, old_data, new_data, changed_fields, executed_at FROM audit_logs
                     EXCEPT SELECT id, table_name, operation, record_id, db_user, app_user_id, old_data, new_data, changed_fields, executed_at FROM audit_logs_before)
                ) THEN
                    RAISE EXCEPTION 'La migración no conservó el historial';
                END IF;
                IF (SELECT count(*) FROM audit_logs_202601) <> 1 OR (SELECT count(*) FROM audit_logs_202602) <> 1 THEN
                    RAISE EXCEPTION 'El historial no se distribuyó por mes';
                END IF;
                EXECUTE 'EXPLAIN (FORMAT JSON) SELECT * FROM audit_logs WHERE executed_at >= ''2026-01-01+00'' AND executed_at < ''2026-02-01+00''' INTO plan;
                IF plan::text NOT LIKE '%audit_logs_202601%' OR plan::text LIKE '%audit_logs_202602%' THEN
                    RAISE EXCEPTION 'No se eliminaron particiones ajenas del plan: %', plan;
                END IF;
            END $$;

            INSERT INTO audit_logs (table_name, operation, record_id, executed_at)
            VALUES ('users', 'INSERT', 'future-default', date_trunc('month', now() AT TIME ZONE 'UTC') + interval '13 months' + interval '1 day');
            SELECT public.ensure_audit_log_partitions(15);
            DO $$
            DECLARE target_name text := 'audit_logs_' || to_char(date_trunc('month', now() AT TIME ZONE 'UTC') + interval '13 months', 'YYYYMM');
            BEGIN
                IF (SELECT count(*) FROM audit_logs_default WHERE record_id='future-default') <> 0 THEN
                    RAISE EXCEPTION 'El evento de reserva no fue movido';
                END IF;
                IF NOT EXISTS (SELECT 1 FROM audit_logs WHERE record_id='future-default') OR to_regclass('public.' || target_name) IS NULL THEN
                    RAISE EXCEPTION 'Falta la partición futura o el evento';
                END IF;
            END $$;

            SELECT set_config('app.current_user_id', '42', false);
            INSERT INTO users VALUES (42, 'secreto-laboratorio');
            DO $$ BEGIN
                IF NOT EXISTS (SELECT 1 FROM audit_logs WHERE table_name='users' AND record_id='42' AND new_data->>'password_hash'='[REDACTADO]' AND app_user_id='42') THEN
                    RAISE EXCEPTION 'El trigger perdió atribución o redacción';
                END IF;
            END $$;
        """
    result = subprocess.run(
        ['postgres', '--single', '-D', str(data), '-j', 'postgres'],
        input='\n'.join(line for line in sql.splitlines() if line.strip()) + '\n\n',
        capture_output=True, text=True,
    )
    output = result.stdout + result.stderr
    if result.returncode or 'ERROR:' in output or 'FATAL:' in output:
        raise SystemExit(output)
    print('OK: migración, datos previos, particiones mensuales, pruning, futuro, identidad y redacción.')
