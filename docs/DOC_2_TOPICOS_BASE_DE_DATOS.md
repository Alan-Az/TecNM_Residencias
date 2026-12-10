# Documento 2: Tópicos de Base de Datos (IFF-1026)

**Proyecto Integrador:** Plataforma Web Modular Institucional TecNM Campus Monclova — Ecosistema Contenerizado con Autenticación Centralizada  
**Módulo Asignado:** Sistema de Residencias Profesionales (`residencias.tecnm-monclova.local`)  
**Asignatura:** Tópicos de Base de Datos (**IFF-1026**)  
**Motor de Base de Datos:** PostgreSQL 19 (Primario + Réplica Física Hot Standby)  
**Institución:** Tecnológico Nacional de México · Campus Monclova · Ingeniería Informática VII Semestre  
**Responsable de Desarrollo y Operación:** Alan Azeim Rodríguez Villanueva (Matrícula: `I23050359`)  
**Fecha de Revisión:** 10 de diciembre de 2026  

---

## Índice

- [1. Modelo y Arquitectura de Datos en Tercera Forma Normal (3FN)](#1-modelo-y-arquitectura-de-datos-en-tercera-forma-normal-3fn)
  - [1.1 Alcance, metodología de inspección y métricas del catálogo PostgreSQL 19](#11-alcance-metodología-de-inspección-y-métricas-del-catálogo-postgresql-19)
  - [1.2 Evolución del esquema versionado vs. base operativa](#12-evolución-del-esquema-versionado-vs-base-operativa)
  - [1.3 Fundamentación de 1FN, 2FN y 3FN con ejemplos reales del dominio](#13-fundamentación-de-1fn-2fn-y-3fn-con-ejemplos-reales-del-dominio)
  - [1.4 Matriz completa de dependencias funcionales y decisiones de diseño](#14-matriz-completa-de-dependencias-funcionales-y-decisiones-de-diseño)
  - [1.5 Integridad referencial, índices únicos y borrado lógico](#15-integridad-referencial-índices-únicos-y-borrado-lógico)
- [2. Desacoplamiento de Identidad, Llaves Foráneas Lógicas y Transacciones Distribuidas](#2-desacoplamiento-de-identidad-llaves-foráneas-lógicas-y-transacciones-distribuidas)
  - [2.1 Separación de bases de datos respecto a `TecNM_LoginControl`](#21-separación-de-bases-de-datos-respecto-a-tecnm_logincontrol)
  - [2.2 Identificadores institucionales únicos y llaves foráneas lógicas](#22-identificadores-institucionales-únicos-y-llaves-foráneas-lógicas)
  - [2.3 Manejo de consistencia y transacciones entre sistemas (sin ACID distribuido)](#23-manejo-de-consistencia-y-transacciones-entre-sistemas-sin-acid-distribuido)
- [3. Alta Disponibilidad y Rendimiento: Replicación Primario / Réplica](#3-alta-disponibilidad-y-rendimiento-replicación-primario--réplica)
  - [3.1 Topología maestro-esclavo (Hot Standby Asíncrono) y `ReadReplicaConnection`](#31-topología-maestro-esclavo-hot-standby-asíncrono-y-readreplicaconnection)
  - [3.2 Evidencia de inspección en PostgreSQL 19 y límites operativos](#32-evidencia-de-inspección-en-postgresql-19-y-límites-operativos)
- [4. Seguridad, Particionamiento y Auditoría de Datos](#4-seguridad-particionamiento-y-auditoría-de-datos)
  - [4.1 Triggers activos (`INSERT`/`UPDATE`/`DELETE`), `audit_logs` y particionamiento mensual](#41-triggers-activos-insertupdatedelete-audit_logs-y-particionamiento-mensual)
  - [4.2 Protección de secretos en bitácora y plan de refuerzo (`audit_events`)](#42-protección-de-secretos-en-bitácora-y-plan-de-refuerzo-audit_events)
- [5. Respaldos, Restauración y Recuperación ante Desastres (PostgreSQL 19)](#5-respaldos-restauración-y-recuperación-ante-desastres-postgresql-19)
  - [5.1 Tipos de artefactos de respaldo y regla de aislamiento](#51-tipos-de-artefactos-de-respaldo-y-regla-de-aislamiento)
  - [5.2 Requisitos previos y verificación criptográfica de paquetes](#52-requisitos-previos-y-verificación-criptográfica-de-paquetes)
  - [5.3 Reconstrucción de cadena incremental (`pg_combinebackup` y `pg_verifybackup`)](#53-reconstrucción-de-cadena-incremental-pg_combinebackup-y-pg_verifybackup)
  - [5.4 Arranque en aislamiento, validación estructural y recuperación de adjuntos](#54-arranque-en-aislamiento-validación-estructural-y-recuperación-de-adjuntos)
  - [5.5 Alternativa de respaldo lógico SQL (`.sql.gz`)](#55-alternativa-de-respaldo-lógico-sql-sqlgz)
  - [5.6 Condiciones de aceptación, evidencia del simulacro (9 dic 2026) y periodicidad](#56-condiciones-de-aceptación-evidencia-del-simulacro-9-dic-2026-y-periodicidad)
- [6. Trazabilidad de Cumplimiento y Referencias Documentales (IFF-1026)](#6-trazabilidad-de-cumplimiento-y-referencias-documentales-iff-1026)

---

## 1. Modelo y Arquitectura de Datos en Tercera Forma Normal (3FN)

### 1.1 Alcance, metodología de inspección y métricas del catálogo PostgreSQL 19

El diseño de datos del Sistema de Residencias Profesionales se fundamenta en mantener cada hecho académico y administrativo en la entidad que le corresponde, evitando redundancia y anomalías de inserción, actualización o borrado. Para validar el modelo real en operación sin comprometer la privacidad, se ejecutó una inspección en modo de **solo lectura** mediante `pg_dump --schema-only` y consultas al catálogo del sistema (`information_schema.table_constraints`) sobre la instancia **PostgreSQL 19** activa, sin exportar filas de usuarios, expedientes ni documentos.

El catálogo inspeccionado contiene:
- **46 tablas base** (conteo que incluye las tablas particionadas mensuales de `audit_logs`).
- **46 claves primarias (PK)** — garantizando identificación unívoca en el 100 % de las tablas.
- **29 relaciones con clave foránea (FK)** — protegiendo la integridad referencial interna del dominio.
- **14 restricciones `UNIQUE`** — asegurando unicidad de códigos institucionales, slugs y pares de relación.

### 1.2 Evolución del esquema versionado vs. base operativa

En el repositorio se conservan los scripts SQL que documentan la evolución del esquema en `docs/database/`:
- **Esquema base inicial:** `01_schema_and_essential_seeds.sql` (tablas núcleo: `roles`, `modules`, `permissions`, `role_permissions`, `user_roles`, `students`, `student_blocks`, `advisors`, `career_heads`, `companies`, `company_agreements`, `agreement_companies`, `projects`, `project_objectives`, `weekly_activities`, `weekly_progress`, `documents`, `evaluations`, `advisory_sessions`, además de la tabla histórica `users` previa a `TecNM_LoginControl`).
- **Extensiones y migraciones:** `03_add_coordinator_role_and_user_careers.sql` (`user_careers`), `add_activities_and_advisory_extensions.sql`, `add_document_deadlines_to_students.sql`, `add_notifications_and_user_search.sql`, `03_companies_and_agreements_migration.sql`, `04_official_templates_migration.sql` (`official_templates`, `official_template_versions`), `05_add_missing_user_columns.sql` y `06_add_document_score.sql`.

En la base PostgreSQL 19 activa en producción, la migración hacia identidad federada eliminó la tabla local `users` y añadió el particionado y triggers de `audit_logs`, alcanzando las **46 tablas base** observadas.

### 1.3 Fundamentación de 1FN, 2FN y 3FN con ejemplos reales del dominio

La normalización aplica a todas las entidades transaccionales y catálogos del módulo:

1. **Primera Forma Normal (1FN — Atomicidad y eliminación de grupos repetidos):**
   - *Regla:* Cada atributo de una fila almacena un único valor atómico de su dominio; no existen arreglos, listas delimitadas ni columnas numeradas (`objetivo_1`, `semana_1`, etc.).
   - *Aplicación concreta:* Un proyecto puede tener múltiples objetivos y un cronograma de 16+ semanas. En lugar de incrustarlos en `projects`, los objetivos se modelan como filas en `project_objectives` (con restricción única `(project_id, objective_number)`), y el plan de trabajo se separa en `weekly_activities` y `weekly_progress` (con restricción única `(activity_id, week_number)`). Esto permite validar, consultar y ampliar periodos sin modificar columnas DDL.

2. **Segunda Forma Normal (2FN — Dependencia funcional completa de la clave):**
   - *Regla:* Todo atributo no clave debe depender de la clave completa de la entidad o relación, nunca de solo una parte de una clave compuesta.
   - *Aplicación concreta:* En tablas puente y de asignación (`user_roles`, `role_permissions`, `user_careers`, `agreement_companies`), la fila representa exclusivamente el vínculo entre dos extremos y sus atributos propios de asociación (por ejemplo, `scope` en `agreement_companies` o las fechas/estado de asignación). Los nombres, descripciones o datos de contacto de los extremos permanecen en `roles`, `permissions`, `careers`, `companies` o `company_agreements`.

3. **Tercera Forma Normal (3FN — Eliminación de dependencias transitivas):**
   - *Regla:* Un atributo no clave depende únicamente de la clave primaria y de ningún otro atributo no clave (`PK → atributo`, nunca `PK → A → B`).
   - *Aplicación concreta:* El nombre y acrónimo de una carrera pertenecen a `careers`; los datos del asesor pertenecen a `advisors`; el RFC, razón social y ubicación de una empresa pertenecen a `companies`. La tabla `projects` conserva únicamente `student_id`, `advisor_id` y `company_id` como claves foráneas. Así, si una empresa actualiza su dirección o contacto, se modifica una sola fila en `companies` sin propagar inconsistencias a los proyectos históricos.

4. **Excepción deliberada y controlada (`audit_logs`):**
   - La tabla de bitácora `audit_logs` almacena snapshots `JSONB` variables (`old_data`, `new_data`) por diseño histórico de auditoría (ya que registra cambios de múltiples tablas con estructuras distintas). No participa como fuente de datos de negocio ni sustituye ninguna relación transaccional normalizada.

### 1.4 Matriz completa de dependencias funcionales y decisiones de diseño

| Entidades | Dependencia funcional representativa | Justificación de diseño y normalización 3FN |
|---|---|---|
| `students` | `student_id → control_number, nombre, apellidos, career_id, login_control_user_id` | El perfil académico depende de su PK; `career_id` referencia al catálogo `careers` (FK) y la identidad central se enlaza por ID lógico (`login_control_user_id`), con `UNIQUE` en `control_number`. |
| `advisors`, `career_heads` | `profile_id → login_control_user_id, employee_code, career/department, nombre` | Perfiles académicos separados por rol funcional; no almacenan contraseñas ni duplican la tabla central de personas de LoginControl. |
| `careers` | `career_id → code, name, acronym, department_id` | Catálogo único de carreras institucionales referenciado desde `students` y `user_careers`. |
| `projects` | `project_id → student_id, advisor_id, company_id, title, dates, status` | Expediente central con sus atributos propios y FKs hacia estudiante (`ON DELETE CASCADE`), asesor (`ON DELETE NO ACTION`) y empresa (`ON DELETE RESTRICT`). |
| `project_objectives` | `objective_id → project_id, objective_number, description, status` | Cada objetivo es una fila identificable; `UNIQUE (project_id, objective_number)` evita duplicidad de numeración sin grupos repetidos en `projects`. |
| `companies` | `company_id → datos de identificación, contacto y ubicación` | Datos empresariales centralizados en una única tabla; evita repetir razón social o domicilio en cada proyecto o convenio. |
| `company_agreements`, `agreement_companies` | `agreement_id → datos del convenio`; `(agreement_id, company_id) → scope` | Separa el convenio maestro de la relación N:M con empresas; `scope` describe únicamente la asociación específica. |
| `documents`, `evaluations`, `advisory_sessions` | `record_id → project_id, datos propios del documento/evaluación/sesión` | Cada registro posee ciclo de vida, puntuaciones (`score`) y metadatos propios enlazados al proyecto por `project_id`. |
| `weekly_activities`, `weekly_progress` | `activity_id → definición`; `progress_id → activity_id, week_number, status, notes` | Desacopla la definición de la actividad de su seguimiento semanal; `UNIQUE (activity_id, week_number)` garantiza un avance único por semana. |
| `roles`, `permissions`, `modules` | `catalog_id → code/slug, name, description` | Catálogos independientes de autorización del módulo con índices únicos en `code` y `slug`. |
| `user_roles`, `role_permissions`, `user_careers` | `assignment_id → IDs de extremos y atributos de asignación` | Tablas puente normalizadas; los IDs de usuario son referencias lógicas porque LoginControl y Residencias operan bases independientes. |
| `student_requirement_statuses` | `status_id → student_id, requirement_id, result, source, timestamp` | Registra el cumplimiento de cada requisito por estudiante (incluyendo `Source=external_api`) sin duplicar la definición del requisito. |
| `notifications`, `user_notification_reads` | `notification_id → contenido/destino`; `read_id → notification_id, usuario, read_at` | Separa la emisión del aviso institucional del evento individual de lectura por cada usuario destinatario. |
| `official_templates`, `official_template_versions` | `template_id → definición`; `version_id → template_id, número, archivo, metadatos` | Separa la identidad lógica de la plantilla oficial de su historial versionado de archivos. |

### 1.5 Integridad referencial, índices únicos y borrado lógico

Las claves primarias e índices únicos protegen códigos institucionales (`control_number`, `roles.code`, `modules.slug`, `permissions.slug`) y evitan duplicados en relaciones puente. En entidades que deben preservar historial académico y trazabilidad en bitácora, se utiliza **borrado lógico** (`is_active = false`, `deleted_at`, `deleted_by`) en lugar de eliminación física destructiva. Para reproducir los conteos estructurales en el entorno operativo se ejecuta:

```sql
SELECT constraint_type, count(*)
FROM information_schema.table_constraints
WHERE table_schema = 'public'
GROUP BY constraint_type
ORDER BY constraint_type;
```

---

## 2. Desacoplamiento de Identidad, Llaves Foráneas Lógicas y Transacciones Distribuidas

### 2.1 Separación de bases de datos respecto a `TecNM_LoginControl`

En cumplimiento de la restricción arquitectónica de identidad centralizada, `TecNM_LoginControl` y el Sistema de Residencias operan **bases de datos completamente desacopladas**:
- `TecNM_LoginControl` es la única autoridad sobre credenciales, contraseñas, sesiones centrales, catálogo global de módulos, asignaciones de acceso y revocaciones.
- La base PostgreSQL 19 de Residencias **no posee tabla `users`** en operación y no almacena contraseñas ni tokens centrales. Un cambio de nombre o contraseña en el proveedor central no exige replicar ni sincronizar tablas de autenticación dentro de Residencias.

### 2.2 Identificadores institucionales únicos y llaves foráneas lógicas

Para resolver la vinculación multibase sin crear acoplamiento físico entre motores distintos, Residencias implementa **llaves foráneas lógicas**:
- Cuando `TecNM_LoginControl` completa el canje del código temporal (`POST /api/modules/exchange`), devuelve el **UUID institucional** del usuario autenticado.
- Residencias almacena ese identificador como `login_control_user_id` en los perfiles y asignaciones (`students`, `advisors`, `career_heads`, `user_roles`, `user_careers`), complementado con los identificadores institucionales únicos del dominio académico (`control_number` para estudiantes y `employee_code` para personal).
- **Frontera de integridad:** No existe una `FOREIGN KEY` física entre la base de LoginControl y la de Residencias; la validez de la identidad se garantiza en el límite del servicio mediante el contrato HTTP con LoginControl (`exchange` y `validate-session`), mientras que las 29 FKs internas de PostgreSQL garantizan la integridad referencial entre perfiles, carreras, proyectos, documentos y asignaciones dentro de Residencias.

### 2.3 Manejo de consistencia y transacciones entre sistemas (sin ACID distribuido)

Las operaciones que cruzan fronteras de red hacia sistemas externos (`TecNM_LoginControl`, las 4 APIs interdepartamentales de requisitos y el servidor de correo SMTP) **no suponen la existencia de transacciones ACID distribuidas** (como *two-phase commit*). En su lugar:
- Las consultas se diseñan para ser **idempotentes**, con correlación y reintentos acotados.
- En validaciones externas de requisitos (`student_requirement_statuses`), si el servicio interdepartamental no responde o entrega un resultado inválido, el sistema registra el error y **conserva el último estado local conocido** con su fuente y marca de tiempo, evitando sobrescribir información válida por una falla temporal.
- El envío de notificaciones por correo SMTP se ejecuta de forma asíncrona y desacoplada de la transacción académica principal.

---

## 3. Alta Disponibilidad y Rendimiento: Replicación Primario / Réplica

### 3.1 Topología maestro-esclavo (Hot Standby Asíncrono) y `ReadReplicaConnection`

Para garantizar continuidad operativa y aislar la carga de consultas pesadas (reportes institucionales y tableros) respecto a las operaciones transaccionales críticas (registros de expedientes, dictámenes y entregas), la arquitectura opera dos instancias de **PostgreSQL 19**:
1. **Nodo Primario:** Atiende todas las operaciones de escritura (`INSERT`, `UPDATE`, `DELETE`) y las lecturas inmediatas que requieren consistencia estricta tras escritura.
2. **Nodo Réplica Física (*Hot Standby*):** Recibe el flujo WAL (*Write-Ahead Logging*) en modo **asíncrono** desde el primario mediante `docker/postgres/init-replication.sh` y `docker/postgres/replica-entrypoint.sh` (orquestado como servicio `postgres_replica` en `docker-compose.yml`, con `wal_level=replica`, `summarize_wal=on` y `hot_standby=on`). El backend desplegado incorpora la cadena de conexión `ReadReplicaConnection`, permitiendo que el cliente de reportes ejecute consultas de lectura tolerantes al retraso sobre la réplica sin competir por I/O o bloqueos con el primario.

### 3.2 Evidencia de inspección en PostgreSQL 19 y límites operativos

- **Resultado de inspección (9 de diciembre de 2026):** Ambos contenedores (primario y réplica) se encontraron saludables en la red interna `tecnm_internal`. El nodo primario reportó `walreceiver` activo en estado `streaming` y modo `async`; la réplica respondió `pg_is_in_recovery() = true` con LSN de recepción y replay completamente al día (**0 bytes de diferencia** entre WAL actual y replay en el instante consultado).
- **Riesgo conocido y mitigación:** Por naturaleza de la replicación asíncrona, una caída abrupta del primario podría dejar sin replicar las últimas transacciones confirmadas inmediatamente antes del fallo; por ello, la estrategia de continuidad se respalda con copias físicas e incrementales independientes. *Pendiente operativo:* ejecutar un simulacro de *failover* y *failback* en un ambiente desechable (nunca sobre la instancia activa para no interrumpir el servicio).

---

## 4. Seguridad, Particionamiento y Auditoría de Datos

### 4.1 Triggers activos (`INSERT`/`UPDATE`/`DELETE`), `audit_logs` y particionamiento mensual

La auditoría de transacciones en PostgreSQL 19 combina campos de trazabilidad en entidades (`created_by`, `updated_by`, `deleted_by`, `created_at`, `updated_at`, `deleted_at`) con una bitácora centralizada impulsada por **triggers a nivel de base de datos**:
- **Cobertura verificada:** Al consultar `information_schema.triggers`, se confirmó la existencia de triggers para **`INSERT`, `UPDATE` y `DELETE`** sobre las entidades críticas del módulo: `students`, `advisors`, `projects`, `documents`, `evaluations`, `notifications`, tablas de configuración, roles y asignaciones. Los borrados lógicos quedan capturados como `UPDATE` y los borrados físicos como `DELETE`.
- **Particionado mensual y scripts de seguridad:** La tabla `audit_logs` tiene instalado **particionamiento mensual en el nodo primario** (`docs/database/02_views_and_triggers.sql`), lo que permite acotar el tamaño de los índices activos, optimizar consultas por rango de fechas y facilitar políticas de retención o archivado histórico sin degradar la tabla principal. Asimismo, el usuario de aplicación (`residency_app`) se aprovisiona con privilegios mínimos mediante `docker/postgres/provision-app.sh` y `docs/database/security/provision-app.sql`.
- **Contenido de cada registro de auditoría:** Nombre de la tabla afectada, tipo de operación, clave primaria del registro, usuario de base de datos, ID del usuario de aplicación, snapshots `old_data` y `new_data` (`JSONB`), listado exacto de campos modificados e instante UTC. La función común del trigger omite `UPDATE` redundantes sin cambios reales en los datos.

### 4.2 Protección de secretos en bitácora y plan de refuerzo (`audit_events`)

- **Redacción automática de datos sensibles:** La función del trigger inspecciona los nombres de columnas y redacta automáticamente los valores de cualquier campo cuyo nombre refiera a contraseña, secreto, token o API key antes de persistir el snapshot en `audit_logs`.
- **Plan de refuerzo identificado:** Dado que en la inspección se revisaron las definiciones del catálogo sin ejecutar DML de prueba sobre datos reales, se documentaron cuatro mejoras para endurecer la auditoría:
  1. Evolucionar hacia una tabla *append-only* `audit_events` que incluya `request/correlation ID` y origen controlado.
  2. Propagar contexto de sesión seguro para el usuario autenticado (registrando explícitamente un identificador de proceso técnico cuando la operación ocurra fuera de la API, sin inferir actores).
  3. Denegar permisos de `UPDATE` y `DELETE` sobre la bitácora al usuario de aplicación.
  4. Ejecutar pruebas DML aisladas (`INSERT`, `UPDATE`, `DELETE`) por cada tabla crítica verificando actor, timestamp, detalle y comportamiento ante fallos del trigger.

---

## 5. Respaldos, Restauración y Recuperación ante Desastres (PostgreSQL 19)

### 5.1 Tipos de artefactos de respaldo y regla de aislamiento

El módulo administrativo de respaldos (`src/backend/Modules/Backups/`), complementado con automatización por cron (`scripts/install-backup-cron.sh`) y scripts de prueba (`scripts/test-backup.py`, `scripts/test-restore.py`, `scripts/test-attachments-backup.py`, `scripts/measure-recovery.py`), genera cuatro tipos de artefactos trazables (registrando estado, respaldo padre, checksum SHA-256 y duración):
- `full_db`: Respaldo de base de datos.
- `attachments`: Respaldo de archivos adjuntos (`/app/uploads`).
- `full_system`: Copia física completa de PostgreSQL 19 (mediante `pg_basebackup`) junto con el estado de los archivos del sistema.
- `incremental`: Copia incremental de PostgreSQL 19 y deltas de archivos adjuntos; depende estrictamente de un `full_system` padre y de todos los incrementales intermedios en orden cronológico (no puede restaurarse de forma aislada).

**Regla operativa inviolable:** Este procedimiento **nunca se ejecuta sobrescribiendo la base activa de producción**. Toda validación o recuperación se realiza primero en una máquina o contenedor aislado con red, volumen y nombre de base separados.

### 5.2 Requisitos previos y verificación criptográfica de paquetes

Antes de iniciar cualquier restauración (runbook `docs/database/backup-incremental-postgresql19.md`), se reúnen:
1. El paquete `full_system` base y toda la cadena de incrementales descendientes ordenados por `parent`/hora de creación, junto con sus checksums.
2. Binarios de **PostgreSQL 19** (`pg_verifybackup`, `pg_combinebackup`, `pg_ctl`, `psql`) de la misma versión mayor que generó el respaldo.
3. Espacio en disco suficiente y una carpeta de trabajo privada con permisos restringidos. Si falta un padre o un incremental intermedio, se detiene el proceso y se vuelve a descargar la cadena completa.

**Verificación previa a la reconstrucción:**
- Validar integridad de transferencia y compresión sin extraer: `sha256sum -c checksums.txt`, `gzip -t archivo.tar.gz` y `tar -tzf archivo.tar.gz` (rechazando rutas absolutas, `..` o enlaces simbólicos que escapen del directorio de trabajo).
- Extraer cada paquete en un directorio independiente (uno para la base completa y uno por cada incremental) preservando manifiestos.
- Ejecutar `pg_verifybackup` individualmente sobre el directorio de la base completa y sobre cada directorio incremental. Cualquier discrepancia de manifiesto, checksum o archivo faltante aborta la operación.

### 5.3 Reconstrucción de cadena incremental (`pg_combinebackup` y `pg_verifybackup`)

Una vez verificadas todas las piezas por separado, se consolidan en orden cronológico ascendente hacia un directorio de salida vacío:

```bash
pg_combinebackup /ruta/trabajo/base-completa /ruta/trabajo/incremental-01 /ruta/trabajo/incremental-02 -o /ruta/trabajo/base-combinada
pg_verifybackup /ruta/trabajo/base-combinada
```

No se omiten incrementales intermedios ni se reordena la secuencia; se conservan las salidas de ambas herramientas y se documenta el punto temporal recuperado.

### 5.4 Arranque en aislamiento, validación estructural y recuperación de adjuntos

1. **Arranque aislado de PostgreSQL 19:** Se monta `/ruta/trabajo/base-combinada` en un volumen de prueba exclusivo perteneciente al usuario del servicio PostgreSQL, escuchando únicamente en *loopback* o red privada de ensayo. Una vez concluido el *recovery* físico, se verifica versión y estado:

```sql
SELECT current_setting('server_version'), pg_is_in_recovery();
```

   A continuación se valida existencia de la base, presencia de las 46 tablas/migraciones, secuencias, relaciones FK, conteos de referencia razonables y roles/permisos (sin imprimir contraseñas).
2. **Recuperación y cotejo de archivos adjuntos:** Los paquetes `full_system` incluyen el manifiesto `uploads-state.json` con la ruta relativa y el hash SHA-256 esperado de cada documento PDF. Para cadenas incrementales, se parte de los archivos de la base completa, se aplican cronológicamente las adiciones/actualizaciones de cada incremental y se procesan las bajas registradas en `uploads-deleted.json`. Al final se valida presencia física y SHA-256 archivo por archivo (no solo por conteo).

### 5.5 Alternativa de respaldo lógico SQL (`.sql.gz`)

Como ruta alternativa complementaria (que no sustituye la cadena física incremental), un dump lógico `.sql.gz` se valida primero con `gzip -t` y se importa únicamente en una base desechable vacía con un rol de ensayo:

```bash
gzip -dc dump.sql.gz | psql --set ON_ERROR_STOP=1 --dbname=base_de_prueba
```

### 5.6 Condiciones de aceptación, evidencia del simulacro (9 dic 2026) y periodicidad

Una prueba de recuperación se da por aprobada únicamente al verificar los **7 criterios**: (1) correspondencia y checksums de paquetes; (2) aprobación de `pg_verifybackup` en base, incrementales y combinado; (3) arranque de PostgreSQL 19 en aislamiento aceptando consultas; (4) integridad de tablas, relaciones y datos al punto temporal; (5) coincidencia SHA-256 de todos los adjuntos; (6) flujo de lectura autorizado en instancia de aplicación de ensayo; (7) registro de tiempos (declaración → BD disponible → API saludable → flujo funcional) para medir RTO real. Se programa repetición al menos **trimestral** y tras cambios de formato o versión mayor.

**Evidencia del simulacro ejecutado el 9 de diciembre de 2026:**
- `pg_verifybackup` aprobó el respaldo completo, el incremental y el directorio combinado por `pg_combinebackup`.
- La copia completa inició en un contenedor PostgreSQL 19 aislado devolviendo `PostgreSQL 19.0` y `pg_is_in_recovery() = false`.
- **Adjuntos:** Los **22 archivos** del respaldo completo y los **3 archivos** reconstruidos de la cadena incremental coincidieron al **100 %** con sus hashes SHA-256 esperados.
- **Límites documentados con transparencia:** `gzip -t` aprobó un dump `.sql.gz` (sin ejecutar su importación SQL independiente). El simulacro acreditó la recuperabilidad física de datos y adjuntos, pero no midió el RTO integral con backend/proxy/usuario ni incluyó *failover* entre primario y réplica.

---

## 6. Trazabilidad de Cumplimiento y Referencias Documentales (IFF-1026)

| Requisito de IFF-1026 | Estado | Evidencia y archivos de respaldo |
|---|---|---|
| Base normalizada (mínimo 3FN) desacoplada de `TecNM_LoginControl` | **Cumplido** | Sección 1; `docs/database/modelo-normalizado-3fn.md`, `01_schema_and_essential_seeds.sql` (46 tablas, 46 PK, 29 FK, 14 UNIQUE; sin tabla `users` en operación) |
| Identificadores institucionales únicos mediante FKs lógicas | **Cumplido** | Sección 2 (`login_control_user_id`, `control_number`, `employee_code`) |
| Esquema de réplica/espejeo maestro-esclavo para reportes | **Cumplido (operativo)** | Sección 3; `docker/postgres/replica-entrypoint.sh`, `docker/postgres/init-replication.sh` (primario `streaming/async` y réplica `pg_is_in_recovery() = true` con lag de 0 bytes y sin errores; no se forzó caída del primario en vivo para no interrumpir el servicio activo) |
| Tablas/triggers de auditoría (`INSERT`/`UPDATE`/`DELETE`) | **Cumplido (activo en catálogo)** | Sección 4 (`audit_logs` particionada mensualmente y triggers `INSERT`/`UPDATE`/`DELETE` verificados en `information_schema.triggers` sin fallos; no se ejecutó DML de prueba sobre producción para preservar la integridad de datos reales) |
| Respaldos automatizados (completos/incrementales) y DR | **Cumplido (simulacro físico)** | Sección 5; `docs/database/backup-incremental-postgresql19.md` (simulacro 9 dic 2026 con `pg_verifybackup`, `pg_combinebackup` y SHA-256 de 22+3 adjuntos) |
