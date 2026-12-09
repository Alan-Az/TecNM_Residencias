# Documentación Técnica General y Arquitectura del Sistema (`TecNM_Residencias`)

**Proyecto:** Sistema de Gestión de Residencias Profesionales — TecNM Campus Monclova  
**Versión de plataforma:** v2.0  
**Alcance:** Arquitectura integral, stack tecnológico, topología Docker/TLS/HA, PostgreSQL 19 maestro-réplica o nativo, identidad federada sin tabla `users`, requisitos 3FN e interoperabilidad B2B, tiempo real con SignalR, OpenAPI 3.0, búsqueda global y scripts operativos.

---

## 1. Visión General de la Arquitectura

`TecNM_Residencias` implementa una arquitectura **monolítica modular** en el backend, desacoplada de una **SPA (Single Page Application)** en el frontend y respaldada por PostgreSQL 19 con réplica de lectura. La base puede ejecutarse en Compose o nativamente en Debian, usando un proxy inverso Nginx con TLS y balanceo de las instancias de API.

```mermaid
flowchart TB
    Client["Navegador / Cliente HTTPS"] -->|":8080 (301) / :8443 (TLS 1.2/1.3)"| Proxy["Nginx Reverse Proxy\n(residencia-v2-proxy)"]
    Proxy -->|"/"| Frontend["Frontend SPA Vue 3 + Nginx\n(residencia-v2-frontend :80)"]
    Proxy -->|"/api/ y /hubs/ (upstream backend_pool)"| Backend1["Backend API .NET 10\n(residencia-v2-backend :5185)"]
    Proxy -->|"/api/ y /hubs/ (failover)"| Backend2["Backend API Réplica .NET 10\n(residencia-v2-backend-2 :5185)"]

    Backend1 <-->|"HTTPS B2B (exchange / validate-session)"| LoginControl["TecNM_LoginControl\n(Identidad Central)"]
    Backend2 <-->|"HTTPS B2B (exchange / validate-session)"| LoginControl
    Backend1 -->|"HTTPS B2B (Bearer API Key)"| ExtMod["Módulos Externos\n(Servicio Social / Complementarias / Control Escolar)"]

    Backend1 -->|"AppDbContext (Lectura/Escritura)"| PgMaster["PostgreSQL 19 Maestro\n(residencia-v2-db :5432 o host nativo :5439)"]
    Backend2 -->|"AppDbContext (Lectura/Escritura)"| PgMaster
    Backend1 -->|"AppReadDbContext (Solo Lectura)"| PgReplica["PostgreSQL 19 Réplica Hot Standby\n(residencia-v2-db-replica :5432 o host nativo :5440)"]
    Backend2 -->|"AppReadDbContext (Solo Lectura)"| PgReplica
    PgMaster -->|"Streaming Replication (WAL)"| PgReplica
```

### Principios arquitectónicos clave
1. **Identidad federada sin cuentas locales:** No existe tabla `users` ni almacenamiento local de contraseñas. La autenticación delega en `TecNM_LoginControl` y la autorización vive en `user_roles`, `career_heads`, `advisors` y `students`. El vínculo de identidad es `login_control_user_id` (`UUID`); `email` es un dato de contacto.
2. **Separación de cargas de lectura y escritura:** `AppDbContext` apunta al nodo maestro para transacciones y escrituras; `AppReadDbContext` apunta a la réplica `hot_standby` con `NoTracking` para reportes, métricas y consultas analíticas.
3. **Interoperabilidad B2B con tolerancia a fallos:** Los requisitos previos de Residencias se modelan en **3FN** (`eligibility_requirements` y `student_requirement_statuses`) con soporte híbrido (`manual`, `excel`, `external_api`).
4. **Cero exposición directa de contenedores:** Todos los puertos publicados en `docker-compose.yml` se enlazan exclusivamente a `127.0.0.1` y la capa de datos reside en la red aislada `tecnm_internal` (`internal: true`).

---

## 2. Stack Tecnológico y Versiones

### 2.1 Backend (`src/backend/TecNM.Residency.csproj`)
- **Runtime y Framework:** `.NET 10.0` (`net10.0`), ASP.NET Core Web API (`Microsoft.NET.Sdk.Web`), `Nullable` habilitado, `ImplicitUsings` habilitado.
- **Acceso a datos:** `Npgsql.EntityFrameworkCore.PostgreSQL` `10.0.0`, `Microsoft.EntityFrameworkCore.Design` `10.0.0`.
- **Autenticación:** `Microsoft.AspNetCore.Authentication.JwtBearer` `10.0.0`.
- **Documentos y exportación:**
  - `QuestPDF` `2025.7.0` (generación de PDFs institucionales y cartas de presentación).
  - `MiniExcel` `1.39.0` (importación/exportación de plantillas Excel).
  - `DocumentFormat.OpenXml` `3.5.1`, `Mammoth` `1.12.1`, `HtmlAgilityPack` `1.13.0` (procesamiento de formatos `.docx` y conversión HTML).
- **Correo y red:** `MailKit` `4.11.0`, `MimeKit` `4.11.0`, `DnsClient` `1.8.0`.
- **Tiempo real y documentación API:** SignalR integrado en ASP.NET Core y generador OpenAPI 3.0.3 nativo vía `IApiDescriptionGroupCollectionProvider` (sin dependencia externa de Swagger/Swashbuckle).

### 2.2 Frontend (`src/frontend/package.json`)
- **Framework:** `vue` `^3.5.40`, `vue-router` `^4.6.4`, `pinia` `^4.0.3`.
- **Cliente HTTP:** `axios` `^1.19.0`.
- **Build y tipado:** `vite` `^8.2.0`, `@vitejs/plugin-vue` `^6.0.8`, `typescript` `^5.9.3`.
- **WebSockets:** Cliente nativo SignalR JSON protocol sobre `WebSocket` en `src/frontend/src/services/notificationHub.js` (sin paquetes externos).

### 2.3 Contenedores e Infraestructura (`docker-compose.yml`, `src/backend/Dockerfile`, `src/frontend/Dockerfile`)
- **Base de datos:** `postgres:19-alpine`.
- **Proxy inverso y servidor web SPA:** `nginx:alpine`.
- **Build backend:** `mcr.microsoft.com/dotnet/sdk:10.0` (etapa `build`) y `mcr.microsoft.com/dotnet/aspnet:10.0` (etapa `final`).
- **Build frontend:** `node:20-alpine` (etapa `build` con `npm ci && npm run build`) y `nginx:alpine` (etapa `final`).

### 2.4 Pruebas (`tests/backend/RTecNM_V2_Backend.Tests.csproj`, `tests/frontend/`, `scripts/`)
- **Backend:** `xunit` `2.9.3`, `xunit.runner.visualstudio` `3.1.4`, `Moq` `4.21.0`, `Microsoft.EntityFrameworkCore.InMemory` `10.0.12`, `Microsoft.NET.Test.Sdk` `17.14.1`, `coverlet.collector` `6.0.4`.
- **Frontend:** `vitest` `^5.0.5`, `@vue/test-utils` `^2.5.1`, `happy-dom` `^21.0.4`.
- **Operación e infraestructura:** Suite de scripts Python 3 (`scripts/test-*.py`).

---

## 3. Topología Docker, Redes, TLS y Alta Disponibilidad (HA)

Definida en `docker-compose.yml` bajo el proyecto `residenciastecnm-v2`:

### 3.1 Servicios y límites de recursos

| Servicio | Contenedor | Imagen / Build | Puerto Local (`127.0.0.1`) | Límites CPU / RAM | Redes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `postgres` | `residencia-v2-db` | `postgres:19-alpine` | `Privado (5432)` | `1.0` CPU / `512M` | `tecnm_internal` |
| `postgres_replica` | `residencia-v2-db-replica` | `postgres:19-alpine` | `Privado (5432)` | `0.75` CPU / `384M` | `tecnm_internal` |
| `backend` | `residencia-v2-backend` | `./src/backend/Dockerfile` | `5185:5185` | `1.5` CPU / `768M` | `tecnm_internal`, `tecnm_public` |
| `backend-2` | `residencia-v2-backend-2` | `residenciastecnm-v2-backend:latest` | `5186:5185` | `1.5` CPU / `768M` | `tecnm_internal`, `tecnm_public` |
| `frontend` | `residencia-v2-frontend` | `./src/frontend/Dockerfile` | `5085:443` | `0.5` CPU / `256M` | `tecnm_public` |
| `proxy` | `residencia-v2-proxy` | `nginx:alpine` | `8080:80`, `8443:443` | `0.5` CPU / `128M` | `tecnm_public` |

### 3.2 Aislamiento de red
- `tecnm_internal`: `driver: bridge`, **`internal: true`**. Aísla a `postgres` y `postgres_replica` de cualquier acceso exterior o salida a Internet.
- `tecnm_public`: `driver: bridge`. Comunica `proxy`, `frontend`, `backend` y `backend-2`.
- `backend` y `backend-2` incluyen `extra_hosts: ["host.docker.internal:host-gateway"]` para comunicarse con `TecNM_LoginControl` en el host cuando corresponda, y comparten el volumen `./src/backend/uploads:/app/uploads` para archivos adjuntos.

### 3.3 Balanceo HA y Terminación TLS (`docker/nginx/reverse-proxy.conf`)
- **Upstream `backend_pool`:**
  - `server backend:5185 max_fails=1 fail_timeout=5s;`
  - `server backend-2:5185 max_fails=1 fail_timeout=5s;`
- **Failover en `/api/` y `/hubs/`:**
  - `proxy_next_upstream error timeout http_502 http_503 http_504;`
  - `proxy_next_upstream_tries 2;` (en `/api/`), `proxy_connect_timeout 2s;`, `proxy_read_timeout 120s;`.
  - Para `/hubs/` (SignalR WebSockets): `access_log off;` (evita registrar el `access_token` de la query en logs), `Upgrade $http_upgrade` y `Connection "upgrade"`.
- **TLS y cabeceras de seguridad:**
  - Puerto `80` redirige `301` a `https://$host:8443$request_uri`.
  - Puerto `443 ssl` con `TLSv1.2 TLSv1.3`, `ssl_ciphers HIGH:!aNULL:!MD5`, certificados montados desde `./docker/nginx/certs` (`residencias.crt`, `residencias.key`).
  - Cabeceras: `Strict-Transport-Security "max-age=31536000; includeSubDomains"`, `X-Frame-Options "SAMEORIGIN"`, `X-Content-Type-Options "nosniff"`, `Referrer-Policy "strict-origin-when-cross-origin"`.
  - `client_max_body_size 20M` en Nginx (`src/backend/Program.cs` configura `MaxRequestBodySize = 30 * 1024 * 1024` y `MultipartBodyLengthLimit = 30 * 1024 * 1024` en Kestrel/FormOptions).
- **Healthcheck (`src/backend/Program.cs`):**
  - Endpoint anónimo `GET /api/v1/health`: prueba `CanConnectAsync` en `AppDbContext` (`primaryDb`) y `AppReadDbContext` (`readReplica`). Responde `200 OK` si el maestro está disponible (`status: "healthy"`) o `503` si falla (`status: "unhealthy"`), incluyendo `instance` (`Environment.MachineName`) y `timestamp`.

---

## 4. PostgreSQL 19 Maestro + Réplica (`AppReadDbContext`) y Auditoría

### 4.1 Replicación Streaming WAL
- **Nodo Maestro (`postgres`):** Arranca con parámetros WAL:
  - `wal_level=replica`
  - `max_wal_senders=5`
  - `max_replication_slots=5`
  - `wal_keep_size=256MB`
  - `hot_standby=on`
  - `docker/postgres/init-replication.sh` agrega reglas `host replication all ... scram-sha-256` en `pg_hba.conf` para `127.0.0.1/32`, `10.0.0.0/8`, `172.16.0.0/12` y `192.168.0.0/16`.
  - Inicialización automática de esquema vía `./docs/database/01_schema_and_essential_seeds.sql:/docker-entrypoint-initdb.d/01-schema.sql:ro`.
- **Nodo Réplica (`postgres_replica`):** Usa `docker/postgres/replica-entrypoint.sh`:
  - Espera `pg_isready` contra `PRIMARY_HOST:PRIMARY_PORT`.
  - Si `PGDATA/PG_VERSION` no existe, ejecuta `pg_basebackup -h ... -p ... -U ... -D "${PGDATA}" -Fp -Xs -P -R`.
  - Arranca el motor con `exec docker-entrypoint.sh postgres -c hot_standby=on`.

### 4.2 Doble `DbContext` en Backend
- **`AppDbContext` (`src/backend/Data/AppDbContext.cs`):**
  - Conectado a `ConnectionStrings:DefaultConnection` (maestro).
  - Configura `Database.AutoTransactionBehavior = AutoTransactionBehavior.Always`.
  - Registra `AuditSessionInterceptor` (`src/backend/Data/AuditSessionInterceptor.cs`).
- **`AppReadDbContext` (`src/backend/Data/AppReadDbContext.cs`):**
  - Hereda de `AppDbContext`, conectado a `ConnectionStrings:ReadReplicaConnection` (con fallback a `DefaultConnection` si no está definido).
  - Configura `Database.AutoTransactionBehavior = AutoTransactionBehavior.Never` y `ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking`.

### 4.3 Auditoría Transaccional y Redacción de Secretos
- `AuditSessionInterceptor` implementa `DbTransactionInterceptor` (`TransactionStarted`/`Async` y `TransactionUsed`/`Async`). En cada transacción autenticada ejecuta `SELECT set_config('app.current_user_id', @userId, true)` (alcance local de transacción, evitando fugas entre conexiones del pool de Npgsql).
- En base de datos, `fn_audit_trigger()` (actualizada en `docs/database/migrations/20261202_redact_audit_secrets.sql`) lee `current_setting('app.current_user_id', true)` y redacta cualquier llave cuyo nombre coincida con `(password|passwd|secret|token|credential|api_key)` reemplazando su valor por `"[REDACTADO]"` antes de insertar en `audit_logs`.

---

## 5. Identidad Federada sin Tabla `users`

Según `docs/specs/propuesta-identidad-requisitos-alumnos.md` y la migración `docs/database/migrations/20261208_federated_identity_3fn_requirements.sql`, **se eliminó la tabla `users`** y toda contraseña local.

```mermaid
sequenceDiagram
    participant U as Usuario (Navegador)
    participant P as Nginx Proxy / Backend
    participant LC as TecNM_LoginControl
    participant DB as PostgreSQL (user_roles / advisors / career_heads / students)

    U->>P: GET /api/v1/auth/central/callback?ticket=<64hex>
    P-->>U: Set-Cookie residencias_central_state + 302 a LoginControl:AuthorizeUrl
    U->>LC: Autenticación institucional (Google/Microsoft)
    LC-->>U: 302 a /api/v1/auth/central/callback?code=...&state=...
    U->>P: GET /api/v1/auth/central/callback?code=...&state=...
    P->>P: Valida state (FixedTimeEquals)
    P->>LC: POST ExchangeUrl (Bearer ApiKey, {moduleId, code})
    LC-->>P: { user: { id, emails, nombres }, session: { id, expiresAt } }
    P->>DB: Resuelve perfil por UUID (user_roles -> career_heads -> advisors -> students)
    P-->>U: Set-Cookie residencias_central_result + 302 /auth/login?central=1
    U->>P: POST /api/v1/auth/central/complete (Sec-Fetch-Site != cross-site)
    P-->>U: 200 OK { token JWT local, usuario, roles, permisos }
```

### 5.1 Flujo y Componentes
1. **`LoginControlController` (`src/backend/Modules/Auth/LoginControlController.cs`):**
   - Ruta base `api/v1/auth/central` con `[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]`.
   - `GET callback`: valida que `AuthorizeUrl` y `ExchangeUrl` usen HTTPS, genera `state` aleatorio de 32 bytes (64 hex) en cookie `HttpOnly` (`residencias_central_state`, `SameSite=Lax`, `MaxAge=2m`). Al recibir `code` y `state`, compara en tiempo constante (`CryptographicOperations.FixedTimeEquals`) e intercambia el código con `HttpClient("LoginControl")`.
   - `HttpClient("LoginControl")` (`src/backend/Program.cs`): deshabilita redirecciones (`AllowAutoRedirect = false`) y soporta *certificate pinning* SHA-256 mediante `LoginControl:CertificateSha256` verificando vigencia temporal del certificado.
   - El resultado del login se almacena 2 minutos en `IMemoryCache` (`central-result:<id>`) y se entrega al SPA mediante `POST complete` (que bloquea peticiones `Sec-Fetch-Site: cross-site` con `403`).
2. **Resolución de perfiles (`AuthService.CentralStudentLoginAsync`, `src/backend/Modules/Auth/AuthService.cs`):**
   - Busca exclusivamente por `LoginControlUserId` (`UUID`) siguiendo esta prioridad:
     1. `user_roles` (`UserRoleAssignment`): roles administrativos/staff (`admin`, `coordinator`, `department_head`, `vinculacion`, `director`, `academic`, etc.).
     2. `career_heads` (`CareerHead`): Jefes de Carrera (`career_id`, `employee_code`, `full_name`).
     3. `advisors` (`Advisor`): Asesores internos/externos (`department_id`, `advisor_type`, `employee_code`, `full_name`).
     4. `students` (`Student`): Estudiantes (`control_number`, `career_id`, requisitos 3FN y bloqueos `student_blocks`).
   - Los perfiles existentes requieren que un administrador asigne el UUID de LoginControl antes del acceso. El correo no vincula identidades. Los alumnos nuevos pueden registrar un perfil con el UUID central; si ya existe un expediente con el mismo correo, se rechaza el alta automática. El nombre puede sincronizarse desde LoginControl.
3. **Validación continua de sesión (`CentralSessionValidator`, `src/backend/Modules/Auth/CentralSessionValidator.cs`):**
   - Invocado en `JwtBearerEvents.OnTokenValidated` en cada petición HTTP autenticada.
   - Verifica claims `central_user_id`, `central_session_id`, `central_session_expires_at` y realiza `POST /api/modules/validate-session` contra `LoginControl` (timeout de 5 s; válido únicamente con `204 NoContent`).
4. **RBAC (`RequirePermissionAttribute`, `src/backend/Modules/Auth/RequirePermissionAttribute.cs`):**
   - Permite bypass si `isAdmin == "true"` o rol `admin`, y evalúa coincidencia exacta o jerárquica por prefijo (`Permission.StartsWith(c.Value + ".")`).

---

## 6. Requisitos en 3FN e Interoperabilidad B2B (`ExternalRequirementsService`)

### 6.1 Esquema Normalizado (3FN)
Implementado en `eligibility_requirements` y `student_requirement_statuses` (`src/backend/Modules/Students/EligibilityRequirement.cs`, `StudentRequirementStatus.cs`):
- **`eligibility_requirements`:** Catálogo con códigos `SOCIAL_SERVICE`, `COMPLEMENTARY_ACTIVITIES`, `NO_SPECIAL_COURSES`, `REQUIRED_SEMESTER`.
- **`student_requirement_statuses`:** Relación única `(student_id, requirement_id)` con `is_met`, `source` (`'manual' | 'excel' | 'external_api'`), `verified_at`, `verified_by_email` y `notes`.
- La entidad `Student` expone propiedades calculadas (`[NotMapped]`): `HasSocialService`, `HasComplementaryActivities`, `HasSpecialRequirements`, `HasRequiredSemester`.

### 6.2 Cliente B2B `ExternalRequirementsService` (`src/backend/Modules/Students/ExternalRequirementsService.cs`)
- Usa `HttpClient("ExternalModules")` (timeout de 5 segundos configurado en `src/backend/Program.cs`).
- Mapea los 4 códigos a secciones de configuración:
  - `SOCIAL_SERVICE` -> `ExternalModules:SocialService`
  - `COMPLEMENTARY_ACTIVITIES` -> `ExternalModules:ComplementaryActivities`
  - `NO_SPECIAL_COURSES` -> `ExternalModules:AcademicControlSpecials`
  - `REQUIRED_SEMESTER` -> `ExternalModules:AcademicControlSemester`
- Envía peticiones servidor-a-servidor `GET <BaseUrl>?controlNumber=<matricula>` con cabecera `Authorization: Bearer <ApiKey>`.
- Espera `{ met: bool, updatedAt: DateTimeOffset? }`. Si un módulo externo no está configurado, responde HTTP != 2xx o falla la red, registra advertencia y **conserva el último estado verificado local** (`manual` o `excel`).

---

## 7. Tiempo Real (SignalR) y Documentación OpenAPI 3.0

### 7.1 SignalR (`NotificationHub` y `ConnectionSessionMonitor`)
- **Endpoint:** `/hubs/notifications` (`src/backend/Modules/Notifications/NotificationHub.cs`), protegido con `[Authorize]` y `CloseOnAuthenticationExpiration = true` en `src/backend/Program.cs`.
- **Autenticación WebSocket:** `JwtBearerEvents.OnMessageReceived` extrae `access_token` de la query string únicamente cuando la ruta inicia con `/hubs`.
- **Grupos:** Al conectar, agrega la conexión a `user:{userId}` y `role:{role}` por cada rol del usuario.
- **Monitoreo de sesión activa:** `ConnectionSessionMonitor.RunAsync` (`src/backend/Modules/Notifications/ConnectionSessionMonitor.cs`) ejecuta `CentralSessionValidator.IsValidAsync` cada **30 segundos**; si la sesión central expira o se revoca, invoca `Context.Abort()`.
- **Cliente Frontend:** `src/frontend/src/services/notificationHub.js` implementa el protocolo JSON de SignalR (`{"protocol":"json","version":1}\x1e`), maneja pings (`type: 6`), eventos `ReceiveNotification` (`type: 1`) y reconexión automática cada 5 segundos.

### 7.2 OpenAPI 3.0.3 y Visor `/api/docs` (`src/backend/Program.cs`)
- **`GET /api/v1/openapi.json` (`.AllowAnonymous()`):** Construye dinámicamente el documento `openapi: "3.0.3"` recorriendo `IApiDescriptionGroupCollectionProvider`, extrayendo rutas, métodos HTTP, parámetros de ruta/query, cuerpos JSON y esquema de seguridad `Bearer` JWT.
- **`GET /api/docs` (`.AllowAnonymous()`):** Sirve un visor HTML autocontenido con filtro por ruta/controlador y campo opcional para Bearer JWT que consume `/api/v1/openapi.json`.

---

## 8. Búsqueda Global y 10 Vistas SQL (`vw_search_*`)

El módulo `Searches` (`src/backend/Modules/Searches/`) centraliza las búsquedas paginadas de tablas mediante `SearchesController` (`/api/v1/searches/sources` y `POST /api/v1/searches/filter-paged`), `SearchRegistry` y `SearchService`.

### 8.1 Las 10 Vistas SQL
Definidas en `SearchService.EnsureViewsExistAsync` (`src/backend/Modules/Searches/SearchService.cs`) y en `docs/database/migrations/20261207_global_search_table_views.sql`:

| Clave (`SourceKey`) | Vista SQL | Descripción / Origen Principal |
| :--- | :--- | :--- |
| `USERS` | `vw_search_users` | Agrega `user_roles` + `roles` con `students`/`advisors`/`career_heads`/`careers` por email |
| `STUDENTS` | `vw_search_students` | Padrón de `students` con nombre completo concatenado y `career_id` |
| `ADVISORS` | `vw_search_advisors` | `advisors` con conteo calculado `assigned_students_count` |
| `PROJECTS` | `vw_search_projects` | `projects` unidos a `students`, `advisors` y `companies` (excluye `status = 'draft'`) |
| `COMPANIES` | `vw_search_companies` | Catálogo de `companies` (RFC, sector, contacto) |
| `CAREERS` | `vw_search_careers` | Catálogo de `careers` (`code`, `acronym`, `name`) |
| `ROLES` | `vw_search_roles` | Catálogo de `roles` RBAC |
| `OFFICIAL_TEMPLATES` | `vw_search_official_templates` | Formatos oficiales (`official_templates`) |
| `DOCUMENTS` | `vw_search_documents` | `documents` unidos a `projects` y `students` |
| `NOTIFICATIONS` | `vw_search_notifications` | Avisos y notificaciones (`notifications`) |

### 8.2 Controles de Seguridad en `SearchService`
- **Lista blanca de fuentes y columnas:** `SearchRegistry` valida `SourceKey`, columnas buscables (`IsSearchable`) y columna de ordenamiento (`SortColumn`), evitando inyección SQL en identificadores.
- **Consultas parametrizadas y paginación acotada:** `PageSize` se restringe con `Math.Clamp(request.PageSize, 1, 50)` y los patrones de búsqueda (`StartsWith`, `EndsWith`, `Exact`, `Contains`) se envían vía `@searchPattern`.
- **Aislamiento RBAC:** `Student` solo accede a `COMPANIES` y `OFFICIAL_TEMPLATES`; `Advisor` se limita a `PROJECTS`, `DOCUMENTS`, `COMPANIES` y `OFFICIAL_TEMPLATES` filtrados por su ámbito asignado.

---

## 9. Desglose de Módulos Backend y Frontend

### 9.1 Backend (`src/backend/Modules/` y `src/backend/Core/`)
- **`Core/`:** `BaseEntity`, `Result<T>`, `PaginatedResult<T>`, `PaginationQuery`, `QueryableExtensions`, `CurrentUserService`, `JwtSettings`, `JwtSecretPolicy`, `InstitutionalEmail`, `StringSanitizer`, `ExcelHelper`, `PdfExportService`, `PresentationLetterPdfService`, `ProjectPdfService`, `EmailVerification/` (`EmailVerificationService`), `Notifications/` (`EmailQueue`, `EmailTemplateService`, `EmailBackgroundWorker`, `SmtpOptions`), `Settings/` (`SystemSetting`, `SystemSettingService`, `SystemSettingsController`, `InstitutionalEmailOptions`).
- **`Modules/Auth/`:** `LoginControlController`, `CentralSessionValidator`, `AuthController`, `AuthService`, `AuthRepository`, `RolesController`, `RoleService`, `RoleRepository`, `RequirePermissionAttribute`, `CareerHeadAdvisorRemediation`, entidades `Role`, `Module`, `Permission`, `RolePermission`, `UserRoleAssignment`, `UserCareer`, `CareerHead`.
- **`Modules/Students/`:** `StudentsController`, `StudentService`, `StudentRepository`, `ExternalRequirementsService`, entidades `Student`, `EligibilityRequirement`, `StudentRequirementStatus`, `StudentBlock`.
- **`Modules/Advisors/`:** `AdvisorsController`, `AdvisorService`, `AdvisorRepository`, entidades `Advisor`, `AdvisorDepartment`, `AdvisorType`.
- **`Modules/Careers/`:** `CareersController`, `CareerService`, `CareerRepository`, entidad `Career`.
- **`Modules/Companies/`:** `CompaniesController`, `CompanyService`, `CompanyRepository`, entidades `Company`, `CompanyAgreement`, `AgreementCompany`.
- **`Modules/Projects/`:** `ProjectsController`, `ProjectService`, `ProjectRepository`, `AccreditationRemediation`, `SolicitudRemediation`, entidades `Project`, `ProjectObjective`, `ProjectStatus`.
- **`Modules/Activities/`:** `ActivitiesController`, `ActivityService`, `ActivityRepository`, entidades `WeeklyActivity`, `WeeklyProgress`.
- **`Modules/Evaluations/`:** `EvaluationsController`, `EvaluationService`, `EvaluationRepository`, entidades `Evaluation`, `AdvisorySession`.
- **`Modules/Documents/`:** `DocumentsController`, `DocumentService`, `DocumentRepository`, entidades `Document`, `DocumentType`, `DocumentStatus`.
- **`Modules/OfficialTemplates/`:** `OfficialTemplatesController`, `OfficialTemplateService`, `OfficialTemplateRepository`, entidades `OfficialTemplate`, `OfficialTemplateVersion`.
- **`Modules/Notifications/`:** `NotificationsController`, `NotificationService`, `NotificationRepository`, `NotificationHub`, `ConnectionSessionMonitor`, entidades `Notification`, `UserNotificationRead`.
- **`Modules/Admin/`:** `AdminController`, `DashboardMetricsService`, `ReportGeneratorService`.
- **`Modules/Searches/`:** `SearchesController`, `SearchService`, `SearchRegistry`.

### 9.2 Frontend (`src/frontend/src/`)
- **Núcleo (`app/`, `stores/`, `services/`, `composables/`):**
  - `src/app/layouts/MainLayout.vue` y `mainLayout.config.ts`
  - `src/app/router/index.js`
  - `src/stores/auth.js` (Pinia: decodificación de expiración JWT en `sessionStorage`, roles y permisos)
  - `src/services/api.js` (Axios con `baseURL: '/api'`, inyección Bearer, manejo de 401 y `getUploadErrorMessage` saneado)
  - `src/services/notificationHub.js`
  - `src/composables/`: `useAudit.js`, `useConfirm.js`, `useGlobalSearch.js`, `useTableSort.js`
- **Vistas por módulo (`src/frontend/src/modules/`):**
  - `auth/views/LoginView.vue`
  - `dashboard/views/DashboardView.vue`
  - `students/views/`: `StudentsView.vue`, `StudentProfileView.vue`
  - `advisors/views/`: `AdvisorsView.vue`, `AdvisorAssignmentView.vue`
  - `companies/views/CompaniesView.vue`
  - `projects/views/`: `ProposalView.vue`, `ReviewView.vue`
  - `activities/views/ScheduleView.vue`
  - `evaluations/views/`: `AdvisorySessionsView.vue`, `GradingView.vue`, `TrackingTimelineView.vue`
  - `documents/views/DocumentsView.vue`
  - `templates/views/OfficialTemplatesView.vue`
  - `notifications/views/BroadcastNotificationsView.vue`
  - `admin/views/`: `CareersView.vue`, `CoordinatorDocumentDeadlines.vue`, `ReportsView.vue`, `RolesView.vue`, `StudentFormatReviewView.vue`, `SystemSettingsView.vue`

---

## 10. Guardas de Seguridad y Scripts Operativos

### 10.1 Guardas de Seguridad en Código e Infraestructura
- **`JwtSecretPolicy` (`src/backend/Core/JwtSecretPolicy.cs`):** Impide el arranque en `src/backend/Program.cs` si `Jwt:Secret` tiene menos de 32 bytes UTF-8 o coincide con secretos de ejemplo conocidos.
- **`InstitutionalEmail` (`src/backend/Core/InstitutionalEmail.cs`):** Valida dominios institucionales permitidos (`@monclova.tecnm.mx`, `@tecnm.mx` o configurados en `InstitutionalEmailOptions`).
- **Protección de secretos en scripts (`scripts/test-secret-guards.py`):** Verifica que `database/scripts/setup-local-postgres.sh` y `database/scripts/setup-replication.sh` fallen inmediatamente si faltan `DB_PASSWORD` o `REPL_PASSWORD`, y que no sobrescriban contraseñas de roles PostgreSQL existentes.
- **Aislamiento de puertos y red (`scripts/test-compose-network.py`):** Valida `docker compose config` asegurando que los 6 servicios publiquen únicamente en `127.0.0.1` y que `tecnm_internal` sea `internal: true`.
- **Redacción de auditoría (`docs/database/migrations/20261202_redact_audit_secrets.sql`):** Enmascara llaves sensibles en `audit_logs` con `"[REDACTADO]"`.

### 10.2 Scripts Operativos y de Verificación
- **Base de datos (`database/scripts/`):**
  - `setup-local-postgres.sh`: Provisiona PostgreSQL nativo (puerto `5439`, rol, BD y esquemas).
  - `setup-replication.sh`: Configura rol de replicación y streaming en PostgreSQL nativo.
  - `backup-db.sh`: Respaldo completo lógico (`pg_dump --clean --if-exists | gzip`) con escritura atómica (`umask 077`, `mktemp`), verificación `gzip -t` y retención de 14 días (modo `--docker` o `--local`).
  - `backup-incremental.sh`: Copia física completa diaria con `pg_switch_wal()` y `pg_basebackup -Ft -z -Xs`; pese al nombre histórico, no produce deltas.
  - `restore-db.sh`: Restauración controlada de `.sql`, `.sql.gz` o `.dump` (`PGDMP`) con validación previa de integridad.
  - `attachments-backup.py`: Empaquetado y restauración segura de adjuntos (`src/backend/uploads/`) validando contra *path traversal* y enlaces simbólicos.
  - `import_students_from_pdf.py`: Utilidad de importación de alumnos desde PDF.
- **Operación y observabilidad (`scripts/` y raíz):**
  - `scripts/generate-tls-certs.sh`: Genera certificado autofirmado RSA 2048 con SAN en `docker/nginx/certs/`.
  - `scripts/install-backup-cron.sh`: Instala (soporta `--dry-run`) respaldo SQL semanal, copia física diaria con WAL y mantenimiento mensual de particiones.
  - `scripts/measure-http.py`: Mide disponibilidad puntual y latencia `p95` sobre URLs GET de solo lectura.
  - `scripts/monitor-resources.py`: Recolecta uso de disco, salud HTTPS (`/api/v1/health`) y `docker stats --no-stream` de contenedores `residencia-v2-*`.
  - `deploy-server.sh` y `update-server.sh`: Despliegue inicial y actualización segura en producción con respaldo preventivo.
  - `control.sh` / `control.ps1`: Panel CLI de administración local/servidor.
  - Suite de pruebas operativas en `scripts/`: `test-attachments-backup.py`, `test-audit-npgsql-pool.py`, `test-audit-partitioning.py`, `test-audit-redaction.py`, `test-audit-transaction-scope.py`, `test-backup.py`, `test-compose-network.py`, `test-measure-http.py`, `test-migration-failure.py`, `test-pg18-backup-and-replica.py`, `test-remove-user-passwords.py`, `test-restore.py`, `test-secret-guards.py`.
