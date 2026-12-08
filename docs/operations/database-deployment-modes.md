# Modos de despliegue de PostgreSQL

El sistema de Residencias admite dos instalaciones PostgreSQL. Ambos usan el mismo esquema, migraciones y credencial limitada `DB_APP_USER`; el proyecto LoginControl permanece como servicio externo.

## PostgreSQL en contenedores

Modo recomendado para demo/laboratorio y el Compose base. `docker-compose.yml` usa PostgreSQL 19 y crea una réplica de lectura. La API conecta a `postgres:5432` y `postgres_replica:5432` en la red privada.

```bash
cp .env.example .env
# Completar DB_PASSWORD, DB_APP_PASSWORD y JWT_SECRET en .env.
docker compose config -q
docker compose up -d --build --wait
```

Para exponer los puertos de PostgreSQL al host en desarrollo, combina con `docker-compose.dev.yml`; sus puertos quedan ligados a `127.0.0.1:5439` y `127.0.0.1:5440`.

## PostgreSQL nativo en Debian 13

Instala PostgreSQL 19 desde PGDG con las instrucciones oficiales de [PostgreSQL para Debian](https://www.postgresql.org/download/linux/debian/). En Debian 13, el repositorio PGDG proporciona la versión 19; confirma que servidor y utilidades sean de la misma versión mayor antes de configurar la replicación.

1. Prepara el primario en el puerto `5439` y, si se requiere lectura separada, una segunda instancia local en `5440`. Configura `wal_level=replica`, autenticación SCRAM, `REPL_USER` y `REPL_PASSWORD` según la guía [de replicación y recuperación](../database/disaster-recovery-and-replication.md).
2. Configura `DB_PASSWORD`, `DB_APP_PASSWORD`, `REPL_PASSWORD` y `JWT_SECRET` en `.env`. La cuenta administrativa debe ser distinta de la cuenta de API.
3. Ejecuta `bash database/scripts/setup-local-postgres.sh` para preparar un primario nativo ya instalado; para inicializar la réplica se usa `bash database/scripts/setup-replication.sh --init-replica` después de respaldar y confirmar rutas/puertos.
4. Valida Compose sin arrancar servicios: `docker compose -f docker-compose.yml -f docker-compose.native.yml config -q`.
5. Arranca API, frontend y proxy conservando los servicios de base fuera de contenedores: `docker compose -f docker-compose.yml -f docker-compose.native.yml up -d --build --wait`.

`docker-compose.native.yml` desactiva solo los servicios PostgreSQL de Compose y sustituye las conexiones de ambas API y respaldos por `NATIVE_DB_*`. En Linux, Compose mapea `host.docker.internal` al gateway del host. El puerto nativo debe escuchar en una dirección accesible desde el gateway y `pg_hba.conf` debe permitir las subredes de Docker con SCRAM; limita el firewall a esas redes. La réplica local ayuda a separar consultas, pero no constituye alta disponibilidad entre servidores.

## Migraciones, integración y mantenimiento

Las instalaciones limpias aplican el esquema base y `docs/database/migrations/current.txt`. Para bases existentes, valida la ruta en una copia protegida, genera y prueba un respaldo y ejecuta las migraciones en una ventana aprobada. `20261212_01_audit_partitioning.sql` migra auditoría a meses UTC; prueba aislada disponible en `python3 scripts/test-audit-partitioning.py`.

Los módulos B2B se configuran mediante las variables `EXTERNAL_*` de `.env.example`. Si URLs o claves están vacías, la sincronización conserva el estado local. Los tests usan respuestas HTTP simuladas y no requieren endpoints institucionales.

Para cron de respaldos y mantenimiento mensual de particiones, inspecciona las tareas con `bash scripts/install-backup-cron.sh --mode local --dry-run` o `--mode docker --dry-run`. La instalación real de cron y cualquier migración de una base institucional se hace en el servidor después de validar credenciales, respaldo, conectividad y ventana de cambio.
