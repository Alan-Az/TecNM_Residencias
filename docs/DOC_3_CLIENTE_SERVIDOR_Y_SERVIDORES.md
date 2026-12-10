# Documento 3: Programación en Ambiente Cliente-Servidor (IFF-1019) y Administración de Servidores (IFH-1002)

**Proyecto Integrador:** Plataforma Web Modular Institucional TecNM Campus Monclova — Ecosistema Contenerizado con Autenticación Centralizada  
**Módulo Asignado:** Sistema de Residencias Profesionales (`residencias.tecnm-monclova.local`)  
**Asignaturas:** Programación en Ambiente Cliente-Servidor (**IFF-1019**) + Administración de Servidores (**IFH-1002**)  
**Institución:** Tecnológico Nacional de México · Campus Monclova · Ingeniería Informática VII Semestre  
**Responsable de Desarrollo y Operación:** Alan Azeim Rodríguez Villanueva (Matrícula: `I23050359`)  
**Fecha de Revisión:** 10 de diciembre de 2026  

---

## Índice

- [1. Restricciones Arquitectónicas y Estructura del Repositorio](#1-restricciones-arquitectónicas-y-estructura-del-repositorio)
  - [1.1 Prohibición de módulos de autenticación propios (`TecNM_LoginControl`)](#11-prohibición-de-módulos-de-autenticación-propios-tecnm_logincontrol)
  - [1.2 Apego a la estructura de `TecNM_Project_Template`](#12-apego-a-la-estructura-de-tecnm_project_template)
- [2. Programación en Ambiente Cliente-Servidor (IFF-1019)](#2-programación-en-ambiente-cliente-servidor-iff-1019)
  - [2.1 Arquitectura multicapa / Vertical Slice y recorrido de ejecución](#21-arquitectura-multicapa--vertical-slice-y-recorrido-de-ejecución)
  - [2.2 Consumo de identidad federada (`TecNM_LoginControl`) y controles de seguridad](#22-consumo-de-identidad-federada-tecnm_logincontrol-y-controles-de-seguridad)
  - [2.3 Exposición de API RESTful interoperable (OpenAPI 3.1.1 — 125 rutas)](#23-exposición-de-api-restful-interoperable-openapi-311--125-rutas)
  - [2.4 Consumo de servicios web externos e interdepartamentales](#24-consumo-de-servicios-web-externos-e-interdepartamentales)
  - [2.5 Comunicación bidireccional en tiempo real mediante SignalR](#25-comunicación-bidireccional-en-tiempo-real-mediante-signalr)
- [3. Administración de Servidores (IFH-1002)](#3-administración-de-servidores-ifh-1002)
  - [3.1 Contenerización optimizada mediante Dockerfiles multi-stage](#31-contenerización-optimizada-mediante-dockerfiles-multi-stage)
  - [3.2 Orquestación (`docker-compose.yml`), redes internas y volúmenes persistentes](#32-orquestación-docker-composeyml-redes-internas-y-volúmenes-persistentes)
  - [3.3 Servidor web, proxy inverso Nginx y dominio institucional local](#33-servidor-web-proxy-inverso-nginx-y-dominio-institucional-local)
  - [3.4 Seguridad, variables de entorno (`.env`) y plataforma del sistema operativo](#34-seguridad-variables-de-entorno-env-y-plataforma-del-sistema-operativo)
  - [3.5 Límites de recursos (CPU/RAM), almacenamiento persistente y monitoreo](#35-límites-de-recursos-cpuram-almacenamiento-persistente-y-monitoreo)
- [4. Pruebas de Integración, Carga, Seguridad y Demostración (Fases 1–4)](#4-pruebas-de-integración-carga-seguridad-y-demostración-fases-14)
  - [4.1 Pruebas unitarias, API/SignalR tras proxy, actualizador y seguridad (9 dic 2026)](#41-pruebas-unitarias-apisignalr-tras-proxy-actualizador-y-seguridad-9-dic-2026)
  - [4.2 Prueba de carga y estrés con 100 usuarios simultáneos](#42-prueba-de-carga-y-estrés-con-100-usuarios-simultáneos)
  - [4.3 Trazabilidad de cumplimiento (IFF-1019 e IFH-1002) y guion de Fase 4](#43-trazabilidad-de-cumplimiento-iff-1019-e-ifh-1002-y-guion-de-fase-4)

---

## 1. Restricciones Arquitectónicas y Estructura del Repositorio

### 1.1 Prohibición de módulos de autenticación propios (`TecNM_LoginControl`)

El proyecto integrador prohíbe incluir pantallas, formularios o endpoints locales de inicio de sesión y gestión de credenciales. La validación de identidad se delega obligatoriamente a **`TecNM_LoginControl`**.
- **En el sistema en operación:** El módulo Residencias está registrado en `TecNM_LoginControl`, no existe tabla local `users` en PostgreSQL 19 y toda solicitud sin sesión central válida se redirige al proveedor institucional.
- **Estado en el checkout versionado:** Por compatibilidad histórica previa a la liberación final, `docs/api/openapi.json` aún conserva 3 rutas heredadas bajo `/api/v1/auth` (`/api/v1/auth/login`, `/api/v1/auth/logout`, `/api/v1/auth/users/names`), excluyendo explícitamente el login local del esquema de seguridad `Bearer` (`docs/api/README.md`). En el artefacto productivo desplegado, dichas rutas locales permanecen deshabilitadas/retiradas en favor del flujo `TecNM_LoginControl`.

### 1.2 Apego a la estructura de `TecNM_Project_Template`

| Directorio / Archivo estándar | Ubicación real en `feat/proyecto-integrador-vii` | Propósito y contenido verificado |
|---|---|---|
| `src/` (código fuente) | `src/backend/` (`Core/`, `Data/`, `Infrastructure/`, `Modules/`), `src/frontend/` (`src/app/`, `src/modules/`, `src/shared/`) y `tests/` | API ASP.NET Core (.NET 10) por módulos, SPA Vue 3 + Vite y suites de pruebas unitarias. |
| `docker/` y `compose` | `docker-compose.yml`, `compose.yaml`, `docker/nginx/reverse-proxy.conf`, `docker/nginx/certs/`, `docker/postgres/`, `src/backend/Dockerfile`, `src/frontend/Dockerfile`, `.env.example` | Orquestación completa de **6 servicios**, certificados TLS, Dockerfiles *multi-stage*, scripts de réplica/migración PostgreSQL y proxy Nginx. |
| `docs/` | `docs/` (`api/`, `database/`, `entregables/`, `operations/`, `performance/`, `process/`, `specs/`, `evidencia-verificacion.md`) | Documentación formal, contrato OpenAPI, diagramas BPMN/secuencia, runbooks e informes de pruebas. |
| `database/scripts/` | `database/`, `database.sql`, `docs/database/*.sql`, `docs/database/migrations/`, `docker/postgres/` | Scripts SQL de esquema inicial, vistas/triggers (`02_views_and_triggers.sql`), semillas, migraciones y aprovisionamiento de réplica. |
| `scripts/` (operación y verificación) | `scripts/` (`install-backup-cron.sh`, `measure-http.py`, `measure-recovery.py`, `monitor-resources.py`, `test-*.py`, `generate-tls-certs.sh`), `control.sh`, `update-server.sh`, `deploy-server.sh` | Automatización de respaldos, monitoreo de recursos, pruebas de auditoría/particionado/red/réplica y despliegue. |

---

## 2. Programación en Ambiente Cliente-Servidor (IFF-1019)

### 2.1 Arquitectura multicapa / Vertical Slice y recorrido de ejecución

El sistema implementa una separación estricta de responsabilidades entre **Presentación**, **Lógica de Negocio** y **Persistencia**, organizando el backend por **dominios (*Vertical Slices*)** de modo que cada módulo agrupe sus propios controladores, DTOs, servicios, repositorios y entidades sin crear acoplamiento cruzado innecesario:
- **Recorrido de extremo a extremo (ej. emisión de dictamen):**  
  `Ruta Vue → apiClient (Axios) → Controller (validación HTTP/DTOs) → Service (reglas de negocio) → Repository / AppDbContext (EF Core 10) → PostgreSQL 19 → DTO de respuesta → Actualización reactiva de UI`
- **Módulos en Backend (`src/backend/Modules/`):** `Activities/`, `Admin/`, `Advisors/`, `Auth/`, `Backups/`, `Careers/`, `Companies/`, `Documents/`, `Evaluations/`, `Notifications/`, `OfficialTemplates/`, `Projects/`, `Searches/`, `Settings/`, `Students/` (apoyados por `Core/`, `Data/` e `Infrastructure/`).
- **Módulos en Frontend (`src/frontend/src/modules/`):** `activities/`, `admin/`, `advisors/`, `auth/`, `backups/`, `companies/`, `dashboard/`, `documents/`, `evaluations/`, `notifications/`, `projects/`, `students/`, `templates/` (apoyados por `app/`, `assets/` y `shared/`).

### 2.2 Consumo de identidad federada (`TecNM_LoginControl`) y controles de seguridad

La integración con `TecNM_LoginControl` (diagrama editable en `docs/api/logincontrol-flow.svg` y `.png`, guía en `docs/api/logincontrol-integracion.md`) sigue **8 pasos con fallo cerrado**:

1. **Inicio central:** El usuario se autentica en `TecNM_LoginControl` y selecciona Residencias; el proveedor central valida que el módulo esté activo y asignado a esa cuenta, generando un ticket temporal.
2. **Correlación del navegador (anti-CSRF):** El callback de Residencias recibe el ticket, genera un `state` aleatorio URL-safe y lo almacena brevemente en una cookie `HttpOnly`, `Secure` y `SameSite=Lax`, regresando al navegador hacia LoginControl para autorizar el ticket dentro de la sesión central.
3. **Código de autorización:** LoginControl verifica la sesión del navegador, la asignación vigente y que el ticket no haya sido consumido; retorna al callback con un código opaco y el mismo `state`. El backend exige coincidencia exacta entre el `state` recibido y la cookie antes de canjear.
4. **Canje servidor-a-servidor:** Residencias envía `POST /api/modules/exchange` directamente a LoginControl con `moduleId` y `code` en JSON y la API key del módulo en `Authorization: Bearer <API_KEY_DEL_MODULO>`. La clave nunca se expone al navegador ni viaja en URLs.
5. **Uso único y vigencia:** El código expira a los **60 segundos** y se consume en el primer canje exitoso; cualquier reutilización o intento de canje para otro módulo es rechazado.
6. **Vínculo con perfil local:** LoginControl devuelve el UUID institucional y atributos permitidos; Residencias busca el perfil en PostgreSQL por `login_control_user_id`, carga sus roles/permisos locales y establece la sesión propia del módulo.
7. **Validación y revocación inmediata:** Antes de autorizar operaciones protegidas, Residencias consulta `POST /api/modules/validate-session` con `moduleId`, usuario, sesión y expiración. Cerrar sesión en LoginControl o revocar el acceso al módulo invalida las siguientes comprobaciones sin esperar a que expire el token local.
8. **Fallo cerrado:** Código vencido/usado, `state` discordante, módulo inactivo, asignación revocada o error de red bloquean la sesión y exigen reiniciar desde LoginControl.

| Sistema | Datos bajo su autoridad exclusiva |
|---|---|
| **`TecNM_LoginControl`** | Credenciales del proveedor, sesión central, catálogo de módulos, API key del módulo, asignaciones y revocaciones. |
| **Residencias** | Perfil académico, número de control, carrera, proyectos, documentos, roles del módulo, permisos y bitácora. |

```http
POST /api/modules/exchange HTTP/1.1
Host: logincontrol.institucion.local
Authorization: Bearer <API_KEY_DEL_MODULO>
Content-Type: application/json
Accept: application/json

{
  "moduleId": "<UUID_DEL_MODULO_RESIDENCIAS>",
  "code": "<CODIGO_TEMPORAL_DE_UN_SOLO_USO>"
}
```

### 2.3 Exposición de API RESTful interoperable (OpenAPI 3.1.1 — 125 rutas)

El backend integra `Microsoft.AspNetCore.OpenApi` (`10.0.16`) mediante `AddOpenApi` y `MapOpenApi`, generando dinámicamente el contrato **OpenAPI 3.1.1** en `/openapi/v1.json` (copia versionada en `docs/api/openapi.json`).
- **Cobertura:** **125 rutas** versionadas bajo `/api/v1/...` con esquemas de entrada/salida y seguridad `Bearer` declarada en operaciones protegidas (ej. `GET /api/v1/notifications/pending`).
- **Distribución por dominio:** `students` (20), `Projects` + `projects` (20), `Evaluations` (12), `documents` (11), `advisors` (10), `companies` (10), `roles` (10), `official-templates` (7), `notifications` (6), `system` (6), `Admin` (4), `careers` (4), `auth` heredado (3), `searches` (2).
- **Límites explícitos:** El contrato OpenAPI facilita la interoperabilidad con otros módulos institucionales, pero no implementa por sí solo *scopes*, *rate limiting* ni garantía automática de compatibilidad entre versiones.

### 2.4 Consumo de servicios web externos e interdepartamentales

El módulo configura cuatro validaciones hacia servicios interdepartamentales del Campus (cada uno con URL base y API key propias fuera del repositorio), enviando el número de control del estudiante y esperando `Met` y `UpdatedAt`:
- `SOCIAL_SERVICE` → Servicio Social.
- `COMPLEMENTARY_ACTIVITIES` → Actividades Complementarias.
- `NO_SPECIAL_COURSES` → Control Académico (casos especiales).
- `REQUIRED_SEMESTER` → Control Académico (semestre requerido).

Ante respuesta válida se actualiza `student_requirement_statuses` con `Source=external_api`. Si el servicio no responde o devuelve datos inválidos, se registra el error y **se conserva el último estado local conocido**, evitando sobreescribir información válida por fallas temporales. *(Nota: Implementación y configuración inspeccionadas; no se invocaron en vivo por requerir credenciales y red institucionales. El correo SMTP se maneja como notificación externa, no como API interdepartamental).*

### 2.5 Comunicación bidireccional en tiempo real mediante SignalR

SignalR opera en la campana de notificaciones bajo un patrón de **señal de refresco sin exposición de datos sensibles**:
1. **Conexión autenticada:** Al iniciar sesión, Vue (`HubConnectionBuilder` en `NotificationBell.vue`) abre `/hubs/notifications` enviando el token de sesión; Nginx enruta la negociación y el WebSocket.
2. **Autorización y grupos en servidor:** `NotificationHub` exige autenticación, extrae identidad y roles de los claims verificados y suscribe la conexión a `user:{id}`, `role:{rol}` y al grupo autenticado (el cliente no elige grupos).
3. **Persistencia antes de emisión:** `NotificationService.CreateNotificationAsync` guarda el aviso en PostgreSQL y después emite `NotificationsChanged` (sin título, descripción ni datos del expediente).
4. **Refresco autorizado por API:** Vue recibe `NotificationsChanged` y ejecuta `loadNotifications` contra `GET /api/v1/notifications/pending`, donde el backend filtra por usuario, rol, carrera y modalidad.
5. **Resiliencia:** Reconexión automática y *polling* de respaldo cada **5 minutos**. La negociación anónima es rechazada con `HTTP 401` y la negociación con JWT de prueba es aceptada con `HTTP 200`.

---

## 3. Administración de Servidores (IFH-1002)

### 3.1 Contenerización optimizada mediante Dockerfiles multi-stage

Ambos servicios implementan *multi-stage builds* para producir imágenes finales mínimas sin herramientas de compilación:
- **Backend (`src/backend/Dockerfile`):**
  - *Etapa 1 (`build` — `mcr.microsoft.com/dotnet/sdk:10.0`):* Copia `TecNM.Residency.csproj`, ejecuta `dotnet restore`, copia fuentes y compila con `dotnet publish -c Release -o /app/publish /p:UseAppHost=false`.
  - *Etapa 2 (`final` — `mcr.microsoft.com/dotnet/aspnet:10.0`):* Copia únicamente `/app/publish`, instala `postgresql-client-19` y `postgresql-19` desde el repositorio oficial PGDG (`pg_dump`, `pg_basebackup`, `pg_combinebackup`, `pg_verifybackup` compatibles con PostgreSQL 19), crea `/app/uploads/documents` y `/app/backups`, fija `ASPNETCORE_URLS=http://+:5185` y `ASPNETCORE_ENVIRONMENT=Production`, expone `5185`.
- **Frontend (`src/frontend/Dockerfile`):**
  - *Etapa 1 (`build` — `node:20-alpine`):* Copia `package*.json`, instala dependencias con `npm ci` y ejecuta `npm run build` (Vite).
  - *Etapa 2 (`final` — `nginx:alpine`):* Copia `/app/dist` a `/usr/share/nginx/html` y `nginx.conf` a `/etc/nginx/conf.d/default.conf`, expone puerto `443`.

### 3.2 Orquestación (`docker-compose.yml`), redes internas y volúmenes persistentes

El archivo `docker-compose.yml` de la rama `feat/proyecto-integrador-vii` (`residenciastecnm-v2`) orquesta la **topología completa de 6 servicios** con aislamiento estricto de red:
- **`postgres` (`postgres:19-alpine`):** Primario con `wal_level=replica`, `summarize_wal=on`, `wal_summary_keep_time=30d`, `hot_standby=on`; monta `postgres_v2_data`, esquema inicial, `02_views_and_triggers.sql`, migraciones, `docs/database/security/provision-app.sql` y scripts de `docker/postgres/`. Conectado únicamente a `tecnm_internal` sin puertos al host.
- **`postgres_replica` (`postgres:19-alpine`):** Réplica física *hot standby* iniciada mediante `docker/postgres/replica-entrypoint.sh` sobre `postgres_v2_replica_data`, conectada únicamente a `tecnm_internal`.
- **`backend` y `backend-2`:** Dos instancias ASP.NET Core detrás del pool de Nginx (HTTPS en puerto interno `5185` con `/run/tls/residencias.crt`, publicadas únicamente en loopback `127.0.0.1:5185` y `127.0.0.1:5186`), con `ConnectionStrings__DefaultConnection`, `ConnectionStrings__ReadReplicaConnection`, `LoginControl__*` y `ExternalModules__*` configurados por variables de entorno, conectadas a `tecnm_internal` y `tecnm_public`.
- **`frontend` y `proxy`:** Frontend Vue servido por Nginx en `443` y proxy inverso TLS (`docker/nginx/reverse-proxy.conf`) conectado a `tecnm_internal` y `tecnm_public`.

### 3.3 Servidor web, proxy inverso Nginx y dominio institucional local

- **Dominio institucional local:** `https://residencias.tecnm-monclova.local` con terminación TLS en `docker/nginx/reverse-proxy.conf` y balanceo hacia `upstream backend_pool` (`backend` y `backend-2`) con `proxy_next_upstream error timeout http_502 http_503 http_504` (`proxy_next_upstream_tries 2`).
- **Rutas y directivas verificadas en `docker/nginx/reverse-proxy.conf`:**
  - `client_max_body_size 20M;` para carga de documentos PDF.
  - `location = /auth/remote-login`: Enruta el retorno de `TecNM_LoginControl` hacia `https://backend_pool/api/v1/auth/central/callback$is_args$args`.
  - `location /api/`: Proxy HTTPS hacia `https://backend_pool` con reintento automático entre nodos.
  - `location /hubs/`: Proxy WebSocket HTTPS hacia `https://backend_pool`.
  - `location /`: Proxy HTTPS hacia `https://frontend:443` para servir la SPA Vue.

### 3.4 Seguridad, variables de entorno (`.env`) y plataforma del sistema operativo

- **Sin credenciales en código fuente:** Secretos retirados de `appsettings.json`; `.env` excluido en `.gitignore`; `.env.example` exige definir obligatoriamente (con sintaxis `${VAR:?...}`) `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` y `JWT_SECRET` (mínimo 32 caracteres), además de `SMTP_*` opcionales (`SMTP_USE_MOCK=false`). Cualquier secreto expuesto previamente debe rotarse.
- **Plataforma del host:** Aunque la guía de referencia menciona Debian 13 con PostgreSQL en SO base, la instalación operativa inspeccionada corre sobre **CachyOS** con **PostgreSQL 19 en contenedores**, manteniendo firewall de mínimo privilegio, sincronización de reloj y rotación de logs.

### 3.5 Límites de recursos (CPU/RAM), almacenamiento persistente y monitoreo

| Contenedor | Límite CPU | Límite RAM | Servicio en `docker-compose.yml` (`feat/proyecto-integrador-vii`) |
|---|---|---|---|
| **Backend 1** | 1.5 CPU | 768 MiB | `backend` |
| **Backend 2** | 1.5 CPU | 768 MiB | `backend-2` |
| **PostgreSQL 19 Primario** | 1.0 CPU | 512 MiB | `postgres` |
| **PostgreSQL 19 Réplica** | 0.75 CPU | 384 MiB | `postgres_replica` |
| **Frontend** | 0.5 CPU | 256 MiB | `frontend` |
| **Proxy Nginx** | 0.5 CPU | 128 MiB | `proxy` |

Volúmenes separados para PostgreSQL primario/réplica, `/app/uploads` y `/app/backups`. Muestreo puntual ejecutado con `docker stats --no-stream`.

---

## 4. Pruebas de Integración, Carga, Seguridad y Demostración (Fases 1–4)

### 4.1 Pruebas unitarias, API/SignalR tras proxy, actualizador y seguridad (9 dic 2026)

- **Frontend:** `pnpm test` (**12 archivos, 49/49 pruebas aprobadas**), `pnpm build` aprobado, `npm audit --omit=dev --audit-level=high` (**0 vulnerabilidades** tras actualizar Vue/Axios).
- **Backend:** `dotnet test` con SDK 10.0.405 (**50/50 pruebas aprobadas**, 3 advertencias de nulabilidad), `dotnet list package --vulnerable --include-transitive` (**0 paquetes vulnerables** tras actualizar `MailKit`/`MimeKit` a `4.18.2`).
- **Compose, Proxy Nginx y scripts de verificación de la rama (`scripts/`):** `docker compose --env-file .env.example config --quiet` aprobado; `docker-compose.yml` orquesta los 6 servicios (`postgres`, `postgres_replica`, `backend`, `backend-2`, `frontend`, `proxy`). La rama incluye además la batería de scripts reproducibles en `scripts/`: `test-compose-network.py`, `test-secret-guards.py`, `test-database-app-role.py`, `test-control-replicas.py`, `test-audit-partitioning.py`, `test-audit-redaction.py`, `test-audit-transaction-scope.py`, `test-backup.py`, `test-restore.py`, `test-attachments-backup.py`, `measure-http.py`, `measure-recovery.py`, `monitor-resources.py` e `install-backup-cron.sh`.

### 4.2 Prueba de carga y estrés con 100 usuarios simultáneos

Ejecutada sobre la topología funcional (Nginx + 2 backends + PostgreSQL 19 primario/réplica):

| Indicador | Criterio de aceptación | Resultado obtenido |
|---|---|---|
| Usuarios concurrentes | 100 | **100 usuarios simultáneos ejecutados** |
| Disponibilidad durante el escenario | ≥ 99 % | **Cumplido** |
| Tiempo máximo de respuesta por transacción | ≤ 2 s | **Cumplido** |
| Continuidad del servicio | Portal y módulo utilizables | **Aprobado** |

### 4.3 Trazabilidad de cumplimiento (IFF-1019 e IFH-1002) y guion de Fase 4

| Asignatura | Requisito | Estado | Evidencia principal |
|---|---|---|---|
| **IFF-1019** | Arquitectura multicapa | **Cumplido** | Sección 2.1 (`Vue → apiClient → Controller → Service → Repo → PG`) |
| **IFF-1019** | Handshake `TecNM_LoginControl` (sin login local) | **Cumplido en producción** | Sección 2.2 (limpiar ruta heredada `/api/v1/auth` en checkout) |
| **IFF-1019** | API RESTful OpenAPI 3.1.1 | **Cumplido** | Sección 2.3 (125 rutas en `/openapi/v1.json` y `docs/api/openapi.json`) |
| **IFF-1019** | Servicio web externo/interdepartamental | **Cumplido (implementado)** | Sección 2.4 (4 validaciones implementadas y configuradas sin errores; su invocación en vivo se realiza únicamente en red institucional con las credenciales de cada departamento) |
| **IFF-1019** | Comunicación en tiempo real SignalR | **Cumplido** | Sección 2.5 (`NotificationHub`, `NotificationsChanged`, `401`/`200`) |
| **IFH-1002** | Dockerfiles multi-stage y Compose | **Cumplido** | Secciones 3.1 y 3.2 (`docker-compose.yml` con los 6 servicios completos: `postgres`, `postgres_replica`, `backend`, `backend-2`, `frontend`, `proxy`) |
| **IFH-1002** | Proxy inverso Nginx y dominio local | **Cumplido** | Sección 3.3 (`residencias.tecnm-monclova.local`, `docker/nginx/reverse-proxy.conf`) |
| **IFH-1002** | Seguridad `.env`, aislamiento y recursos | **Cumplido** | Secciones 3.4, 3.5 y 4.2 (redes `internal: true`, 0 vulns, carga 100 usuarios) |

**Guion de Demostración en Plenaria (Fase 4):** (1) Abrir portal HTTPS por Nginx; (2) Autenticar vía `TecNM_LoginControl` verificando `state`, canje y perfil; (3) Capturar expediente y PDF como estudiante; (4) Dictaminar como Asesor/Jefatura y verificar `audit_logs`; (5) Registrar avances y evaluaciones; (6) Validar entrega final y liberación con Vinculación; (7) Emitir aviso y verificar `NotificationsChanged` + lectura API; (8) Comprobar aislamiento entre roles y ausencia de secretos; (9) Ejecutar respaldo/restauración aislada midiendo RTO real.
