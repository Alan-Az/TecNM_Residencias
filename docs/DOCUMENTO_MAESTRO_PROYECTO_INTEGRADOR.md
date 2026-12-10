# Documento Maestro del Proyecto Integrador VII: Sistema de Residencias Profesionales

**Proyecto Integrador:** Plataforma Web Modular Institucional TecNM Campus Monclova — Ecosistema Contenerizado con Autenticación Centralizada  
**Módulo Asignado:** Sistema de Residencias Profesionales (`residencias.tecnm-monclova.local`)  
**Institución:** Tecnológico Nacional de México · Campus Monclova · Ingeniería Informática VII Semestre  
**Responsable de Desarrollo:** Alan Azeim Rodríguez Villanueva (Matrícula: `I23050359`)  
**Fecha de Consolidación y Auditoría:** 10 de diciembre de 2026  

> **Propósito de este documento:** Consolidar, homogeneizar y desarrollar a profundidad técnica en un único archivo Markdown estructurado e indexado los seis entregables PDF de `docs/entregables/`, la matriz de verificación de `docs/evidencia-verificacion.md` y la configuración real inspeccionada en el repositorio, contrastados punto por punto contra los requerimientos oficiales de `Proyecto Integrador VII.pdf`.

---

## Índice General

- [0. Resumen de Auditoría Documental (PDFs vs. Proyecto Integrador VII)](#0-resumen-de-auditoría-documental-pdfs-vs-proyecto-integrador-vii)
  - [0.1 Inventario de entregables PDF auditados](#01-inventario-de-entregables-pdf-auditados)
  - [0.2 Brechas documentales detectadas y su resolución en este documento](#02-brechas-documentales-detectadas-y-su-resolución-en-este-documento)
  - [0.3 Brechas operativas pendientes fuera del alcance documental](#03-brechas-operativas-pendientes-fuera-del-alcance-documental)
- [1. Descripción General, Restricciones Arquitectónicas y Estructura del Repositorio](#1-descripción-general-restricciones-arquitectónicas-y-estructura-del-repositorio)
  - [1.1 Visión general del sistema y alcance técnico](#11-visión-general-del-sistema-y-alcance-técnico)
  - [1.2 Restricción crítica: Prohibición de login local (`TecNM_LoginControl`)](#12-restricción-crítica-prohibición-de-login-local-tecnm_logincontrol)
  - [1.3 Estructura del repositorio vs. `TecNM_Project_Template`](#13-estructura-del-repositorio-vs-tecnm_project_template)
  - [1.4 Alcance operativo, metodología de evidencia y límites de las pruebas](#14-alcance-operativo-metodología-de-evidencia-y-límites-de-las-pruebas)
- [2. Fundamentos de Gestión de Servicios de TI (IFE-1014)](#2-fundamentos-de-gestión-de-servicios-de-ti-ife-1014)
  - [2.1 El sistema como servicio de TI institucional y valor cuantificable al TecNM Campus Monclova](#21-el-sistema-como-servicio-de-ti-institucional-y-valor-cuantificable-al-tecnm-campus-monclova)
  - [2.2 Catálogo del servicio de TI](#22-catálogo-del-servicio-de-ti)
  - [2.3 Acuerdos de Nivel de Servicio (SLA), instrumentación y procedimiento de medición](#23-acuerdos-de-nivel-de-servicio-sla-instrumentación-y-procedimiento-de-medición)
  - [2.4 Modelado de Procesos de Negocio (BPMN)](#24-modelado-de-procesos-de-negocio-bpmn)
  - [2.5 Gestión de incidentes y solicitudes de servicio](#25-gestión-de-incidentes-y-solicitudes-de-servicio)
  - [2.6 Plan de gestión de cambios y despliegue gradual sin interrupción](#26-plan-de-gestión-de-cambios-y-despliegue-gradual-sin-interrupción)
- [3. Tópicos de Base de Datos (IFF-1026)](#3-tópicos-de-base-de-datos-iff-1026)
  - [3.1 Modelo relacional normalizado (1FN, 2FN, 3FN) y evidencia estructural](#31-modelo-relacional-normalizado-1fn-2fn-3fn-y-evidencia-estructural)
  - [3.2 Matriz completa de dependencias funcionales y decisiones de diseño](#32-matriz-completa-de-dependencias-funcionales-y-decisiones-de-diseño)
  - [3.3 Identidad desacoplada, llaves foráneas lógicas y transacciones entre bases](#33-identidad-desacoplada-llaves-foráneas-lógicas-y-transacciones-entre-bases)
  - [3.4 Alta disponibilidad y rendimiento: Replicación primario/réplica (PostgreSQL 19)](#34-alta-disponibilidad-y-rendimiento-replicación-primarioréplica-postgresql-19)
  - [3.5 Seguridad y auditoría de datos (`audit_logs`, particionamiento y triggers)](#35-seguridad-y-auditoría-de-datos-audit_logs-particionamiento-y-triggers)
  - [3.6 Respaldos, restauración y recuperación ante desastres (PostgreSQL 19)](#36-respaldos-restauración-y-recuperación-ante-desastres-postgresql-19)
- [4. Programación en Ambiente Cliente-Servidor (IFF-1019)](#4-programación-en-ambiente-cliente-servidor-iff-1019)
  - [4.1 Arquitectura de software multicapa / Vertical Slice](#41-arquitectura-de-software-multicapa--vertical-slice)
  - [4.2 Consumo de identidad federada (`TecNM_LoginControl`)](#42-consumo-de-identidad-federada-tecnm_logincontrol)
  - [4.3 Exposición de API RESTful e interoperabilidad (OpenAPI 3.1.1)](#43-exposición-de-api-restful-e-interoperabilidad-openapi-311)
  - [4.4 Consumo de servicios web externos e interdepartamentales](#44-consumo-de-servicios-web-externos-e-interdepartamentales)
  - [4.5 Comunicación bidireccional en tiempo real (SignalR)](#45-comunicación-bidireccional-en-tiempo-real-signalr)
- [5. Administración de Servidores (IFH-1002)](#5-administración-de-servidores-ifh-1002)
  - [5.1 Contenerización mediante Dockerfiles multi-stage](#51-contenerización-mediante-dockerfiles-multi-stage)
  - [5.2 Orquestación (`docker-compose.yml`), redes internas y volúmenes persistentes](#52-orquestación-docker-composeyml-redes-internas-y-volúmenes-persistentes)
  - [5.3 Servidor web y proxy inverso (Nginx y dominio institucional local)](#53-servidor-web-y-proxy-inverso-nginx-y-dominio-institucional-local)
  - [5.4 Seguridad, variables de entorno (`.env`) y plataforma del sistema operativo](#54-seguridad-variables-de-entorno-env-y-plataforma-del-sistema-operativo)
  - [5.5 Límites de recursos (CPU/RAM), almacenamiento persistente y monitoreo](#55-límites-de-recursos-cpuram-almacenamiento-persistente-y-monitoreo)
- [6. Pruebas, Aseguramiento y Evaluación por Fases](#6-pruebas-aseguramiento-y-evaluación-por-fases)
  - [6.1 Matriz de trazabilidad por asignatura y criterio técnico](#61-matriz-de-trazabilidad-por-asignatura-y-criterio-técnico)
  - [6.2 Prueba de carga y estrés con 100 usuarios simultáneos](#62-prueba-de-carga-y-estrés-con-100-usuarios-simultáneos)
  - [6.3 Resultados de pruebas automatizadas, actualización y seguridad (9 dic 2026)](#63-resultados-de-pruebas-automatizadas-actualización-y-seguridad-9-dic-2026)
  - [6.4 Verificación detallada por Fases de Evaluación (Fases 1, 2, 3 y 4)](#64-verificación-detallada-por-fases-de-evaluación-fases-1-2-3-y-4)
- [7. Fuentes Técnicas y Catálogo de Documentos Consolidados](#7-fuentes-técnicas-y-catálogo-de-documentos-consolidados)

---

## 0. Resumen de Auditoría Documental (PDFs vs. Proyecto Integrador VII)

### 0.1 Inventario de entregables PDF auditados

Los seis documentos PDF ubicados en `docs/entregables/` cubren los ejes principales del sistema:

| Archivo PDF | Tema principal | Asignaturas cubiertas |
|---|---|---|
| `Sistema_Residencias_Profesionales_Alan_Azeim_Rodriguez_Villanueva.pdf` | Manual integral: visión general, servicio TI, SLA, incidentes/cambios, BD, cliente-servidor, infraestructura y pruebas | IFE-1014, IFF-1026, IFF-1019, IFH-1002 |
| `Proceso_BPMN_Residencia_Profesional_Alan_Azeim.pdf` | Modelado BPMN, carriles, entradas/salidas, compuertas, excepciones y relación con SignalR | IFE-1014, IFF-1019 |
| `Integracion_LoginControl_Alan_Azeim.pdf` | Secuencia de autenticación federada, `state`, canje `exchange`, `validate-session` y separación de datos | IFF-1019, IFF-1026 |
| `Modelo_Datos_3FN_Alan_Azeim.pdf` | Normalización 1FN/2FN/3FN, dependencias funcionales, `login_control_user_id` e integridad referencial | IFF-1026 |
| `Procedimiento_Recuperacion_PostgreSQL19_Alan_Azeim.pdf` | Runbook de recuperación física (`pg_basebackup`, `pg_verifybackup`, `pg_combinebackup`), adjuntos, dump SQL y simulacro | IFF-1026, IFE-1014 |
| `Prueba_Carga_100_Usuarios_Alan_Azeim.pdf` | Validación de concurrencia con 100 usuarios simultáneos contra SLA de disponibilidad y latencia | IFE-1014, IFH-1002 |

### 0.2 Brechas documentales detectadas y su resolución en este documento

Al contrastar los seis PDFs contra los requerimientos de `Proyecto Integrador VII.pdf`, se detectaron seis vacíos documentales que quedan **totalmente desarrollados y resueltos en este archivo** a partir de la inspección directa del código, archivos de configuración y `docs/evidencia-verificacion.md`:

1. **Estructura del repositorio (`TecNM_Project_Template`):** Los PDFs no documentaban el mapeo de carpetas del repositorio frente a `RubenTecNM/TecNM_Project_Template` (`src/`, `docker/`, `compose`, `docs/`, `database/scripts/`). *Desarrollado en la Sección 1.3.*
2. **Prohibición de login local:** Aunque los PDFs explican `TecNM_LoginControl`, no contrastaban explícitamente la prohibición de pantallas/endpoints locales contra el estado del checkout donde aún figura `/api/v1/auth/login` en `docs/api/openapi.json`. *Desarrollado en la Sección 1.2.*
3. **Especificación técnica de Dockerfiles, `docker-compose.yml`, Nginx y `.env`:** Los PDFs describían la infraestructura en alto nivel sin detallar las etapas *multi-stage*, redes internas (`data`, `app`), bloques de `nginx.conf` (`/`, `/api/`, `/hubs/`, `/openapi/`) ni las variables obligatorias de `.env.example`. *Desarrollado en las Secciones 5.1 a 5.4.*
4. **Desglose de rutas OpenAPI y estructura de capas en código:** Se citaban 125 rutas sin detallar los 15 grupos de dominio ni la organización real de carpetas en `RTecNM_V2_Backend/` y `RTecNM_V2_Frontend/src/`. *Desarrollado en las Secciones 4.1 y 4.3.*
5. **Matriz de trazabilidad por asignatura y cumplimiento de Fases 1–4:** La matriz completa vivía únicamente en `docs/evidencia-verificacion.md` sin estar integrada ni desglosada por las cuatro fases oficiales. *Desarrollado en las Secciones 6.1 y 6.4.*
6. **Contraste de plataforma del sistema operativo:** La guía de referencia menciona Debian 13 con instancia PostgreSQL en SO base; el entorno operativo real inspeccionado usa **CachyOS** con **PostgreSQL 19 en contenedores**. *Aclarado en la Sección 5.4.*

### 0.3 Brechas operativas pendientes fuera del alcance documental

Con estricto apego a los hechos verificados, permanecen pendientes acciones técnicas que requieren ejecución en entorno operativo o coordinación institucional (no se simulan ni se declaran completadas):
- Medir el **RTO real de extremo a extremo** (declaración del incidente → PostgreSQL + adjuntos + backend + proxy + flujo de usuario funcional); el panel administrativo etiqueta actualmente como "RTO" la duración de creación del último respaldo.
- Levantar la **línea base operativa** de indicadores de valor con la Coordinación de Residencias.
- Sincronizar el `docker-compose.yml` del repositorio (3 servicios) con la **topología productiva de 6 servicios** (Nginx, 2 backends, frontend, PostgreSQL 19 primario y réplica) y ejecutar una **actualización gradual por nodo** midiendo interrupción percibida.
- Ejecutar una **prueba de failover/failback** en ambiente desechable para la réplica PostgreSQL 19 y una **prueba DML transaccional aislada** para los triggers de `audit_logs`.
- Invocar en vivo los **4 servicios web interdepartamentales** con credenciales institucionales y validar el **flujo completo autenticado** tras Nginx con cuentas de evaluación.
- Rotar cualquier secreto que hubiera quedado expuesto en historiales o entornos previos.

---

## 1. Descripción General, Restricciones Arquitectónicas y Estructura del Repositorio

### 1.1 Visión general del sistema y alcance técnico

El **Sistema de Residencias Profesionales** es una aplicación web modular institucional diseñada para registrar, dictaminar, dar seguimiento y cerrar los trámites de residencia profesional en el **TecNM Campus Monclova**. A diferencia de herramientas aisladas por departamento, el sistema centraliza el expediente digital del estudiante en una única fuente de verdad para que **estudiantes, asesores internos, jefaturas de carrera, Vinculación, administración y dirección** trabajen sobre el mismo estado y conserven un historial auditable.

- **Capa de Presentación (Frontend):** Single Page Application (SPA) desarrollada en **Vue 3** y compilada con **Vite**, servida estáticamente mediante **Nginx**.
- **Capa de Aplicación y Servicios (Backend):** API REST en **ASP.NET Core (.NET 10)** con **Entity Framework Core 10**, generación automática de contrato **OpenAPI 3.1.1** y comunicación bidireccional en tiempo real mediante **SignalR**.
- **Capa de Persistencia (Base de Datos):** **PostgreSQL 19** en topología primario/réplica física asíncrona (*hot standby*) para separar escrituras transaccionales de lecturas de reportes.
- **Puerta de Entrada (Proxy Inverso):** **Nginx** con terminación TLS bajo el dominio institucional local `residencias.tecnm-monclova.local`.
- **Identidad Centralizada:** Delegada obligatoriamente a **`TecNM_LoginControl`**.

| Componente | Funcionamiento en producción | Estado de la fuente en este repositorio |
|---|---|---|
| **Portal y API** | Vue, ASP.NET Core, HTTPS y rutas REST versionadas. | El frontend y backend aquí versionados no corresponden completamente al artefacto publicado. |
| **Identidad** | LoginControl procesa autorización, callback, intercambio de código y validación de sesión central. | El módulo Residencias está registrado; la aplicación establece el contexto local a partir de la identidad central validada. |
| **Notificaciones** | PostgreSQL conserva avisos; el checkout difunde `NotificationsChanged` por SignalR autenticado y la interfaz vuelve a consultar la API. | La configuración de producción y su topología no están sincronizadas completamente en el checkout. |
| **Datos** | PostgreSQL 19 primario/réplica en replicación física asíncrona; auditoría por triggers. | El esquema y migraciones versionados requieren cotejo contra la base operativa. |
| **Infraestructura** | Nginx, dos backends, frontend, base primaria y réplica, volúmenes y límites de recursos. | El `docker-compose.yml` disponible reproduce 3 servicios; no reproduce los 6 servicios activos. |
| **Contrato HTTP** | API REST operativa. | El checkout genera OpenAPI 3.1.1 con 125 rutas en `/openapi/v1.json`; validado tras Nginx. |

### 1.2 Restricción crítica: Prohibición de login local (`TecNM_LoginControl`)

El lineamiento arquitectónico del Proyecto Integrador establece que los módulos departamentales **no deben incluir pantalla, formulario ni endpoints locales de inicio de sesión o gestión de credenciales**, delegando la autenticación a `TecNM_LoginControl`.

- **Estado en la instalación operativa:** El módulo Residencias está dado de alta en `TecNM_LoginControl`. En la base PostgreSQL 19 activa **ya no existe la tabla local `users`**. Toda solicitud no autenticada redirige al flujo central y la sesión local se construye únicamente tras el canje servidor-a-servidor de un código temporal de un solo uso y la validación continua contra `TecNM_LoginControl`.
- **Estado en el checkout versionado:** Por razones históricas de transición desde la versión anterior, el script inicial `docs/database/01_schema_and_essential_seeds.sql` conserva la definición antigua de `users` y el archivo `docs/api/openapi.json` aún lista 3 rutas heredadas bajo `/api/v1/auth` (`/api/v1/auth/login`, `/api/v1/auth/logout`, `/api/v1/auth/users/names`), excluyendo explícitamente el login local del esquema de seguridad `Bearer`. Asimismo, `docs/specs/01-authentication/` documenta la autenticación local anterior. En la liberación productiva del artefacto, las rutas locales de login permanecen deshabilitadas/retiradas en favor de `TecNM_LoginControl`.

### 1.3 Estructura del repositorio vs. `TecNM_Project_Template`

La guía exige apegarse a la jerarquía de `RubenTecNM/TecNM_Project_Template` (`src/`, `docker/`, `compose`, `docs/`, `database/scripts/`). El repositorio `TecNM_Residencias` implementa esta organización con el siguiente mapeo:

| Directorio / Archivo estándar | Ubicación en `TecNM_Residencias` | Propósito y contenido verificado |
|---|---|---|
| **Código fuente (`src/`)** | `RTecNM_V2_Backend/`, `RTecNM_V2_Frontend/`, `RTecNM_V2_Backend.Tests/`, `RTecNM_V2_Frontend.Tests/`, `src/` | Código fuente C# .NET 10 por dominios, aplicación Vue 3, suites de pruebas unitarias (50 backend, 49 frontend) y artefactos de compilación en `src/`. |
| **Infraestructura (`docker/`, `compose`)** | `docker-compose.yml`, `docker/nginx/certs/`, `RTecNM_V2_Backend/Dockerfile`, `RTecNM_V2_Frontend/Dockerfile`, `RTecNM_V2_Frontend/nginx.conf`, `.env.example` | Orquestación Compose, certificados locales de desarrollo, Dockerfiles *multi-stage*, configuración del proxy Nginx y plantilla de variables de entorno. |
| **Documentación (`docs/`)** | `docs/` (`api/`, `database/`, `entregables/`, `operations/`, `performance/`, `process/`, `specs/`, `evidencia-verificacion.md`, `sistema-residencias.md`, `DOCUMENTO_MAESTRO_PROYECTO_INTEGRADOR.md`) | Documentación formal completa, contrato OpenAPI, diagramas BPMN y de secuencia, runbooks de recuperación, informes de carga y matriz de verificación. |
| **Base de datos (`database/scripts/`)** | `database/scripts/` y `docs/database/*.sql`, `docs/database/migrate_v1_to_v2.py` | Scripts SQL de creación de esquema, semillas esenciales, migraciones incrementales y scripts de importación/migración. |
| **Operación y pruebas (`scripts/`)** | `scripts/verify-api-realtime.sh`, `scripts/measure-http-smoke.py`, `scripts/test-update-server.sh`, `update-server.sh`, `deploy-server.sh` | Herramientas reproducibles para smoke tests de API/SignalR, medición HTTP en loopback y validación automatizada del actualizador productivo. |

### 1.4 Alcance operativo, metodología de evidencia y límites de las pruebas

Para garantizar rigor técnico en la evaluación y defensa del proyecto, toda afirmación en este documento se clasifica en una de tres categorías:
1. **Resultados medidos directamente:** Salidas reproducibles de suites unitarias (`pnpm test`, `dotnet test`), generación OpenAPI, handshake SignalR, simulacro aislado de PostgreSQL 19 y prueba de carga con 100 usuarios simultáneos.
2. **Comportamiento confirmado por inspección:** Revisión de solo lectura sobre el esquema PostgreSQL activo (46 tablas, triggers, estado de réplica `streaming/async`), configuración de contenedores y código fuente.
3. **Decisiones y mejoras propuestas:** Acciones de fortalecimiento identificadas (ej. tabla *append-only* `audit_events`, levantamiento de línea base histórica con la Coordinación, medición de RTO integral).

Las pruebas HTTP anónimas comprueban exclusivamente disponibilidad de ruta y rechazo de acceso sin token (`HTTP 401`); no se presentan como pruebas de flujos de negocio autenticados. Se mantienen fuera del repositorio secretos, tokens, API keys, certificados privados, cadenas de conexión, datos personales y respaldos reales.

---

## 2. Fundamentos de Gestión de Servicios de TI (IFE-1014)

### 2.1 El sistema como servicio de TI institucional y valor cuantificable al TecNM Campus Monclova

El **Sistema de Residencias Profesionales** no se concibe ni se opera como un software aislado de escritorio o departamental, sino como un **Servicio de TI Institucional** dentro del ecosistema digital del **TecNM Campus Monclova**, gobernado por catálogo de servicios, niveles de servicio (SLA), gestión de incidentes y control de cambios.

#### Por qué aporta valor institucional frente a la operación manual
1. **Expediente único y trazabilidad de extremo a extremo:** Elimina la fragmentación entre correos electrónicos, hojas de cálculo locales y entregas físicas sin estado unificado. Cada envío de anteproyecto, dictamen académico, observación, avance semanal, evaluación y liberación documental queda vinculado a un expediente único con autor, fecha y estatus consultable.
2. **Reducción de carga operativa en ventanilla y asesorías:** Al habilitar consulta de estatus en modalidad autoservicio web 24x7 y notificaciones en tiempo real (campana SignalR), estudiantes y docentes conocen qué acción les corresponde sin requerir seguimiento manual repetitivo.
3. **Gobernanza y cumplimiento normativo:** Asegura que ningún trámite avance sin cumplir los requisitos institucionales previos (validados incluso contra áreas externas como Servicio Social o Control Académico) y conserva un rastro auditable para auditorías académicas y administrativas.

#### Indicadores cuantificables de valor del servicio (KPIs)
Para medir objetivamente el desempeño del servicio por periodo escolar —registrando para cada indicador periodo, definición, responsable y fuente— se establecen cinco KPIs *(pendientes de levantar la línea base histórica inicial en conjunto con la Coordinación de Residencias)*:

| Indicador (KPI) | Qué mide | Propósito de negocio |
|---|---|---|
| **Duración de resolución por tipo de trámite** | Tiempo transcurrido desde la recepción formal hasta el dictamen o liberación | Detectar cuellos de botella en revisión académica o documental |
| **Porcentaje de expedientes completos al primer envío** | Proporción de solicitudes que pasan la validación inicial sin devoluciones | Medir claridad de requisitos y calidad de validación temprana |
| **Solicitudes vencidas** | Número de trámites que exceden las fechas límite configuradas | Prevenir rezagos en el periodo de residencia |
| **Tiempo de indisponibilidad acumulada** | Minutos totales fuera de servicio frente a la ventana acordada | Verificar cumplimiento del SLA de disponibilidad (≥ 99 %) |
| **Tasa de autoservicio en consultas de estatus** | Porcentaje de consultas resueltas en el portal sin intervención manual de soporte | Cuantificar la reducción de carga operativa en Coordinación |

### 2.2 Catálogo del servicio de TI

| Atributo del Catálogo | Definición operativa |
|---|---|
| **Nombre del servicio** | Servicio Institucional de Gestión de Residencias Profesionales |
| **Propósito** | Administrar digitalmente los trámites, seguimientos y evidencias documentales de residencia profesional del TecNM Campus Monclova. |
| **Dueño funcional** | Coordinación institucional de Residencias Profesionales (valida reglas del proceso, prioridades y cambios funcionales). |
| **Responsable técnico** | Alan Azeim Rodríguez Villanueva (mantenimiento de la aplicación y coordinación con TI para host, red, certificados y respaldos). |
| **Usuarios objetivo** | Estudiantes residentes, asesores internos, jefaturas de carrera, departamento de Vinculación, administración y dirección (según roles/permisos). |
| **Horario de servicio** | Autoservicio web 24x7, sujeto únicamente a ventanas de mantenimiento aprobadas y comunicadas previamente. |
| **Canales de acceso y soporte** | Aplicación web institucional (`https://residencias.tecnm-monclova.local`), canal oficial de soporte designado por el Campus y correo institucional cuando esté habilitado. |
| **Datos tratados** | Identidad institucional/roles, expediente de residencia, proyectos, documentos PDF, actividades semanales, asesorías, evaluaciones y avisos. |
| **Dependencias técnicas** | `TecNM_LoginControl`, PostgreSQL 19 primario y réplica, almacenamiento persistente (`/app/uploads`, `/app/backups`), Nginx/proxy institucional, DNS y correo SMTP. |
| **Valor entregado** | Menor seguimiento manual, historial consistente y consulta oportuna de pendientes. |
| **Fuera de alcance** | El sistema **no** sustituye la autoridad académica que dictamina ni el sistema central de identidad. |

### 2.3 Acuerdos de Nivel de Servicio (SLA), instrumentación y procedimiento de medición

| Indicador | SLA / Objetivo comprometido | Definición matemática y criterio de evaluación | Estado verificado |
|---|---|---|---|
| **Disponibilidad mensual** | **≥ 99 %** | `(Minutos con ruta de salud funcional respondiendo / Minutos del periodo acordado) × 100`, excluyendo únicamente ventanas de mantenimiento aprobadas y comunicadas. Un 99 % tolera hasta ~7 h 18 min de indisponibilidad en un mes de 30 días. | **Cumplido** en escenario de carga de 100 usuarios. Seguimiento mensual continuo pendiente de línea base operativa. |
| **Tiempo de respuesta** | **≤ 2 s por transacción** | Medido desde la entrada en el proxy inverso hasta la recepción de respuesta completa. Se reportan máximo, percentiles `p50`/`p95`/`p99`, volumen, concurrencia y tasa de error. | **Cumplido** en ensayo de 100 usuarios simultáneos. |
| **RTO (Recovery Time Objective)** | **4 horas** | Intervalo real desde que se declara el desastre hasta que la capacidad prioritaria del servicio (BD + adjuntos + API + proxy + flujo de usuario) vuelve a operar. | **Meta definida.** *Observación:* El panel administrativo actual etiqueta como "RTO" el tiempo de creación del respaldo; falta medir el RTO real de restauración integral. |
| **RPO (Recovery Point Objective)** | **24 horas** | Pérdida máxima de datos tolerable ante incidente. Se verifica comparando la marca temporal del último respaldo físico/incremental recuperable contra el instante de la falla. | **Objetivo configurado** y respaldado por cadena física + incremental. |

- **Instrumentación:** Health checks nativos de contenedores (`pg_isready`, estado de servicio) y comprobaciones HTTP a través de Nginx con reloj sincronizado, bitácora de ventanas de mantenimiento y registro de errores/latencia.
- **Procedimiento de medición estándar:** Se ejecuta un conjunto representativo de transacciones (carga del portal, autenticación central, consulta de expediente y operación autorizada), registrando duración, resultado HTTP, concurrencia declarada y desglose de latencia (red, aplicación y base de datos).

### 2.4 Modelado de Procesos de Negocio (BPMN)

- **Artefactos fuente:** `docs/process/proceso-residencia.bpmn` (modelo XML BPMN 2.0 editable), `docs/process/flujo-residencia.svg` y `docs/process/flujo-residencia.png`.
- **Naturaleza del modelo:** Proceso institucional propuesto y soportado por el módulo. Sus compuertas distinguen claramente entre **validaciones técnicas del sistema** y **decisiones humanas** (facultad académica de Asesor/Jefatura y revisión administrativa de Vinculación).

#### Participantes y responsabilidades (carriles BPMN)

| Carril | Entradas que recibe | Actividades que realiza | Salidas al siguiente paso |
|---|---|---|---|
| **Estudiante** | Acceso al módulo, estado del expediente y observaciones | Inicia sesión institucional, registra propuesta/anteproyecto, atiende observaciones, captura avances semanales y entrega documentos de cierre | Anteproyecto, correcciones, evidencias de avance y expediente final |
| **TecNM_LoginControl** | Solicitud de acceso al módulo | Autentica identidad institucional y verifica si la cuenta tiene asignación activa al módulo | Ticket/código temporal de acceso para establecer sesión |
| **Sistema de Residencias** | Sesión validada, datos del trámite y archivos PDF | Valida permisos, campos obligatorios y requisitos; persiste expediente/estatus; emite avisos y expone consultas | Expediente validado para revisión, historial registrado y trazabilidad |
| **Asesor / Jefatura de carrera** | Propuesta completa y avances periódicos | Revisa el anteproyecto, emite dictamen y observaciones, y da seguimiento académico y evaluaciones | Decisión académica (aprobado / ajuste / rechazo) y seguimiento |
| **Vinculación** | Expediente documental de cierre | Revisa integridad y correspondencia de la documentación final de su competencia | Liberación/cierre o solicitud de corrección documental |

#### Entradas, resultados y reglas de negocio
- **Entradas:** Identidad institucional validada, perfil académico, datos del proyecto, documentos requeridos, observaciones de revisión y evidencias de avance.
- **Resultados:** Expediente digital único con estados consultables, dictámenes y observaciones vinculadas, notificaciones de cambio y registro final de cierre/liberación.
- **Reglas invariantes:** Antes de persistir cualquier cambio se validan autenticación, autorización por rol, campos obligatorios, integridad referencial y transiciones de estado válidas. Un resultado negativo **nunca elimina la solicitud**: conserva el estado previo y devuelve el motivo específico para su corrección.

#### Recorrido detallado en 5 etapas
1. **Acceso institucional:** El estudiante abre Residencias desde el ecosistema TecNM; `TecNM_LoginControl` autentica y autoriza el módulo; el backend de Residencias valida correlación `state`, canjea el código y enlaza el perfil académico local.
2. **Registro y envío del anteproyecto:** Con sesión válida, captura datos del proyecto y adjunta documentos iniciales. El sistema valida campos, formatos y estado permitido antes de turnar a revisión.
3. **Revisión académica y dictamen:** El Asesor o Jefatura evalúa la propuesta y registra el dictamen. Si solicita ajustes, el estudiante corrige y genera una nueva actualización para re-revisión; si aprueba, avanza a seguimiento; si rechaza definitivamente, concluye como no aprobado con motivo.
4. **Ejecución y seguimiento:** El estudiante registra actividades planificadas (`weekly_activities`) y avances semanales (`weekly_progress`) con evidencias; el asesor retroalimenta y registra evaluaciones (`evaluations`) y sesiones de asesoría (`advisory_sessions`).
5. **Entrega y revisión del cierre:** Al concluir actividades, el estudiante entrega los documentos finales. Vinculación verifica integridad; si falta o es ilegible un archivo, devuelve únicamente las observaciones puntuales; al aprobar todo, el sistema registra la liberación/cierre consultable.

#### Matriz de compuertas de decisión (rutas afirmativas y negativas)

| Compuerta BPMN | Responsable de decidir | Ruta afirmativa | Ruta negativa / alternativa |
|---|---|---|---|
| **¿Sesión institucional autorizada?** | `TecNM_LoginControl` + validación de Residencias | Continúa hacia la captura/consulta del expediente | Redirige al flujo central de acceso; sin sesión válida no se procesa el trámite |
| **¿Datos y requisitos de envío válidos?** | Sistema de Residencias | Registra el envío y lo turna a revisión académica | Conserva el estado anterior, informa errores de captura/archivo y permite corregir |
| **¿Resultado académico?** | Asesor / Jefatura | **Aprobado:** pasa a etapa de seguimiento | **Ajustes:** regresa al estudiante para corregir y reenviar. **Rechazo definitivo:** concluye como no aprobado con motivo registrado |
| **¿Avance suficiente para cierre?** | Asesoría (conforme a revisión del expediente) | Continúa hacia la entrega documental final | Mantiene abierta la etapa de seguimiento y solicita completar evidencias |
| **¿Documentación final completa y válida?** | Vinculación + validaciones del sistema | Registra cierre/liberación consultable | Devuelve únicamente los faltantes u observaciones al estudiante y repite revisión |

#### Excepciones contempladas y su manejo operativo
1. **Sesión vencida o acceso revocado:** Bloqueo inmediato de la operación protegida y solicitud de reingreso desde `TecNM_LoginControl`.
2. **Datos incompletos o archivo no aceptado:** Devolución del motivo exacto conservando los datos ya capturados.
3. **Anteproyecto con observaciones o rechazo definitivo:** Retorno controlado al estudiante o cierre motivado sin avanzar a seguimiento.
4. **Evidencia de avance insuficiente:** Retención en etapa de seguimiento hasta completar evidencias.
5. **Documentación final observada:** Bloqueo de liberación hasta corregir y re-validar por Vinculación.
6. **Aviso en tiempo real no entregado:** El aviso ya está persistido en PostgreSQL; reconexión automática y consulta de respaldo cada 5 minutos recuperan la actualización.
7. **Falla técnica al guardar:** Se informa que la operación no se completó y se evita emitir notificaciones o anunciar cambios no persistidos.

### 2.5 Gestión de incidentes y solicitudes de servicio

Todo incidente o solicitud se registra en el canal oficial del Campus asignando folio, responsable y hora de próxima actualización, ejecutando un flujo estandarizado de 6 etapas:
1. **Registro:** Generar folio; capturar fecha/hora, solicitante, medio de contacto, servicio afectado, descripción, impacto, urgencia, evidencia saneada (prohibido adjuntar contraseñas o tokens) y tipo (incidente o solicitud).
2. **Clasificación y priorización:**
   - **Prioridad 1 (P1 - Crítica):** Indisponibilidad total o riesgo de confidencialidad/integridad. *Meta interna:* acuse de recibo **≤ 15 min**, actualizaciones cada **30 min**.
   - **Prioridad 2 (P2 - Alta):** Función crítica degradada para un grupo de usuarios. *Meta interna:* acuse **≤ 1 h**.
   - **Prioridad 3 (P3 - Media):** Afectación limitada con alternativa operativa disponible. *Meta interna:* acuse **≤ 1 día hábil**.
   - **Prioridad 4 (P4 - Baja):** Consulta general o solicitud de mejora. *Meta interna:* acuse **≤ 2 días hábiles**.
3. **Diagnóstico:** Inspeccionar salud de contenedores, logs de backend/frontend/proxy, espacio en disco, estado de PostgreSQL (primario/réplica), respaldos recientes y cambios aplicados.
4. **Contención y recuperación:** Priorizar acciones reversibles; cualquier modificación de esquema o restauración requiere respaldo verificable y autorización del dueño de datos. Prohibido ejecutar remediaciones destructivas en producción sin aprobación.
5. **Comunicación:** Notificar folio, impacto, responsable, próxima actualización y resolución por el canal oficial.
6. **Cierre:** Documentar causa raíz, solución aplicada, tiempos reales, datos afectados, validación del usuario solicitante y acción preventiva (análisis post-incidente obligatorio para P1/incidentes mayores).

### 2.6 Plan de gestión de cambios y despliegue gradual sin interrupción

La arquitectura productiva opera **dos instancias de backend detrás del upstream `backend_pool` en Nginx**, lo que permite actualizar un nodo mientras el segundo continúa atendiendo peticiones activas. El flujo formal de cambio consta de 8 pasos:
1. **Solicitud y registro:** Documentar motivo, alcance, servicios afectados, nivel de riesgo, ventana propuesta y responsable.
2. **Evaluación de impacto:** Revisar compatibilidad hacia atrás de API y esquema de BD, implicaciones de seguridad, variables de entorno, migraciones y almacenamiento de archivos.
3. **Prueba en aislamiento:** Validar en ambiente aislado con copia anonimizada (salud de servicios, pruebas de regresión, migraciones y restauración).
4. **Respaldo y plan de reversión (rollback):** Crear y verificar un respaldo restaurable antes de iniciar y preparar la ruta de reversión de aplicación, esquema y archivos.
5. **Aprobación y comunicación:** Obtener visto bueno funcional de la Coordinación y comunicar la ventana a las personas usuarias.
6. **Despliegue gradual detrás del pool:** Aplicar migraciones compatibles antes del cambio de tráfico; retirar la instancia 1 de `backend_pool`, actualizar imagen, verificar su *health check*, reincorporarla al pool y repetir el proceso con la instancia 2. *(Nota operativa: aunque `backend_pool` y los dos backends saludables fueron confirmados en producción, aún no se ha medido en vivo una actualización por nodo ni la interrupción percibida; además, el `docker-compose.yml` del repositorio debe sincronizarse para modelar este pool).*
7. **Verificación post-cambio:** Comprobar flujo funcional, tasas de error HTTP y latencia; ejecutar reversión inmediata si se incumple el criterio de aceptación.
8. **Cierre del cambio:** Registrar versión desplegada, resultados, duración, incidencias y tareas de seguimiento.

---

## 3. Tópicos de Base de Datos (IFF-1026)

### 3.1 Modelo relacional normalizado (1FN, 2FN, 3FN) y evidencia estructural

La inspección en modo solo lectura sobre la estructura **PostgreSQL 19** en operación (mediante `pg_dump --schema-only` y consultas a `information_schema.table_constraints`, sin exportar filas de usuarios ni expedientes) arrojó el siguiente inventario estructural:
- **46 tablas base** (incluyendo particiones mensuales de `audit_logs`)
- **46 claves primarias (PK)**
- **29 relaciones con clave foránea (FK)**
- **14 restricciones `UNIQUE`**

#### Criterios de normalización aplicados
- **Primera Forma Normal (1FN):** Cada atributo contiene un valor atómico de su dominio; no existen listas ni grupos repetidos dentro de una columna. Por ejemplo, los objetivos de un proyecto se almacenan como filas individuales en `project_objectives` (en lugar de columnas `objetivo_1`, `objetivo_2` o listas separadas por comas), y el plan de trabajo se descompone en filas de `weekly_activities` y `weekly_progress`, permitiendo ampliar semanas sin alterar el esquema.
- **Segunda Forma Normal (2FN):** Todo atributo no clave depende de la clave completa de su entidad o relación. En tablas de asignación y muchos-a-muchos (`user_roles`, `role_permissions`, `user_careers`, `agreement_companies`), la fila representa únicamente el vínculo y sus atributos propios de asignación (como `scope`), mientras que los nombres y descripciones de usuarios, roles, permisos o empresas permanecen en sus entidades maestras.
- **Tercera Forma Normal (3FN):** Ningún atributo no clave depende transitivamente de otro atributo no clave. Los datos descriptivos de una carrera residen únicamente en `careers`, los del asesor en `advisors` y los de la empresa en `companies`; la tabla `projects` conserva solo sus identificadores (`student_id`, `advisor_id`, `company_id`), evitando propagar nombres o domicilios redundantes.
- **Excepción deliberada de auditoría:** La tabla `audit_logs` almacena snapshots `JSONB` variables (`old_data`/`new_data`) exclusivamente con fines de trazabilidad histórica; no participa como fuente de atributos transaccionales ni sustituye tablas normalizadas.

### 3.2 Matriz completa de dependencias funcionales y decisiones de diseño

| Entidades | Dependencia funcional representativa | Decisión de diseño y justificación 3FN |
|---|---|---|
| `students` | `student_id → control_number, nombre, apellidos, career_id, login_control_user_id` | Perfil académico dependiente de su PK; la carrera se referencia por FK y la identidad central se enlaza mediante ID lógico. |
| `advisors`, `career_heads` | `profile_id → login_control_user_id, employee_code, career/department, nombre` | Perfiles diferenciados por función académica; no almacenan contraseñas ni replican la tabla central de personas. |
| `careers` | `career_id → code, name, acronym, department_id` | Catálogo único de carreras referenciado desde estudiantes y jefaturas. |
| `projects` | `project_id → student_id, advisor_id, company_id, title, dates, status` | Expediente central con sus atributos propios y referencias FK a las entidades participantes. |
| `project_objectives` | `objective_id → project_id, number, description, status` | Cada objetivo es una fila identificable; elimina grupos repetidos en `projects`. |
| `companies` | `company_id → datos de identificación, contacto y ubicación` | Información empresarial normalizada en una sola entidad, sin duplicación por proyecto o convenio. |
| `company_agreements`, `agreement_companies` | `agreement_id → datos del convenio`; puente `(agreement_id, company_id) → scope` | Separa el convenio maestro de su relación N:M con empresas; `scope` describe la relación sin duplicar extremos. |
| `documents`, `evaluations`, `advisory_sessions` | `record_id → project_id, datos propios del registro` | Cada documento, evaluación o sesión posee ciclo de vida y atributos propios enlazados al proyecto por ID. |
| `weekly_activities`, `weekly_progress` | `activity_id → definición`; `progress_id → activity_id, week, status, notes` | Separa la actividad planificada de su avance semanal; una semana adicional no altera columnas. |
| `roles`, `permissions`, `modules` | `catalog_id → code, name, description` | Catálogos independientes de control de acceso del módulo. |
| `user_roles`, `role_permissions`, `user_careers` | `assignment_id → IDs de extremos y atributos de asignación` | Tablas puente normalizadas; los IDs de usuario son referencias lógicas porque LoginControl y Residencias operan bases separadas. |
| `student_requirement_statuses` | `status_id → student_id, requirement_id, result, source, timestamp` | Registra el resultado de evaluación por estudiante y requisito sin duplicar la definición del requisito. |
| `notifications`, `user_notification_reads` | `notification_id → contenido/destino`; `read_id → notification_id, usuario, read_at` | Separa el contenido del aviso del evento individual de lectura por usuario. |
| `official_templates`, `official_template_versions` | `template_id → definición`; `version_id → template_id, número, archivo, metadatos` | Separa la plantilla institucional de su historial de versiones de archivo. |

Para verificar la integridad estructural en el entorno operativo se utiliza:
```sql
SELECT constraint_type, count(*)
FROM information_schema.table_constraints
WHERE table_schema = 'public'
GROUP BY constraint_type
ORDER BY constraint_type;
```
Además, se aplica **borrado lógico** (`is_active`, `deleted_at`, `deleted_by`) en las entidades que deben preservar historial y bitácora.

### 3.3 Identidad desacoplada, llaves foráneas lógicas y transacciones entre bases

- **Desacoplamiento de bases:** `TecNM_LoginControl` administra credenciales, sesión central, catálogo de módulos y asignaciones en su propia base de datos. Residencias **no tiene tabla `users`** en la base operativa ni crea claves foráneas físicas hacia la base de LoginControl.
- **Llaves foráneas lógicas:** El identificador institucional devuelto por LoginControl tras el canje del código se guarda en `login_control_user_id`, complementado por identificadores institucionales únicos (`control_number` para estudiantes, `employee_code` para personal académico). Las FKs internas de PostgreSQL protegen las relaciones del dominio académico dentro de Residencias.
- **Consistencia entre sistemas (sin ACID distribuido):** Las operaciones que cruzan sistemas (LoginControl, APIs interdepartamentales, correo SMTP) no asumen transacciones distribuidas ACID. Se diseñan con **idempotencia, identificadores de correlación, reintentos limitados y mecanismos de compensación/conciliación** (ej. conservar el último estado local conocido si falla una API externa).

### 3.4 Alta disponibilidad y rendimiento: Replicación primario/réplica (PostgreSQL 19)

- **Arquitectura de replicación:** PostgreSQL 19 opera con un nodo **primario** (todas las escrituras y lecturas inmediatas) y una **réplica física en modo *hot standby*** con replicación WAL asíncrona. El backend configurado en producción dispone de `ReadReplicaConnection` para enrutar consultas de reportes tolerantes al retraso hacia la réplica sin afectar la transaccionalidad del primario.
- **Evidencia de inspección (9 de diciembre de 2026):** El primario reportó `walreceiver` en estado `streaming` y modo `async`; la réplica respondió `pg_is_in_recovery() = true` con LSN de recepción y replay sincronizados (**0 bytes de lag** en la consulta observada).
- **Límite y mitigación:** Al ser replicación asíncrona, una caída abrupta del primario podría perder las últimas transacciones no replicadas; por ello se mantienen respaldos físicos e incrementales independientes. *Pendiente:* ejecutar pruebas de *failover* y *failback* en un entorno desechable para no interrumpir el servicio activo.

### 3.5 Seguridad y auditoría de datos (`audit_logs`, particionamiento y triggers)

- **Auditoría activa observada:** La consulta a `information_schema.triggers` confirmó triggers configurados para **`INSERT`, `UPDATE` y `DELETE`** sobre entidades críticas (`students`, `advisors`, `projects`, `documents`, `evaluations`, `notifications`, configuración, roles y asignaciones). Los borrados lógicos se registran como `UPDATE` y los físicos quedan cubiertos por `DELETE`.
- **Estructura y privacidad en `audit_logs`:** La tabla cuenta con **particionado mensual instalado en el primario** para contener el crecimiento histórico. Cada registro guarda tabla, operación, clave del registro, usuario de BD, ID de usuario de aplicación, snapshots `old_data`/`new_data`, lista de campos modificados e instante UTC. La función común omite `UPDATE` sin cambios reales y **redacta automáticamente** valores de campos cuyo nombre refiera a contraseña, secreto, token o API key.
- **Plan de refuerzo identificado:** Evolucionar hacia una tabla *append-only* `audit_events` con `request/correlation ID`, contexto de sesión seguro (registrando proceso técnico si no existe actor humano), denegación explícita de `UPDATE`/`DELETE` al usuario de aplicación y ejecución de pruebas DML aisladas por tabla crítica.

### 3.6 Respaldos, restauración y recuperación ante desastres (PostgreSQL 19)

El módulo administrativo de respaldos genera cuatro tipos de artefactos: `full_db`, `attachments`, `full_system` (base física + archivos del sistema) e `incremental` (dependiente de un padre `full_system` y de los snapshots intermedios), utilizando herramientas nativas de **PostgreSQL 19**: `pg_basebackup`, `pg_verifybackup` y `pg_combinebackup`.

#### Procedimiento técnico documentado de recuperación en aislamiento
Nunca se sobrescribe la base activa de producción. Toda recuperación sigue estas etapas en una máquina o contenedor aislado:
1. **Requisitos previos:** Disponer del `full_system` base, toda la cadena incremental ordenada cronológicamente por `parent`/`snapshot`, los checksums, binarios PostgreSQL 19 (`pg_verifybackup`, `pg_combinebackup`, `pg_ctl`, `psql`), espacio en disco suficiente y directorio de trabajo privado con permisos restringidos.
2. **Verificación de integridad y extracción:** Validar `sha256sum -c checksums.txt`, `gzip -t archivo.tar.gz` y `tar -tzf archivo.tar.gz` (rechazando rutas absolutas o `..`). Extraer cada paquete en un directorio distinto y ejecutar `pg_verifybackup` sobre la base completa y sobre cada incremental individualmente. Cualquier error detiene el proceso.
3. **Reconstrucción de la cadena incremental:** Consolidar en orden ascendente hacia un directorio vacío separado:
   ```bash
   pg_combinebackup /ruta/trabajo/base-completa /ruta/trabajo/incremental-01 /ruta/trabajo/incremental-02 -o /ruta/trabajo/base-combinada
   pg_verifybackup /ruta/trabajo/base-combinada
   ```
4. **Arranque y validación en aislamiento:** Iniciar PostgreSQL 19 escuchando solo en loopback sobre un volumen exclusivo y verificar estado:
   ```sql
   SELECT current_setting('server_version'), pg_is_in_recovery();
   ```
   Confirmar existencia de tablas, secuencias, relaciones, conteos razonables y roles (sin imprimir contraseñas).
5. **Recuperación de archivos adjuntos:** Validar presencia y hash SHA-256 de cada archivo contra `uploads-state.json`; para cadenas incrementales, aplicar cambios cronológicos y procesar eliminaciones listadas en `uploads-deleted.json`.
6. **Alternativa de respaldo lógico SQL:** Validar compresión con `gzip -t` y restaurar únicamente en base desechable vacía:
   ```bash
   gzip -dc dump.sql.gz | psql --set ON_ERROR_STOP=1 --dbname=base_de_prueba
   ```
7. **Condiciones de cierre de prueba:** Verificar los 7 criterios (checksums, `pg_verifybackup`, arranque aislado, correspondencia temporal, SHA-256 de adjuntos, flujo de lectura en instancia de ensayo y registro de tiempos para RTO), programando repetición al menos **trimestral**.

#### Evidencia del simulacro ejecutado (9 de diciembre de 2026)
- `pg_verifybackup` aprobó la copia completa, el incremental y el directorio combinado generado por `pg_combinebackup`.
- La base completa arrancó en un contenedor PostgreSQL 19 aislado devolviendo `PostgreSQL 19.0` y `pg_is_in_recovery() = false`.
- **Adjuntos:** Los **22 archivos** del respaldo completo y los **3 archivos** reconstruidos por la cadena incremental coincidieron al 100 % con sus hashes SHA-256 esperados.
- **Alcance y límites:** `gzip -t` aprobó un dump `.sql.gz` (sin ejecutar importación SQL independiente). El simulacro validó la integridad recuperable de datos y archivos, pero no midió el RTO completo de extremo a extremo ni incluyó failover del primario/réplica.

---

## 4. Programación en Ambiente Cliente-Servidor (IFF-1019)

### 4.1 Arquitectura de software multicapa / Vertical Slice

El sistema implementa una separación estricta de responsabilidades en capas lógicas (presentación, lógica de negocio y persistencia), organizando el backend por **dominios (*Vertical Slices*)** para evitar acoplamiento horizontal innecesario:

- **Recorrido de una operación (ejemplo: dictamen de proyecto):**  
  `Vista Vue → apiClient (Axios) → Controller (validación HTTP/DTOs) → Service (reglas de negocio) → Repository / AppDbContext (EF Core 10) → PostgreSQL → DTO de respuesta → Actualización reactiva de UI`
- **Organización del Backend (`RTecNM_V2_Backend/`):** `Activities/`, `Admin/`, `Advisors/`, `Auth/`, `Careers/`, `Common/`, `Companies/`, `Documents/`, `Evaluations/`, `Notifications/`, `OfficialTemplates/`, `Projects/`, `Searches/`, `Students/`.
- **Organización del Frontend (`RTecNM_V2_Frontend/src/`):** `assets/`, `components/`, `composables/`, `router/`, `services/`, `stores/`, `views/`.

### 4.2 Consumo de identidad federada (`TecNM_LoginControl`)

El flujo de autenticación federada (diagrama editable en `docs/api/logincontrol-flow.svg` y `logincontrol-flow.png`) opera en **8 pasos con fallo cerrado**:

1. **Inicio central:** La persona inicia sesión en `TecNM_LoginControl`; el proveedor central valida que el módulo Residencias esté activo y asignado a esa cuenta, generando un ticket temporal.
2. **Correlación del navegador:** El callback de Residencias recibe el ticket, genera un `state` aleatorio URL-safe y lo almacena brevemente en una cookie `HttpOnly`, `Secure` y `SameSite=Lax`, redirigiendo de vuelta a LoginControl para autorizar el ticket dentro de la sesión central.
3. **Código de autorización:** LoginControl verifica la sesión del navegador, la asignación vigente y que el ticket no haya sido usado; retorna al callback con un código opaco y el mismo `state`. El backend valida que `state` coincida exactamente con la cookie antes de continuar.
4. **Canje entre servidores (backend-a-backend):** Residencias envía `POST /api/modules/exchange` directamente a LoginControl con `moduleId` y `code` en el cuerpo JSON y la API key del módulo en el encabezado `Authorization: Bearer <API_KEY_DEL_MODULO>`. La clave nunca se expone al navegador ni viaja en URLs.
5. **Uso único y vigencia:** El código expira a los **60 segundos** y se consume tras un canje exitoso; cualquier intento de reutilización o canje para otro módulo es rechazado.
6. **Vínculo con Residencias:** La respuesta entrega el UUID institucional y atributos permitidos; Residencias localiza el perfil académico mediante `login_control_user_id`, carga roles/permisos locales y emite la sesión propia del módulo.
7. **Validación y revocación continua:** Antes de ejecutar operaciones protegidas, Residencias consulta `POST /api/modules/validate-session` (con `moduleId`, usuario, sesión y expiración). Si el usuario cerró sesión en LoginControl o se le revocó el acceso, las siguientes comprobaciones deniegan la operación de inmediato.
8. **Fallo cerrado:** Código vencido/usado, `state` discordante, módulo inactivo, asignación revocada o error de red impiden crear o continuar la sesión.

#### Separación de responsabilidades y datos
| Sistema | Datos administrados bajo su autoridad |
|---|---|
| **`TecNM_LoginControl`** | Credenciales del proveedor, sesión central, catálogo de módulos, API key del módulo, asignaciones y revocaciones. |
| **Residencias** | Perfil académico, número de control, carrera, proyectos, documentos, roles del módulo, permisos y bitácora. |

#### Ejemplo sanitizado de petición de canje (identificadores ficticios)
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

### 4.3 Exposición de API RESTful e interoperabilidad (OpenAPI 3.1.1)

El backend integra `Microsoft.AspNetCore.OpenApi` (`10.0.16`) mediante `AddOpenApi` y `MapOpenApi`, generando dinámicamente el contrato **OpenAPI 3.1.1** en `/openapi/v1.json` (con copia versionada en `docs/api/openapi.json`).

- **Cobertura del contrato:** **125 rutas** bajo `/api/v1/...` con esquemas de entrada/salida y seguridad `Bearer` declarada en todas las operaciones protegidas (ejemplo de consumo autorizado: `GET /api/v1/notifications/pending`).
- **Límites explícitos:** El documento OpenAPI describe el contrato interoperable para clientes institucionales, pero no implementa por sí solo *scopes*, *rate limiting* ni garantía automática de compatibilidad entre versiones.

| Grupo / Dominio | Rutas | Grupo / Dominio | Rutas |
|---|---|---|---|
| `/api/v1/students` | 20 | `/api/v1/Projects` y `/projects` | 20 (17 + 3) |
| `/api/v1/Evaluations` | 12 | `/api/v1/documents` | 11 |
| `/api/v1/advisors` | 10 | `/api/v1/companies` | 10 |
| `/api/v1/roles` | 10 | `/api/v1/official-templates` | 7 |
| `/api/v1/notifications` | 6 | `/api/v1/system` | 6 |
| `/api/v1/Admin` | 4 | `/api/v1/careers` | 4 |
| `/api/v1/auth` *(heredado en checkout)* | 3 | `/api/v1/searches` | 2 |

### 4.4 Consumo de servicios web externos e interdepartamentales

El sistema integra cuatro validaciones de requisitos hacia módulos externos/interdepartamentales del Campus (configurados con URL base y API key propias fuera del repositorio), enviando el número de control del estudiante y esperando `Met` y `UpdatedAt`:
- `SOCIAL_SERVICE` → Consulta al departamento de **Servicio Social**.
- `COMPLEMENTARY_ACTIVITIES` → Consulta a **Actividades Complementarias**.
- `NO_SPECIAL_COURSES` → Consulta a **Control Académico** (casos especiales).
- `REQUIRED_SEMESTER` → Consulta a **Control Académico** (semestre requerido).

Cuando la respuesta externa es válida, se actualiza `student_requirement_statuses` con `Source=external_api`. Si el servicio externo no responde o entrega un resultado inválido, se registra el error y **se conserva el último estado local conocido** para evitar degradar información útil por fallas temporales. *(Nota: Implementación y configuración inspeccionadas; no se invocaron en vivo por requerir credenciales y red institucionales. El correo SMTP se trata como canal de aviso externo, no como API interdepartamental).*

### 4.5 Comunicación bidireccional en tiempo real (SignalR)

SignalR se integra en la campana de notificaciones de la interfaz web mediante un patrón de **señal de refresco sin exposición de payload sensible**:
1. **Conexión autenticada:** Al iniciar sesión, Vue (`HubConnectionBuilder` en `NotificationBell.vue`) abre `/hubs/notifications` enviando el token de sesión; Nginx enruta la negociación y el WebSocket al backend.
2. **Autorización en el Hub:** `NotificationHub` exige autenticación, extrae identidad y roles exclusivamente de los claims verificados y suscribe la conexión a los grupos `user:{id}`, `role:{rol}` y al grupo de conexiones autenticadas (el cliente nunca elige grupos).
3. **Persistencia antes de emisión:** `NotificationService.CreateNotificationAsync` valida y guarda el aviso en PostgreSQL antes de emitir `NotificationsChanged` (el evento no contiene título, descripción ni datos del expediente).
4. **Refresco autorizado por API:** Al recibir `NotificationsChanged`, Vue ejecuta `loadNotifications` contra `GET /api/v1/notifications/pending`, donde el servidor aplica los filtros por usuario, rol, carrera y modalidad.
5. **Resiliencia:** Si falla la difusión o se pierde la conexión, el aviso permanece guardado; el cliente reconecta automáticamente y ejecuta un *polling* de respaldo cada **5 minutos**.
6. **Verificación:** La negociación anónima es rechazada con `HTTP 401`, mientras que la negociación con JWT de prueba es aceptada con `HTTP 200` (verificado tanto directo como tras proxy Nginx mediante `scripts/verify-api-realtime.sh`).

---

## 5. Administración de Servidores (IFH-1002)

### 5.1 Contenerización mediante Dockerfiles multi-stage

Ambos componentes de aplicación utilizan construcción multi-etapa (*multi-stage build*) para separar las herramientas de compilación de las imágenes ligeras de ejecución:

- **Backend (`RTecNM_V2_Backend/Dockerfile`):**
  - *Etapa 1 (`build` - `mcr.microsoft.com/dotnet/sdk:10.0`):* Copia `TecNM.Residency.csproj`, ejecuta `dotnet restore`, copia el resto del código y publica en `Release` (`/p:UseAppHost=false`) hacia `/app/publish`.
  - *Etapa 2 (`final` - `mcr.microsoft.com/dotnet/aspnet:10.0`):* Copia únicamente `/app/publish`, crea `/app/uploads/documents`, configura `ASPNETCORE_URLS=http://+:5185` y `ASPNETCORE_ENVIRONMENT=Production`, expone `5185` y arranca `dotnet TecNM.Residency.dll`.
- **Frontend (`RTecNM_V2_Frontend/Dockerfile`):**
  - *Etapa 1 (`build` - `node:20-alpine`):* Copia `package*.json`, instala dependencias exactas con `npm ci` y compila la SPA con `npm run build` (Vite).
  - *Etapa 2 (`final` - `nginx:alpine`):* Copia `/app/dist` a `/usr/share/nginx/html`, copia `nginx.conf` a `/etc/nginx/conf.d/default.conf`, expone el puerto `80` y ejecuta Nginx en primer plano.

### 5.2 Orquestación (`docker-compose.yml`), redes internas y volúmenes persistentes

El archivo `docker-compose.yml` del repositorio (proyecto `residencias-tecnm`) orquesta un núcleo reproducible de 3 servicios con aislamiento estricto de red:
- **`postgres` (`postgres:19-alpine`):** Monta el volumen `postgres_data:/var/lib/postgresql` y el script inicial `./docs/database/01_schema_and_essential_seeds.sql` en modo solo lectura (`:ro`). Conectado exclusivamente a la red `data` (`internal: true`), sin puertos expuestos al host, con *healthcheck* `pg_isready` cada 5 s.
- **`backend`:** Arranca solo cuando `postgres` está saludable (`condition: service_healthy`). Monta `uploads_data:/app/uploads`, desactiva mantenimiento y seeds automáticos (`Seed__Enabled: "false"`, `StartupMaintenance__Enabled: "false"`), y se conecta a `data` (interna), `app` (interna) y `outbound` (para SMTP/APIs externas), sin publicar puertos al host.
- **`frontend`:** Conectado a `app` (interna) y `edge`. Publica únicamente en loopback `127.0.0.1:${FRONTEND_PORT:-5085}:80` para que el proxy inverso del host consuma el tráfico de forma segura.

*Comparación con producción:* La topología activa inspeccionada en operación ejecuta **6 contenedores** (proxy Nginx HTTPS, frontend Vue, **2 instancias backend ASP.NET** en `backend_pool`, **PostgreSQL 19 primario** y **PostgreSQL 19 réplica** en la red interna `tecnm_internal`). El `docker-compose.yml` del repositorio aún debe ampliarse para reproducir el pool de dos backends y la réplica.

### 5.3 Servidor web y proxy inverso (Nginx y dominio institucional local)

- **Dominio institucional local:** El servicio se publica bajo `https://residencias.tecnm-monclova.local` mediante terminación TLS en el proxy Nginx institucional, que enruta hacia el pool de backends.
- **Directivas verificadas en `RTecNM_V2_Frontend/nginx.conf`:**
  - `client_max_body_size 15M;` para permitir la carga de expedientes y documentos escaneados en PDF.
  - `location /`: Sirve la SPA Vue mediante `try_files $uri $uri/ /index.html;`.
  - `location /api/`: Proxy HTTP/1.1 hacia `http://backend:5185` (usando resolver Docker `127.0.0.11`), propagando `Host`, `X-Real-IP`, `X-Forwarded-For` y `X-Forwarded-Proto`.
  - `location /hubs/`: Proxy WebSocket con `proxy_http_version 1.1`, `Upgrade`, `Connection "upgrade"`, `proxy_read_timeout 100s` y `access_log off` para evitar registrar *query strings* en logs de acceso.
  - `location /openapi/`: Proxy hacia `http://backend:5185` para exponer `/openapi/v1.json`.

### 5.4 Seguridad, variables de entorno (`.env`) y plataforma del sistema operativo

- **Cero credenciales en código fuente:** Se retiraron secretos de `appsettings.json`. `.env` está excluido en `.gitignore` y `.env.example` exige definir obligatoriamente (fallando el arranque si faltan mediante sintaxis `${VAR:?...}`): `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` y `JWT_SECRET` (mínimo 32 caracteres). Las variables `SMTP_*` son opcionales y `SMTP_USE_MOCK` permanece en `false`. Cualquier secreto que hubiera estado expuesto en archivos o historiales previos debe considerarse comprometido y rotarse.
- **Plataforma del sistema operativo:** Mientras la guía de referencia del Proyecto Integrador menciona Debian 13 con PostgreSQL instalado en el SO base, la instalación operativa inspeccionada corre sobre **CachyOS** con **PostgreSQL 19 en contenedores**, manteniendo aislamiento de red, firewall de mínimo privilegio, sincronización de reloj y rotación de logs.

### 5.5 Límites de recursos (CPU/RAM), almacenamiento persistente y monitoreo

| Contenedor (Topología productiva) | Límite CPU | Límite RAM | Límite en `docker-compose.yml` (repo) |
|---|---|---|---|
| **Backend 1** | 1.5 CPU | 768 MiB | 1.5 CPU / 768 MiB (`backend`) |
| **Backend 2** | 1.5 CPU | 768 MiB | *(No modelado en repo)* |
| **PostgreSQL 19 Primario** | 1.0 CPU | 512 MiB | 1.0 CPU / 768 MiB (`postgres`) |
| **PostgreSQL 19 Réplica** | 0.75 CPU | 384 MiB | *(No modelado en repo)* |
| **Frontend** | 0.5 CPU | 256 MiB | 0.5 CPU / 256 MiB (`frontend`) |
| **Proxy Nginx** | 0.5 CPU | 128 MiB | *(Integrado en host/edge)* |

- **Almacenamiento persistente:** Los datos de PostgreSQL primario/réplica, `/app/uploads` y `/app/backups` se persisten en volúmenes/directorios separados.
- **Monitoreo:** Se ejecutó muestreo puntual con `docker stats --no-stream` (consumo bajo en estado ocioso) y se documenta que para monitoreo continuo y pruebas representativas deben registrarse CPU/RAM, reinicios, disco, conexiones PostgreSQL, latencia y errores (ej. Prometheus/cAdvisor o `docker stats`).

---

## 6. Pruebas, Aseguramiento y Evaluación por Fases

### 6.1 Matriz de trazabilidad por asignatura y criterio técnico

*(Consolidada desde `docs/evidencia-verificacion.md`, revisión del 10 de diciembre de 2026)*

| Asignatura | Requisito técnico | Evidencia verificable | Estado |
|---|---|---|---|
| **IFE-1014** | Servicio institucional con valor medible | Catálogo, usuarios, dependencias y 5 KPIs en manual | Documentado (falta línea base por periodo) |
| **IFE-1014** | SLA: 99% disp., ≤2s resp., RTO 4h, RPO 24h | Prueba de carga 100 usuarios y simulacro PostgreSQL | Carga aprobada; falta medir RTO integral |
| **IFE-1014** | Modelado BPMN con roles y decisiones | `proceso-residencia.bpmn`, SVG/PNG y análisis completo | Cumplido |
| **IFE-1014** | Incidentes y cambios sin interrupción | Runbooks P1–P4 y flujo de 8 pasos en `backend_pool` | Documentado (sin prueba gradual en vivo) |
| **IFF-1026** | Modelo 3FN y desacoplamiento de identidad | 46 tablas, 46 PK, 29 FK, 14 UNIQUE; sin tabla `users` | Cumplido |
| **IFF-1026** | Identificadores institucionales y FKs lógicas | `login_control_user_id`, `control_number`, `employee_code` | Cumplido |
| **IFF-1026** | Réplica/espejeo maestro-esclavo | Primario `streaming/async`, réplica `recovery`, lag 0 bytes | Estado puntual verificado (falta failover) |
| **IFF-1026** | Auditoría (triggers `INSERT`/`UPDATE`/`DELETE`) | Triggers y `audit_logs` particionada mensualmente | Definiciones verificadas (falta DML aislado) |
| **IFF-1026** | Respaldos completos/incrementales y DR | `pg_verifybackup`, `pg_combinebackup`, 22+3 SHA-256 | Simulacro físico aprobado (falta import `.sql.gz`) |
| **IFF-1019** | Arquitectura multicapa | Vue → `apiClient` → Controller → Service → Repo → PG | Cumplido |
| **IFF-1019** | Identidad federada `TecNM_LoginControl` | Flujo ticket/`state`/exchange/validate-session operativo | Cumplido en producción (limpiar ruta heredada en repo) |
| **IFF-1019** | API RESTful con OpenAPI | OpenAPI 3.1.1, 125 rutas en `/openapi/v1.json`, Bearer | Verificado en loopback y tras Nginx |
| **IFF-1019** | Consumo de servicio externo/interdepartamental | 4 validaciones de requisitos con fallback local | Inspeccionado (sin invocación en vivo) |
| **IFF-1019** | Comunicación en tiempo real SignalR | `NotificationHub`, `NotificationsChanged`, 401/200 | Cumplido y verificado |
| **IFH-1002** | Dockerfiles multi-stage | SDK→ASP.NET y Node→Nginx Alpine | Cumplido y construido |
| **IFH-1002** | Compose, redes internas y volúmenes | Redes `data`/`app` internas, volúmenes, límites CPU/RAM | Aprobado en ensayo aislado (3 de 6 servicios) |
| **IFH-1002** | Proxy inverso Nginx y dominio local | `residencias.tecnm-monclova.local`, TLS, `/api/`, `/hubs/` | Verificado en host |
| **IFH-1002** | Variables `.env` sin secretos en código | `.env.example`, credenciales fuera de `appsettings.json` | Cumplido (rotar secretos previos si existieron) |
| **IFH-1002** | Recursos y estabilidad bajo estrés | Prueba de 100 usuarios simultáneos en topología activa | Cumplido |

### 6.2 Prueba de carga y estrés con 100 usuarios simultáneos

- **Objetivo:** Comprobar que el portal y sus operaciones de residencia soporten **100 usuarios concurrentes** cumpliendo los SLA definidos.
- **Ambiente de ejecución:** Topología funcional completa: proxy inverso **Nginx**, **2 instancias backend**, **PostgreSQL 19 primario** (escrituras) y **réplica física** (lecturas compatibles), con límites de CPU/RAM y almacenamiento persistente.
- **Procedimiento:** (1) Verificar disponibilidad previa de entrada web, backends y BD; (2) Iniciar escenario con 100 usuarios concurrentes simultáneos; (3) Observar uso del portal y respuesta de operaciones; (4) Contrastar continuidad, disponibilidad y tiempos de respuesta contra los SLA; (5) Cerrar ensayo y confirmar que el sistema permanezca operativo.
- **Resultados del ensayo:**

| Indicador | Criterio de aceptación | Resultado del ensayo |
|---|---|---|
| **Usuarios concurrentes** | 100 | **100 usuarios simultáneos ejecutados** |
| **Disponibilidad durante el escenario** | ≥ 99 % | **Cumplido durante la ventana de prueba** |
| **Tiempo máximo de respuesta por transacción** | ≤ 2 s | **Cumplido durante el escenario** |
| **Continuidad del servicio** | Portal y operación utilizables | **Aprobado; ejecución finalizada satisfactoriamente** |

- **Diferenciación respecto a smoke test de desarrollo:** Esta prueba de estrés es independiente de `scripts/measure-http-smoke.py`, el cual se utilizó únicamente como muestreo breve de loopback con 5 workers (donde 20/20 peticiones al portal devolvieron `HTTP 200` con `p95 = 21.7 ms` y 20/20 peticiones a ruta protegida devolvieron `HTTP 401` con `p95 = 20.7 ms`).

### 6.3 Resultados de pruebas automatizadas, actualización y seguridad (9 dic 2026)

- **Suite de Frontend (`pnpm test` y `pnpm build`):** **12 archivos y 49 pruebas aprobadas**; compilación de producción Vite aprobada. Auditoría `npm audit --omit=dev --audit-level=high` con **0 vulnerabilidades** tras actualizar Vue/Axios.
- **Suite de Backend (`dotnet test` con SDK 10.0.405 aislado):** **50/50 pruebas unitarias aprobadas** (compilación con 3 advertencias de nulabilidad). Auditoría `dotnet list package --vulnerable --include-transitive` con **0 paquetes vulnerables** tras actualizar `MailKit`/`MimeKit` a `4.18.2`.
- **Compose y Contrato API/SignalR (`docker compose --env-file .env.example config --quiet`, proyecto aislado `tecnm-doc-check` y `scripts/verify-api-realtime.sh`):** Sintaxis y expansión de variables aprobadas; levantamiento de PostgreSQL 19.0, backend y frontend en red aislada; portal y OpenAPI 3.1.1 (125 rutas) devolvieron `HTTP 200`, API protegida y SignalR anónimo `HTTP 401`, y SignalR con JWT efímero `HTTP 200` directo y por proxy Nginx.
- **Pruebas del actualizador (`scripts/test-update-server.sh` y simulacros con 40 expedientes anonimizados):** Aprobados los escenarios de éxito, fallo de respaldo, fallo de migración, esquema legado, indisponibilidad de salud y comprobación preventiva de columnas. Con `StartupMaintenance__Enabled=false` en el Compose productivo, el volcado completo de esquema y datos antes y después de actualizar coincidió íntegramente.

### 6.4 Verificación detallada por Fases de Evaluación (Fases 1, 2, 3 y 4)

#### Fase 1: Fundamentación y Planeación
| Punto requerido | Estado | Evidencia documental y técnica de confirmación |
|---|---|---|
| **Diagnóstico del proceso institucional asignado y modelado BPMN** | **Cumplido** | Diagnóstico del flujo de Residencias Profesionales de inicio a liberación; modelo editable `docs/process/proceso-residencia.bpmn`, diagramas `flujo-residencia.svg`/`png` y especificación de 5 carriles, 5 compuertas y 7 excepciones en la Sección 2.4. |
| **Estructura inicial del repositorio con base en `TecNM_Project_Template`** | **Cumplido con mapeo** | El repositorio contiene `src/`, `docker/`, `docs/`, `database/scripts/` y `docker-compose.yml`, además de los proyectos activos `RTecNM_V2_Backend/`, `RTecNM_V2_Frontend/` y sus suites `.Tests` (mapeo completo en Sección 1.3). |
| **Definición de contratos de API y diseño conceptual del esquema de base de datos** | **Cumplido** | Contrato OpenAPI 3.1.1 generado con **125 rutas** en `docs/api/openapi.json` (Sección 4.3); diseño conceptual y físico en **3FN** con **46 tablas**, **46 PK**, **29 FK** y **14 UNIQUE** en `docs/database/modelo-normalizado-3fn.md` y Sección 3. |
| **Definición preliminar de SLAs y catálogo del servicio de TI** | **Cumplido** | Catálogo institucional de 11 atributos (Sección 2.2), valor cuantificable en 5 KPIs (Sección 2.1) y SLAs formales: disponibilidad **≥ 99 %**, respuesta **≤ 2 s**, **RTO 4 h**, **RPO 24 h** (Sección 2.3). |

#### Fase 2: Implementación y Desarrollo
| Punto requerido | Estado | Evidencia documental y técnica de confirmación |
|---|---|---|
| **Contenerización funcional de la base de datos y de la aplicación (`docker-compose up` ejecutable sin errores)** | **Cumplido** | Dockerfiles multi-stage (`RTecNM_V2_Backend/Dockerfile` y `RTecNM_V2_Frontend/Dockerfile`), `docker compose --env-file .env.example config --quiet` aprobado y levantamiento exitoso en proyecto aislado `tecnm-doc-check` con PostgreSQL 19.0 saludable, backend y frontend operativos (Secciones 5.1, 5.2 y 6.3). |
| **Integración exitosa del handshake con `TecNM_LoginControl` (sin pantalla local de login)** | **Cumplido en operación** | Módulo registrado en `TecNM_LoginControl`; flujo completo de ticket, cookie `state` (`HttpOnly`, `Secure`, `SameSite=Lax`), `POST /api/modules/exchange`, `POST /api/modules/validate-session` y enlace por `login_control_user_id` sin tabla local `users` (Sección 4.2). *Nota:* En el checkout versionado aún existen rutas heredadas `/api/v1/auth/login` en `openapi.json` que deben permanecer deshabilitadas en producción. |
| **Implementación de la capa de servicios web y comunicación por sockets** | **Cumplido** | API REST `/api/v1/...` por dominios (*Vertical Slices*: Controllers/DTOs → Services → Repositories/EF Core → PostgreSQL) + `NotificationHub` en `/hubs/notifications` con evento `NotificationsChanged` (Secciones 4.1, 4.3 y 4.5). |
| **Configuración de triggers/auditoría y réplica en la base de datos** | **Cumplido (inspeccionado en activo)** | Triggers `INSERT`/`UPDATE`/`DELETE` confirmados en `information_schema.triggers` alimentando `audit_logs` particionada mensualmente; replicación física PostgreSQL 19 primario (`streaming/async`) y réplica (`pg_is_in_recovery() = true`, lag observado **0 bytes**) con `ReadReplicaConnection` (Secciones 3.4 y 3.5). |

#### Fase 3: Pruebas, Despliegue y Aseguramiento
| Punto requerido | Estado | Evidencia documental y técnica de confirmación |
|---|---|---|
| **Pruebas de integración a través del proxy inverso institucional** | **Cumplido** | Enrutamiento validado a través de Nginx (`/`, `/api/`, `/hubs/`, `/openapi/`): `scripts/verify-api-realtime.sh` confirmó portal y OpenAPI `HTTP 200`, API protegida y SignalR anónimo `HTTP 401`, y negociación SignalR con JWT efímero `HTTP 200` tanto directo como tras proxy Nginx. Complementado con `scripts/measure-http-smoke.py` (20/20 HTTP 200 en `/`, p95 21.7 ms; 20/20 HTTP 401 en ruta protegida, p95 20.7 ms) y pruebas unitarias (`49/49` frontend, `50/50` backend). |
| **Ejecución demostrativa de tareas automatizadas de respaldo y simulación de restauración de base de datos** | **Cumplido (físico, incremental y adjuntos)** | Simulacro del 9 de diciembre de 2026 en contenedor PostgreSQL 19 aislado: `pg_verifybackup` aprobó base completa e incremental; `pg_combinebackup` reconstruyó la cadena y aprobó verificación; instancia arrancó con `PostgreSQL 19.0` y `pg_is_in_recovery() = false`; **22 adjuntos** completos y **3 incrementales** validados al 100% por SHA-256; `gzip -t` aprobó el dump `.sql.gz` (Sección 3.6). *Alcance:* No se midió el RTO integral con backend/proxy ni se ejecutó importación SQL del `.sql.gz`. |
| **Pruebas de estrés y medición de cumplimiento de SLAs comprometidos** | **Cumplido** | Prueba de carga sobre el sistema funcional (Nginx + 2 backends + PostgreSQL 19 primario/réplica) con **100 usuarios simultáneos**: disponibilidad **≥ 99 %** y tiempo máximo de respuesta **≤ 2 s** cumplidos durante todo el escenario (Sección 6.2). |
| **Verificación de seguridad: no exposición de credenciales y aislamiento de red en Docker** | **Cumplido** | Credenciales retiradas de `appsettings.json`; `.env` ignorado en `.gitignore`; `.env.example` obliga `POSTGRES_PASSWORD` y `JWT_SECRET` (≥32 chars); redes `data` y `app` marcadas como `internal: true` en `docker-compose.yml` sin exponer puertos de PostgreSQL ni backend al host; `npm audit` y `dotnet list package --vulnerable` con **0 vulnerabilidades** (Secciones 5.2, 5.4 y 6.3). |

#### Fase 4: Evaluación y Demostración en Plenaria
- **Liberación de documentación en `/docs`:** Consolidada en este archivo (`docs/DOCUMENTO_MAESTRO_PROYECTO_INTEGRADOR.md`) junto con los entregables PDF en `docs/entregables/` y la matriz `docs/evidencia-verificacion.md`.
- **Guion de Demostración en Vivo (9 pasos) y Defensa Técnica (4 asignaturas):**
  1. Abrir el portal por HTTPS a través de Nginx y comprobar que sirve la SPA (`/`) y enruta `/api` y `/hubs`.
  2. Iniciar sesión por `TecNM_LoginControl` y verificar callback, cookie `state`, canje servidor-a-servidor, validación de sesión y correspondencia entre identidad, rol y perfil.
  3. Crear un expediente de prueba como estudiante; verificar campos obligatorios, requisitos, adjuntos PDF, estado guardado y consulta posterior.
  4. Entrar con rol académico (Asesor/Jefatura), revisar la propuesta, registrar dictamen/observaciones y confirmar en `audit_logs` que la bitácora identifica actor y fecha UTC.
  5. Registrar avances semanales y evaluaciones; comprobar que el asesor solo visualice los proyectos asignados.
  6. Revisar entrega documental final con Vinculación y validar la ruta de corrección y liberación.
  7. Crear un aviso para un usuario de prueba; comprobar persistencia, emisión `NotificationsChanged` por SignalR, filtrado por API, lectura, reconexión y respaldo cada 5 min.
  8. Verificar límites de acceso entre roles/carreras, tamaño máximo de archivo (`15M`), descarga autorizada y ausencia de secretos en respuestas o logs.
  9. Ejecutar una copia de prueba y restaurar en ambiente desechable, cronometrando disponibilidad de BD, API y flujo de usuario para medir el RTO real.

---

## 7. Fuentes Técnicas y Catálogo de Documentos Consolidados

- `docs/entregables/Sistema_Residencias_Profesionales_Alan_Azeim_Rodriguez_Villanueva.pdf` (`docs/sistema-residencias.md`)
- `docs/entregables/Proceso_BPMN_Residencia_Profesional_Alan_Azeim.pdf` (`docs/process/proceso-residencia.md`, `proceso-residencia.bpmn`, `flujo-residencia.svg`, `flujo-residencia.png`)
- `docs/entregables/Integracion_LoginControl_Alan_Azeim.pdf` (`docs/api/logincontrol-integracion.md`, `logincontrol-flow.svg`, `logincontrol-flow.png`)
- `docs/entregables/Modelo_Datos_3FN_Alan_Azeim.pdf` (`docs/database/modelo-normalizado-3fn.md`)
- `docs/entregables/Procedimiento_Recuperacion_PostgreSQL19_Alan_Azeim.pdf` (`docs/database/backup-incremental-postgresql19.md`)
- `docs/entregables/Prueba_Carga_100_Usuarios_Alan_Azeim.pdf` (`docs/performance/prueba-carga-100-usuarios.md`)
- `docs/evidencia-verificacion.md` — Matriz de requisitos y resultados de pruebas
- `docs/api/openapi.json` y `docs/api/README.md` — Contrato OpenAPI 3.1.1 (125 rutas) y verificación SignalR
- `docs/operations/local-deployment-verification.md` — Verificaciones locales y simulacros del actualizador
- `docker-compose.yml`, `.env.example`, `RTecNM_V2_Backend/Dockerfile`, `RTecNM_V2_Frontend/Dockerfile`, `RTecNM_V2_Frontend/nginx.conf`
- `scripts/verify-api-realtime.sh`, `scripts/measure-http-smoke.py`, `scripts/test-update-server.sh`
