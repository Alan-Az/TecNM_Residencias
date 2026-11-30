# Arquitectura de Datos, Auditoría, Respaldos y Replicación (IFF-1026 / IFH-1002)

## 1. Desacoplamiento y Llaves Foráneas Lógicas
- La base de datos `postgre_recidencias` opera desacoplada de la base de datos central de `TecNM_LoginControl`.
- La tabla `users` incorpora las columnas definidas en `docs/database/migrations/06_audit_and_federated_identity.sql`:
  - `sso_subject_id`: identificador único del sujeto en `TecNM_LoginControl`.
  - `institutional_identifier`: número de control o clave de empleado institucional.
  - `auth_provider`: `'local'` (legado/migrado) o `'login_control'`.

---

## 2. Bitácora Activa de Auditoría
- Tabla `audit_logs` + función trigger `fn_audit_trigger()` aplicada sobre entidades críticas (`users`, `students`, `projects`, `documents`, `evaluations`, `companies`, `company_agreements`, `advisory_sessions`, `notifications`, `official_templates`).
- Registra automáticamente `table_name`, `operation` (`INSERT`/`UPDATE`/`DELETE`), `record_id`, `db_user`, `app_user_id`, `old_data`, `new_data`, `changed_fields` y `executed_at`.

---

## 3. Operación Nativa, Respaldos y Recuperación ante Desastres

| Script | Propósito |
| --- | --- |
| `database/scripts/setup-local-postgres.sh` | Instala/verifica dependencias, configura PostgreSQL nativo en puerto `5439`, crea rol/BD e inicializa esquema sin sobrescribir datos existentes. |
| `database/scripts/backup-db.sh` | Genera respaldo comprimido `.sql.gz` en `backups/` (modo `--local` o `--docker`) con retención de 14 días. |
| `database/scripts/restore-db.sh <archivo>` | Restaura un respaldo `.sql` o `.sql.gz` con confirmación previa. |
| `database/scripts/setup-replication.sh` | Configura `wal_level = replica`, rol `replicator` y permite clonar una réplica de solo lectura (`--init-replica`). |
| `control.sh` / `control.ps1` | Panel interactivo unificado para iniciar, detener, revisar estatus, recrear servicios y recrear la BD (con o sin conservación de datos). |
