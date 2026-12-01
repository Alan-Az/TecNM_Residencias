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
- La migración `20261202_redact_audit_secrets.sql` redacta valores de columnas de primer nivel cuyo nombre contenga `password`, `passwd`, `secret`, `token`, `credential` o `api_key`. Conserva los nombres de campos modificados. No limpia eventos anteriores ni detecta datos sensibles bajo otros nombres o dentro de valores JSON; se requiere una revisión adicional del historial y del esquema. La identidad de aplicación todavía no se establece en las transacciones.
- Ensayo aislado: `python3 scripts/test-audit-redaction.py` crea un clúster temporal PostgreSQL en modo monousuario; no se conecta a las bases instaladas. La migración preparada aún debe aplicarse a la instalación real después de respaldar y validar.

---

## 3. Operación Nativa, Respaldos y Recuperación ante Desastres

| Script | Propósito |
| --- | --- |
| `database/scripts/setup-local-postgres.sh` | Instala/verifica dependencias, usa el puerto configurado de PostgreSQL nativo, crea rol/BD e inicializa esquema sin sobrescribir datos existentes. No cambia el puerto de una instancia existente. |
| `database/scripts/backup-db.sh` | Genera respaldo comprimido `.sql.gz` en `backups/` (modo `--local` o `--docker`) con retención de 14 días. |
| `database/scripts/restore-db.sh <archivo>` | Comprueba y restaura SQL `.sql` o `.sql.gz`, o un archivo personalizado de `pg_dump -Fc`, usando `pg_restore` para este último. Requiere confirmación interactiva o `-y`; nunca usarlo para pruebas sobre bases reales. |
| `database/scripts/setup-replication.sh` | Configura `wal_level = replica`, rol `replicator` y permite clonar una réplica de solo lectura (`--init-replica`). |
| `control.sh` / `control.ps1` | Panel interactivo unificado para iniciar, detener, revisar estatus, recrear servicios y recrear la BD (con o sin conservación de datos). |

Para ejecutar los scripts directamente, proporciona `DB_PASSWORD` para preparar PostgreSQL y `REPL_PASSWORD` para configurar la replicación. Los respaldos y restauraciones locales usan `DB_PASSWORD` o `PGPASSWORD` si están definidas; en caso contrario PostgreSQL utiliza su mecanismo habitual de autenticación, incluido `.pgpass` o la solicitud interactiva. El panel Linux carga `DB_PASSWORD` desde `.env`.

Al preparar PostgreSQL, `setup-local-postgres.sh` conserva la contraseña de un rol existente. `DB_PASSWORD` debe coincidir con su contraseña vigente; una rotación requiere coordinarse explícitamente con todos los servicios que utilicen ese rol.

Los respaldos personalizados se reconocen por su cabecera, no por su extensión. Antes de modificar la base se valida su índice con `pg_restore --list`; para SQL comprimido se comprueba la integridad gzip. La restauración puede reemplazar datos: ensayar primero en una base aislada. El respaldo de la base no incluye los archivos adjuntos de `RTecNM_V2_Backend/uploads`, que deben copiarse por separado.

Para copiar los adjuntos y ensayar su recuperación, desde la raíz de Residencias:

```bash
python3 database/scripts/attachments-backup.py crear RTecNM_V2_Backend/uploads backups/adjuntos_20261201.tar.gz
python3 database/scripts/attachments-backup.py restaurar backups/adjuntos_20261201.tar.gz /tmp/adjuntos-recuperados
```

Cambia el nombre de archivo para cada respaldo y usa un destino de restauración que todavía no exista; no se sobrescriben archivos. El archivo resultante es privado y se verifica antes de publicarlo. La restauración rechaza rutas ascendentes, enlaces y tipos especiales. La copia no sigue enlaces simbólicos. Los nombres de las rutas de origen/destino deben apuntar al volumen efectivo de la instalación; el ejemplo corresponde al Compose actual. Para que la base y los adjuntos correspondan al mismo momento, detén las escrituras durante ambos respaldos y verifica la restauración de ambos en un entorno aislado. No hay instantánea atómica entre la base y los archivos, retención automática ni programación de esta copia. Los archivos pueden contener información sensible; protege el directorio y la copia externa. Comprueba espacio libre antes de restaurar. Prueba aislada: `python3 scripts/test-attachments-backup.py`.

El respaldo automatizado escribe primero en un archivo temporal privado, comprueba la integridad gzip y que el contenido no esté vacío, y solo entonces lo publica; un fallo de `pg_dump` no deja un archivo aparentemente válido. No sobrescribe otro respaldo creado en el mismo segundo. Estas comprobaciones no sustituyen una restauración de prueba: no garantizan por sí solas que el volcado sea semánticamente válido o que incluya los archivos adjuntos. `python3 scripts/test-backup.py` comprueba estos casos con comandos simulados, sin conectarse a PostgreSQL. Los respaldos incrementales físicos y su restauración siguen pendientes; el volcado SQL comprimido es completo, no incremental.

El [procedimiento de laboratorio para incrementales físicos](backup-incremental-postgresql18.md) describe las condiciones y verificaciones necesarias; todavía no se ha ejecutado ni constituye una implementación automatizada.

Los paneles y scripts detienen la aplicación de migraciones cuando PostgreSQL informa un error y muestran el archivo fallido. Una migración fallida puede haber aplicado instrucciones anteriores: revisar el estado y el respaldo antes de reintentar. El registro persistente de versiones de migración aún está pendiente.
