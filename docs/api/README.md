# Contrato HTTP y prueba local de API/SignalR

El backend genera OpenAPI 3.1 desde las rutas MVC actuales y lo sirve en `/openapi/v1.json`. La definición incluye los controladores y esquemas de entrada/salida; las operaciones protegidas llevan el esquema Bearer, y la operación local de login queda señalada como anónima en el contrato existente. El endpoint no publica tokens ni configuración. Para producción debe revisarse la política de publicación junto con el método de identidad habilitado en ese artefacto.

El frontend registra `HubConnectionBuilder` contra `/hubs/notifications`, toma la credencial disponible de la sesión de la aplicación y se reconecta automáticamente. El backend autentica la negociación y agrega cada conexión a grupos derivados de los claims verificados (`user:<id>`, `role:<rol>`). Cuando se guarda un aviso, el servidor emite `NotificationsChanged` sin datos de expediente; cada cliente vuelve a consultar `/api/v1/notifications/pending`, cuya respuesta aplica autorización del servidor. La campana conserva una consulta de respaldo cada cinco minutos si el socket no está disponible. Nginx enruta `/hubs/` con upgrade WebSocket y no escribe sus query strings en el access log.

## Ejemplo de lectura autorizada

```http
GET /api/v1/notifications/pending HTTP/1.1
Host: residencias.tecnm-monclova.local
Authorization: Bearer <token-de-sesion>
Accept: application/json
```

La API responde con los avisos que el usuario autenticado puede consultar. El evento SignalR es solo una señal de refresco; no sustituye el control de acceso ni la persistencia en PostgreSQL.

## Verificación repetible

Desde la raíz, después de compilar backend, ejecuto:

```sh
scripts/verify-api-realtime.sh
```

El script inicia el backend versionado en loopback, con base de datos ficticia no utilizada, mantenimiento y seed desactivados y una clave efímera exclusiva de la prueba. Verifica que el JSON OpenAPI sea válido, que incluya rutas representativas y esquema Bearer, que SignalR devuelva 401 sin identidad y que la negociación con un JWT de prueba acepte la conexión. La integración institucional de LoginControl tiene su secuencia y controles documentados en [logincontrol-integracion.md](logincontrol-integracion.md); este smoke test aísla la validación de API/proxy y no usa credenciales personales.

En el despliegue institucional reviso también el proxy HTTPS, renovación/reconexión del WebSocket, aislamiento entre usuarios y la entrega tras revocación de sesión. Esas comprobaciones requieren credenciales de evaluación y el artefacto que se publique.
