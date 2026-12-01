# Identidad de aplicación en la auditoría

## Estado

La función `fn_audit_trigger()` registra en `audit_logs.app_user_id` el valor de `app.current_user_id`, o `NULL` cuando no se ha definido. La inspección del backend no encontró ninguna asignación de ese parámetro; por tanto, **todavía no se acredita la identidad del usuario de aplicación en general**. Los eventos existentes pueden tener `NULL`. No se modificaron la base real ni el backend.

`CurrentUserService.UserId` obtiene un identificador numérico de los claims y devuelve 0 cuando no existe. La integración debe definir si ese valor representa al usuario local de Residencias, diferenciándolo del UUID de LoginControl, y registrar ausencia de actor en tareas de arranque o segundo plano. Solo se puede emplear un claim ya autenticado y validado; nunca un valor proporcionado libremente en la solicitud.

## Ensayo en PostgreSQL aislado

```bash
python3 scripts/test-audit-transaction-scope.py
```

Se ejecutó en PostgreSQL 18.7 en una sola sesión monousuario con un clúster temporal. El ensayo crea el trigger de la migración 06, asigna actores con `set_config('app.current_user_id', actor, true)` en la misma transacción que las escrituras y verifica commits, rollback, rollback a savepoint y transacciones posteriores sin actor. También demuestra que asignar el actor en una transacción y escribir en otra no atribuye el evento. No abre conexiones al servicio configurado ni modifica datos reales.

La opción `true` limita el ajuste a la transacción; una implementación debe asignarlo **dentro de cada transacción de escritura y en la misma conexión física**. No basta configurarlo una vez al abrir una conexión ni ejecutar `set_config` como comando independiente en autocommit. No usar un ajuste de sesión permanente: podría atribuir el siguiente trabajo a la persona anterior si la conexión se reutiliza o su limpieza falla. La prueba anterior reutiliza una sesión del servidor, pero **no prueba Npgsql ni su pool de conexiones**.

## Cobertura y precauciones para una implementación

- La mayoría de repositorios escriben mediante `SaveChangesAsync`, pero `SystemSettingService` también actualiza `students` mediante `ExecuteSqlRawAsync`, lo que dispara auditoría; envolver únicamente `SaveChanges` dejaría esas escrituras sin actor.
- `ProjectRepository.UpdateWithObjectivesAsync` abre una transacción explícita, usa varios `SaveChangesAsync`, aplica la estrategia de reintentos y hace rollback ante fallos. Una solución no debe introducir una transacción anidada incompatible, confirmar antes de tiempo ni cambiar su atomicidad o reintentos. El actor debe establecerse también en transacciones ya existentes y restaurarse correctamente ante savepoints.
- `DbSeeder` y otras tareas no tienen necesariamente contexto HTTP. `SearchService` crea comandos directamente desde `GetDbConnection`; aunque los comandos observados son lecturas, se requiere inventariar todos los accesos presentes y futuros antes de afirmar cobertura completa.
- La identidad debe establecerse con parámetros SQL, sin interpolación. `app.current_user_id` es un parámetro personalizado que un cliente con acceso SQL puede cambiar: es atribución declarada por el backend, no una prueba criptográfica frente a una credencial de base comprometida. Los permisos de conexión y el acceso a auditoría siguen siendo necesarios.
- Una solución viable debe documentar propiedad y ciclo de vida de transacciones, comportamiento sin HTTP, cancelaciones y excepciones, conexión y estado tras reintentos y savepoints, y cobertura tanto de EF como del SQL directo. Debe ensayarse con Npgsql y pool real de tamaño 1: alternar usuarios y procesos sin actor en la misma conexión física, incluyendo commit, rollback, errores, cancelación, reintento y transacción ya existente. Probar adicionalmente comandos directos, concurrencia y aislamiento entre solicitudes.

Hasta contar con esas pruebas no se ha incorporado un interceptor ni un ajuste de sesión global, porque podrían introducir atribuciones incorrectas o cambiar el comportamiento transaccional. La prueba monousuario demuestra el alcance de PostgreSQL, no garantiza por sí sola seguridad del pooling ni cobertura de todas las rutas.
