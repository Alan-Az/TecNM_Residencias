# Respaldos y Auditoría (Backups) — Backend

## Alcance

Módulo administrativo para la generación, sincronización en disco, verificación de integridad (SHA-256 y validez de archivo comprimido), descarga segura, cálculo de métricas RPO/RTO y baja lógica de respaldos de base de datos PostgreSQL y adjuntos (`/app/uploads`).

## Especificación de referencia

- Estándares generales: [00-architecture-and-standards.md](../../../../docs/specs/00-architecture-and-standards.md)
- Reglas backend: [AGENTS.md](../../AGENTS.md)

## Seguridad y autorización

- Acceso exclusivo para rol `admin` (`[Authorize(Roles = "admin")]` a nivel de `BackupsController`).
- Sin SQL crudo (`FromSqlRaw` / `ExecuteSqlRaw`): todas las consultas usan EF Core LINQ asíncrono (`AppDbContext` / `AppReadDbContext`).
- Ejecución de `pg_dump` mediante `ProcessStartInfo` con `UseShellExecute = false`, argumentos en `ArgumentList` (sin concatenación de shell) y `PGPASSWORD` inyectado únicamente en `ProcessStartInfo.Environment` del proceso hijo.
- Prevención de Path Traversal en descarga, creación y sincronización mediante `Path.GetFullPath` validado estrictamente dentro del directorio raíz configurado (`Backups:Directory`, por defecto `/app/backups`).
- Rechazo de enlaces simbólicos (symlinks) y entradas con traversal (`..`) al empaquetar adjuntos de `Uploads`.
- Escritura atómica en disco: archivo temporal `.tmp` validado (gzip / tar.gz / zip) antes de renombrar al destino final.
- Guardia de concurrencia: solo un respaldo con `status = 'running'` e `is_active = true` a la vez; solicitudes concurrentes retornan `409 Conflict`.

## Endpoints (`/api/v1/admin/backups`)

1. `GET /api/v1/admin/backups` — Lista paginada (`PaginatedResult<BackupSnapshotDto>`) con búsqueda y ordenamiento, usando `AppReadDbContext` y `ToPaginatedAsync`. Parámetros opcionales: `pageNumber`, `pageSize`, `search`, `sortBy`, `sortDir`, `includeInactive` (bool).
2. `GET /api/v1/admin/backups/summary` — Resumen de RPO/RTO y uso de disco (`BackupSummaryDto`).
3. `POST /api/v1/admin/backups` — Inicia y ejecuta respaldo manual (`CreateBackupRequestDto`: `snapshotType` en `full_db | attachments | full_snapshot`, `notes` opcional). Retorna `200 OK` con `BackupSnapshotDto` o `409 Conflict` si hay uno en ejecución.
4. `POST /api/v1/admin/backups/sync` — Escanea el directorio de respaldos en disco (`.sql.gz`, `.tar.gz`, `.zip`) y registra archivos existentes no indexados aún en `backup_snapshots`.
5. `POST /api/v1/admin/backups/{id}/verify` — Verifica existencia en disco, validez del archivo comprimido y coincidencia de checksum SHA-256 (`BackupVerificationDto`).
6. `GET /api/v1/admin/backups/{id}/download` — Descarga el archivo del respaldo validando estrictamente la ruta dentro del directorio de respaldos.
7. `DELETE /api/v1/admin/backups/{id}` — Baja lógica (`IsActive = false`) del registro de auditoría en `backup_snapshots` (no elimina archivos físicos si están protegidos o registra auditoría estándar `BaseEntity`).

## Criterios de aceptación

- Solo usuarios con rol `admin` pueden acceder a cualquier endpoint del módulo.
- Dos respaldos manuales simultáneos no pueden ejecutarse al mismo tiempo (el segundo recibe `409 Conflict`).
- Todo respaldo completado registra `sha256_checksum`, `size_bytes`, `duration_ms`, `started_at`, `completed_at` y `verification_status`.
- La verificación detecta archivos faltantes, corruptos o con checksum alterado.
- Cualquier intento de Path Traversal en rutas de archivo es rechazado.
- Compilación limpia (`dotnet build src/backend/TecNM.Residency.csproj`) y pruebas unitarias pasando (`dotnet test tests/backend/RTecNM_V2_Backend.Tests.csproj`).
