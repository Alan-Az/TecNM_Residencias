# Cumplimiento Técnico del Proyecto Integrador VII — `TecNM_Residencias`

**Proyecto:** `TecNM_Residencias` (TecNM Campus Monclova)  
**Fecha de consolidación:** 2026-12-02  
**Materias integradas:** `IFE-1014`, `IFF-1026`, `IFF-1019`, `IFH-1002`  
**Documentos base:** [integrator-remediation.md](integrator-remediation.md), [service-catalog-sla-bpmn.md](service-catalog-sla-bpmn.md), [sla-dr-evidence.md](sla-dr-evidence.md), [disaster-recovery-and-replication.md](../database/disaster-recovery-and-replication.md)

---

## Resumen Ejecutivo por Materia

| Materia | Qué solicita | Aplicación verificada en el proyecto | Evidencia principal | Estado / Pendiente real en producción |
| --- | --- | --- | --- | --- |
| **IFE-1014** | Catálogo de servicio, SLA medibles, proceso BPMN 2.0, gestión de incidentes/cambios y evidencia de continuidad/DR. | Catálogo, SLA y procedimientos documentados; BPMN 2.0 XML; carga concurrente HTTPS (`100/100`, `max=0.094 s`), *rolling update* (`75/75 HTTP 200`) y simulacro DR aislado (`RTO=5.30 s`). | [service-catalog-sla-bpmn.md](service-catalog-sla-bpmn.md), [residencias-proceso.bpmn](residencias-proceso.bpmn), [sla-dr-evidence.md](sla-dr-evidence.md) | Aprobar institucionalmente responsables, horarios, RTO/RPO y BPMN con áreas académicas; medir disponibilidad mensual continua (`≥ 99 %` en `220 h/mes`). |
| **IFF-1026** | Normalización 3FN, identidad federada sin `users`, auditoría segura, replicación de lectura, respaldos completos/incrementales/adjuntos y DR. | Esquema federado; interceptor + redacción; auditoría mensual particionada con ensayo aislado; réplica streaming; módulo web con cadenas incrementales físicas y deltas de adjuntos. La cadena y restauración PostgreSQL 19 aún requieren ensayo aislado. | [Módulo de respaldos](../../src/backend/Modules/Backups/), [migración incremental](../database/migrations/20261213_01_backup_incremental.sql), [guía de recuperación](../database/backup-incremental-postgresql19.md) | Aplicar la migración y configuración WAL en instalaciones existentes; ensayar restauración y adjuntos en PostgreSQL 19 aislado; cron CLI todavía produce copias físicas completas; medir retención, RTO y RPO. |
| **IFF-1019** | Arquitectura modular en plantilla institucional, API REST con OpenAPI 3.0, integración B2B, tiempo real y pruebas. | Estructura alineada a `TecNM_Project_Template`; OpenAPI 3.0.3 (`129` rutas) + UI offline `/api/docs`; cliente B2B `ExternalRequirementsService`; SignalR `/hubs/notifications`; búsqueda global sobre `10` vistas `vw_search_*`; `66/66` tests backend y `47/47` frontend. | [Program.cs](../../src/backend/Program.cs), [ExternalRequirementsService.cs](../../src/backend/Modules/Students/ExternalRequirementsService.cs), [StudentsController.cs](../../src/backend/Modules/Students/StudentsController.cs), [globalSearch.js](../../src/frontend/src/shared/api/globalSearch.ts) | Conectar URLs y API keys reales de Servicio Social, Complementarias y Control Escolar (`ExternalModules:*`); validar E2E en navegador con OAuth real de `LoginControl` y SignalR. |
| **IFH-1002** | Aislamiento de red, HTTPS/TLS, protección de secretos, balanceo HA, continuidad operativa y monitoreo. | Redes `tecnm_internal` (`internal: true`) y `tecnm_public`; puertos atados a `127.0.0.1`; Nginx TLSv1.2/TLSv1.3 (`:8443`) + redirección `301` (`:8080`); balanceo `backend`/`backend-2`; `JwtSecretPolicy`; `monitor-resources.py`. | [docker-compose.yml](../../docker-compose.yml), [reverse-proxy.conf](../../docker/nginx/reverse-proxy.conf), [JwtSecretPolicy.cs](../../src/backend/Core/JwtSecretPolicy.cs), [monitor-resources.py](../../scripts/monitor-resources.py) | Sustituir certificados TLS locales por certificados institucionales; configurar `JWT_SECRET` propio (`≥ 32` bytes) y `LOGIN_CONTROL_CERTIFICATE_SHA256` en `.env` productivo. |

---

## 1. IFE-1014 — Gestión de Servicios de TI, SLA, BPMN y Continuidad

### Qué solicita
- Definir el catálogo del servicio (valor, destinatarios, responsables, horario, dependencias, canal de atención y reglas de acceso).
- Establecer objetivos de nivel de servicio (SLA): disponibilidad mensual, tiempo máximo de transacción estándar, `RTO` y `RPO`, con fórmulas y metodología de medición.
- Modelar el flujo del trámite en estándar BPMN 2.0.
- Definir procedimientos de gestión de incidentes, solicitudes, cambios y continuidad operativa sin afirmaciones no verificadas.

### Cómo se aplicó en el proyecto
- **Catálogo y SLA:** En [service-catalog-sla-bpmn.md](service-catalog-sla-bpmn.md) se definió el servicio *Gestión de Residencias Profesionales* para TecNM Campus Monclova, con horario propuesto de lunes a viernes (`08:00–18:00`, hora de Monterrey), disponibilidad objetivo `≥ 99 %` mensual (`220 h/mes`, máximo `2 h 12 min` de indisponibilidad), tiempo máximo por transacción estándar `≤ 2 s`, `RTO ≤ 15 min` y `RPO ≤ 24 h`.
- **Modelado BPMN 2.0:** En [residencias-proceso.bpmn](residencias-proceso.bpmn) se modeló el proceso en BPMN 2.0 XML con carriles para estudiante, sistemas de identidad/Residencias y jefatura/asesoría, contemplando validación de requisitos, revisión con correcciones, asignación de asesor, seguimiento y dictamen final.
- **Medición de desempeño y simulacro DR:** En [sla-dr-evidence.md](sla-dr-evidence.md) se registraron las fórmulas aplicadas y mediciones en laboratorio:
  - Carga concurrente HTTPS (`100` solicitudes en `10` hilos): SPA `/` obtuvo `100/100` (`p50=0.007 s`, `p95=0.091 s`, `max=0.092 s`) y `/api/v1/openapi.json` obtuvo `100/100` (`p50=0.017 s`, `p95=0.090 s`, `max=0.094 s`), todos `≤ 2.000 s`.
  - Continuidad y *rolling update*: recreación secuencial de `backend` y `backend-2` con `nginx -s reload` bajo tráfico HTTPS continuo a `/api/v1/health` logró **75/75 HTTP 200 (0 fallos)** en `13.32 s` (`max=1.051 s`).
  - Simulacro DR aislado sobre `dr_drill_tmp`: respaldo (`0.21 s`, `12,822` bytes) + restauración y verificación (`roles=8`, `eligibility_requirements=4`) en `4.87 s`, alcanzando **RTO total de `5.30 s`** (`≤ 15 min`).
- **Herramienta de verificación puntual:** `scripts/measure-http.py` (probado sin red con `scripts/test-measure-http.py`) permite medir respuestas HTTP `2xx` y `p95` de cabeceras de forma reproducible.

### Porqué técnico de cada decisión
- **Criterio de máximo (`≤ 2.000 s`) además de percentiles:** El SLA exige que ninguna transacción estándar supere `2 s`; reportar `p50/p95/p99` junto con `max` evita ocultar colas largas tras un promedio favorable.
- **Separación explícita entre metas propuestas y evidencia puntual:** Las pruebas cortas en laboratorio validan latencia, failover y tiempo de restauración de BD, pero no equivalen a disponibilidad mensual continua ni a una prueba integral de trámite completo con dependencias externas.
- **Enrutamiento analítico a réplica (`AppReadDbContext`):** Descargar consultas pesadas de reportes y métricas hacia la réplica protege el tiempo de respuesta transaccional del nodo maestro.

### Archivos más relevantes
- `docs/operations/service-catalog-sla-bpmn.md`
- `docs/operations/residencias-proceso.bpmn`
- `docs/operations/sla-dr-evidence.md`
- `docs/operations/integrator-remediation.md`
- `scripts/measure-http.py`
- `scripts/test-measure-http.py`

### Pendientes reales en producción
1. Obtener validación formal de las áreas académicas sobre nombres, carriles y decisiones del diagrama BPMN, así como la designación oficial de responsables y horarios de servicio.
2. Configurar sonda externa continua desde la red de usuarios para medir disponibilidad mensual real (`≥ 99 %` sobre `220 h/mes`).
3. Aprobar institucionalmente los valores `RTO ≤ 15 min` y `RPO ≤ 24 h` mediante simulacro completo que incluya aplicación, base de datos y adjuntos.

---

## 2. IFF-1026 — Bases de Datos: Identidad Federada, 3FN, Auditoría, Replicación y DR

### Qué solicita
- Desacoplar la base de datos de `TecNM_Residencias` de `TecNM_LoginControl` eliminando credenciales locales redundantes (`users`).
- Mantener el esquema en Tercera Forma Normal (3FN).
- Garantizar trazabilidad de cambios con bitácora de auditoría segura y atribución de actor por transacción.
- Implementar replicación streaming de solo lectura, respaldos completos e incrementales WAL, respaldo de adjuntos y procedimiento de restauración probado.

### Cómo se aplicó en el proyecto
- **Identidad federada sin `users` y 3FN:** Se eliminó la tabla `users`; la vinculación de identidad se realiza por `email` y `login_control_user_id` en [AuthService.cs](../../src/backend/Modules/Auth/AuthService.cs), agregando `employee_code` en `advisors` y `career_heads`. Los requisitos de elegibilidad se normalizaron en 3FN mediante `eligibility_requirements` (4 códigos verificados) y `student_requirement_statuses` (fuentes `manual`, `excel`, `external_api`) en [01_schema_and_essential_seeds.sql](../database/01_schema_and_essential_seeds.sql) y [20261208_federated_identity_3fn_requirements.sql](../database/migrations/20261208_federated_identity_3fn_requirements.sql).
- **Auditoría transaccional y redacción de secretos:** `audit_logs` y `fn_audit_trigger()` registran cambios en entidades críticas; [AuditSessionInterceptor.cs](../../src/backend/Data/AuditSessionInterceptor.cs) inyecta `SELECT set_config('app.current_user_id', @userId, true)` al iniciar/usar transacciones de EF Core. La migración `20261202_redact_audit_secrets.sql` redacta columnas de primer nivel sensibles (`password`, `passwd`, `secret`, `token`, `credential`, `api_key`), validada en clúster temporal con `scripts/test-audit-redaction.py`.
- **Replicación streaming y lectura separada:** En [docker-compose.yml](../../docker-compose.yml), `postgres` (PostgreSQL 19 Alpine) opera con `wal_level=replica`, `max_wal_senders=5`, `max_replication_slots=5`, `wal_keep_size=256MB` y `hot_standby=on`. [init-replication.sh](../../docker/postgres/init-replication.sh) habilita `scram-sha-256` en `pg_hba.conf` para subredes privadas y [replica-entrypoint.sh](../../docker/postgres/replica-entrypoint.sh) clona el maestro con `pg_basebackup -Fp -Xs -P -R` en `postgres_replica` (ensayos previos de laboratorio). En backend, [AppReadDbContext.cs](../../src/backend/Data/AppReadDbContext.cs) (`QueryTrackingBehavior.NoTracking`) enruta consultas de métricas e informes hacia `ReadReplicaConnection`.
- **Particiones de auditoría:** La migración [20261212_01_audit_partitioning.sql](../database/migrations/20261212_01_audit_partitioning.sql) convierte la tabla a rangos mensuales UTC con partición de reserva y mantenimiento anticipado. `python3 scripts/test-audit-partitioning.py` ejecuta la migración en un clúster temporal y verifica preservación de datos, secuencia, trigger, pruning y expansión futura. Esto no equivale a ejecutarla en producción ni mide rendimiento.
- **Vistas de búsqueda:** `10` vistas `vw_search_*` verificadas tanto en maestro como en réplica.
- **Respaldos, adjuntos y automatización:**
  - Completo semanal: `database/scripts/backup-db.sh` (`.sql.gz`, retención `14` días, escritura en temporal privado y validación `gzip`).
  - Incrementales del módulo web: `full_system` crea el respaldo base físico y `incremental` agrega deltas PostgreSQL y de adjuntos; cada snapshot persiste su padre. [backup-incremental-postgresql19.md](../database/backup-incremental-postgresql19.md) documenta descarga/restauración de cadena. Pendiente ensayo real sobre PostgreSQL 19 antes de declarar la recuperación validada.
  - Copia física diaria con WAL del cron: [backup-incremental.sh](../../database/scripts/backup-incremental.sh) ejecuta `pg_basebackup -Ft -z -Xs -P`; pese a su nombre histórico, sigue generando copias completas y no forma una cadena diferencial.
  - Restauración: `database/scripts/restore-db.sh` valida índice (`pg_restore --list`) o integridad `gzip` antes de restaurar.
  - Adjuntos: `database/scripts/attachments-backup.py` empaqueta y restaura `uploads` rechazando rutas ascendentes y enlaces simbólicos.
  - Cron idempotente: [install-backup-cron.sh](../../scripts/install-backup-cron.sh) genera respaldo SQL semanal, copia física diaria y mantenimiento mensual de particiones, verificado con `--dry-run`.
  - Endurecimiento de scripts nativos: `database/scripts/setup-local-postgres.sh` y `database/scripts/setup-replication.sh` usan variables `psql -v` y `env ... su -m postgres` para soportar contraseñas con caracteres especiales sin rotar roles existentes.

### Porqué técnico de cada decisión
- **Eliminar `users`:** Evita mantener dos fuentes de verdad de contraseñas y perfiles cuando `LoginControl` centraliza la autenticación institucional.
- **`set_config(..., true)` en `AuditSessionInterceptor`:** Limitar el parámetro `app.current_user_id` al ámbito local de la transacción (`is_local = true`) impide que la identidad de un usuario se filtre a otro request que reutilice la conexión del pool de Npgsql.
- **`AppReadDbContext` con `NoTracking`:** Las métricas y reportes no modifican entidades; desactivar el *ChangeTracker* reduce memoria y CPU en el backend mientras aísla la carga analítica en `postgres_replica`.
- **Escritura en archivo temporal + `pg_switch_wal()`:** Garantiza que un fallo de `pg_dump` o `pg_basebackup` no publique una copia truncada como válida y fuerza el cierre del segmento WAL antes de la copia física completa.

### Archivos más relevantes
- `src/backend/Data/AppDbContext.cs`
- `src/backend/Data/AppReadDbContext.cs`
- `src/backend/Data/AuditSessionInterceptor.cs`
- `src/backend/Modules/Auth/AuthService.cs`
- `src/backend/Modules/Admin/DashboardMetricsService.cs`
- `src/backend/Modules/Admin/ReportGeneratorService.cs`
- `docker/postgres/init-replication.sh`
- `docker/postgres/replica-entrypoint.sh`
- `database/scripts/backup-db.sh`
- `database/scripts/backup-incremental.sh`
- `database/scripts/restore-db.sh`
- `database/scripts/attachments-backup.py`
- `database/scripts/setup-local-postgres.sh`
- `database/scripts/setup-replication.sh`
- `scripts/install-backup-cron.sh`
- `docs/database/01_schema_and_essential_seeds.sql`
- `docs/database/migrations/20261208_federated_identity_3fn_requirements.sql`
- `docs/database/disaster-recovery-and-replication.md`

### Pendientes reales en producción
1. Ejecutar `bash scripts/install-backup-cron.sh` (sin `--dry-run`) en el servidor Debian destino para activar el cron semanal e incremental.
2. Aplicar `20261202_redact_audit_secrets.sql` en la base de datos instalada real únicamente después de tomar y validar un respaldo completo.
3. Implementar registro persistente de versiones de migración ejecutadas y coordinar ventana/instantánea conjunta entre BD y `src/backend/uploads` (actualmente no existe instantánea atómica ni cron automático para adjuntos).
4. En despliegue nativo Debian 13 / PostgreSQL 19, considerar que una segunda instancia local de réplica no sustituye alta disponibilidad física entre servidores distintos.

---

## 3. IFF-1019 — Arquitectura de Servicios, OpenAPI 3.0, Integración B2B y Tiempo Real

### Qué solicita
- Alinear la estructura del proyecto a la plantilla institucional (`TecNM_Project_Template`).
- Exponer contratos REST documentados bajo OpenAPI 3.0 con esquema de seguridad `Bearer` JWT.
- Integrar servicios web B2B externos para validar requisitos académicos con tolerancia a fallos.
- Proveer notificaciones en tiempo real seguras, búsqueda global eficiente y pruebas unitarias en backend y frontend.

### Cómo se aplicó en el proyecto
- **Alineación a plantilla institucional:** Separación en `src/backend/`, `src/frontend/`, `tests/backend/`, `tests/frontend/`, reutilización de componentes `Ui*`, `MainLayout`, `UiSidebar` y tokens institucionales Light/Dark.
- **OpenAPI 3.0.3 y UI offline:** En [Program.cs](../../src/backend/Program.cs), `GET /api/v1/openapi.json` inspecciona `IApiDescriptionGroupCollectionProvider` para generar dinámicamente la especificación OpenAPI 3.0.3 (`129` rutas, parámetros `path`/`query`, `requestBody` y `securitySchemes.Bearer`); `GET /api/docs` sirve una interfaz HTML/JS autocontenida sin CDN externos (ambos verificados con HTTP `200`).
- **Integración B2B de requisitos:** [ExternalRequirementsService.cs](../../src/backend/Modules/Students/ExternalRequirementsService.cs) y el endpoint `POST /api/v1/students/{id}/sync-requirements` consultan Servicio Social, Actividades Complementarias y Control Escolar mediante `HttpClient("ExternalModules")` (timeout `5 s`). `.env.example` ya expone las variables de cada URL y llave para Compose; si faltan, la sincronización conserva el respaldo local. Las pruebas usan handlers simulados, sin endpoints institucionales.
- **Tiempo real con SignalR:** `/hubs/notifications` (`NotificationHub`) en [Program.cs](../../src/backend/Program.cs) usa `CloseOnAuthenticationExpiration = true`, extrae `access_token` de query string para `/hubs` y valida la vigencia de la sesión central en `JwtBearerEvents.OnTokenValidated` mediante [CentralSessionValidator.cs](../../src/backend/Modules/Auth/CentralSessionValidator.cs) (`/hubs/notifications/negotiate` devuelve `401` sin JWT).
- **Búsqueda global:** Las 13 vistas de tabla del frontend consumen `POST /api/v1/searches/filter-paged` vía [globalSearch.js](../../src/frontend/src/shared/api/globalSearch.ts), respaldado por `10` vistas `vw_search_*` y definición de `official_templates` en el esquema SQL.
- **Calidad y pruebas verificadas:** build backend sin errores (se reportaron advertencias de paquetes vulnerables); suite frontend actual `67/67` y build Vite de `341` módulos. En este entorno el runner backend no pudo abrir su socket de comunicación y la suite quedó sin ejecutar.

### Porqué técnico de cada decisión
- **OpenAPI dinámico sin paquetes externos:** Evita dependencias de terceros y garantiza que rutas nuevas como `sync-requirements` aparezcan automáticamente en `/api/v1/openapi.json` y `/api/docs` en redes aisladas sin acceso a internet.
- **Timeout de `5 s` + respaldo local en `ExternalRequirementsService`:** Impide que la indisponibilidad o latencia de sistemas externos bloquee la operación de Residencias Profesionales.
- **Validación central de sesión en JWT y SignalR:** Permite revocar acceso REST y cerrar WebSockets activos cuando `LoginControl` invalida o expira la sesión central.

### Archivos más relevantes
- `src/backend/Program.cs`
- `src/backend/Modules/Students/ExternalRequirementsService.cs`
- `src/backend/Modules/Students/StudentsController.cs`
- `src/backend/Modules/Auth/CentralSessionValidator.cs`
- `src/backend/Modules/Notifications/NotificationHub.cs`
- `src/backend/Data/DbSeeder.cs`
- `src/frontend/src/shared/api/globalSearch.ts`
- `tests/backend/RTecNM_V2_Backend.Tests.csproj`
- `tests/frontend/vitest.config.js`

### Pendientes reales en producción
1. Obtener contratos y credenciales autorizados para conectar las URLs reales de Servicio Social, Actividades Complementarias y Control Escolar.
2. Ejecutar prueba E2E autenticada en navegador contra el flujo OAuth real de `LoginControl` para validar el intercambio de callback y la recepción de eventos SignalR en vivo.

---

## 4. IFH-1002 — Redes, Seguridad Perimetral, TLS/HTTPS, Balanceo HA y Monitoreo

### Qué solicita
- Segmentar redes para aislar la base de datos del acceso externo.
- Servir la aplicación únicamente sobre HTTPS/TLS con redirección desde HTTP y cabeceras de seguridad.
- Proteger secretos criptográficos y validar certificados de integración externa.
- Proveer balanceo de carga entre instancias de backend con conmutación por fallo (*failover*) y monitoreo de salud/recursos.

### Cómo se aplicó en el proyecto
- **Segmentación de redes y puertos:** [docker-compose.yml](../../docker-compose.yml) define `tecnm_internal` (`driver: bridge`, `internal: true`) para `postgres` y `postgres_replica`, separada de `tecnm_public` para `backend`, `backend-2`, `frontend` y `proxy`. Todos los puertos publicados en el host están atados a `127.0.0.1`. PostgreSQL se publica únicamente al activar el override de desarrollo, validado con `scripts/test-compose-network.py`.
- **Proxy inverso y TLS/HTTPS:** [reverse-proxy.conf](../../docker/nginx/reverse-proxy.conf) redirige `:80` con `301` hacia `https://$host:8443$request_uri`, termina `TLSv1.2`/`TLSv1.3` en `:443`, añade `Strict-Transport-Security`, `X-Frame-Options`, `X-Content-Type-Options` y `Referrer-Policy`, y desactiva `access_log` en `/hubs/` para no registrar tokens de SignalR en URL. Los certificados locales se generan fuera de Git (`docker/nginx/certs/` en `.gitignore`) mediante `scripts/generate-tls-certs.sh`.
- **Balanceo HA y failover:** `upstream backend_pool` distribuye `/api/` y `/hubs/` entre `backend:5185` y `backend-2:5185` (`max_fails=1 fail_timeout=5s`, `proxy_next_upstream error timeout http_502 http_503 http_504`, `proxy_next_upstream_tries 2`). El healthcheck `GET /api/v1/health` verifica `primaryDb` y `readReplica`. Se verificó failover deteniendo `backend-2` (`20/20 HTTP 200`) y *rolling update* con `nginx -s reload` (`75/75 HTTP 200`, `0` fallos).
- **Guardas de secretos y TLS pinning:** [JwtSecretPolicy.cs](../../src/backend/Core/JwtSecretPolicy.cs) exige un secreto JWT explícito de al menos `32` bytes y rechaza valores de ejemplo conocidos (`scripts/test-secret-guards.py` OK). En [Program.cs](../../src/backend/Program.cs), `HttpClient("LoginControl")` soporta validación por huella SHA-256 (`LoginControl:CertificateSha256`) y vigencia del certificado.
- **Monitoreo de recursos y salud:** [monitor-resources.py](../../scripts/monitor-resources.py) consulta uso de disco, `GET /api/v1/health` sobre HTTPS y estadísticas de contenedores `residencia-v2-*` vía `docker stats --no-stream`.

### Porqué técnico de cada decisión
- **`internal: true` + binding a `127.0.0.1`:** Impide conexiones directas desde la red externa hacia PostgreSQL o hacia puertos internos de aplicación, obligando a que todo el tráfico pase por el proxy institucional.
- **`access_log off` en `/hubs/`:** WebSockets en SignalR transmiten `access_token` en el *query string*; deshabilitar el log de acceso en esa ubicación evita exponer JWTs en archivos de bitácora.
- **Dos instancias `backend` + `backend-2` con `proxy_next_upstream`:** Permite reiniciar o actualizar una instancia sin interrumpir peticiones REST entrantes, siempre que el esquema de base de datos sea compatible entre versiones.
- **Rechazo de secretos JWT de ejemplo al arranque:** Falla rápido en el inicio de la aplicación si `.env` conserva valores por defecto inseguros.

### Archivos más relevantes
- `docker-compose.yml`
- `docker/nginx/reverse-proxy.conf`
- `scripts/generate-tls-certs.sh`
- `scripts/test-compose-network.py`
- `scripts/test-secret-guards.py`
- `scripts/monitor-resources.py`
- `src/backend/Core/JwtSecretPolicy.cs`
- `src/backend/Program.cs`

### Pendientes reales en producción
1. Reemplazar los certificados TLS locales autofirmados (`docker/nginx/certs/`) por certificados emitidos por la autoridad certificadora institucional para `residencias.tecnm-monclova.local`.
2. Generar y configurar un `JWT_SECRET` productivo único (`≥ 32` bytes) y la huella `LOGIN_CONTROL_CERTIFICATE_SHA256` real en `.env` antes de reconstruir contenedores.
3. Probar la autenticación completa con `LoginControl` bajo TLS institucional y mantener recolección periódica de métricas con `scripts/monitor-resources.py` en el servidor Debian destino.
