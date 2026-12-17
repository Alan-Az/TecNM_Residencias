# Plan de permisos para dictamen, expediente y liberación

## Objetivo

Controlar mediante permisos específicos las acciones de dictaminar anteproyectos, subir los archivos del dictamen y del oficio de liberación, y emitir la liberación. Un usuario solo podrá ejecutar una acción si su cuenta activa tiene el permiso exacto asignado mediante un rol activo y tiene acceso al proyecto correspondiente. La administración de usuarios, roles y permisos debe quedar protegida contra asignaciones y escalaciones no autorizadas.

Este documento es un plan de trabajo: no afirma que los cambios o las pruebas ya se hayan realizado.

## Alcance y situación actual

- `ProjectsController.UpdateStatus` exige `projects.review` y también limita la operación a administrador y jefe de carrera; `ProjectService.UpdateStatusAsync` repite restricciones por rol y controla algunas transiciones.
- `DocumentsView.vue` muestra la carga de dictamen con una condición de rol; el formulario no ofrece `libranza`. `DocumentsController.Upload` valida acceso al proyecto, pero no exige un permiso específico para estos tipos.
- `AdminController.IssueReleaseLetter` está limitado a `admin,departmenthead`. La ruta de reportes tiene sus propias condiciones de roles y permiso.
- `ReportGeneratorService.IssueReleaseLetterAsync` marca el proyecto como completado y devuelve un DTO, pero no genera ni almacena el PDF como documento de tipo `libranza`.
- `RequirePermissionAttribute` admite coincidencias jerárquicas y permite eludir la comprobación al administrador. `auth.js` también admite coincidencias jerárquicas y permisos predeterminados; el guard de rutas permite que el rol sustituya el permiso.
- Los permisos se incluyen en el token. `DbSeeder` agrega y elimina permisos para roles predeterminados durante el arranque, lo que puede revertir cambios administrativos. `AuthService` contiene mecanismos de respaldo y herencia de permisos que deben evaluarse.
- `RolesController` exige explícitamente el rol `admin` además de `admin.roles`. Esa barrera de administración debe conservarse salvo decisión explícita posterior.

## Principios de seguridad

1. **Denegación por defecto:** un permiso ausente, inactivo o revocado no autoriza la acción. Para las operaciones de este plan se exige coincidencia exacta; un permiso padre o hermano no implica otro.
2. **Permiso y alcance:** tener permiso no permite acceder a cualquier proyecto. Conservar y verificar la pertenencia a carrera, asignación o ámbito institucional según corresponda; la ausencia de alcance válido debe denegar, no conceder acceso global.
3. **Servidor como autoridad:** ocultar botones no sustituye la validación del servidor. Validar también llamadas directas a la API, cambios de tipo de documento y rutas alternativas.
4. **Separación de responsabilidades:** permisos de operación no otorgan administración de roles, usuarios o privilegios. Mantener la protección exclusiva de administración en el servidor.
5. **Revocación efectiva:** consultar o invalidar permisos al cambiar roles, permisos o estado del usuario; no confiar exclusivamente en permisos antiguos del JWT.
6. **Compatibilidad controlada:** no dar nuevos privilegios a roles por inferencia. Documentar diferencias de acceso antes de migrar y permitir asignaciones explícitas desde administración.
7. **Auditoría:** registrar quién hizo qué, sobre qué recurso y cuándo, incluyendo cambios de permisos y denegaciones relevantes, sin registrar tokens ni documentos sensibles.

## Catálogo propuesto

Los identificadores finales se registrarán como permisos independientes y visibles en la administración de roles:

| Permiso | Acción autorizada | No concede |
| --- | --- | --- |
| `projects.review` | Revisar y emitir la resolución del anteproyecto, incluidas las transiciones expresamente autorizadas. | Subir archivos o emitir liberaciones. |
| `documents.dictamen.upload` | Subir o reemplazar el archivo clasificado como dictamen de aprobación, sujeto al acceso al proyecto y reglas del expediente. | Aprobar el anteproyecto ni subir el oficio. |
| `documents.release.upload` | Subir o reemplazar el oficio de liberación como `libranza`, sujeto al acceso al proyecto y reglas de cierre. | Emitir una liberación ni dictaminar. |
| `documents.release.issue` | Ejecutar la emisión de la liberación cuando se cumplan sus requisitos. | Administrar roles ni subir dictámenes. |
| `documents.digital` | Acceder al expediente cuando también exista acceso al proyecto. | Ninguna operación de escritura. |
| `admin.reports` | Acceder a reportes autorizados. | Emitir liberaciones por sí mismo. |
| `admin.roles` | Permiso existente de administración de roles. | Eliminar la barrera adicional de administrador ni otorgar otras acciones por coincidencia parcial. |

`documents.upload` seguirá cubriendo los tipos generales que ya tenga autorizados, pero no sustituirá los permisos específicos de dictamen y liberación. Revisar `documents.letters.generate`: mantenerlo para compatibilidad solo en sus usos anteriores, sin que implique automáticamente `documents.release.issue` o `.upload`. Evitar permisos nuevos con relaciones jerárquicas que puedan activar el comparador existente antes de corregirlo.

### Asignación inicial

- Preparar una matriz de permisos actuales por rol y una migración que preserve, hasta donde sea posible, los accesos legítimos existentes sin ampliar privilegios silenciosamente.
- Habilitar los permisos específicos para jefatura de carrera y departamento **solo mediante asignación administrativa explícita** tras revisar su alcance. No concederles administración de roles ni usuarios.
- Definir el tratamiento del administrador: asignarle explícitamente los permisos operativos necesarios y evitar que el bypass de administrador los haga imposibles de revocar en estas operaciones. Mantener por separado una recuperación administrativa documentada y protegida.
- No modificar automáticamente roles personalizados. Documentar qué permisos deben recibir y cómo verificar sus asignaciones.

## Implementación

### 1. Inventario y diseño de autorización

- Enumerar controladores, servicios, rutas y botones relacionados con estado de proyecto, expediente, cambio de clasificación, liberación, usuarios y roles. Identificar todas las rutas que modifican los mismos recursos, incluidas cargas directas por API, reclasificación, reemplazo, borrado y restauración.
- Documentar por acción los permisos exactos, controles de alcance y transiciones permitidas. Identificar cualquier autorización por rol que siga siendo necesaria para limitar el alcance, sin confundirla con el permiso de ejecutar la acción.
- Revisar el modelo de roles múltiples, roles heredados, usuarios inactivos, roles inactivos y datos existentes; acordar cómo se resuelve el alcance para cada combinación, especialmente carreras vacías o múltiples.

### 2. Fuente confiable de permisos

- Crear o adaptar un servicio central del servidor para comprobar permisos exactos y vigentes de roles activos asignados a usuarios activos. El permiso sensible no debe concederse por prefijo, por permisos predeterminados ni por coincidencia de nombre de rol.
- Consultar la base de datos por operación sensible o usar una caché con invalidación verificable al cambiar usuario, rol, permiso o asignación. Definir el comportamiento ante fallas de base de datos: denegar la operación sensible.
- Eliminar para estas acciones las concesiones implícitas derivadas de roles de respaldo y del rol de asesor; migrar usuarios antiguos de forma explícita antes de retirar compatibilidad.
- Revisar por separado los usos existentes de `RequirePermissionAttribute`: no cambiar globalmente la semántica sin inventariar y probar todos sus consumidores. Asegurar que el filtro y los servicios sensibles usen la misma comprobación exacta.
- Alinear la sesión del frontend con los permisos efectivos: actualización al iniciar sesión y al recibir cambios o rechazos. El frontend puede quedar temporalmente desactualizado, pero el servidor debe rechazar inmediatamente una revocación.

### 3. Permisos y migración

- Registrar los nuevos permisos idempotentemente en el catálogo y mostrar nombres claros en la pantalla de roles.
- Cambiar el sembrado para que inicialice asignaciones solo cuando corresponda, sin restaurar permisos retirados ni eliminar los asignados por administración en cada arranque. Distinguir instalación nueva de actualización; cubrir reinicios y despliegues repetidos.
- Crear una migración reproducible y reversible para instalaciones existentes, con respaldo previo, comprobaciones de integridad y reporte de asignaciones antes y después. No depender únicamente de editar el SQL de instalación inicial.
- Actualizar semillas de instalación limpia, especificaciones y documentación de despliegue. Comprobar permisos inactivos, roles eliminados y asignaciones duplicadas.

### 4. Dictamen del anteproyecto

- Sustituir los bloqueos de rol que determinan quién puede dictaminar por la comprobación exacta de `projects.review` en la API y en el límite de servicio apropiado. Conservar la comprobación de acceso y alcance del proyecto.
- Preservar reglas de negocio: carta o constancia requerida, estado del proyecto, transiciones válidas y registro de observaciones. Separar cualquier operación administrativa más amplia en otro permiso si la auditoría detecta que `UpdateStatus` permite acciones que no pertenecen al dictamen.
- Mostrar botones y permitir navegación según el permiso efectivo, sin que el rol o permisos predeterminados sustituyan la comprobación. Ajustar rutas y menú de forma coherente.
- Confirmar que un jefe de carrera solo dictamina proyectos de su ámbito y que un jefe de departamento no adquiere alcance global por recibir el permiso si su alcance no lo permite.

### 5. Archivos de dictamen y liberación

- En la API, exigir `documents.dictamen.upload` para `dictamen` y `documents.release.upload` para `libranza`, además del acceso al proyecto, tanto en carga como en reemplazo.
- Proteger reclasificaciones hacia esos tipos y revisar otras operaciones que podrían crear o alterar los documentos sin pasar por la carga habitual. Denegar cambios que permitan eludir el permiso específico.
- Mostrar las opciones del formulario según permisos exactos y condiciones de proyecto; agregar la opción de `libranza` para usuarios autorizados. El frontend debe comunicar claramente restricciones y errores del servidor.
- Mantener validaciones de tipo, extensión, tamaño, almacenamiento, descarga y auditoría. Verificar que un estudiante no obtenga estos tipos por tener `documents.upload`.

### 6. Emisión de liberación

- Exigir `documents.release.issue` y acceso al proyecto en el servidor; ajustar permisos de visualización de reportes sin convertir `admin.reports` en permiso de emisión. Verificar que la lista de proyectos y la emisión respeten el alcance del usuario.
- Definir con responsables institucionales el formato oficial, firmantes, requisitos de emisión, vigencia y estados; no inventar firmas ni afirmar que un documento está firmado. Precisar las condiciones de evaluaciones y documentos antes de producir una liberación oficial.
- Implementar generación real del PDF, almacenamiento seguro, registro activo como `libranza`, metadatos y auditoría. Si se permite subir un oficio externo, diferenciar su origen del documento generado.
- Hacer atómica la operación: no marcar el proyecto completado si falla la generación, escritura o registro; manejar limpieza de archivos fallidos y concurrencia. Definir comportamiento idempotente y política de reemisión/versionado.
- Alinear el expediente, descarga y reportes con el documento realmente registrado. Tratar los proyectos previamente marcados como completados sin `libranza` mediante un reporte y un procedimiento de reparación revisable.

### 7. Protección de roles y usuarios

- Conservar la restricción de servidor que reserva gestión de roles y asignaciones a administradores autorizados; revisar todos los controladores y servicios que crean usuarios, asignan roles, modifican `IsAdmin` o cambian permisos.
- Impedir que una persona sin autoridad administrativa se asigne roles, permisos, el rol administrador o la marca de superadministrador mediante cualquier DTO, endpoint, actualización de perfil o importación. No confiar en botones ocultos.
- Validar que solo se asignen roles y permisos existentes y activos; registrar actor, destinatario, cambios anteriores y posteriores. Revisar protección contra desactivar o retirar el último administrador y los flujos de recuperación.
- Invalidar o actualizar las autorizaciones efectivas después de modificaciones; revisar tokens de usuarios desactivados y sesiones existentes.

## Plan de pruebas

Ejecutar pruebas automatizadas y manuales contra una base de datos aislada con usuarios, proyectos y carreras de prueba. Registrar comandos, resultados y versión probada.

### Pruebas unitarias y de integración de permisos

- Para cada permiso específico: concedido permite la acción dentro del alcance; ausente, inactivo, rol inactivo o usuario inactivo la deniega.
- Probar permisos padre, hijo, similares y solo `documents.upload`: ninguno concede otro permiso específico por coincidencia parcial.
- Verificar roles múltiples, rol personalizado, asignaciones retiradas, usuarios sin rol y cuentas con permisos de asesor. Comprobar que el respaldo de permisos no restablece accesos revocados.
- Revocar un permiso con sesión ya iniciada y comprobar que la siguiente llamada sensible se deniega. Repetir al desactivar usuario, rol y permiso. Probar caída de la fuente de autorización.
- Verificar la política acordada para administradores, incluida la separación entre administración y acciones operativas.

### Pruebas por acción y alcance

- Con `projects.review`, aprobar y rechazar un anteproyecto permitido; sin él, comprobar 403 por API aunque el botón se fuerce. Repetir con proyectos fuera de carrera y sin alcance definido.
- Verificar carta o constancia obligatoria, estados inválidos, proyectos completados o cancelados y reglas de transición; ninguna autorización debe eliminar requisitos de negocio.
- Subir y reemplazar dictamen con y sin `documents.dictamen.upload`; hacer lo mismo con `libranza` y `documents.release.upload`. Intentar crear, reemplazar y reclasificar directamente por API sin permiso.
- Emitir liberación con y sin `documents.release.issue`, con y sin `admin.reports`, y en proyectos dentro y fuera del alcance. El permiso de reportes o de subida no debe autorizar emisión.
- Probar generación exitosa, contenido y descarga del PDF, registro `libranza`, estado final, auditoría, emisión duplicada y concurrencia. Inyectar fallas de generación, disco y base de datos y verificar que no quede un proyecto completado sin documento registrado.

### Escalación y administración

- Intentar desde cada rol no administrativo listar o modificar roles según la política establecida, crear cuentas privilegiadas, asignarse roles, activar `IsAdmin`, cambiar permisos e invocar endpoints directamente. Las operaciones administrativas deben responder 403 y no modificar datos.
- Intentar agregar campos de rol o administrador a solicitudes de perfil, importación y DTO no administrativos; comprobar que no se aceptan privilegios adicionales.
- Verificar que un administrador autorizado puede gestionar roles, que los cambios quedan auditados y que no se puede perder accidentalmente el último acceso administrativo.

### Frontend, regresión y migración

- Verificar botones, rutas y menús con cada permiso por separado, sin permiso, con permiso revocado durante la sesión y con permisos de reportes sin emisión. Confirmar mensajes comprensibles ante 403.
- Probar expediente, cargas de estudiantes, revisión de asesores, reportes y otras funciones que usan el autorizador compartido para detectar regresiones.
- Ejecutar migración desde una copia representativa: instalación nueva, actualización, segunda ejecución y reinicio. Verificar que los cambios de permisos persisten y que no se conceden permisos inesperados.
- Ejecutar compilación y pruebas del backend (`dotnet build` y `dotnet test`) y los comandos de build, lint y pruebas disponibles del frontend. Añadir pruebas de integración con base de datos real para transacciones y concurrencia cuando las pruebas en memoria no sean suficientes.
- Hacer una prueba manual de extremo a extremo con administrador, jefe de carrera, jefe de departamento, asesor y estudiante; incluir usuario sin privilegios y rol personalizado.

## Entrega y criterios de aceptación

- [ ] Cada acción sensible comprueba en servidor su permiso exacto y el alcance del proyecto.
- [ ] Permisos generales, roles similares y acceso a reportes no conceden acciones sensibles implícitamente.
- [ ] Solo administración autorizada puede administrar roles, asignaciones y privilegios; los cambios quedan auditados.
- [ ] La revocación es efectiva en la siguiente petición sensible, incluso con una sesión previa.
- [ ] Los permisos asignados por administración sobreviven reinicios y despliegues repetidos.
- [ ] El dictamen y el oficio se muestran y cargan según permisos; no hay vías de reclasificación para eludirlos.
- [ ] La emisión produce y registra el PDF real de forma consistente, o permanece deshabilitada hasta acordar e implementar el formato y requisitos oficiales.
- [ ] Se preservan las reglas de negocio y el aislamiento por carrera o alcance; se documentan los permisos asignados inicialmente.
- [ ] Pasan las pruebas automatizadas y manuales, con evidencia de resultados y revisión de regresiones.
- [ ] Hay instrucciones de despliegue, respaldo, reversión y recuperación, y un informe de proyectos históricos sin oficio registrado.

## Orden de ejecución y despliegue

1. Inventario, matriz de acceso y definición de alcance y formato oficial.
2. Pruebas que reproduzcan los comportamientos actuales y los casos de acceso indebido.
3. Servicio de autorización exacta y revocación; protección de administración.
4. Migración y sembrado idempotente, con verificación en copia de datos.
5. Cambios de dictamen y carga de archivos; después emisión real de liberación.
6. Ajustes de interfaz, documentación y pruebas integrales.
7. Despliegue gradual con respaldo, revisión de la matriz de permisos y comprobación posterior. Si falla, revertir aplicación y migración según el procedimiento probado, sin perder cambios de permisos posteriores al respaldo.
