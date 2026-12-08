# Respaldos completos e incrementales de Residencias

## Modalidades del módulo

- **Completo del sistema:** copia física completa del clúster PostgreSQL y copia completa de `/app/uploads`. Inicia una nueva cadena.
- **Incremental:** copia los bloques de PostgreSQL modificados desde el manifiesto del respaldo anterior y guarda solo adjuntos nuevos o modificados, además de una lista de eliminaciones. Requiere un completo anterior y conserva la cadena desde ese completo.

Los respaldos lógicos históricos (`full_db`, `attachments`, `full_snapshot`) no son bases válidas de una cadena incremental. No se convierten ni se borran al activar esta función.

## Requisitos de PostgreSQL

La función usa `pg_basebackup`, `pg_verifybackup` y `pg_combinebackup` de PostgreSQL 19. El servicio `postgres` de `docker-compose.yml` habilita `wal_level=replica`, `summarize_wal=on` y conserva resúmenes WAL durante 30 días. Los respaldos manuales usan las credenciales `Backups__Username`/`Backups__Password`; esa cuenta debe tener `REPLICATION` (o ser superusuario) y las reglas de `pg_hba.conf` deben permitir la replicación desde el backend.

Al aplicar cambios a un clúster Compose existente, primero genera y comprueba un respaldo independiente. En una ventana operativa, aplica la migración y reinicia PostgreSQL para activar la nueva configuración; después reconstruye las API para instalar `postgresql-client-19`:

```bash
docker compose -f docker-compose.yml exec -T postgres sh -lc 'psql -X -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -f /migrations/20261213_01_backup_incremental.sql'
docker compose -f docker-compose.yml up -d postgres
docker compose -f docker-compose.yml up -d --build backend backend-2
```

Comprueba `SHOW summarize_wal;` y `SHOW wal_summary_keep_time;` después del reinicio. La configuración debe estar activa antes de generar el completo base: un respaldo lógico antiguo no sirve. Para PostgreSQL nativo, aplica como administrador `docs/database/migrations/20261213_01_backup_incremental.sql` con `psql -X -v ON_ERROR_STOP=1 -f ...`, configura `summarize_wal=on` y `wal_summary_keep_time=30d` en el clúster, y reinícialo de forma controlada.

El módulo rechaza tablespaces adicionales porque aún no dispone de un mapeo seguro de sus rutas. Un respaldo físico incluye **todo el clúster**, no una sola base. También bloquea la operación si detecta otras bases de aplicación en esa instancia. El Compose estándar reserva su clúster de PostgreSQL para Residencias; no configures el módulo contra una instancia compartida con LoginControl u otra aplicación.

## Crear una cadena

1. En `/admin/backups`, selecciona **Respaldo completo del sistema** y espera a que termine.
2. Verifica el resultado con **Verificar**.
3. Selecciona **Respaldo incremental** para capturar los cambios desde el respaldo completado más reciente de la cadena.
4. Conserva el completo y cada incremental dependiente. El módulo registra `parent_snapshot_id`, impide dar de baja un elemento con descendientes completados y permite **Descargar cadena** desde cualquier integrante.

Si PostgreSQL no tiene los resúmenes WAL, la cuenta no puede replicar, falta el padre o su checksum no coincide, el incremental se rechaza sin publicar un archivo incompleto. Genera un nuevo completo para iniciar otra cadena. Los incrementales no se purgan automáticamente.

## Restaurar una cadena descargada

Descarga **la cadena completa** del incremental que quieres restaurar, usando el endpoint administrativo `GET /api/v1/admin/backups/{id}/chain-download`. Descomprímela y extrae cada `.tar.gz` en un directorio propio, en el orden indicado por su ID:

```bash
umask 077
mkdir -p /ruta/privada/chain /ruta/privada/parts
unzip backup-chain-ID.zip -d /ruta/privada/chain

# Repite para cada .tar.gz, respetando el orden por ID (de menor a mayor).
mkdir -p /ruta/privada/parts/1
tar -xzf /ruta/privada/chain/1_backup_system_full_FECHA.tar.gz -C /ruta/privada/parts/1
mkdir -p /ruta/privada/parts/2
tar -xzf /ruta/privada/chain/2_backup_system_incremental_FECHA.tar.gz -C /ruta/privada/parts/2

pg_combinebackup -o /ruta/privada/restored/PGDATA \
  /ruta/privada/parts/1/database \
  /ruta/privada/parts/2/database
pg_verifybackup /ruta/privada/restored/PGDATA

python3 database/scripts/restore-incremental-uploads.py \
  /ruta/privada/restored/uploads \
  /ruta/privada/parts/1 \
  /ruta/privada/parts/2
```

Agrega todos los elementos de la cadena, desde el completo hasta el incremental final, como argumentos consecutivos de `pg_combinebackup` y del restaurador de adjuntos. Los nombres mostrados son ilustrativos; usa los que contiene el ZIP.

Antes de arrancar `PGDATA`, revisa `postgresql.conf`, `postgresql.auto.conf`, `pg_hba.conf`, tablespaces y la configuración de archivado. Restaura como usuario PostgreSQL sin privilegios administrativos, en un directorio nuevo, aislado y con puerto/socket exclusivos; no uses `--link`. La copia física contiene roles y bases de datos del clúster configurado. Valida filas y adjuntos de prueba antes de dirigir tráfico hacia la instancia restaurada.

`pg_verifybackup` valida los manifiestos y archivos, mientras que `pg_combinebackup` requiere la cadena ordenada completa. El ensayo de ambos no sustituye la prueba periódica de arranque y lectura de los datos restaurados.

Referencias oficiales: [pg_basebackup 19](https://www.postgresql.org/docs/19/app-pgbasebackup.html), [pg_verifybackup 19](https://www.postgresql.org/docs/19/app-pgverifybackup.html), [pg_combinebackup 19](https://www.postgresql.org/docs/19/app-pgcombinebackup.html) y [resumen WAL 19](https://www.postgresql.org/docs/19/runtime-config-wal.html#RUNTIME-CONFIG-WAL-SUMMARIZATION).
