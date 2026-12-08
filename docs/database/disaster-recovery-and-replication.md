# Arquitectura de Datos, Auditoría, Respaldos y Replicación (IFF-1026 / IFH-1002)

## 1. Desacoplamiento y Llaves Foráneas Lógicas
- La base de datos `postgre_recidencias` opera desacoplada de la base de datos central de `TecNM_LoginControl`.
- El esquema vigente no mantiene cuentas ni contraseñas locales en `users`. Residencias enlaza estudiantes y personal con `login_control_user_id`; es una referencia federada entre bases, no una FK física.

---

## 2. Bitácora Activa de Auditoría
- Tabla `audit_logs` + función trigger `fn_audit_trigger()` aplicada sobre entidades críticas (`users`, `students`, `projects`, `documents`, `evaluations`, `companies`, `company_agreements`, `advisory_sessions`, `notifications`, `official_templates`).
- Registra automáticamente `table_name`, `operation` (`INSERT`/`UPDATE`/`DELETE`), `record_id`, `db_user`, `app_user_id`, `old_data`, `new_data`, `changed_fields` y `executed_at`.
- La migración `20261202_redact_audit_secrets.sql` redacta valores de columnas de primer nivel con nombres sensibles. No limpia eventos anteriores ni detecta datos bajo otros nombres o dentro de JSON.
- `AuditSessionInterceptor` asigna el actor federado en transacciones EF Core. `python3 scripts/test-audit-npgsql-pool.py` lo ensaya con Npgsql pool 1 contra PostgreSQL aislado.
- `20261212_01_audit_partitioning.sql` configura particiones mensuales UTC y mantenimiento anticipado. `python3 scripts/test-audit-partitioning.py` prueba su ejecución aislada, sin acceder a bases instaladas.

---

## 3. Operación Nativa, Respaldos y Recuperación ante Desastres

| Script | Propósito |
| --- | --- |
| `database/scripts/setup-local-postgres.sh` | Instala/verifica dependencias, usa el puerto configurado de PostgreSQL nativo, crea rol/BD e inicializa esquema sin sobrescribir datos existentes. No cambia el puerto de una instancia existente. |
| `database/scripts/backup-db.sh` | Genera respaldo comprimido `.sql.gz` en `backups/` (modo `--local` o `--docker`) con retención de 14 días. |
| `database/scripts/backup-incremental.sh` | Genera un respaldo físico completo con WAL incluido; hoy no crea una cadena diferencial incremental. |
| `database/scripts/ensure-audit-partitions.sh` | Crea particiones mensuales futuras y mueve filas de reserva a sus meses. |
| `database/scripts/restore-db.sh <archivo>` | Comprueba y restaura SQL `.sql` o `.sql.gz`, o un archivo personalizado de `pg_dump -Fc`, usando `pg_restore` para este último. Requiere confirmación interactiva o `-y`; nunca usarlo para pruebas sobre bases reales. |
| `database/scripts/setup-replication.sh` | Configura `wal_level = replica`, rol `replicator` y permite clonar una réplica de solo lectura (`--init-replica`). |
| `control.sh` / `control.ps1` | Panel interactivo unificado para iniciar, detener, revisar estatus, recrear servicios y recrear la BD (con o sin conservación de datos). |

Para ejecutar los scripts directamente, proporciona `DB_PASSWORD` para preparar PostgreSQL y `REPL_PASSWORD` para configurar la replicación. Los respaldos y restauraciones locales usan `DB_PASSWORD` o `PGPASSWORD` si están definidas; en caso contrario PostgreSQL utiliza su mecanismo habitual de autenticación, incluido `.pgpass` o la solicitud interactiva. El panel Linux carga `DB_PASSWORD` desde `.env`.

Al preparar PostgreSQL, `setup-local-postgres.sh` conserva la contraseña de un rol existente. `DB_PASSWORD` debe coincidir con su contraseña vigente; una rotación requiere coordinarse explícitamente con todos los servicios que utilicen ese rol.

Los respaldos personalizados se reconocen por su cabecera, no por su extensión. Antes de modificar la base se valida su índice con `pg_restore --list`; para SQL comprimido se comprueba la integridad gzip. La restauración puede reemplazar datos: ensayar primero en una base aislada. El respaldo de la base no incluye los archivos adjuntos de `src/backend/uploads`, que deben copiarse por separado.

Para copiar los adjuntos y ensayar su recuperación, desde la raíz de Residencias:

```bash
python3 database/scripts/attachments-backup.py crear src/backend/uploads backups/adjuntos_20261201.tar.gz
python3 database/scripts/attachments-backup.py restaurar backups/adjuntos_20261201.tar.gz /tmp/adjuntos-recuperados
```

Cambia el nombre de archivo para cada respaldo y usa un destino de restauración que todavía no exista; no se sobrescriben archivos. El archivo resultante es privado y se verifica antes de publicarlo. La restauración rechaza rutas ascendentes, enlaces y tipos especiales. La copia no sigue enlaces simbólicos. Los nombres de las rutas de origen/destino deben apuntar al volumen efectivo de la instalación; el ejemplo corresponde al Compose actual. Para que la base y los adjuntos correspondan al mismo momento, detén las escrituras durante ambos respaldos y verifica la restauración de ambos en un entorno aislado. No hay instantánea atómica entre la base y los archivos, retención automática ni programación de esta copia. Los archivos pueden contener información sensible; protege el directorio y la copia externa. Comprueba espacio libre antes de restaurar. Prueba aislada: `python3 scripts/test-attachments-backup.py`.

El respaldo SQL semanal y el respaldo físico diario se prueban por separado. `backup-incremental.sh` usa actualmente `pg_basebackup` sin `--incremental`, por lo que produce una copia física completa con WAL, no una incremental diferencial. El ensayo `scripts/test-pg18-backup-and-replica.py` verifica el flujo de PostgreSQL 18 con `--incremental`, `pg_combinebackup` y réplica, pero el cron no lo usa. La restauración física automatizada y una cadena incremental operativa siguen pendientes; no declarar RPO de producción con base en el ensayo.

El [procedimiento de laboratorio para incrementales físicos](backup-incremental-postgresql18.md) describe las condiciones y verificaciones. Requiere validar herramientas compatibles, la cadena completa y la restauración en un host aislado antes de programarlo.

Los paneles y scripts detienen la aplicación de migraciones cuando PostgreSQL informa un error y muestran el archivo fallido. Una migración fallida puede haber aplicado instrucciones anteriores: revisar el estado y el respaldo antes de reintentar. El registro persistente de versiones de migración aún está pendiente.
