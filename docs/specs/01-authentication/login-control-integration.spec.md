# Integración de alumnos con LoginControl

## Objetivo

LoginControl autentica a los alumnos. Residencias conserva el perfil local, sus relaciones y los requisitos de acceso. Todos los roles se autentican mediante LoginControl; Residencias conserva sus roles y permisos locales. La base de datos de cada sistema permanece independiente.

## Contrato

- Registrar Residencias como módulo y seguir el protocolo de ticket, state y canje descrito en `TecNM_LoginControl/module-integration.md`. El canje se realiza exclusivamente desde el backend; la clave del módulo no llega al navegador.
- Identificar alumnos y personal exclusivamente por el UUID `users.id` entregado por LoginControl, comparándolo con `login_control_user_id`. El correo es un dato de contacto y no autoriza vincular ni recuperar perfiles. Los expedientes importados con UUID vacío requieren asignación administrativa explícita del UUID antes del acceso; no se vinculan durante el login.
- Impedir que un UUID central se vincule a más de un alumno. Ante una vinculación diferente a la existente, rechazar el acceso y solicitar revisión administrativa.
- Exigir actividades complementarias, servicio social, requisitos especiales y semestre verificado, además de respetar los bloqueos activos. Rechazar el acceso si falta cualquiera y no emitir una sesión local. El semestre es un indicador administrado, no un cálculo automático.
- No aceptar contraseñas locales para ningún rol. El personal debe existir como usuario activo en Residencias con UUID central asignado previamente. La API protege por defecto todos los endpoints salvo el intercambio central.
- El inicio de sesión no crea un expediente de alumno para una identidad desconocida. Solo puede crear el perfil cuando existe una asignación activa y explícita del rol `student` para ese UUID; un alumno ya vinculado por UUID conserva su acceso. Si una identidad pasa a un rol de personal, el perfil de alumno se desactiva lógicamente y se conserva su historial académico. El listado y las opciones de alumnos omiten perfiles inactivos por defecto.
- Las altas y ediciones de perfiles de usuarios, alumnos y asesores no solicitan ni generan contraseñas locales. El esquema nuevo no tiene `password_hash`; en bases existentes, la migración manual `docs/database/manual-migrations/20261203_remove_local_password_hash.sql` elimina los hashes heredados. No se modifican las credenciales de LoginControl.
- Configurar URL de autorización, URL de canje, identificador de módulo y clave mediante variables de entorno. No incluir secretos en Git. Para Docker, las URL del navegador y del backend deben ser alcanzables desde sus respectivos entornos.

## Migración y aceptación

La migración es aditiva: conserva IDs, perfiles, proyectos y documentos, añade un UUID central opcional y el indicador de semestre, inicialmente falso. No vincula usuarios de forma automática ni modifica bases de LoginControl. Antes de activar el acceso estricto por UUID, asignar y revisar los UUID pendientes en una copia aislada y luego en producción mediante un cambio administrativo aprobado. Un registro sin UUID no puede reclamar la identidad por correo.

La eliminación de `password_hash` es una migración separada y destructiva para los hashes heredados, pero conserva usuarios y relaciones. Respaldar primero, desplegar coordinadamente el backend actualizado y aplicar la migración manual; el backend anterior no funciona con la columna eliminada. La columna heredada obligatoria también impide crear usuarios con el backend nuevo hasta migrar o volverla nullable. No se alteran las contraseñas técnicas de PostgreSQL o servicios externos.

Verificar el protocolo completo con LoginControl, vencimiento y uso único de códigos, state inválido, errores del servicio, alumnos sin UUID coincidente, correos duplicados, identidad ya vinculada y cada requisito pendiente. Comprobar que un correo igual con UUID distinto o vacío nunca concede el perfil existente, el acceso central de otros roles y la conservación de relaciones tras migrar.

## Revocación central y despliegue coordinado

El backend de LoginControl necesita la migración aditiva `TecNM_LoginControl/docs/database/migrations/20261204_central_session_revocation.sql` y después `20261205_session_validation_index.sql`. Se ejecutan explícitamente con respaldo verificado y ambos sistemas detenidos; los scripts de inicio no las aplican, y crear el índice puede bloquear escrituras. Después se actualizan ambos backends juntos y los usuarios vuelven a iniciar sesión: el código nuevo de Residencias rechaza tokens anteriores sin los datos de sesión, y no es compatible con el intercambio anterior de LoginControl. No se han aplicado ni desplegado automáticamente.

En cada petición autenticada, Residencias consulta `POST /api/modules/validate-session` en el mismo origen HTTPS configurado para `ExchangeUrl`, con la API key del módulo. LoginControl comprueba sesión no revocada ni vencida y asignación activa. Si LoginControl no responde, la operación se rechaza. El token local no vence después de la sesión central, y `expiresIn` refleja la vigencia restante. Cada conexión SignalR abierta vuelve a consultar cada 30 segundos y se cierra si la validación falla; la consulta tiene un tiempo máximo de cinco segundos. Por ello, la revocación no es instantánea: pueden recibirse eventos hasta la siguiente comprobación y su conclusión, además de retrasos de planificación. Cada conexión hace su propia consulta, lo que añade carga proporcional al número de conexiones. SignalR también cierra la conexión cuando vence el token local. Falta comprobar el comportamiento extremo a extremo con ambos sistemas ejecutándose.

La retención de filas vencidas de `revoked_sessions` requiere mantenimiento posterior. Las sesiones de LoginControl anteriores a la actualización carecen del nuevo identificador y deberán iniciarse de nuevo.
