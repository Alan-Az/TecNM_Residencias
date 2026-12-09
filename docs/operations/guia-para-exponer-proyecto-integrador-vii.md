# Guía para exponer el Proyecto Integrador VII

Esta guía sigue la numeración de las 17 diapositivas de la [presentación HTML](presentacion-proyecto-integrador-vii.html).

## El hilo conductor en una frase

Un estudiante entra con su identidad institucional, demuestra que cumple requisitos, presenta un anteproyecto, recibe un dictamen y un asesor, registra avances y documentos durante 26 semanas y termina con una evaluación; el sistema protege ese recorrido con permisos, auditoría, réplica y respaldos.

## Qué explicar en cada diapositiva

### 1. Portada — Residencias Profesionales

Presenta el sistema como el trámite completo de residencias, no como una sola pantalla. Las cuatro claves corresponden a las materias que se integran: gestión de servicios de TI, bases de datos, programación cliente-servidor y administración de servidores. Introduce la pregunta que organiza el resto: **¿cómo pasa una solicitud estudiantil de la identificación al cierre, sin perder control ni datos?**

### 2. Propósito — Un trámite institucional como servicio de TI

Explica el valor para la institución: el alumno y el personal pueden conocer el estado de la residencia desde la elegibilidad hasta la evaluación. Las cuatro tarjetas indican qué aporta cada materia al mismo trámite: medir el servicio, organizar y proteger los datos, comunicar navegador y servidor, y operar la infraestructura. Por ejemplo, una propuesta aprobada debe quedar visible al estudiante, registrada para auditoría y disponible aunque falle una instancia de la API.

### 3. Arquitectura — Seis servicios, dos API y dos nodos de datos

Sigue las flechas: el navegador muestra Vue; Nginx recibe la petición cifrada y la envía a una de dos instancias idénticas del backend; el backend lee o escribe en PostgreSQL. `backend` y `backend-2` se crean desde la misma imagen, de modo que Nginx puede distribuir solicitudes y usar la otra instancia si una falla. El nodo principal recibe escrituras; la réplica recibe consultas de reportes y métricas. Los seis servicios de Compose son `frontend`, `proxy`, `backend`, `backend-2`, `postgres` y `postgres_replica`.

### 4. Proceso — Flujo real de una residencia

Recorre el proceso como si siguieras un expediente: estudiante → requisitos → propuesta y anteproyecto → revisión de jefatura → asesor → actividades, sesiones y documentos → evaluación y cierre. Destaca las dos bifurcaciones: si falta un requisito, el trámite no avanza; si jefatura pide cambios, la propuesta vuelve al estudiante y se revisa otra vez. Los requisitos pueden registrarse de forma manual o desde Excel; la conexión con otros departamentos está preparada en código, pero pendiente de configurar con servicios reales.

### 5. Pantallas, primera parte — Gestión Académica y Residencia Profesional

Usa los mismos nombres que ve el usuario en el menú. **Estudiantes** consulta expedientes y requisitos; **Asesores** administra el catálogo y **Asignación de Asesores** los relaciona con residencias. **Empresas Receptoras** registra los lugares donde trabajan los alumnos. Después, **Propuestas de Proyecto** recibe el anteproyecto, **Revisión de Proyectos** permite emitir el dictamen y **Cronograma de Actividades** organiza los avances de 26 semanas. El recorrido es: **alumno y empresa → propuesta → revisión → asesor → actividades**.

### 6. Pantallas, segunda parte — Evaluación y Cierre, formatos y avisos

**Formatos Oficiales** ofrece las plantillas que debe usar el estudiante. **Asesorías y Seguimiento** registra reuniones; **Línea de Seguimiento** permite revisar el historial de supervisión; **Calificaciones** reúne la evaluación. **Documentos Digitales** conserva las evidencias y **Fechas Límite de Documentos** fija cuándo entregarlas. **Avisos Masivos** comunica mensajes a grupos; los avisos pueden llegar a la pantalla mediante SignalR. La búsqueda global no tiene una opción propia en este menú: funciona dentro de las pantallas y se explica en la diapositiva 9.

### 7. Pantallas, tercera parte — Panel Principal y Administración

**Panel Principal** resume información según el rol. **Reportes** muestra indicadores; **Roles y Permisos** controla quién puede usar cada función; **Carreras** mantiene el catálogo académico; **Configuración del Sistema** ajusta parámetros y correo; **Respaldos y Auditoría** permite administrar copias y consultar cambios. En las tres láminas aparecen **20 opciones del menú**, no 20 servicios independientes: varias pantallas usan las mismas funciones del backend y cada usuario ve solo las opciones permitidas por su rol. Conecta **Respaldos y Auditoría** con las diapositivas 11 y 12, donde se explica cómo recuperar datos.

### 8. Datos — 3FN, identidad lógica y réplica

Residencias tiene una base propia, separada de LoginControl. El UUID enlaza la identidad entre ambos sistemas sin duplicar contraseñas ni depender del correo. La tercera forma normal evita repetir hechos en muchas filas: un requisito se define una vez y el cumplimiento se registra por estudiante. El servidor principal transmite sus cambios mediante WAL a una réplica de solo lectura; ésta ayuda a consultar sin cargar el principal. **La réplica copia también errores o borrados**, por eso no sustituye los respaldos históricos.

### 9. Vistas SQL — Diez vistas para búsqueda global

Una *vista* es una consulta guardada que presenta datos de varias tablas como si fueran una tabla de lectura. Las diez vistas cubren usuarios/perfiles, estudiantes, asesores, proyectos, empresas, carreras, roles, formatos, documentos y notificaciones. En el ejemplo, `vw_search_projects` entrega título, nombre del estudiante y empresa sin escribir otra vez todas las uniones de tablas. La API limita columnas, página de resultados y permisos: una vista facilita consultar, pero no concede acceso a cualquiera. El correo visible en una búsqueda es dato de presentación, no la llave usada para autenticar.

### 10. Triggers — Auditoría de cambios críticos

Un *trigger* es una regla de la base de datos que se ejecuta automáticamente cuando cambia una fila. En 17 tablas, `fn_audit_trigger()` registra inserciones, modificaciones y eliminaciones en `audit_logs`. Ejemplo: si el estado de `projects` pasa a `approved`, el trigger `trg_audit_projects` anota la operación, el campo `status`, el valor anterior, el nuevo, la fecha y la identidad que hizo el cambio. Esto permite reconstruir **quién cambió qué y cuándo**, incluso cuando distintos módulos escriben en la misma tabla; los campos sensibles se ocultan en la bitácora.

### 11. Respaldo manual — Completo e incremental

El **completo** copia el clúster PostgreSQL y los archivos adjuntos y abre una cadena recuperable. Cada **incremental** guarda cambios desde su respaldo padre inmediato: bloques modificados, adjuntos nuevos o cambiados y archivos eliminados. `parent_snapshot_id` indica el orden de las piezas y SHA-256 ayuda a detectar archivos alterados. Para restaurar se necesita el completo y todos los incrementales posteriores, en orden; un incremental aislado no representa el sistema entero. **El panel permite crear, verificar y descargar la cadena, pero no subir respaldos ni restaurar la base.** La recuperación se ejecuta fuera de la aplicación, desde el servidor, conforme a la guía técnica: si la base falla, el panel y la sesión podrían no estar disponibles. Todavía falta un ensayo integral documentado de esta nueva cadena física con adjuntos.

### 12. Automatización y recuperación — Scripts, cron y evidencia

Aclara que hay **dos mecanismos distintos**. El cron propuesto ejecutaría los domingos un `pg_dump`: copia completa de los datos de Residencias en formato lógico. De lunes a sábado ejecutaría `backup-incremental.sh`, que usa `pg_basebackup`: otra copia **completa de los datos**, pero en el formato físico interno de PostgreSQL y con WAL. El nombre del script no significa que esta tarea haga incrementales. **Ninguna de las dos tareas incluye adjuntos**, y el cron no programa `attachments-backup.py`; ese script debe ejecutarse aparte. El módulo web administrativo sí puede crear un respaldo completo del sistema con base y adjuntos, y después incrementales de ambos. El simulacro de **5.30 s** restauró un respaldo SQL en un entorno aislado: demuestra ese procedimiento, **no** la restauración de la cadena física incremental. La instalación real del cron sigue pendiente según la evidencia citada.

### 13. Resultados del servicio: respuesta y recuperación

Primero explica qué se midió. Un programa envió **100 solicitudes a la página**, que pasaron por el proxy hasta el frontend, y **100 solicitudes al estado de la API**, que pasaron por el proxy al backend; este último comprobó la base principal y la réplica. Se contó como tiempo de respuesta el lapso hasta recibir cada respuesta completa. Respondieron las **200 solicitudes**. La más lenta de la página tardó **0.200 segundos** y la más lenta de la API, **0.197 segundos**; la meta propuesta es **2 segundos**. Estas fueron dos pruebas separadas: **no se abrió el navegador, no se inició sesión y no se midió una pantalla enviando un trámite al backend**. Para comprobar esa interacción hace falta otra prueba.

Las otras dos cifras corresponden a recuperación, no a velocidad de la página. **1.61 segundos** fue el tiempo para restaurar la base de datos y cuatro archivos en un entorno separado; falta iniciar la aplicación y completar un trámite para conocer el tiempo de recuperación del servicio. **0.24 segundos** era la antigüedad de la copia en una falla simulada inmediatamente después del respaldo; una falla real en otro momento puede producir otra cifra.

Las siglas resumen las metas: **SLA** es el acuerdo sobre disponibilidad y rapidez; **RTO** es el tiempo máximo previsto para recuperar el servicio; **RPO** es la antigüedad máxima aceptable de los datos recuperados. La meta de disponibilidad es **99 % durante el mes**: si se prestara servicio 220 horas, permitiría hasta **2 horas y 12 minutos** de interrupción. La prueba de 200 consultas no demuestra esa meta mensual. Para comprobar RTO y RPO hacen falta una recuperación completa y mediciones con el calendario real de respaldos.

### 14. Resultados — Pruebas de continuidad

El **8 de diciembre**, las **200 de 200** consultas de la prueba respondieron. El **2 de diciembre**, al detener uno de los dos servidores que atienden la aplicación, respondieron **20 de 20** consultas; el otro servidor siguió atendiendo. Durante una actualización hecha un servidor a la vez, respondieron **75 de 75** consultas. La copia de la base y cuatro archivos se recuperó en **1.61 segundos** en un entorno separado, sin iniciar la aplicación. Son pruebas puntuales: todavía falta observar el servicio durante un mes y probar una recuperación completa. Los **5.30 segundos** de la diapositiva 12 pertenecen a otro simulacro con un respaldo SQL anterior; no son el mismo procedimiento.

### 15. Integración — REST, interoperabilidad y tiempo real

La **API documentada es la de Residencias**: `/api/docs` muestra sus rutas y `/api/v1/openapi.json` publica su descripción. LoginControl tiene una API distinta que Residencias usa para iniciar y validar sesiones. El consumo de datos de Servicio Social, Actividades Complementarias y Control Escolar es una **integración preparada, aún pendiente**: existe el código, pero faltan direcciones y claves reales de esos servicios. Por eso la sincronización no debe presentarse como una consulta externa ya operativa; se conserva el último requisito local verificado. **SignalR comunica el backend de Residencias con sus navegadores** para enviar notificaciones sin recargar. No es la comunicación con LoginControl: la validación de la sesión central usa peticiones HTTP, incluso mientras una conexión SignalR sigue abierta. Ejemplo actual: Residencias puede enviar un aviso al alumno; ejemplo futuro: consultar requisitos externos antes de la propuesta cuando existan los servicios de otros departamentos.

### 16. Operación — Despliegue, seguridad y gestión

Docker Compose levanta los seis servicios con redes, volúmenes y límites de CPU/RAM. Nginx es la puerta HTTPS y los nodos PostgreSQL quedan en la red interna; secretos como contraseñas y llaves se entregan por variables de entorno. El endpoint `/api/v1/health` indica si principal y réplica responden. La operación diaria también incluye registrar incidentes, probar cambios, hacer un respaldo preventivo y actualizar instancias por turnos para mantener el servicio.

### 17. Cierre — Trazabilidad y continuidad

Une todo: el alumno sigue un trámite visible, cada rol actúa dentro de sus permisos, los cambios críticos dejan rastro, la réplica atiende lecturas y los respaldos permiten recuperar datos. Para la demostración, sigue el recorrido real del alumno y muestra después una vista SQL, un registro de auditoría, el estado de principal/réplica y el panel de respaldos. Cierra con honestidad técnica: las pruebas puntuales ya registradas no reemplazan el ensayo completo de la cadena física ni el monitoreo mensual del SLA.

## Glosario rápido de siglas y palabras de la presentación

| Término | Significado sencillo |
| --- | --- |
| TecNM / TI | Tecnológico Nacional de México / tecnologías de la información. |
| BD / SQL / 3FN | Base de datos / lenguaje para consultarla / tercera forma normal: estructura que reduce datos repetidos y dependencias incorrectas. |
| SPA / Vue | Aplicación de una sola página, que cambia pantallas sin recargar todo el sitio / biblioteca con la que se construye la interfaz. |
| API / REST / endpoint | Interfaz para que programas intercambien datos / estilo de operaciones web sobre HTTP / dirección de una operación concreta. |
| OpenAPI | Documento que describe las rutas, datos y seguridad de una API. |
| BPMN | *Business Process Model and Notation*: notación para dibujar procesos, responsables y decisiones. |
| SLA | *Service Level Agreement*: acuerdo o meta medible del nivel de servicio, como disponibilidad y tiempo de respuesta. |
| RTO / RPO | *Recovery Time Objective*: tiempo máximo objetivo para recuperar el servicio / *Recovery Point Objective*: antigüedad máxima objetivo de los datos recuperables. |
| p50 / p95 / p99 | Percentiles 50, 95 y 99 de los tiempos medidos; indican cuántas respuestas quedan por debajo de cierto tiempo. |
| UUID / JWT / RBAC | Identificador único de usuario / token firmado de sesión / control de acceso según el rol de cada persona. |
| B2B / callback / `state` | Comunicación entre los dos servidores / respuesta de LoginControl al terminar el acceso / valor que permite comprobar que esa respuesta pertenece a la solicitud iniciada. |
| HTTPS / TLS / proxy inverso | Comunicación web cifrada / protocolo que la cifra / servidor que recibe peticiones y las dirige al servicio correspondiente. |
| Docker Compose / contenedor / volumen | Herramienta que arranca los servicios juntos / aplicación empaquetada y aislada / almacenamiento que permanece aunque se reemplace un contenedor. |
| Backend / frontend / upstream | Servidor de lógica y datos / interfaz del navegador / grupo de servidores a los que Nginx puede enviar peticiones. |
| Failover / rolling update / hot standby | Continuar con otra instancia al fallar una / actualizar instancias una por una / réplica preparada para consultas. |
| WAL / trigger / vista SQL | Registro de cambios de PostgreSQL usado para replicar y recuperar / regla automática ante cambios de filas / consulta guardada para lectura. |
| SHA-256 / `pg_dump` / `pg_basebackup` | Huella para verificar integridad de un archivo / exportación lógica SQL / copia física del clúster PostgreSQL. |
| Cron / DR / `--dry-run` | Programador de tareas / recuperación ante desastres / simulación de un comando sin instalar o ejecutar su cambio real. |
| SignalR / notificación en tiempo real | Tecnología para enviar eventos del servidor al navegador sin que éste recargue la página. |
