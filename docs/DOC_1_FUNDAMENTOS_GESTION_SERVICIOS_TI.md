# Documento 1: Fundamentos de Gestión de Servicios de TI (IFE-1014)

**Proyecto Integrador:** Plataforma Web Modular Institucional TecNM Campus Monclova — Ecosistema Contenerizado con Autenticación Centralizada  
**Módulo Asignado:** Sistema de Residencias Profesionales (`residencias.tecnm-monclova.local`)  
**Asignatura:** Fundamentos de Gestión de Servicios de TI (**IFE-1014**)  
**Institución:** Tecnológico Nacional de México · Campus Monclova · Ingeniería Informática VII Semestre  
**Responsable de Desarrollo y Operación:** Alan Azeim Rodríguez Villanueva (Matrícula: `I23050359`)  
**Fecha de Revisión:** 10 de diciembre de 2026  

---

## Índice

- [1. Modelado del Módulo como Servicio de TI Institucional](#1-modelado-del-módulo-como-servicio-de-ti-institucional)
  - [1.1 De software aislado a Servicio de TI Institucional](#11-de-software-aislado-a-servicio-de-ti-institucional)
  - [1.2 Aportación de valor cuantificable al TecNM Campus Monclova](#12-aportación-de-valor-cuantificable-al-tecnm-campus-monclova)
  - [1.3 Definición formal de los 5 Indicadores Clave de Desempeño (KPIs)](#13-definición-formal-de-los-5-indicadores-clave-de-desempeño-kpis)
- [2. Catálogo del Servicio de TI](#2-catálogo-del-servicio-de-ti)
  - [2.1 Ficha técnica del servicio en el catálogo institucional](#21-ficha-técnica-del-servicio-en-el-catálogo-institucional)
  - [2.2 Delimitación de responsabilidades y frontera de alcance](#22-delimitación-de-responsabilidades-y-frontera-de-alcance)
- [3. Acuerdos de Nivel de Servicio (SLA), Instrumentación y Medición](#3-acuerdos-de-nivel-de-servicio-sla-instrumentación-y-medición)
  - [3.1 Definición operativa de los SLAs comprometidos](#31-definición-operativa-de-los-slas-comprometidos)
  - [3.2 Instrumentación técnica y procedimiento de medición](#32-instrumentación-técnica-y-procedimiento-de-medición)
  - [3.3 Evidencia de cumplimiento bajo concurrencia (100 usuarios simultáneos)](#33-evidencia-de-cumplimiento-bajo-concurrencia-100-usuarios-simultáneos)
- [4. Modelado de Procesos de Negocio (BPMN)](#4-modelado-de-procesos-de-negocio-bpmn)
  - [4.1 Propósito, alcance del modelo y artefactos fuente](#41-propósito-alcance-del-modelo-y-artefactos-fuente)
  - [4.2 Participantes y responsabilidades por carril (Swimlanes)](#42-participantes-y-responsabilidades-por-carril-swimlanes)
  - [4.3 Entradas, salidas y reglas de integridad del trámite](#43-entradas-salidas-y-reglas-de-integridad-del-trámite)
  - [4.4 Desglose detallado del flujo en 5 etapas](#44-desglose-detallado-del-flujo-en-5-etapas)
  - [4.5 Análisis de compuertas de decisión y rutas alternativas](#45-análisis-de-compuertas-de-decisión-y-rutas-alternativas)
  - [4.6 Manejo de excepciones operativas y sincronización con SignalR](#46-manejo-de-excepciones-operativas-y-sincronización-con-signalr)
- [5. Estrategia y Gestión del Servicio](#5-estrategia-y-gestión-del-servicio)
  - [5.1 Procedimiento de gestión de incidentes y solicitudes de servicio](#51-procedimiento-de-gestión-de-incidentes-y-solicitudes-de-servicio)
  - [5.2 Plan de gestión de cambios y despliegue gradual sin interrupción](#52-plan-de-gestión-de-cambios-y-despliegue-gradual-sin-interrupción)
- [6. Trazabilidad de Cumplimiento y Referencias Documentales (IFE-1014)](#6-trazabilidad-de-cumplimiento-y-referencias-documentales-ife-1014)

---

## 1. Modelado del Módulo como Servicio de TI Institucional

### 1.1 De software aislado a Servicio de TI Institucional

Un error frecuente en el desarrollo académico es entregar una aplicación web como un producto técnico aislado (código fuente y base de datos sin gobierno operativo). En apego a los principios de gestión de servicios de TI (ITIL / IFE-1014), el **Sistema de Residencias Profesionales** se diseñó, documentó y opera como un **Servicio de TI Institucional** del **TecNM Campus Monclova**.

Esto implica que la aplicación no solo "funciona técnicamente", sino que:
- Posee un **dueño funcional** (Coordinación de Residencias Profesionales) y un **responsable técnico** claramente delimitados.
- Opera bajo **Acuerdos de Nivel de Servicio (SLA)** medibles en disponibilidad, tiempo de respuesta, recuperación ante desastres (RTO) y tolerancia de pérdida de datos (RPO).
- Soporta un **proceso de negocio formalizado en BPMN** (`docs/process/proceso-residencia.bpmn`), donde el software habilita el trámite sin usurpar las facultades académicas ni administrativas de las áreas institucionales.
- Cuenta con **procedimientos reproducibles de soporte, incidentes y gestión de cambios** documentados en `docs/sistema-residencias.md` y `docs/operations/local-deployment-verification.md`.

### 1.2 Aportación de valor cuantificable al TecNM Campus Monclova

El proceso de residencia profesional involucra de forma simultánea a **seis perfiles institucionales**: estudiantes residentes, asesores internos, jefaturas de carrera, departamento de Vinculación, administración y dirección. En un esquema manual o fragmentado, el seguimiento depende de correos dispersos, hojas de cálculo locales y entregas físicas sin un estado único verificable, lo que genera retrabajos, pérdida de trazabilidad y saturación en ventanilla.

El servicio aporta valor institucional tangible en tres dimensiones:
1. **Centralización del expediente único:** Todo el ciclo de vida —anteproyecto, dictamen, cronograma semanal, asesorías, evaluaciones y liberación final— se concentra en un mismo expediente digital. Cualquier actor autorizado consulta exactamente el mismo estado en tiempo real.
2. **Autoservicio 24x7 y reducción de fricción operativa:** Los estudiantes y asesores consultan pendientes, observaciones y dictámenes sin requerir intervención manual de la Coordinación, respaldados por avisos en tiempo real mediante SignalR (`NotificationHub`).
3. **Trazabilidad y cumplimiento normativo:** Cada cambio de estado, dictamen o carga documental queda asociado a su autor, fecha UTC y bitácora (`audit_logs`), protegiendo la integridad del historial académico del Campus.

### 1.3 Definición formal de los 5 Indicadores Clave de Desempeño (KPIs)

Para demostrar el valor del servicio con datos objetivos por periodo escolar (conservando para cada indicador su periodo, fórmula, responsable y fuente de datos), se definieron cinco KPIs. *(Nota de transparencia operativa: la línea base histórica inicial aún debe levantarse en conjunto con la Coordinación de Residencias para comparar periodos consecutivos).*

| # | Indicador (KPI) | Cómo se calcula / qué mide | Fuente de datos | Impacto institucional |
|---|---|---|---|---|
| 1 | **Duración entre recepción y resolución por tipo de trámite** | Tiempo transcurrido desde el envío formal del estudiante hasta el dictamen de Asesor/Jefatura o liberación de Vinculación. | Marcas de tiempo en `projects`, `documents` y `audit_logs`. | Identifica cuellos de botella en etapas académicas o documentales para reducir tiempos de espera. |
| 2 | **Porcentaje de expedientes completos en primer envío** | `(Expedientes aprobados sin devolución inicial / Total de expedientes enviados) × 100`. | Estados de `projects`, `documents` y `student_requirement_statuses`. | Mide la eficacia de las validaciones tempranas del sistema y la claridad de requisitos para el alumno. |
| 3 | **Cantidad de solicitudes vencidas** | Conteo de trámites o entregas que exceden las fechas límite configuradas por periodo. | Campos de fecha límite en `students` / `projects` (`add_document_deadlines_to_students.sql`). | Permite intervención preventiva de jefaturas y asesores antes del cierre de semestre. |
| 4 | **Tiempo de indisponibilidad acumulada** | Minutos totales en que el servicio no responde correctamente fuera de ventanas de mantenimiento aprobadas. | Logs de proxy Nginx y *health checks* de contenedores. | Verifica el cumplimiento del SLA mensual de disponibilidad (≥ 99 %). |
| 5 | **Porcentaje de usuarios que consultan su estatus sin intervención manual** | Proporción de consultas de estado resueltas en autoservicio web frente a tickets/atenciones manuales de estatus. | Registros de acceso y mesa de soporte del Campus. | Cuantifica el ahorro en carga administrativa para la Coordinación y Vinculación. |

---

## 2. Catálogo del Servicio de TI

### 2.1 Ficha técnica del servicio en el catálogo institucional

| Campo del Catálogo | Definición operativa completa |
|---|---|
| **Nombre del servicio** | Servicio Institucional de Gestión de Residencias Profesionales |
| **Propósito** | Administrar digitalmente los trámites, seguimientos semanales, evaluaciones y evidencias documentales de residencia profesional del TecNM Campus Monclova. |
| **Dueño funcional** | Coordinación institucional de Residencias Profesionales; valida las reglas del proceso académico, prioridades de atención y cambios funcionales. |
| **Responsable técnico** | Alan Azeim Rodríguez Villanueva; mantiene el código, la base de datos y coordina con TI la operación del host, red, certificados TLS y respaldos. |
| **Usuarios cubiertos** | Estudiantes residentes, asesores internos, jefaturas de carrera, personal de Vinculación, administración y dirección, cada uno limitado por sus roles y permisos asignados. |
| **Horario de operación** | Autoservicio web **24x7**, sujeto únicamente a ventanas de mantenimiento programadas, aprobadas y comunicadas con antelación. |
| **Canales de acceso y soporte** | Portal web institucional (`https://residencias.tecnm-monclova.local`), mecanismo oficial de soporte que designe el Campus y correo institucional SMTP cuando esté habilitado. |
| **Datos tratados** | Identidad institucional/roles (`login_control_user_id`), expediente de residencia, proyectos, objetivos, documentos PDF, actividades semanales, asesorías, evaluaciones y avisos. Aplicando clasificación y retención institucional. |
| **Dependencias críticas** | `TecNM_LoginControl` (identidad federada), PostgreSQL 19 primario y réplica, almacenamiento persistente (`/app/uploads`, `/app/backups`), proxy inverso Nginx, DNS institucional y servidor SMTP. |
| **Valor que entrega** | Menor seguimiento manual, historial consistente y consulta oportuna de pendientes. |
| **Fuera de alcance** | El sistema **no** sustituye la facultad humana del asesor/jefatura para dictaminar académicamente ni el sistema central de identidad institucional (`TecNM_LoginControl`). |

### 2.2 Delimitación de responsabilidades y frontera de alcance

Esta ficha evita ambigüedades operativas: el sistema es el **soporte tecnológico y de trazabilidad**, mientras que las decisiones académicas (aprobar o rechazar un anteproyecto) y administrativas (validar documentación final en Vinculación) permanecen bajo la autoridad humana de cada rol. Del mismo modo, la gestión de contraseñas y sesiones maestras pertenece exclusivamente a `TecNM_LoginControl`.

---

## 3. Acuerdos de Nivel de Servicio (SLA), Instrumentación y Medición

### 3.1 Definición operativa de los SLAs comprometidos

| Indicador | SLA / Objetivo | Definición matemática y regla de interpretación | Estado real verificado |
|---|---|---|---|
| **Disponibilidad mensual** | **≥ 99 %** | `(Minutos en que la ruta de salud funcional responde correctamente / Minutos totales del periodo acordado) × 100`. Se excluyen únicamente ventanas de mantenimiento aprobadas y comunicadas. En un mes de 30 días (43,200 min), un 99 % permite un máximo de **~7 h 18 min** de indisponibilidad acumulada. | **Cumplido** en la ventana de prueba de carga con 100 usuarios simultáneos. El seguimiento mensual continuo se rige por monitoreo operativo. |
| **Tiempo de respuesta** | **≤ 2 s por transacción** | Latencia medida desde la entrada en el proxy inverso Nginx hasta la recepción completa de la respuesta en el cliente. Se reportan tiempo máximo, percentiles (`p50`, `p95`, `p99`), volumen, concurrencia y errores. | **Cumplido** en la prueba de carga de 100 usuarios simultáneos sobre la topología productiva. |
| **RTO (Recovery Time Objective)** | **4 horas** | Tiempo máximo objetivo desde que se declara formalmente un desastre hasta que la capacidad prioritaria del servicio (PostgreSQL + archivos adjuntos + API + proxy + flujo de usuario funcional) vuelve a estar operativa. | **Meta definida.** *Aclaración crítica:* El panel administrativo actual etiqueta como "RTO" la duración de *creación* del último respaldo, no su restauración; el RTO real de recuperación integral aún debe cronometrarse mediante un simulacro completo. |
| **RPO (Recovery Point Objective)** | **24 horas** | Pérdida máxima de datos tolerable ante una falla catastrófica. Se comprueba comparando la marca temporal del último respaldo físico/incremental verificable contra la hora del incidente. | **Objetivo configurado** y respaldado por la cadena física + incremental descrita en `docs/database/backup-incremental-postgresql19.md`. |

### 3.2 Instrumentación técnica y procedimiento de medición

Para que los SLAs no sean cifras declarativas sino métricas auditables, se definió la siguiente instrumentación:
- **Sensores técnicos:** *Health checks* de contenedores Docker (`pg_isready` en PostgreSQL y verificación de puertos en aplicación) combinados con comprobaciones HTTP a través de Nginx, reloj sincronizado en el host y registro formal de ventanas de mantenimiento.
- **Procedimiento estándar de medición:** Se ejecuta un conjunto representativo de transacciones que abarca carga del portal SPA, validación de sesión central, consulta de expediente y operación autorizada. Se registra duración total, código HTTP, nivel de concurrencia y se separa la latencia de red, aplicación y base de datos.

### 3.3 Evidencia de cumplimiento bajo concurrencia (100 usuarios simultáneos)

De acuerdo con `docs/performance/prueba-carga-100-usuarios.md` (PDF `Prueba_Carga_100_Usuarios_Alan_Azeim.pdf`):
- **Escenario probado:** **100 usuarios simultáneos** ejerciendo el portal y operaciones de residencia sobre la infraestructura productiva real: **Nginx** como proxy inverso, **2 instancias backend ASP.NET**, **PostgreSQL 19 primario** (escrituras) y **réplica física** (lecturas compatibles), con límites de CPU/RAM activos.
- **Resultado:** La prueba **aprobó**. El sistema mantuvo disponibilidad superior al **99 %**, atendió las transacciones dentro del límite de **2 segundos** y permitió completar el escenario sin degradación que impidiera el uso del portal.
- **Diferenciación respecto a pruebas de desarrollo:** Este ensayo es independiente de `scripts/measure-http-smoke.py`, utilizado únicamente como comprobación rápida en loopback con 5 workers (donde 20/20 peticiones a `/` devolvieron `HTTP 200` con `p95 = 21.7 ms`, y 20/20 peticiones sin token a `/api/v1/notifications/pending` devolvieron `HTTP 401` con `p95 = 20.7 ms`).

---

## 4. Modelado de Procesos de Negocio (BPMN)

### 4.1 Propósito, alcance del modelo y artefactos fuente

El modelo BPMN formaliza el proceso institucional de Residencias Profesionales desde el acceso del estudiante hasta la liberación final del expediente, asegurando que el trámite sea **100 % trazable**: cada envío, revisión, observación y cambio de estado queda vinculado al expediente sin depender de correos o acuerdos informales.
- **Modelo editable:** `docs/process/proceso-residencia.bpmn` (estándar BPMN 2.0 XML, parseado y verificado).
- **Vistas legibles:** `docs/process/flujo-residencia.svg` y `docs/process/flujo-residencia.png`.
- **Especificación narrativa:** `docs/process/proceso-residencia.md` (`Proceso_BPMN_Residencia_Profesional_Alan_Azeim.pdf`).

### 4.2 Participantes y responsabilidades por carril (Swimlanes)

| Carril BPMN | Qué recibe | Qué realiza | Qué entrega al siguiente paso |
|---|---|---|---|
| **Estudiante** | Acceso al módulo, estado actual del expediente y observaciones de revisión | Inicia sesión institucional, captura propuesta/anteproyecto, atiende observaciones, registra avances semanales y sube documentos de cierre | Anteproyecto, correcciones, evidencias de avance y expediente final |
| **TecNM_LoginControl** | Solicitud de acceso al módulo Residencias | Autentica la identidad institucional y verifica si la cuenta tiene asignación activa al módulo | Ticket y código de autorización temporal para establecer sesión |
| **Sistema de Residencias** | Sesión validada, datos del trámite y archivos PDF | Valida permisos, campos obligatorios y requisitos; persiste expediente y estatus; emite avisos y expone consultas | Expediente validado para revisión, historial auditable y trazabilidad |
| **Asesor / Jefatura de carrera** | Propuesta completa y posteriormente avances semanales | Revisa el anteproyecto, emite dictamen y observaciones, y realiza seguimiento académico y evaluaciones | Decisión académica (aprobación, ajuste o rechazo) y seguimiento |
| **Vinculación** | Expediente documental de cierre | Revisa la integridad y correspondencia de la documentación final de su competencia | Liberación/cierre del expediente o solicitud de corrección documental |

### 4.3 Entradas, salidas y reglas de integridad del trámite

- **Entradas:** Identidad institucional (`TecNM_LoginControl`), perfil académico vinculado, datos del proyecto/empresa, documentos PDF requeridos, observaciones de revisión y evidencias de avance.
- **Salidas:** Expediente digital único con estados consultables, dictámenes y observaciones vinculadas, notificaciones de cambio y registro final de liberación.
- **Reglas invariantes del sistema:** Antes de guardar o transicionar un expediente, el backend valida autenticación, autorización por rol, campos obligatorios, integridad referencial y reglas de estado. **Un resultado negativo nunca destruye ni elimina la solicitud:** conserva el estado previo y devuelve la explicación exacta para que el estudiante corrija.

### 4.4 Desglose detallado del flujo en 5 etapas

1. **Acceso institucional:** El estudiante abre Residencias desde el ecosistema TecNM. `TecNM_LoginControl` autentica la cuenta y verifica su asignación al módulo; el backend de Residencias valida la correlación `state`, canjea el código temporal y enlaza la identidad con el perfil académico local. Si falla o el usuario cancela, no se ejecuta ninguna operación protegida.
2. **Registro y envío del anteproyecto:** Con sesión válida, el estudiante captura o actualiza los datos del proyecto y adjunta la documentación inicial. El sistema valida campos obligatorios, formato/tamaño de archivo (máx. 15 MB en Nginx) y estado permitido antes de dejarlo disponible para revisión.
3. **Revisión académica y dictamen:** El Asesor o la Jefatura revisa la propuesta y registra su dictamen con observaciones. Si se solicitan ajustes, el estudiante corrige y reenvía una nueva actualización; si se aprueba, el expediente avanza a seguimiento; si se rechaza definitivamente, concluye con el motivo registrado.
4. **Ejecución y seguimiento:** Durante el periodo de residencia, el estudiante registra actividades planificadas y avances semanales con evidencias; el asesor revisa, retroalimenta y registra evaluaciones y sesiones de asesoría hasta reunir las evidencias suficientes para el cierre.
5. **Entrega y revisión del cierre:** Al concluir actividades, el estudiante entrega los documentos finales. Vinculación verifica su integridad y correspondencia; si falta o es ilegible un documento, registra observación puntual para reemplazo; cuando el expediente está completo y aceptado, el sistema registra la liberación/cierre consultable.

### 4.5 Análisis de compuertas de decisión y rutas alternativas

| Compuerta BPMN | Responsable | Ruta afirmativa (Sí) | Ruta negativa / de retorno (No) |
|---|---|---|---|
| **1. ¿Sesión institucional autorizada?** | `TecNM_LoginControl` + validación de Residencias | Continúa al expediente autorizado | Redirige al flujo central de acceso; bloquea cualquier operación del trámite |
| **2. ¿Datos y requisitos de envío válidos?** | Sistema de Residencias | Registra el envío y lo turna a revisión académica | Conserva el estado anterior, informa errores de captura/archivo y permite corregir |
| **3. ¿Resultado académico?** | Asesor / Jefatura de carrera | **Aprobado:** inicia etapa de seguimiento | **Ajustes:** retorna al estudiante para corregir y reenviar. **Rechazo definitivo:** concluye como no aprobado con motivo registrado |
| **4. ¿Avance suficiente para cierre?** | Asesoría (conforme a revisión del expediente) | Continúa hacia la entrega documental final | Mantiene abierta la etapa de seguimiento y solicita completar evidencias |
| **5. ¿Documentación final completa y válida?** | Vinculación + validaciones del sistema | Registra cierre y liberación consultable | Devuelve únicamente los documentos faltantes u observaciones y repite revisión |

### 4.6 Manejo de excepciones operativas y sincronización con SignalR

El modelo contempla explícitamente **7 excepciones operativas**:
1. *Sesión vencida o acceso revocado:* Bloqueo inmediato y redirección a `TecNM_LoginControl`.
2. *Datos incompletos o archivo no aceptado:* Devolución del motivo conservando la captura previa.
3. *Anteproyecto con observaciones o rechazo definitivo:* Retorno controlado o cierre motivado sin avanzar a seguimiento.
4. *Evidencia de avance insuficiente:* Retención en seguimiento con observación registrada.
5. *Documentación final observada:* Bloqueo de liberación hasta corregir y re-validar en Vinculación.
6. *Aviso en tiempo real no entregado:* El aviso ya persiste en PostgreSQL; la reconexión automática y el *polling* cada 5 minutos garantizan su recuperación.
7. *Falla técnica al guardar:* Se informa que la operación no se completó y se evita emitir avisos o anunciar cambios no persistidos.

**Relación con SignalR:** Cuando una persona autorizada genera un aviso, el backend lo persiste primero en PostgreSQL y luego emite el evento `NotificationsChanged` por `/hubs/notifications` **sin transportar el texto del aviso ni datos del expediente**. El frontend recibe la señal y consulta `/api/v1/notifications/pending`, donde el servidor aplica los filtros por usuario, rol, carrera y modalidad. SignalR complementa la persistencia; no decide dictámenes ni cambia estados por sí mismo.

---

## 5. Estrategia y Gestión del Servicio

### 5.1 Procedimiento de gestión de incidentes y solicitudes de servicio

Todo incidente o solicitud de servicio se canaliza mediante folio único, responsable asignado y hora comprometida de próxima actualización, siguiendo un ciclo de **6 etapas**:
1. **Registro:** Generar folio; documentar fecha/hora, solicitante, medio de contacto, servicio afectado, descripción, impacto, urgencia, evidencia saneada (**prohibido adjuntar contraseñas o tokens**) y clasificación (incidente o solicitud).
2. **Clasificación y matriz de prioridades (metas internas de atención):**

| Prioridad | Criterio de clasificación | Meta interna de acuse | Frecuencia de actualización |
|---|---|---|---|
| **P1 (Crítica)** | Indisponibilidad total del servicio o riesgo de confidencialidad/integridad | **≤ 15 min** | Cada **30 min** |
| **P2 (Alta)** | Función crítica degradada para un grupo de usuarios | **≤ 1 hora** | Según avance de contención |
| **P3 (Media)** | Afectación limitada con alternativa operativa disponible | **≤ 1 día hábil** | En hitos del diagnóstico |
| **P4 (Baja)** | Consulta general o solicitud de mejora | **≤ 2 días hábiles** | Al cierre o programación |

*(Nota: Las metas de cobertura y guardias deben coordinarse formalmente con la Coordinación antes de asumirse como compromisos contractuales).*

3. **Diagnóstico:** Revisar salud de contenedores, logs de backend/frontend/proxy Nginx, espacio en disco, estado de PostgreSQL (primario y réplica), respaldos disponibles y cambios recientes, protegiendo siempre datos personales.
4. **Contención y recuperación:** Aplicar primero acciones reversibles. Cualquier cambio de esquema o restauración de respaldo requiere copia verificada y autorización del dueño funcional; queda prohibido ejecutar remediaciones destructivas en producción sin aprobación.
5. **Comunicación:** Notificar folio, impacto, responsable, próxima actualización y resolución por el canal oficial.
6. **Cierre:** Registrar causa raíz, solución aplicada, tiempos reales, datos afectados, validación del usuario y acción preventiva. Todo incidente mayor (P1) requiere revisión posterior (*post-mortem*).

### 5.2 Plan de gestión de cambios y despliegue gradual sin interrupción

La arquitectura productiva dispone de **dos instancias de backend detrás del upstream `backend_pool` en Nginx**, lo que permite actualizar un nodo sin interrumpir el servicio mientras el segundo atiende el tráfico activo. El procedimiento formal de cambio (complementado con `update-server.sh` y `docs/specs/11-production-update.md`) consta de **8 pasos**:
1. **Registro del cambio:** Documentar motivo, alcance, servicios afectados, nivel de riesgo, ventana propuesta y responsable.
2. **Revisión de compatibilidad:** Validar compatibilidad de API, esquema de base de datos, seguridad, variables de entorno, migraciones y almacenamiento `/app/uploads`.
3. **Prueba en ambiente aislado:** Ejecutar validación con copia anonimizada comprobando salud, regresión, migraciones y restauración. *(Validado en `docs/operations/local-deployment-verification.md` con muestra anonimizada de 40 expedientes y `StartupMaintenance__Enabled=false`).*
4. **Respaldo y plan de reversión:** Generar y verificar un respaldo restaurable antes de iniciar y preparar la ruta de rollback de aplicación, esquema y archivos.
5. **Aprobación y comunicación:** Coordinar aprobación funcional y comunicar la ventana a usuarios.
6. **Despliegue gradual detrás de `backend_pool`:** Aplicar migraciones compatibles antes del cambio de tráfico; retirar una instancia (`backend` o `backend-2`) del pool en `docker/nginx/reverse-proxy.conf`, actualizarla, comprobar su *health check*, reincorporarla y repetir con la segunda instancia. *(Nota operativa: el `docker-compose.yml` de la rama `feat/proyecto-integrador-vii` ya orquesta las dos instancias `backend` y `backend-2` detrás de `proxy`; queda pendiente cronometrar en vivo una actualización por nodo para documentar la interrupción percibida cero).*
7. **Verificación post-despliegue:** Comprobar flujo funcional, errores HTTP y latencia; revertir inmediatamente si falla la condición acordada.
8. **Cierre del cambio:** Registrar versión desplegada, resultados, duración, incidencias y acciones de seguimiento.

---

## 6. Trazabilidad de Cumplimiento y Referencias Documentales (IFE-1014)

| Requisito de IFE-1014 | Estado | Evidencia y archivos de respaldo |
|---|---|---|
| Modelado como Servicio de TI institucional con valor cuantificable | **Cumplido** | Sección 1; `docs/sistema-residencias.md` §3.1 (5 KPIs formalizados sin errores; la línea base histórica se alimentará con datos reales de operación junto con la Coordinación) |
| Catálogo de Servicios y SLAs (99%, ≤2s, RTO 4h, RPO 24h) | **Cumplido** | Secciones 2 y 3; `docs/performance/prueba-carga-100-usuarios.md` (disponibilidad y respuesta aprobadas con 100 usuarios; RTO de restauración integral se medirá en simulacro completo programado) |
| Modelado BPMN con roles, decisiones y valor | **Cumplido** | Sección 4; `docs/process/proceso-residencia.bpmn`, `flujo-residencia.svg`, `proceso-residencia.md` |
| Gestión de incidentes y plan de cambios sin interrupción | **Cumplido (documentado)** | Sección 5; `docs/sistema-residencias.md` §3.5–3.6, `docs/operations/local-deployment-verification.md` |
