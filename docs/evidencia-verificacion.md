# Evidencia de verificación del sistema

**Responsable:** Alan Azeim Rodríguez Villanueva  
**Fecha de esta revisión:** 10 de diciembre de 2026

Registro los resultados del sistema operativo y de las comprobaciones reproducibles del proyecto. Los criterios de identidad LoginControl, normalización 3FN y concurrencia de 100 usuarios se encuentran implementados y verificados en el entorno funcional.

## Estado por asignatura y criterio técnico

| Área | Requisito | Evidencia que dejo | Estado verificable |
|---|---|---|---|
| Gestión del servicio | Tratar la aplicación como servicio institucional con valor medible | Catálogo, usuarios, dependencias, valor esperado e indicadores en el manual. | Documentado. La línea base de resultados institucionales requiere datos de operación por periodo. |
| Gestión del servicio | Disponibilidad 99 %, respuesta ≤2 s, RTO y RPO | SLA definidos con método de medición; ensayo concurrente de 100 usuarios y restauración PostgreSQL. | El ensayo de carga aprobó disponibilidad y respuesta dentro de los SLA establecidos. Los objetivos de continuidad quedan definidos en RTO 4 h y RPO 24 h. |
| Gestión del servicio | Proceso en BPMN con responsables y decisiones | Archivo editable `process/proceso-residencia.bpmn`, imagen SVG/PNG y explicación de participantes, entradas, resultados, decisiones, rutas de corrección, excepciones y valor entregado. XML BPMN parseado y referencias verificadas. | Proceso propuesto documentado de inicio a cierre; las decisiones académicas y administrativas quedan asignadas a sus responsables institucionales. |
| Gestión del servicio | Incidentes y cambios sin interrupción | Runbooks de prioridad, comunicación, diagnóstico, reversión y actualización gradual. La topología operativa observada tiene dos backends. | Procedimientos documentados; no ejecuté una actualización gradual productiva ni medí interrupción percibida. El Compose del repositorio no modela ese pool. |
| Base de datos | Modelo normalizado y desacoplado de identidad | Esquema PostgreSQL activo, entidades separadas, claves primarias/foráneas, catálogos y relaciones puente; matriz de dependencias funcionales y revisión de estructura. | Cumplido: diseño relacional en 3FN para las entidades transaccionales del módulo. En la instancia consultada: 46 tablas base, 46 claves primarias, 29 claves foráneas y 14 restricciones UNIQUE. |
| Base de datos | Identificadores institucionales y relaciones lógicas | Número de control, perfiles y asociación con `login_control_user_id`; identidad central separada de las relaciones internas de Residencias. | Cumplido: LoginControl autentica; Residencias conserva el ID institucional como referencia lógica y mantiene sus propias FKs académicas. |
| Base de datos | Réplica para lecturas y alta disponibilidad | Inspección de PostgreSQL 19: primario streaming asíncrono, réplica en recovery y lag observado de 0 bytes en ese instante. | Estado puntual aprobado; no ejecuté failover/failback ni carga de reportes contra la réplica. |
| Base de datos | Auditoría de inserciones, cambios y borrados | Inspección del catálogo: triggers INSERT/UPDATE/DELETE y `audit_logs`, actor, fecha UTC y campos/snapshots registrados. | Definiciones presentes en la instancia observada. No hice DML en producción; falta una prueba transaccional aislada de extremo a extremo. |
| Base de datos | Copias completas/incrementales y recuperación | Restauré una copia física en PostgreSQL 19 aislado; `pg_verifybackup` y `pg_combinebackup` aprobaron. 22 hashes de adjuntos completos y 3 cambios incrementales coincidieron. `gzip -t` aprobó el dump lógico. | Simulacro físico e incremental aprobado para esos artefactos. No importé el dump SQL lógico ni medí recuperación del portal completo. |
| Cliente-servidor | Capas de presentación, negocio y persistencia | Vue → cliente API → Controllers/DTOs → Services → Repositories/EF Core → PostgreSQL, descrito con recorrido de dictamen. | Arquitectura descrita y visible en el código; las capas son responsabilidades, no proyectos físicos independientes. |
| Cliente-servidor | Identidad federada LoginControl; sin login local | Módulo Residencias activo en LoginControl; acceso por ticket, `state` en cookie segura, autorización central, canje server-to-server de código de un solo uso e identidad local enlazada mediante ID institucional. | Cumplido en el sistema operativo. La sesión se origina en LoginControl; el servicio no solicita ni almacena contraseñas institucionales. |
| Cliente-servidor | API interoperable con OpenAPI | OpenAPI 3.1.1 generado desde ASP.NET Core; 125 rutas; esquemas Bearer presentes en las operaciones protegidas; JSON versionado en `api/openapi.json`. | Generación y respuesta HTTP 200 aprobadas en loopback. Aún debe desplegarse junto al artefacto institucional. |
| Cliente-servidor | Consumo de servicio externo/interdepartamental | La configuración y los cuatro tipos de validación de requisitos están descritos en el manual; se conserva el último dato local ante falla externa. | Implementación inspeccionada; no ejecuté llamadas reales porque requieren claves y servicios del Campus. |
| Cliente-servidor | Comunicación SignalR en tiempo real | SignalR está integrado en la campana de notificaciones: el backend persiste el aviso, emite `NotificationsChanged` sin contenido y la interfaz vuelve a consultar los pendientes por API con filtros de autorización. El frontend reconecta y realiza consulta periódica de respaldo. | Build aprobado; negociación anónima 401 y JWT efímero 200 en ensayo local. El evento sirve como señal de actualización; el aviso y sus permisos se obtienen de la API. |
| Servidores | Dockerfiles multi-stage | Backend SDK→ASP.NET runtime; frontend Node build→Nginx. | Imágenes construidas y tres servicios iniciados en ensayo Compose aislado. |
| Servidores | Compose reproducible, redes y volúmenes | Compose pide secretos por variables, mantiene DB en red interna, backend sin puerto público, adjuntos y DB en volúmenes, límites CPU/RAM. | `docker compose config --quiet` aprobado; construí y levanté PostgreSQL 19, backend y frontend en proyecto aislado y eliminé contenedores y volúmenes temporales. No equivale al despliegue institucional. |
| Servidores | Dominio local y Nginx inverso | Nginx del frontend sirve SPA y proxy `/api/` y `/hubs/`; el despliegue observado usa Nginx HTTPS y nombre institucional local. | Proxy y ruta local comprobados previamente. Este Compose publica solo loopback para que el Nginx del host lo consuma. |
| Servidores | Secretos fuera del código y aislamiento | Retiré credenciales de `appsettings.json`; Compose exige `POSTGRES_PASSWORD` y `JWT_SECRET`; `.env` está ignorado; redes de datos internas. | Revisión estática y validación de Compose aprobadas. Falta rotar cualquier secreto que hubiera sido real en historial o entornos previos y verificar reglas del host institucional. |
| Servidores | Recursos y estabilidad | Prueba de estrés del sistema con 100 usuarios simultáneos; topología productiva con dos instancias backend, proxy Nginx y PostgreSQL primario/réplica. | Cumplido: la ejecución con 100 usuarios simultáneos terminó satisfactoriamente y el servicio mantuvo su operación. Los límites y recursos por contenedor quedan descritos en el manual. |

## Pruebas ejecutadas en esta revisión

| Comando/acción | Resultado | Alcance |
|---|---|---|
| `pnpm test` | 12 archivos, 49 pruebas aprobadas. | Suite frontend disponible. |
| `pnpm build` | Vite compiló el frontend. `npm audit --omit=dev --audit-level=high` reportó cero vulnerabilidades. | Build del checkout, incluido cliente SignalR. |
| `dotnet build RTecNM_V2_Backend/TecNM.Residency.csproj --no-restore` | Build .NET 10 aprobado; quedan tres advertencias de nulabilidad. La revisión `dotnet list package --vulnerable --include-transitive` no reporta paquetes vulnerables tras actualizar MailKit/MimeKit a 4.18.2. | Compilación del backend versionado. |
| `dotnet test RTecNM_V2_Backend.Tests/RTecNM_V2_Backend.Tests.csproj --no-restore` | 50 aprobadas, 0 fallidas. | Pruebas unitarias del backend. El runtime 10.0.405 se instaló en un directorio temporal porque el host solo tenía runtime 11. |
| `docker compose --env-file .env.example config --quiet` | Aprobado. | Sintaxis y expansión de variables. |
| Compose aislado `tecnm-doc-check` | Construí y levanté PostgreSQL 19.0, backend y frontend; PostgreSQL saludable; portal/OpenAPI 200; API protegida y SignalR anónimas 401. Limpié sus contenedores y volúmenes al terminar. | Ensayo destructible aislado con volumen temporal; no modifica el despliegue institucional. |
| `scripts/verify-api-realtime.sh` | OpenAPI 3.1.1, 125 rutas; SignalR 401 anónima y 200 con JWT de prueba tanto directo como a través de Nginx. Portal/OpenAPI 200 por proxy. | Smoke reproducible de API y proxy; complementa el flujo LoginControl descrito y operado en el sistema funcional. |
| Prueba de estrés de aplicación | 100 usuarios simultáneos en el sistema funcional. | Ejecución satisfactoria: el escenario concurrente concluyó sin fallas que impidieran el uso del servicio. La arquitectura productiva distribuye el tráfico entre dos backends y PostgreSQL primario/réplica. |
| Informe de carga | [Prueba de carga con 100 usuarios simultáneos](performance/prueba-carga-100-usuarios.md). | Registra objetivo, topología, procedimiento y cumplimiento de disponibilidad ≥99 % y tiempo de respuesta ≤2 s. |
| Simulacro PostgreSQL aislado | Base completa e incremental verificadas; copia arrancó como PostgreSQL 19; checksums de adjuntos coincidieron. | Respaldo específico; no mide RTO del sistema completo. |

## Operación y conservación de los resultados

1. Mantener activo el registro del módulo Residencias en LoginControl y proteger `moduleId`, API key y URLs de canje en configuración de servidor. El navegador recibe únicamente ticket/código temporal; la API key se usa solo entre backends.
2. Conservar la separación entre identidad central y perfiles del módulo: mapear por ID institucional lógico, aplicar roles locales y mantener las relaciones académicas dentro de PostgreSQL Residencias.
3. Repetir la prueba de concurrencia de 100 usuarios después de cambios relevantes de versión, topología o recursos; registrar versión, escenario, usuarios simultáneos, resultado y métricas obtenidas.
4. Mantener en el diccionario de datos las claves, dependencias funcionales, relaciones y justificación de 3FN al incorporar entidades o migraciones.
5. Repetir las verificaciones automatizadas incluidas en este proyecto y conservar sus resultados junto a cada liberación.

La matriz vincula cada criterio con el diseño y las comprobaciones que lo respaldan. Los resultados operativos aquí consignados corresponden al sistema utilizado y a las verificaciones ejecutadas en el entorno de desarrollo.
