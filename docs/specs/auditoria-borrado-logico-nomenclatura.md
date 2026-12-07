# Especificación: Auditoría Integral, Eliminación Lógica Obligatoria y Nomenclatura de Columnas

**Estado:** En implementación  
**Proyecto:** `TecNM_Residencias` (`postgre_recidencias`)

---

## 1. Estándar de columnas de auditoría y borrado lógico (30/30 tablas)

Todas las tablas de la base de datos deben incluir las siguientes 7 columnas:

| Columna | Tipo PostgreSQL | Regla |
| --- | --- | --- |
| `is_active` | `BOOLEAN NOT NULL DEFAULT TRUE` | Indica si el registro está activo (`true`) o eliminado lógicamente (`false`). |
| `created_at` | `TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP` | Fecha y hora UTC de creación. |
| `created_by` | `VARCHAR(150) NULL` | Correo del actor que creó el registro (o `'system'` / `'b2b_sync'`). |
| `updated_at` | `TIMESTAMPTZ NULL` | Fecha y hora UTC de la última modificación. |
| `updated_by` | `VARCHAR(150) NULL` | Correo del actor que actualizó el registro. |
| `deleted_at` | `TIMESTAMPTZ NULL` | Fecha y hora UTC de la baja lógica (`NULL` si está activo). |
| `deleted_by` | `VARCHAR(150) NULL` | Correo del actor que realizó la baja lógica. |

## 2. Eliminación lógica obligatoria (cero `DELETE` físicos)

- Ninguna operación de negocio ni repositorio ejecutará `DELETE` físico en PostgreSQL.
- `AppDbContext.SaveChanges` / `SaveChangesAsync` interceptará `EntityState.Added`, `EntityState.Modified` y `EntityState.Deleted`:
  - `Added`: asigna `CreatedAt` y `CreatedBy` (desde el correo del usuario autenticado o `'system'`).
  - `Modified`: asigna `UpdatedAt` y `UpdatedBy`.
  - `Deleted`: convierte el estado a `EntityState.Modified`, asigna `IsActive = false`, `DeletedAt = DateTime.UtcNow`, `DeletedBy = actorEmail`, `UpdatedAt = DateTime.UtcNow`, `UpdatedBy = actorEmail`.
- Los repositorios y consultas deben filtrar registros activos (`is_active = TRUE AND deleted_at IS NULL`) salvo consultas explícitas de papelera/auditoría.

## 3. Nomenclatura de columnas sin prefijos redundantes

Las columnas propias de una tabla no repiten el nombre de la tabla; únicamente las llaves foráneas conservan el prefijo de la tabla referenciada:

| Tabla | Columna anterior | Columna estandarizada |
| --- | --- | --- |
| `advisors` | `advisor_type` | `type` |
| `projects` | `project_type` | `type` |
| `documents` | `document_type` | `type` |
| `evaluations` | `evaluation_period` | `period` |
| `official_template_versions` | `version_number` | `version` |
| `company_agreements` | `agreement_scope` | `scope` |
| `project_objectives` | `objective_number` | `number` |
| `weekly_activities` | `activity_number` | `number` |
| `weekly_progress` | `week_number` | `week` |
| `user_notification_reads` | `user_email` | `email` |
