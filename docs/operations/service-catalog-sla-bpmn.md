# Catálogo y gestión del servicio de Residencias (IFE-1014)

Este documento describe el servicio propuesto para TecNM Campus Monclova. Los responsables, horarios y objetivos de recuperación son propuestas del equipo que requieren acuerdo institucional. Las metas son objetivos de evaluación, no una afirmación de cumplimiento; las mediciones y simulacros siguen pendientes.

Para una medición puntual y de solo lectura, ejecutar `python3 scripts/measure-http.py --url https://127.0.0.1:8443/api/v1/health --samples 100 --workers 10 --interval 0 --insecure-local --json`. El script cuenta respuestas HTTP 2xx y calcula p50/p95/p99 y máximo hasta recibir el cuerpo completo; no envía credenciales ni mide el trámite autenticado o la disponibilidad mensual. Una muestra corta no demuestra el cumplimiento del SLA. `python3 scripts/test-measure-http.py` comprueba el cálculo sin red. Los resultados puntuales y el simulacro de recuperación están en [métricas y pruebas](metricas-cuentas-testeos.md).

## Catálogo del servicio

| Atributo | Definición |
| --- | --- |
| Servicio | Gestión de Residencias Profesionales |
| Resultado y valor | Centralizar el expediente, la revisión del anteproyecto y el seguimiento; reducir traslados y tiempo de consulta de estado. La reducción debe medirse frente a una línea base. |
| Destinatarios | Estudiantes, asesores, jefaturas de carrera, coordinación, vinculación y personal autorizado. |
| Responsable de negocio propuesto | Coordinación de Residencias y jefaturas de carrera; confirmar designación institucional. |
| Responsable técnico propuesto | Equipo administrador del módulo; confirmar turnos y contactos. |
| Acceso | Navegador mediante el proxy institucional local y autenticación central con LoginControl. Residencias valida sus requisitos y permisos propios. |
| Horario de servicio propuesto | Lunes a viernes, 08:00–18:00, hora de Monterrey, excepto días de cierre oficial publicados. Fuera de este horario no se compromete atención. |
| Dependencias | LoginControl, proxy y red local, API, PostgreSQL, almacenamiento persistente de adjuntos y, para correo, servicio SMTP configurado. |
| Solicitudes habituales | Acceso o corrección de perfil, revisión de requisitos, asignación de asesor, recuperación de documento o consulta de estado. |
| Canal propuesto | Mesa de ayuda institucional; mientras no exista, responsable técnico asignado. No incluir contraseñas ni documentos sensibles en el aviso. |
| Reglas de acceso | Identidad central válida, perfil y permisos locales; para alumnado, requisitos y bloqueos conforme a las reglas vigentes. |

## Objetivos de nivel de servicio y medición

| Indicador | Objetivo | Cómo medirlo y evidencia necesaria |
| --- | --- | --- |
| Disponibilidad | ≥ 99 % mensual dentro del horario de servicio | Sonda externa al módulo y desde la red de usuarios, cada minuto. Medir el acceso real mediante proxy y operación de consulta autorizada. Disponibilidad = minutos hábiles con servicio utilizable / minutos hábiles del periodo × 100. Contar fallas de dependencias que impidan el trámite; registrar causas y mantenimientos. No excluir mantenimiento salvo acuerdo previo. |
| Tiempo de transacción | ≤ 2 s por transacción estándar | Medir tiempo extremo a extremo en navegador o cliente desde envío hasta respuesta completa, incluyendo proxy, API y base; registrar ruta, carga concurrente, tamaño y percentiles p50/p95/p99 y máximo. El requisito dice máximo: cualquier transacción estándar medida mayor a 2 s incumple el objetivo; los percentiles no sustituyen ese criterio. Excluir cargas de archivos y reportes pesados solo si se acuerda expresamente; reportar fallos y timeouts aparte. |
| RTO | Propuesta: ≤ 15 min | En simulacro aislado, cronometrar desde la declaración de interrupción hasta recuperar acceso y una operación representativa, incluidos aplicación, BD y adjuntos. Registrar inicio, fin, pasos y resultado. Valor pendiente de aprobación y prueba. |
| RPO | Propuesta: ≤ 24 h | Diferencia entre el instante del incidente y el último punto recuperable común de BD y adjuntos; verificar mediante restauración aislada y marcas de tiempo, no por la existencia de un archivo. Valor pendiente de aprobación y prueba. |

Con 220 horas hábiles mensuales, 99 % admite como máximo 2 h 12 min de indisponibilidad dentro de ese periodo. El presupuesto real depende del calendario y horario acordados. Una réplica no reemplaza el respaldo y los scripts existentes no prueban por sí mismos ni el RTO ni el RPO. Mantener evidencia con fecha, ambiente, versión, procedimiento, mediciones y responsable; no usar datos personales ni secretos en los registros compartidos.

## Proceso BPMN

El archivo [residencias-proceso.bpmn](residencias-proceso.bpmn) contiene el proceso **propuesto** en BPMN 2.0 XML, con diagrama importable, carriles, eventos de inicio y fin, tareas, decisiones exclusivas y secuencias. Puede abrirse en un modelador compatible con BPMN 2.0. Los carriles representan estudiante, sistemas de identidad y Residencias, y jefatura/asesoría; no representan límites técnicos de confianza. El camino de requisitos incumplidos termina con indicación de pendiente; el de revisión permite correcciones antes de asignar asesor y dar seguimiento. El resultado esperado es un dictamen disponible para el estudiante.

La emisión de notificaciones y el recorrido completo requieren prueba integrada con los sistemas reales. El modelo es de negocio y no demuestra que cada etapa esté automatizada; validar nombres, responsabilidades y decisiones con las áreas académicas antes de la entrega.

## Incidentes y solicitudes

1. **Registro:** el solicitante comunica horario, servicio o trámite afectado, síntomas, impacto, captura sin datos sensibles y medio de contacto; el responsable asigna folio, fecha y clasificación: incidente (interrupción/degradación) o solicitud (acceso, corrección, información).
2. **Priorización:** crítica cuando no se puede operar el servicio para todos o se sospecha pérdida/exposición de datos; alta cuando afecta a un grupo o trámite sin alternativa; normal para solicitudes y afectaciones individuales. Estos criterios son propuestos; no establecen tiempos de respuesta comprometidos.
3. **Diagnóstico y contención:** operador revisa proxy, aplicación, LoginControl, PostgreSQL, disco y respaldos; documenta evidencias sin tokens ni contraseñas. Ante posible exposición, restringe acceso y escala al responsable institucional; ante falla de datos, evita operaciones destructivas y conserva evidencia.
4. **Resolución:** técnico responsable atiende o escala a la persona responsable de LoginControl, red o base según la dependencia. Cualquier cambio sigue el procedimiento de cambios; la recuperación de datos requiere respaldo verificado y autorización operativa.
5. **Comunicación y cierre:** informar estado y alternativa a usuarios afectados, validar con una operación representativa, registrar causa, acciones, duración y evidencia. Cerrar con confirmación del solicitante o justificación; revisar incidentes recurrentes y medidas preventivas.

Para una solicitud, verificar identidad y autorización mediante los canales institucionales, realizar el cambio permitido, comunicar el resultado y cerrar el folio. No solicitar contraseñas personales; LoginControl administra credenciales.

## Cambios y continuidad del servicio

**Estado:** no se ha demostrado actualización sin interrupción. `docker compose up` con una sola instancia puede cortar conexiones; migraciones destructivas y restauraciones no son reversión automática. El procedimiento siguiente describe condiciones para lograr continuidad y la alternativa segura mientras no estén implementadas.

1. Registrar alcance, responsable, versión, dependencias, compatibilidad con LoginControl y esquema, riesgos, ventana y criterio de aceptación. Preparar imagen inmutable y comprobarla en un entorno aislado con copia anonimizada; revisar compatibilidad entre versiones y migraciones expandir/contraer.
2. Crear y verificar respaldo recuperable de PostgreSQL **y adjuntos**, documentar su ubicación y punto de recuperación; ensayar la restauración en un entorno aislado. No iniciar si falla el respaldo, si la restauración no es viable o si no hay responsable de recuperación.
3. Para una actualización sin interrupción, disponer de al menos dos instancias listas, proxy con comprobación de disponibilidad y retirada gradual de conexiones, sesiones compartidas o portables, compatibilidad de esquema entre versiones y capacidad de volver a enrutar a la versión anterior. Probar en carga, incluyendo SignalR y transacciones activas. Estas capacidades y su prueba integral están pendientes; no afirmar cero caída hasta disponer de evidencia.
4. Si no se cumplen esas condiciones, acordar y anunciar una ventana de mantenimiento; detener cambios de usuarios según el procedimiento operativo, desplegar y ejecutar únicamente las migraciones aprobadas. Nunca ejecutar eliminación de datos o restauración de respaldo como reversión rutinaria.
5. Verificar acceso por proxy, autenticación central, consulta y modificación autorizadas, adjuntos y notificación. Registrar tiempos, errores y versión. Ante fallo, detener despliegue y volver a enrutar a la versión anterior si es compatible con el esquema; si no, activar el plan de recuperación y evaluar pérdida de datos antes de restaurar.
6. Comunicar resultado, cerrar el cambio con evidencia y registrar incidencias y acciones de mejora. La restauración requiere decisión explícita del responsable por el riesgo de sobrescribir transacciones posteriores al respaldo.

Referencias locales: [seguimiento de auditoría](integrator-remediation.md), [recuperación y replicación](../database/disaster-recovery-and-replication.md), [integración de LoginControl](../specs/01-authentication/login-control-integration.spec.md) y `database/scripts/backup-db.sh` / `restore-db.sh`. El documento rector es `Proyecto_Integrador_VII.md`, sección 3.1.
