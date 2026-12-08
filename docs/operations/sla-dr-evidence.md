# Registro de Pruebas, Resultados, Acciones y Fórmulas Aplicadas

**Proyecto:** `TecNM_Residencias` (TecNM Campus Monclova)  
**Fecha de registro:** 2026-12-02  
**Referencia normativa:** `Proyecto_Integrador_VII.md` (IFE-1014, IFF-1026, IFF-1019, IFH-1002)

---

## 1. Fórmulas Aplicadas

1. **Disponibilidad de servicio (IFE-1014):**
   $$\text{Disponibilidad (\%)} = \frac{\text{Solicitudes o minutos exitosos (HTTP 2xx)}}{\text{Total de solicitudes o minutos hábiles evaluados}} \times 100$$
   - Meta mensual en horario de servicio (220 h/mes): $\ge 99\,\%$ (máximo $2\text{ h }12\text{ min}$ de indisponibilidad mensual).
2. **Percentiles de latencia ($p_{50}$, $p_{95}$, $p_{99}$):**
   - Sobre el arreglo ordenado de tiempos de respuesta exitosos $T = [t_1, t_2, \dots, t_N]$ ($t_1 \le \dots \le t_N$):
     $$i_p = \lceil N \times p \rceil - 1, \quad p \in \{0.50, 0.95, 0.99\}$$
   - Meta SLA por transacción estándar: $\max(T) \le 2.000\text{ s}$.
3. **Objetivo de Tiempo de Recuperación ($\text{RTO}$):**
   $$\text{RTO} = t_{\text{servicio\_verificado}} - t_{\text{inicio\_recuperación}}$$
   - En el simulacro aislado de BD: $\text{RTO}_{\text{lab}} = t_{\text{respaldo}} + t_{\text{restauración + verificación}}$.
   - Meta propuesta: $\le 15\text{ min}$ ($900\text{ s}$).
4. **Objetivo de Punto de Recuperación ($\text{RPO}$):**
   $$\text{RPO} = t_{\text{incidente}} - t_{\text{último\_punto\_recuperable\_verificado}}$$
   - Meta propuesta: $\le 24\text{ h}$ con respaldo completo semanal (`backup-db.sh`) + incremental WAL diario (`backup-incremental.sh`).

---

## 2. Registro de Acciones Realizadas

| Área | Acciones ejecutadas | Evidencia / Archivos |
| --- | --- | --- |
| **Estructura y UI (`TecNM_Project_Template`)** | Reorganización a `src/backend/`, `src/frontend/`, `tests/backend/`, `tests/frontend/`; integración de componentes `Ui*`, `MainLayout`, `UiSidebar` y tokens institucionales TecNM en Light/Dark Mode. | [docker-compose.yml](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/docker-compose.yml) |
| **Identidad Federada sin `users` + 3FN** | Eliminación de tabla `users`; vinculación por `email` y `login_control_user_id`; adición de `employee_code` en `advisors` y `career_heads`; normalización 3FN en `eligibility_requirements` y `student_requirement_statuses` (`manual`, `excel`, `external_api`); sincronización automática de nombre al iniciar sesión vía `LoginControl`. | [01_schema_and_essential_seeds.sql](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/docs/database/01_schema_and_essential_seeds.sql), [20261208_federated_identity_3fn_requirements.sql](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/docs/database/migrations/20261208_federated_identity_3fn_requirements.sql), [AuthService.cs](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/src/backend/Modules/Auth/AuthService.cs) |
| **Web Service B2B externo (IFF-1019)** | Implementación de cliente servidor-a-servidor con `Authorization: Bearer <API_KEY>` y `controlNumber`, con respaldo local automático en `student_requirement_statuses`, y endpoint `POST /api/v1/students/{id}/sync-requirements`. | [ExternalRequirementsService.cs](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/src/backend/Modules/Students/ExternalRequirementsService.cs), [StudentsController.cs](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/src/backend/Modules/Students/StudentsController.cs) |
| **Búsqueda Global en Tablas** | Unificación de las 13 vistas de tabla del frontend sobre `POST /api/v1/searches/filter-paged` respaldado por 10 vistas SQL `vw_search_*` y definición de `official_templates` en el esquema SQL. | [globalSearch.js](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/src/frontend/src/shared/api/globalSearch.ts), [DbSeeder.cs](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/src/backend/Data/DbSeeder.cs) |
| **TLS/HTTPS en Proxy Inverso (IFH-1002)** | Generación local de certificados TLS fuera de Git (`docker/nginx/certs/` en `.gitignore`), redirección HTTP `:80 -> https://$host:8443` y terminación TLSv1.2/TLSv1.3 en Nginx con HSTS. | [generate-tls-certs.sh](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/scripts/generate-tls-certs.sh), [reverse-proxy.conf](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/docker/nginx/reverse-proxy.conf) |
| **Replicación Streaming y Respaldo Incremental (IFF-1026)** | Configuración de maestro (`wal_level=replica`, `hot_standby=on`) y servicio `postgres_replica` en Compose; creación de `AppReadDbContext` para enrutar `ReportGeneratorService` y `DashboardMetricsService` a `ReadReplicaConnection`; script `backup-incremental.sh` para WAL e instalador idempotente `scripts/install-backup-cron.sh` (`--dry-run`, semanal `0 2 * * 0` e incremental `0 2 * * 1-6`). | [init-replication.sh](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/docker/postgres/init-replication.sh), [replica-entrypoint.sh](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/docker/postgres/replica-entrypoint.sh), [AppReadDbContext.cs](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/src/backend/Data/AppReadDbContext.cs), [backup-incremental.sh](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/database/scripts/backup-incremental.sh), [install-backup-cron.sh](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/scripts/install-backup-cron.sh) |
| **OpenAPI 3.0 + UI Interactiva (IFF-1019)** | Enriquecimiento de `GET /api/v1/openapi.json` con parámetros, `requestBody` y `securitySchemes.Bearer`, más UI offline en `GET /api/docs`. | [Program.cs](file:///home/lux_az/Documentos/Dev/Recidencias/TecNM_Residencias/src/backend/Program.cs) |

---

## 3. Registro de Pruebas Ejecutadas y Resultados

| Categoría | Comando / Método | Resultado observado |
| --- | --- | --- |
| **Pruebas unitarias Backend** | `DOTNET_ROLL_FORWARD=Major dotnet test tests/backend/RTecNM_V2_Backend.Tests.csproj --no-restore` | **66/66 pasaron** (`Failed: 0, Skipped: 0, Duration: 1 s`). Incluye `ExternalRequirementsServiceTests` y tests sin tabla `users`. |
| **Pruebas unitarias Frontend** | `pnpm --dir tests/frontend test -- --run` | **10/10 archivos, 47/47 pasaron** (`Failed: 0`, corregido `stores/auth.test.js` con JWT `exp` válido). |
| **Build Frontend** | `pnpm --dir frontend run build` | **OK** (`✓ 225 modules transformed, built in 868ms`). |
| **Seguridad Red y Secretos Compose** | `python3 scripts/test-compose-network.py` y `python3 scripts/test-secret-guards.py` | **OK** (puertos limitados a `127.0.0.1`, red `tecnm_internal` interna, guardas de secretos válidas). |
| **Proxy TLS / Redirección HTTPS** | `curl -I http://127.0.0.1:8080/`, `curl -k -I https://127.0.0.1:8443/`, `curl -k .../api/v1/students` | `:8080` → **HTTP 301** a HTTPS; `:8443/` → **HTTP 200**; `:8443/api/v1/students` → **HTTP 401**. |
| **Esquema PostgreSQL y 10 Vistas** | `psql` sobre `residencia-v2-db` (`information_schema.tables` y `views`) | Tabla `users` ausente; `eligibility_requirements` (4 códigos) y **10/10 vistas `vw_search_*`** consultadas sin error. |
| **Replicación Streaming PostgreSQL** | `pg_stat_replication` en `residencia-v2-db`; `pg_is_in_recovery()` en `residencia-v2-db-replica` | Maestro: `172.30.0.4 \| streaming \| async`; Réplica: `pg_is_in_recovery = t`, `roles = 6`. |
| **Respaldo Incremental WAL** | `./database/scripts/backup-incremental.sh` | **OK** (`wal_incremental_postgre_recidencias_20261202_165202.tar.gz`, `3.9M`, `gzip -t` válido). |
| **Programación Cron de Respaldos (`--dry-run`)** | `bash scripts/install-backup-cron.sh --dry-run` | **OK** (sin modificar `crontab`; imprime `0 2 * * 0 .../backup-db.sh --docker -y` y `0 2 * * 1-6 .../backup-incremental.sh`). |
| **Simulacro DR Aislado (RTO)** | `backup-db.sh --docker -y` + restauración en `dr_drill_tmp` + verificación + limpieza | Respaldo `0.21 s` (`12,822` bytes) + Restauración y verificación (`roles=8`, `eligibility_requirements=4`) `4.87 s` = **RTO total 5.30 s** ($\le 15\text{ min}$). |
| **OpenAPI y Docs UI** | `GET https://127.0.0.1:8443/api/v1/openapi.json` y `/api/docs` | `openapi.json`: **HTTP 200**, `paths=129`, `securitySchemes=['Bearer']` (incluye `/api/v1/students/{id}/sync-requirements`); `/api/docs`: **HTTP 200**. |
| **Carga Concurrente HTTPS (SLA)** | 100 solicitudes HTTPS en 10 hilos (`ThreadPoolExecutor`) | `SPA /`: **100/100 (100.0 %)**, `p50=0.007s`, `p95=0.091s`, `p99=0.091s`, `max=0.092s` ($\le 2.000\text{ s}$).<br>`/api/v1/openapi.json`: **100/100 (100.0 %)**, `p50=0.017s`, `p95=0.090s`, `p99=0.094s`, `max=0.094s` ($\le 2.000\text{ s}$). |
| **Continuidad HA, Rolling Update y Monitoreo** | `python3 scripts/monitor-resources.py`; failover deteniendo `backend-2`; rolling update recreando `backend` y `backend-2` con `nginx -s reload` bajo tráfico HTTPS continuo a `/api/v1/health` | `primaryDb=True`, `readReplica=True`; failover: **20/20 HTTP 200**; rolling update (`13.32 s`): **75/75 HTTP 200 (0 fallos)**, `min=0.004s`, `avg=0.027s`, `max=1.051s`. |
| **Hardening de credenciales Postgres y límites Auth/SignalR** | `psql -v` transaccional con contraseña `P@ss'"$\;:!# 123`; `bash -n` en scripts; `curl` a `/api/v1/auth/central/callback`, `/api/modules/authorize`, `/hubs/notifications/negotiate` y `POST .../sync-requirements` | Creación de rol transaccional **OK**; `callback` genera `302` + cookie `httponly` y rechaza `state` inválido; `authorize`, `negotiate` y `sync-requirements` sin JWT devuelven **HTTP 401**. |

*(Nota: Las mediciones de disponibilidad puntual en laboratorio no sustituyen el monitoreo mensual continuo ni las pruebas E2E en navegador con `LoginControl` en producción.)*
