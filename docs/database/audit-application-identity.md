# Identidad de aplicación en la auditoría

## Estado

`AuditSessionInterceptor` se registra en `AppDbContext` y asigna `app.current_user_id` con `SELECT set_config(..., true)` cuando EF Core inicia o reutiliza una transacción. El actor procede de `ICurrentUserService.UserId` solo cuando la solicitud está autenticada y el identificador es positivo. `fn_audit_trigger()` guarda ese valor en `audit_logs.app_user_id`; tareas sin actor conservan `NULL`.

`CurrentUserService.UserId` obtiene el ID de los claims validados por LoginControl. La atribución refleja el ID numérico de aplicación, no el UUID central. Solo se usa un claim autenticado; nunca un valor proporcionado libremente en la solicitud.

## Ensayo en PostgreSQL aislado

```bash
python3 scripts/test-audit-npgsql-pool.py
```

El ensayo crea PostgreSQL temporal y ejecuta `AuditSessionInterceptorTests` con Npgsql y `Maximum Pool Size=1`. Alterna usuarios y una operación sin actor en la conexión reutilizada y comprueba commits, rollback y ausencia de filtración de identidad. No modifica datos reales.

La opción `true` limita el ajuste a la transacción. El interceptor se ejecuta con la transacción de EF Core en la misma conexión física; no deja un valor de sesión persistente en el pool.

## Cobertura y precauciones para una implementación

- La mayoría de repositorios escriben mediante `SaveChangesAsync`, pero `SystemSettingService` también actualiza `students` mediante `ExecuteSqlRawAsync`, lo que dispara auditoría; envolver únicamente `SaveChanges` dejaría esas escrituras sin actor.
- `ProjectRepository.UpdateWithObjectivesAsync` abre una transacción explícita, usa varios `SaveChangesAsync`, aplica la estrategia de reintentos y hace rollback ante fallos. Una solución no debe introducir una transacción anidada incompatible, confirmar antes de tiempo ni cambiar su atomicidad o reintentos. El actor debe establecerse también en transacciones ya existentes y restaurarse correctamente ante savepoints.
- `DbSeeder` y otras tareas no tienen necesariamente contexto HTTP. `SearchService` crea comandos directamente desde `GetDbConnection`; aunque los comandos observados son lecturas, se requiere inventariar todos los accesos presentes y futuros antes de afirmar cobertura completa.
- La identidad debe establecerse con parámetros SQL, sin interpolación. `app.current_user_id` es un parámetro personalizado que un cliente con acceso SQL puede cambiar: es atribución declarada por el backend, no una prueba criptográfica frente a una credencial de base comprometida. Los permisos de conexión y el acceso a auditoría siguen siendo necesarios.
- Una solución viable debe documentar propiedad y ciclo de vida de transacciones, comportamiento sin HTTP, cancelaciones y excepciones, conexión y estado tras reintentos y savepoints, y cobertura tanto de EF como del SQL directo. Debe ensayarse con Npgsql y pool real de tamaño 1: alternar usuarios y procesos sin actor en la misma conexión física, incluyendo commit, rollback, errores, cancelación, reintento y transacción ya existente. Probar adicionalmente comandos directos, concurrencia y aislamiento entre solicitudes.

La cobertura documentada aplica a transacciones EF Core. Las escrituras fuera de EF, comandos directos, tareas de fondo y accesos añadidos después deben revisarse para no atribuir un actor ausente o incorrecto. La prueba aislada acredita el escenario de pool ensayado, no demuestra por sí sola cobertura exhaustiva de toda ruta operativa.
