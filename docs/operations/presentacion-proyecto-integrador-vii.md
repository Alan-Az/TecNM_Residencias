# Guía y Desglose de Presentación — Proyecto Integrador VII (`TecNM_Residencias`)

**Institución:** Tecnológico Nacional de México — Campus Monclova  
**Carrera:** Ingeniería Informática (VII Semestre)  
**Sistema:** Gestión de Residencias Profesionales (`TecNM_Residencias`)  
**Documento base:** `Proyecto_Integrador_VII.md`  
**Rama / Entorno:** `feat/proyecto-integrador-vii` — Stack contenerizado con PostgreSQL 19 + .NET 10 + Vue 3 + Nginx TLS

---

## 0. Panorama General y Restricciones Arquitectónicas Críticas

Antes de entrar a cada asignatura, la presentación debe abrir dejando claras las **3 restricciones críticas** del proyecto:

| Requisito del documento | Dónde existe en el sistema | Cómo se usa | Cómo probarlo |
| --- | --- | --- | --- |
| **1. Prohibición de Login local** (delegado a `TecNM_LoginControl`) | - `src/backend/Modules/Auth/LoginControlController.cs`<br>- `src/backend/Modules/Auth/CentralSessionValidator.cs`<br>- `src/frontend/src/modules/auth/views/LoginView.vue`<br>- `TecNM_LoginControl` (`https://localhost:5175` / `https://localhost:7001`) | El usuario inicia sesión únicamente en `TecNM_LoginControl`. Al abrir el módulo **TecNM Residencias**, LoginControl envía un `ticket` al callback `/api/v1/auth/central/callback`, Residencias valida `state` y canjea el `code` por el usuario en `/api/modules/exchange`. **No existe tabla `users` ni formulario local de contraseña.** | 1. Ir a `https://localhost:8443/` sin sesión → redirige a `/auth/login?central=1&reason=session-expired` (pantalla minimalista sin formulario de contraseña).<br>2. Entrar a `https://localhost:5175/`, iniciar sesión con cuenta institucional y lanzar **TecNM Residencias**. |
| **2. Estructura basada en `TecNM_Project_Template`** | - `src/backend/` (API .NET 10)<br>- `src/frontend/` (SPA Vue 3)<br>- `docker/` (Nginx + Postgres init)<br>- `docs/` (especificaciones, BD, operación)<br>- `database/scripts/` (respaldo, réplica, particiones)<br>- `tests/` (backend y frontend) | Cada capa y dominio vive separado en vertical slices (`src/backend/Modules/<Feature>` y `src/frontend/src/modules/<feature>`). | Mostrar `tree -L 2` o explorar el repositorio y `docs/specs/`. |
| **3. Arquitectura Contenerizada reproducible** | - `docker-compose.yml` (flujo principal HA con 6 servicios)<br>- `docker-compose.native.yml` (override para Postgres nativo en Debian/Linux)<br>- `.env` (variables fuera de Git) | Orquesta `postgres` (primario), `postgres_replica` (réplica), `backend`, `backend-2`, `frontend` y `proxy` (Nginx TLS). | Ejecutar `docker compose -f docker-compose.yml ps` y verificar los 6 contenedores activos y saludables. |

---

## 1. Fundamentos de Gestión de Servicios de TI (`IFE-1014`)

### 1.1. Modelado como Servicio de TI, Catálogo y SLAs
- **Dónde existen los datos:**
  - `docs/operations/service-catalog-sla-bpmn.md` (catálogo formal del servicio, alcance, responsables, horarios y fórmulas de SLA).
  - `docs/operations/sla-dr-evidence.md` (evidencias medidas en laboratorio de latencia, *rolling update* y simulacro DR).
  - `scripts/measure-http.py` (herramienta de medición de latencia HTTP `p50/p95/max` y disponibilidad `2xx`).
- **Cómo se usan:**
  - Define métricas operativas: **Disponibilidad ≥ 99 %** (`220 h/mes`), **Tiempo máximo por transacción ≤ 2 s**, **RTO ≤ 15 min** (para desastre total de BD/almacenamiento; para caída de un contenedor de aplicación el failover entre `backend` y `backend-2` es inmediato, `RTO ≈ 0 s`), **RPO ≤ 24 h**.
  - En el módulo de respaldos (`/admin/backups`), las tarjetas KPI muestran en vivo si el **RPO (≤ 24 h)** se está cumpliendo y cuál fue la última duración (**RTO** de generación).
- **Cómo probarlo en la presentación:**
  - Mostrar `docs/operations/service-catalog-sla-bpmn.md` y `docs/operations/sla-dr-evidence.md` (ej. carga concurrente `100/100` con `max=0.094 s`, *rolling update* `75/75 HTTP 200`, simulacro DR `RTO=5.30 s`).
  - Opcional en vivo:
    ```bash
    python3 scripts/measure-http.py --url https://localhost:8443/api/v1/health --requests 20 --concurrency 5 --insecure
    ```

### 1.2. Modelado BPMN 2.0 y Gestión de Cambios/Incidentes
- **Dónde existen los datos:**
  - `docs/operations/residencias-proceso.bpmn` (diagrama BPMN 2.0 XML con carriles: Estudiante, Sistemas/Residencias, Jefatura/Asesoría).
  - `docs/operations/service-catalog-sla-bpmn.md` (procedimientos de incidentes, solicitudes y gestión de cambios sin interrupción mediante *rolling update* en `backend` y `backend-2`).
- **Cómo se usan:**
  - El flujo del sistema sigue exactamente el BPMN: validación de requisitos de elegibilidad → propuesta de proyecto → revisión/dictamen → asignación de asesor → cronograma de actividades y asesorías → seguimiento y evaluación/liberación.
- **Cómo probarlo en la presentación:**
  - Abrir `docs/operations/residencias-proceso.bpmn` (o su descripción en `service-catalog-sla-bpmn.md`) y contrastar cada etapa con las vistas reales del sistema (`/projects/proposal`, `/projects/review`, `/advisors/assign`, `/activities`, `/evaluations`, `/admin/reports`).

---

## 2. Tópicos de Base de Datos (`IFF-1026`)

### 2.1. Modelo Normalizado (3FN) e Identidad Federada Desacoplada
- **Dónde existen los datos:**
  - `database.sql` y `docs/database/01_schema_and_essential_seeds.sql`
  - `docs/database/normalization-assessment.md`
  - `docs/database/diagrama_entidad_relacion.dbml` y `diccionario-tablas-y-relaciones.md`
  - Tablas clave de elegibilidad 3FN: `eligibility_requirements` (catálogo de requisitos) y `student_requirement_statuses` (estado por alumno y fuente `manual | excel | external_api`).
- **Cómo se usan:**
  - **Sin tabla `users` local:** La identidad se vincula por `email` y `login_control_user_id` (`AuthService.cs`).
  - Al iniciar sesión un alumno, `AuthService.CentralStudentLoginAsync` consulta los requisitos en 3FN (`Servicio Social`, `Actividades Complementarias`, `Especiales`, `Semestre requerido`). Si falta alguno, rechaza el acceso (`403`) y el frontend (`LoginView.vue` + `ErrorStateCard.vue`) muestra una **pantalla minimalista institucional** listando los requisitos pendientes sin exponer errores crudos.
- **Cómo probarlo:**
  ```bash
  docker exec -i residencia-v2-db psql -U residency_user -d postgre_recidencias -c "\dt" -c "SELECT * FROM eligibility_requirements;"
  ```

### 2.2. Alta Disponibilidad y Rendimiento (Réplica Streaming Maestro–Esclavo)
- **Dónde existen los datos:**
  - `docker-compose.yml`: servicio `postgres` (maestro con `wal_level=replica`, `hot_standby=on`) y `postgres_replica` (esclavo clonado con `pg_basebackup`).
  - `docker/postgres/init-replication.sh` y `docker/postgres/replica-entrypoint.sh`.
  - `src/backend/Data/AppReadDbContext.cs` (`QueryTrackingBehavior.NoTracking` conectado a `ReadReplicaConnection`).
- **Cómo se usan:**
  - Las escrituras transaccionales van a `AppDbContext` (`postgres`), mientras que reportes pesados y métricas (`DashboardMetricsService.cs`, `ReportGeneratorService.cs`, consultas paginadas de `BackupService.cs`) leen desde `AppReadDbContext` (`postgres_replica`) sin afectar la transaccionalidad.
- **Cómo probarlo en vivo:**
  ```bash
  docker exec -i residencia-v2-db psql -U residency_user -d postgre_recidencias -c "SELECT client_addr, state, sync_state FROM pg_stat_replication;"
  docker exec -i residencia-v2-db-replica psql -U residency_user -d postgre_recidencias -c "SELECT pg_is_in_recovery();"
  ```
  Y en `/api/v1/health`: verificar `"primaryDb": true, "readReplica": true`.

### 2.3. Auditoría Transaccional, Redacción de Secretos y Particionamiento
- **Dónde existen los datos:**
  - `src/backend/Data/AuditSessionInterceptor.cs` (inyecta `set_config('app.current_user_id', @userId, true)` por transacción).
  - `docs/database/02_views_and_triggers.sql` (`fn_audit_trigger()` y redacción de claves sensibles).
  - `docs/database/migrations/20261212_01_audit_partitioning.sql` (particionamiento mensual de `audit_logs`).
  - `database/scripts/ensure-audit-partitions.sh` y `scripts/test-audit-partitioning.py`.
- **Cómo se usan:**
  - Cada `INSERT/UPDATE/DELETE` en entidades críticas queda registrado en `audit_logs` con el usuario real autenticado (`app.current_user_id`), fecha/hora y JSON redactado (sin `password`, `token`, `secret`, `api_key`).
- **Cómo probarlo:**
  ```bash
  python3 scripts/test-audit-partitioning.py
  ```
  Salida esperada: `OK: migración, datos previos, particiones mensuales, pruning, futuro, identidad y redacción.`

### 2.4. Respaldos Automatizados, Snapshots Manuales y Auditoría Admin
- **Dónde existen los datos:**
  - **Scripts CLI / Cron:** `database/scripts/backup-db.sh` (completo lógico `.sql.gz`), `database/scripts/backup-incremental.sh` (copia física completa con WAL; el incremental real es manual desde el módulo web), `database/scripts/attachments-backup.py` (adjuntos), `database/scripts/restore-db.sh` (restauración lógica), `scripts/install-backup-cron.sh`.
  - **Módulo Web Admin:**
    - BD: tabla `backup_snapshots` (`database.sql` + `docs/database/migrations/20261212_01_backup_snapshots.sql`) con índice único parcial `ux_backup_snapshots_single_running` para evitar ejecuciones simultáneas entre `backend` y `backend-2`.
    - Backend: `src/backend/Modules/Backups/` (`BackupsController.cs` con `[Authorize(Roles = "admin")]` en `/api/v1/admin/backups`, `BackupService.cs`).
    - Frontend: `src/frontend/src/modules/backups/views/BackupsView.vue` (ruta `/admin/backups`, visible solo para `admin` en el menú lateral).
    - Volumen compartido: `./backups:/app/backups` en `docker-compose.yml`.
- **Cómo se usan:**
  - El administrador entra a **Respaldos y Auditoría** (`/admin/backups`), consulta métricas RPO/RTO, genera un respaldo completo del sistema o incrementales dependientes, descarga la cadena requerida para restaurar, verifica integridad y administra bajas lógicas protegidas.
- **Cómo probarlo:**
  - En UI (con rol `admin`): abrir `/admin/backups`, generar un respaldo manual, presionar **Verificar** (valida SHA-256) y **Descargar**.
  - En terminal:
    ```bash
    bash scripts/install-backup-cron.sh --dry-run
    DOTNET_ROLL_FORWARD=Major dotnet test tests/backend/RTecNM_V2_Backend.Tests.csproj --no-restore --filter BackupServiceTests
    ```

---

## 3. Programación en Ambiente Cliente-Servidor (`IFF-1019`)

### 3.1. Arquitectura Multicapa / Vertical Slice y Pantallas de Error Minimalistas
- **Dónde existen los datos:**
  - Backend: `src/backend/Modules/*` (`Controllers` delgados + `Services` cohesivos + `DTOs` + `Configurations` + `Core/` + `Data/`).
  - Frontend: `src/frontend/src/modules/*` (Vue 3 Composition API `<script setup lang="ts">`, Pinia, Vue Router, Axios en `src/frontend/src/shared/api/index.ts`).
  - Manejo de errores minimalista: `ErrorStateCard.vue`, `ErrorView.vue` (`/error/access-denied`, `/error/server`), `NotFoundView.vue` (`404`), `LoginView.vue` y `parseAccessError` / `getFriendlyErrorMessage`.
- **Cómo se usan:**
  - Ningún error técnico, stacktrace o JSON crudo llega al usuario final; si falta Servicio Social, expiró la sesión o no existe una ruta, se muestra una tarjeta institucional minimalista con orientación clara.
- **Cómo probarlo:**
  - Abrir `https://localhost:8443/ruta-inexistente` (muestra 404 minimalista).
  - Abrir `https://localhost:8443/error/access-denied` (muestra 403 minimalista).
  - Ejecutar pruebas unitarias:
    ```bash
    pnpm --dir tests/frontend test
    ```
    Resultado esperado: **17 archivos, 71 pruebas aprobadas**.

### 3.2. API RESTful Documentada (OpenAPI 3.0) y Consumo B2B
- **Dónde existen los datos:**
  - `src/backend/Program.cs` (configuración OpenAPI 3.0 + esquema `Bearer` JWT + UI offline `/api/docs`).
  - `src/backend/Modules/Students/ExternalRequirementsService.cs` y configuración `ExternalModules:*` en `docker-compose.yml` (`SocialService`, `ComplementaryActivities`, `AcademicControlSpecials`, `AcademicControlSemester`).
- **Cómo se usan:**
  - Cualquier módulo institucional puede consultar el contrato REST en `/api/v1/openapi.json` o probar endpoints desde `/api/docs`.
  - `ExternalRequirementsService` consulta los módulos externos con tolerancia a fallos y fallback seguro a los registros en BD cuando no hay URL/API key externa configurada.
- **Cómo probarlo en vivo:**
  - Abrir en navegador o `curl`:
    - `https://localhost:8443/api/docs`
    - `https://localhost:8443/api/v1/openapi.json`

### 3.3. Comunicación Bidireccional en Tiempo Real (SignalR) y Búsqueda Global
- **Dónde existen los datos:**
  - `src/backend/Modules/Notifications/` (Hub `/hubs/notifications` protegido por JWT).
  - `src/frontend/src/modules/notifications/` y `GlobalSearchModal.vue` (`src/backend/Modules/Searches/` sobre 10 vistas `vw_search_*`).
- **Cómo se usan:**
  - Al aprobar/rechazar proyectos, asignar asesores o emitir avisos masivos, SignalR notifica en tiempo real al navegador conectado sin recargar la página.
- **Cómo probarlo:**
  ```bash
  curl -sk -o /dev/null -w "SignalR negotiate (sin JWT): %{http_code}\n" https://localhost:8443/hubs/notifications/negotiate
  ```
  (Debe devolver `401`, demostrando que el hub exige autenticación JWT).

---

## 4. Administración de Servidores (`IFH-1002`)

### 4.1. Contenerización Optimizada, Redes Aisladas y Balanceo HA
- **Dónde existen los datos:**
  - `src/backend/Dockerfile` (multi-stage: `dotnet/sdk:10.0` → `dotnet/aspnet:10.0` + `postgresql-client-19` y `postgresql-19` para `pg_basebackup`, `pg_verifybackup`, `pg_combinebackup` y `pg_waldump`).
  - `src/frontend/Dockerfile` (multi-stage: `node:20-alpine` → `nginx:alpine`).
  - `docker-compose.yml`:
    - Red `tecnm_internal` (`internal: true`): aísla `postgres` y `postgres_replica` sin salida ni exposición pública.
    - Red `tecnm_public`: conecta `proxy` con `frontend`, `backend` y `backend-2`.
    - Puertos del host atados únicamente a `127.0.0.1`.
    - Límites de recursos (`deploy.resources.limits` de CPU y RAM en todos los contenedores).
- **Cómo probarlo:**
  ```bash
  python3 scripts/test-compose-network.py
  python3 scripts/monitor-resources.py --json
  ```

### 4.2. Nginx Proxy Inverso TLS y Gestión Segura de Secretos
- **Dónde existen los datos:**
  - `docker/nginx/reverse-proxy.conf` (TLSv1.2/TLSv1.3 en `:8443`, redirección `301` desde `:8080`, balanceo `backend_pool` entre `backend:5185` y `backend-2:5185`, headers de seguridad, logs sin tokens en `/hubs/`).
  - `.env` / `.env.example` / `src/backend/Core/JwtSecretPolicy.cs` / `scripts/test-secret-guards.py`.
- **Cómo probarlo:**
  ```bash
  curl -sk -o /dev/null -w "HTTP 8080 -> %{http_code}\n" http://localhost:8080/
  curl -sk -o /dev/null -w "HTTPS 8443 -> %{http_code}\n" https://localhost:8443/
  python3 scripts/test-secret-guards.py
  ```

---

## 5. Guion Paso a Paso para la Demostración en Vivo (Fase 4 — Plenaria)

### Paso 1: Verificación previa en terminal (1 min)
```bash
cd TecNM_Residencias
docker compose -f docker-compose.yml ps
python3 scripts/monitor-resources.py --json
```
Mostrar los 6 servicios arriba, el balanceo `backend` / `backend-2` y `primaryDb: true, readReplica: true`.

### Paso 2: Flujo de acceso federado sin login local (2 min)
1. Abrir `https://localhost:8443/` en ventana privada → demostrar que **no hay login local** y muestra la pantalla minimalista de sesión.
2. Abrir `https://localhost:5175/` (`TecNM_LoginControl`), iniciar sesión con cuenta institucional y lanzar **TecNM Residencias**.
3. Mostrar la redirección exitosa hacia `https://localhost:8443/dashboard`.
4. (Opcional) Mostrar `https://localhost:8443/ruta-inexistente` y `https://localhost:8443/error/access-denied` para evidenciar el manejo minimalista de errores.

### Paso 3: Recorrido funcional Alumno / Docente / Coordinación (2 min)
1. Mostrar el flujo central del trámite: perfil de alumno, propuesta/revisión de proyecto, asignación de asesor, cronograma de actividades, asesorías y liberación.
2. Mostrar búsqueda global (`Ctrl+K` / botón de búsqueda) y notificaciones en tiempo real.

### Paso 4: Módulo Admin de Respaldos, Snapshots y Auditoría (2 min)
1. Con rol `admin`, abrir **Respaldos y Auditoría** (`/admin/backups`).
2. Mostrar los KPIs de **RPO ≤ 24 h** y duración (**RTO**).
3. Generar primero **Respaldo completo del sistema**, verificar su **SHA-256**, generar después **Respaldo incremental** y descargar la cadena para demostrar que cada delta conserva su dependencia.

### Paso 5: Evidencia técnica de OpenAPI, Réplica y Pruebas (2 min)
1. Abrir `https://localhost:8443/api/docs` para mostrar la API REST OpenAPI 3.0.
2. En terminal, mostrar las pruebas en verde:
   - `python3 scripts/test-audit-partitioning.py`
   - `python3 scripts/test-compose-network.py`
   - `python3 scripts/test-secret-guards.py`
   - `pnpm --dir tests/frontend test` (`17/17` archivos, `71/71` pruebas)
   - `DOTNET_ROLL_FORWARD=Major dotnet test tests/backend/RTecNM_V2_Backend.Tests.csproj --no-restore` (`94/94` unitarias o `98/98` con Postgres desechable).

---

## 6. Estructura Sugerida de Diapositivas (10–12 Slides)

| # | Título de la Diapositiva | Contenido Visual Clave |
| :---: | --- | --- |
| 1 | **Portada** | TecNM Campus Monclova · Ing. Informática VII · Nombre del Proyecto, Módulo (`TecNM_Residencias`) e Integrantes. |
| 2 | **Contexto y Flujo de Residencias** | Roles (Alumno, Asesor, Jefe de Carrera, Vinculación, Admin) y ciclo completo del trámite (Anteproyecto → Dictamen → Seguimiento → Liberación). |
| 3 | **Restricciones Arquitectónicas Críticas** | 1) Cero login local (`TecNM_LoginControl`), 2) Estructura `TecNM_Project_Template` (`src/`, `docker/`, `docs/`, `database/`, `tests/`), 3) Stack contenerizado reproducible. |
| 4 | **IFE-1014: Gestión de Servicios de TI** | Catálogo de servicio, diagrama BPMN 2.0 resumido, metas SLA (`≥ 99%`, `≤ 2s`, `RTO ≤ 15 min`, `RPO ≤ 24 h`) y resultados medidos (`max 0.094 s`, `RTO 5.30 s`). |
| 5 | **IFF-1026: Base de Datos y Alta Disponibilidad** | Esquema 3FN desacoplado de `users` (`eligibility_requirements`, `student_requirement_statuses`), réplica streaming maestro–esclavo (`AppDbContext` vs `AppReadDbContext`). |
| 6 | **IFF-1026: Auditoría y Respaldos Incrementales** | `AuditSessionInterceptor` (`app.current_user_id`), redacción de secretos, particionamiento mensual y cadena física `full_system` + `incremental` (`pg_basebackup` + `pg_verifybackup` + `pg_combinebackup`). |
| 7 | **IFF-1019: Arquitectura Cliente-Servidor** | Vertical Slice (.NET 10 + Vue 3), handshake federado con `LoginControl`, OpenAPI 3.0 (`/api/docs`), cliente B2B `ExternalRequirementsService` y SignalR (`/hubs/notifications`). |
| 8 | **IFH-1002: Administración de Servidores** | Diagrama de redes Docker (`tecnm_internal` aislada vs `tecnm_public`), Nginx TLSv1.2/1.3, balanceo HA (`backend` + `backend-2`), límites CPU/RAM y `monitor-resources.py`. |
| 9 | **Calidad y Verificación** | Resumen de pruebas: `94/94` unitarias backend, `71/71` frontend, `test-audit-partitioning.py`, `test-compose-network.py`, `test-secret-guards.py` y *rolling update* `75/75 HTTP 200`. |
| 10 | **Demostración en Vivo (Paso a Paso)** | Guía visual rápida de lo que se mostrará en navegador (`LoginControl` → Residencias → Respaldos → `/api/docs`). |
| 11 | **Conclusiones y Pendientes Productivos** | Logros técnicos y pasos finales de implantación en servidor institucional (certificados CA, cron en producción, API keys externas reales). |

---

## 7. Posibles Preguntas del Jurado y Respuestas Clave (Defensa Técnica)

### Transversales / Arquitectura
1. **¿Cómo garantizan que nadie pueda iniciar sesión localmente ni saltarse `TecNM_LoginControl`?**
   - No existe tabla `users`, ni columna de contraseñas, ni endpoint de login por usuario/contraseña. Todo acceso no autenticado redirige a `TecNM_LoginControl`; el backend canjea el ticket de un solo uso mediante `/api/modules/exchange` y en cada petición REST o conexión SignalR (`OnTokenValidated`) `CentralSessionValidator` valida que la sesión central siga vigente.
2. **¿Qué pasa si `TecNM_LoginControl` o los sistemas externos (Servicio Social / Control Escolar) están caídos?**
   - Para requisitos académicos, `ExternalRequirementsService` usa un timeout de `5 s` y hace fallback controlado a `student_requirement_statuses` en PostgreSQL sin tumbar Residencias. Para sesiones, `CentralSessionValidator` rechaza tokens si no puede confirmar vigencia (fail-closed por seguridad), devolviendo un mensaje institucional claro sin exponer stacktraces.

### IFE-1014 (Gestión de Servicios de TI)
3. **¿Cómo midieron y demostraron que cumplen con los SLAs (`≤ 2 s`, disponibilidad y `RTO ≤ 15 min`)?**
   - Con `scripts/measure-http.py` bajo carga concurrente HTTPS (`100/100` exitosas, `max = 0.094 s`), prueba de *rolling update* recreando `backend` y `backend-2` bajo tráfico continuo (`75/75 HTTP 200`, `0` caídas) y simulacro de restauración DR cronometrado (`RTO = 5.30 s`). En `/admin/backups` también se monitorea el cumplimiento de `RPO ≤ 24 h`.
4. **¿Cómo aplican un cambio en producción sin interrumpir a los alumnos y docentes, y qué pasa si se cae un backend?**
   - Gracias al balanceo `upstream backend_pool` en Nginx con dos réplicas (`backend` y `backend-2`) y `proxy_next_upstream`: si un backend cae o se actualiza, Nginx redirige el tráfico al otro en milisegundos (`20/20 HTTP 200` en failover y `75/75 HTTP 200` en *rolling update*), permitiendo reparar el contenedor caído sin afectar al usuario (`RTO ≈ 0 s`). El **RTO ≤ 15 min** se reserva para escenarios de desastre total donde haya que restaurar base de datos y adjuntos (en simulacro de BD tomó `5.30 s`).

### IFF-1026 (Tópicos de Base de Datos)
5. **Si quitaron la tabla `users`, ¿cómo mantienen la integridad referencial y la 3FN?**
   - La identidad se vincula con `email` institucional y `login_control_user_id` (UUID emitido por `LoginControl`), además de llaves institucionales (`control_number` en `students`, `employee_code` en `advisors` y `career_heads`). Los requisitos se normalizaron en `eligibility_requirements` y `student_requirement_statuses` (3FN) evitando columnas repetitivas en `students`.
6. **¿Cómo evitan que la auditoría atribuya cambios al usuario equivocado cuando Npgsql reutiliza conexiones del pool?**
   - `AuditSessionInterceptor` ejecuta `SELECT set_config('app.current_user_id', @userId, true)` con `is_local = true`, lo que limita el parámetro estrictamente a la transacción actual; al hacer `COMMIT` o `ROLLBACK`, PostgreSQL lo limpia automáticamente antes de devolver la conexión al pool. Además `fn_audit_trigger()` redacta columnas sensibles (`password`, `token`, `secret`, `api_key`) y `audit_logs` está particionado mensualmente.
7. **¿Cómo funciona el respaldo incremental de PostgreSQL 19 y por qué aparecen carpetas `1`, `4`, `5` y `16384`?**
   - El clúster tiene `summarize_wal=on`. Primero se genera un `full_system` (`pg_basebackup` + `uploads/` + `uploads-state.json`). Cada `incremental` usa `--incremental` contra el `backup_manifest` del padre y solo guarda bloques de BD cambiados más archivos nuevos/modificados y `uploads-deleted.json`. Para restaurar BD se usa `pg_combinebackup` + `pg_verifybackup` (`pg_waldump`). Las carpetas `1`, `4` y `5` son bases internas de PostgreSQL (`template1`, `template0`, `postgres`) necesarias en todo respaldo físico de clúster, y `16384` es el OID de `postgre_recidencias`.
8. **¿Por qué usan `AppReadDbContext` hacia `postgres_replica`?**
   - Para descargar consultas pesadas de reportes, métricas del dashboard y bitácoras hacia la réplica de solo lectura (`NoTracking`), protegiendo el rendimiento transaccional del nodo maestro.

### IFF-1019 (Cliente-Servidor)
9. **¿Cómo aseguran la interoperabilidad con otros módulos del campus?**
   - Exponiendo una API REST documentada dinámicamente en OpenAPI 3.0 (`/api/v1/openapi.json` y UI `/api/docs`) protegida por Bearer JWT, y consumiendo servicios externos vía `ExternalRequirementsService`.
10. **¿Cómo funciona la comunicación en tiempo real con SignalR y qué seguridad tiene?**
    - El hub `/hubs/notifications` valida el JWT en `OnTokenValidated` contra `CentralSessionValidator` y usa `CloseOnAuthenticationExpiration = true` para desconectar sesiones revocadas. Nginx desactiva `access_log` en `/hubs/` para no registrar tokens de query string en bitácoras.

### IFH-1002 (Administración de Servidores)
11. **¿Cómo impiden el acceso directo desde fuera a PostgreSQL?**
    - `postgres` y `postgres_replica` están conectados únicamente a la red `tecnm_internal` marcada con `internal: true` en `docker-compose.yml`, sin puertos publicados al exterior. Todo el tráfico entra por Nginx (`proxy`) en HTTPS con TLSv1.2/TLSv1.3 y redirección `301` desde HTTP.
12. **¿Cómo protegen las credenciales y la estabilidad del servidor host?**
    - Todas las contraseñas y llaves viven en `.env` (excluido de Git). `JwtSecretPolicy` impide arrancar si `JWT_SECRET` es menor a 32 bytes o usa valores de ejemplo, y cada contenedor tiene límites estrictos de CPU y memoria RAM en `deploy.resources.limits`.
