# Entorno local y verificación

Usa Compose desde la raíz del repositorio. PostgreSQL y su réplica permanecen en una red privada. El navegador entra en `https://localhost:8443`; el proxy valida TLS en sus conexiones a las dos instancias de API y al frontend.

## Arranque

1. Copia `.env.example` como `.env` y configura `DB_PASSWORD`, `JWT_SECRET` y los valores de LoginControl. Conserva el archivo local.
2. Si aún faltan los certificados locales, ejecuta `bash scripts/generate-tls-certs.sh` con OpenSSL. Los tres tipos de contenedor usan ese certificado local. Mantén privada su clave.
3. Comprueba puertos con `python3 scripts/test-compose-network.py --check-ports`.
4. Ejecuta `docker compose up -d --build --wait` y verifica `docker compose ps`.

La entrada HTTP local `http://localhost:8080` redirige al puerto HTTPS configurado. La API directa escucha en HTTPS en `5185` y `5186`. El frontend directo escucha en HTTPS en `5085`.

## Acceso local a PostgreSQL desde el host

Activa el override únicamente para desarrollo con herramientas que necesiten el puerto del host:

```bash
python3 scripts/test-compose-network.py --check-ports --dev
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --wait postgres
```

El primario queda en `127.0.0.1:5439`. Si también se inicia `postgres_replica` con ambos archivos, publica `127.0.0.1:5440`. Usa los mismos archivos de Compose al administrar esa instancia. El backend en contenedor llega a PostgreSQL por `postgres:5432`.

## Esquema y migraciones

Un volumen vacío ejecuta el esquema base, vistas y triggers, configuración de replicación y la lista [current.txt](../database/migrations/current.txt). La API conserva el chequeo de readiness y las migraciones se aplican fuera de su proceso.

En un volumen existente del esquema base actual, valida primero en una copia respaldada y aplica explícitamente las migraciones con `docker compose exec -T postgres bash /docker-entrypoint-initdb.d/04-migrations.sh`. Si aún falta el montaje del runner, inicia el servicio `postgres` con la configuración actual antes de ejecutar ese comando. El runner se detiene si un archivo falla. Revisa el error antes de reintentar. Los archivos históricos corresponden a esquemas anteriores, que requieren su propia ruta de actualización.

## LoginControl y smoke

Registra el callback `https://localhost:8443/api/v1/auth/central/callback` en LoginControl y asigna usuarios autorizados. El navegador usa `LOGIN_CONTROL_AUTHORIZE_URL` y el backend usa `LOGIN_CONTROL_EXCHANGE_URL`. Para un certificado local autofirmado de LoginControl, configura su huella SHA-256 en `LOGIN_CONTROL_CERTIFICATE_SHA256`. Consulta la [especificación de integración](../specs/01-authentication/login-control-integration.spec.md).

```bash
python3 scripts/test-compose-network.py
python3 scripts/smoke-residencias.py
```

El smoke verifica TLS con el certificado local, liveness público `GET /api/health`, readiness `GET /api/v1/health` y un `404` de una ruta API inexistente. Para validar LoginControl, usa usuarios de prueba y verifica canje, consumo en la otra réplica y rechazo de reuso. Los logs de acceso de Nginx se deshabilitan en `/hubs/` para proteger tokens de SignalR en la cadena de consulta.

## Scripts de servidor

Configura `.env` y prepara el certificado TLS antes de ejecutar los scripts. Ambos usan el Compose base y conservan PostgreSQL en la red privada. Requieren Docker con Compose, Python 3 y curl.

- `bash deploy-server.sh` inicia un stack con volúmenes nuevos. Si ya hay contenedores o volúmenes de PostgreSQL, usa la ruta de actualización.
- `bash update-server.sh` requiere un contenedor primario existente. Guarda un respaldo privado en `backups/` antes de aplicar exclusivamente el manifiesto vigente. Si el respaldo falla, se detiene. `--no-backup` omite el respaldo cuando ya tienes una copia validada.

Ambos construyen las imágenes antes de cambiar los servicios. Comprueban la replicación WAL, las dos APIs, el frontend y el proxy con TLS. La actualización puede interrumpir brevemente el acceso mientras se recrean los servicios.

Si conservas un volumen y eliminaste su contenedor, verifica primero el proyecto y el volumen con Compose. Recupera el primario con `docker compose up -d --no-recreate --wait postgres` antes de usar el script de actualización. Para una base legada, valida su ruta de migración en una copia aislada.

Ejecuta `python3 scripts/test-server-ops.py` para comprobar el flujo y sus rutas de error con comandos simulados.

## Identidad de PostgreSQL para la API

Configura dos pares distintos en `.env` antes de arrancar:

| Variables | Uso |
| --- | --- |
| `DB_USER`, `DB_PASSWORD` | Inicialización, migraciones, replicación y respaldos. Mantén estas credenciales fuera de la API. |
| `DB_APP_USER`, `DB_APP_PASSWORD` | Conexiones de ambas instancias de API. El usuario predeterminado es `residency_app`. Genera una clave independiente con `openssl rand -hex 32`. |

La inicialización de un volumen nuevo aplica las migraciones y crea la cuenta mediante [provision-app.sql](../database/security/provision-app.sql). Para un volumen existente, respalda primero y usa `bash update-server.sh`: aplica las migraciones vigentes, aprovisiona la cuenta y recrea las dos API con las credenciales nuevas. No cambies las credenciales administrativas del volumen solo editando `.env`.

La cuenta de aplicación puede consultar y modificar los datos que usa la API y añadir registros de auditoría. PostgreSQL le impide conectarse a otras bases, modificar el esquema permanente, administrar roles o borrar la auditoría. El primario y la réplica aplican esa restricción de conexión.

El Compose predeterminado usa PostgreSQL y backend en Docker. Para PostgreSQL nativo en Linux, combina `docker-compose.yml` con `docker-compose.native.yml`; la guía de configuración está en [database-deployment-modes.md](database-deployment-modes.md). Un backend en el host solo usa PostgreSQL de Docker cuando activas explícitamente `docker-compose.dev.yml`. La API usa las mismas credenciales limitadas en ambos modos.

## Comprobación de dependencias en los paneles

Las acciones de inicio y recreación preparan los requisitos del modo seleccionado antes de cambiar los servicios. En Docker, el panel comprueba el motor, descarga las imágenes públicas que falten y construye las imágenes locales de Residencias. La segunda API reutiliza la imagen del backend.

Para servicios en el host, el panel comprueba el SDK o la versión de Node correspondiente y prepara las dependencias del proyecto. Las instalaciones de herramientas requieren el gestor de paquetes y los permisos que correspondan al sistema. Para el modo PostgreSQL nativo de Windows, la instancia y su cuenta de API deben estar preparadas. Al recrear la base de datos, ambos paneles también validan credenciales, imágenes Docker o herramientas locales (`psql`, `pg_dump`, `gzip` en Bash) antes de respaldar o modificar el esquema. Si una instalación, descarga o compilación falla, el panel muestra el requisito que no pudo preparar.
