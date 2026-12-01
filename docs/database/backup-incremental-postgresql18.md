# Diseño de respaldo físico incremental en PostgreSQL 18

**Estado: procedimiento de laboratorio pendiente de prueba; no está automatizado ni habilitado en la instalación.** El respaldo existente con `pg_dump` es lógico y completo: no sirve como base de un incremental físico. Este procedimiento no altera la configuración, las copias ni los WAL de la instalación actual.

## Condiciones previas

- Preparar un clúster PostgreSQL 18 **independiente** de las bases reales y trabajar en un directorio de pruebas privado, fuera de `PGDATA` y fuera de las rutas de la instalación. No usar el puerto, el socket ni las carpetas de la instancia real. Usar utilidades PostgreSQL 18 para respaldar, verificar y reconstruir.
- Habilitar `summarize_wal = on` en ese clúster **antes de la copia completa** y comprobar `SHOW summarize_wal`, `SHOW wal_level` y `SHOW wal_summary_keep_time`. `wal_level` no puede ser `minimal`; el tiempo de retención de resúmenes debe cubrir holgadamente el intervalo entre copias. Si faltan resúmenes, el incremental falla: iniciar una nueva cadena completa, no borrar ni alterar las cadenas anteriores.
- Usar una cuenta específica con `REPLICATION`, una regla `pg_hba.conf` limitada a la conexión de pruebas y autenticación segura; `--wal-method=stream` necesita dos conexiones de replicación simultáneas y capacidad suficiente en `max_wal_senders`. Usar `.pgpass` protegido u otro mecanismo libpq seguro; no escribir contraseñas en comandos ni documentación.
- Los ejemplos siguientes suponen que el clúster **no tiene tablespaces adicionales**, que hay espacio libre suficiente y que las rutas elegidas no existen. En formato `plain`, los tablespaces adicionales pueden escribirse en sus rutas absolutas originales: no ejecutar el ejemplo si existen; diseñar antes el mapeo aislado de cada uno con `--tablespace-mapping`. La copia física incluye **todo el clúster**, no solamente Residencias; si ambos sistemas comparten instancia, también incluye LoginControl y sus datos.
- `pg_basebackup --wal-method=stream` incluye el WAL necesario para que cada copia sea autocontenida, pero no implementa por sí solo recuperación a cualquier instante (PITR). Esta requiere configurar, conservar y ensayar por separado el archivo continuo de WAL.

## Ensayo propuesto

Tras crear el clúster aislado y verificar las condiciones anteriores, sustituir los valores ilustrativos por sus rutas y conexión de laboratorio, nunca por la instalación real. El usuario del sistema que ejecute los comandos debe tener acceso a las carpetas y al servidor aislado.

```bash
umask 077
LAB_BACKUPS=/ruta/privada/laboratorio/respaldos
mkdir -p "$LAB_BACKUPS"

pg_basebackup -h HOST_LAB -p PUERTO_LAB -U USUARIO_REPLICACION_LAB \
  --format=plain --wal-method=stream -D "$LAB_BACKUPS/completo"
pg_verifybackup "$LAB_BACKUPS/completo"

# En el clúster aislado, crear o modificar datos de prueba aquí.
pg_basebackup -h HOST_LAB -p PUERTO_LAB -U USUARIO_REPLICACION_LAB \
  --format=plain --wal-method=stream \
  --incremental="$LAB_BACKUPS/completo/backup_manifest" \
  -D "$LAB_BACKUPS/incremental1"
pg_verifybackup "$LAB_BACKUPS/incremental1"

pg_combinebackup -o "$LAB_BACKUPS/reconstruido" \
  "$LAB_BACKUPS/completo" "$LAB_BACKUPS/incremental1"
pg_verifybackup "$LAB_BACKUPS/reconstruido"
```

Detenerse ante cualquier error; no considerar válido un directorio parcial. Un siguiente incremental puede referenciar el manifiesto del incremental anterior: conservar la copia completa y **cada** incremental requerido, sus manifiestos y su orden. `pg_combinebackup` debe recibir la cadena completa de más antigua a más reciente. No usar `--link`: arrancar la reconstrucción podría modificar los respaldos de origen. Después de cambiar el estado de checksums, crear una copia completa nueva.

Para verificar recuperación real, arrancar una **copia** de `reconstruido` con PostgreSQL 18 bajo un usuario sin privilegios, con directorios de datos, WAL y tablespaces propios, conexión y puerto exclusivos del laboratorio, y sin acceso a los puertos o datos de producción. Revisar primero `postgresql.conf`, `postgresql.auto.conf`, `pg_hba.conf`, los enlaces y las rutas de archive/restore para evitar conexiones o escrituras a la instancia original. Consultar los datos de prueba anteriores y posteriores a la copia completa, registrar resultados y tiempo de recuperación; destruir solamente el laboratorio al finalizar. La verificación de manifiestos por sí sola no demuestra que el servidor puede arrancar ni que los datos son correctos.

## Pendientes antes de adopción

Ensayar la cadena completa en laboratorio con red/socket disponible, verificar restauración y contenido, definir programación y retención que respeten dependencias, espacio y monitoreo de WAL, y realizar una prueba de recuperación periódica. Coordinar por separado los adjuntos y documentar RPO/RTO medidos. Nunca borrar una copia de la que dependa otra. Ninguna de estas condiciones se considera cumplida por este documento.

Referencias oficiales: [respaldo y recuperación continua](https://www.postgresql.org/docs/18/continuous-archiving.html), [pg_basebackup](https://www.postgresql.org/docs/18/app-pgbasebackup.html), [pg_verifybackup](https://www.postgresql.org/docs/18/app-pgverifybackup.html), [pg_combinebackup](https://www.postgresql.org/docs/18/app-pgcombinebackup.html) y [resúmenes WAL](https://www.postgresql.org/docs/18/runtime-config-wal.html#RUNTIME-CONFIG-WAL-SUMMARIZATION).
