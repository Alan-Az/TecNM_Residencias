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
