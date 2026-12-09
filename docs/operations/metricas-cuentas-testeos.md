# Métricas, Cuentas Realizadas, Fórmulas y Resultados de Testeos

**Proyecto:** `TecNM_Residencias` (TecNM Campus Monclova)  
**Fecha:** 2026-12-02  
**Fuentes verificadas:** `docs/operations/sla-dr-evidence.md`, `docs/operations/integrator-remediation.md` y `scripts/monitor-resources.py`.

## Medición nueva: 8 de diciembre de 2026 (19:55–19:57, America/Monterrey)

Se ejecutaron sondas HTTPS desde este equipo hacia el proxy local y un simulacro de restauración en un contenedor PostgreSQL 19 temporal, aislado de la red. Los respaldos temporales se eliminaron al terminar; no se detuvieron ni modificaron los contenedores de servicio.

| Indicador | Cálculo y resultado observado | Alcance |
| --- | --- | --- |
| Disponibilidad de `GET /` | `100 / 100 × 100 = 100.00 %` | 100 respuestas HTTP 2xx en una muestra concurrente local, 10 trabajadores. No equivale a disponibilidad mensual. |
| Disponibilidad de `GET /api/v1/health` | `100 / 100 × 100 = 100.00 %` | El endpoint declaró sanos principal y réplica durante la muestra; no prueba un trámite autenticado completo. |
| Latencia de `GET /` | `p50=0.098 s`, `p95=0.190 s`, `p99=0.198 s`, `máximo=0.200 s` | Tiempo hasta leer el cuerpo completo. Las 100 respuestas exitosas quedaron por debajo de 2 s. |
| Latencia de `GET /api/v1/health` | `p50=0.095 s`, `p95=0.186 s`, `p99=0.195 s`, `máximo=0.197 s` | Tiempo hasta leer el cuerpo completo. La prueba no incluye interacción de navegador ni LoginControl. |
| Recuperación de datos en simulacro | `1.607 s` desde iniciar PostgreSQL temporal hasta verificar la BD y los adjuntos restaurados | Se comprobó el conteo de 56 tablas, 4 requisitos y los SHA-256 de 4 adjuntos. **No es el RTO del servicio**, pues no se levantó ni verificó la aplicación. |
| Antigüedad del punto en incidente simulado | `0.243 s = t_incidente_simulado − t_inicio_respaldo` | El WAL y los adjuntos no cambiaron durante la copia; se restauraron y verificaron. **No es el RPO operativo ni mensual**: el incidente se simuló inmediatamente tras el respaldo. |

Comandos reproducibles:

```bash
python3 scripts/test-measure-http.py
python3 scripts/measure-http.py --url https://127.0.0.1:8443/ --samples 100 --workers 10 --interval 0 --timeout 5 --insecure-local --json
python3 scripts/measure-http.py --url https://127.0.0.1:8443/api/v1/health --samples 100 --workers 10 --interval 0 --timeout 5 --insecure-local --json
python3 scripts/measure-recovery.py
```

`--insecure-local` solo se acepta para HTTPS en `localhost`, porque el certificado de este entorno es autofirmado. La sonda lee la respuesta completa y calcula percentiles por rango más cercano sobre las respuestas exitosas. La restauración usa `pg_dump` de solo lectura, copia los adjuntos a un directorio temporal privado y ejecuta `pg_restore` en un PostgreSQL desechable sin red. Para medir el SLA mensual se requieren sondas durante todo el horario acordado; para RTO/RPO operativos hace falta restaurar una cadena completa de BD y adjuntos y comprobar el trámite desde la aplicación.

---

## 1. Fórmulas Aplicadas

### 1.1 Disponibilidad de servicio (IFE-1014)

$$\text{Disponibilidad (\%)} = \frac{\text{Solicitudes o minutos exitosos (HTTP 2xx)}}{\text{Total de solicitudes o minutos hábiles evaluados}} \times 100$$

- **Meta mensual en horario de servicio ($220\text{ h/mes}$):** $\ge 99\,\%$ (indisponibilidad máxima permitida de $2\text{ h }12\text{ min}$ al mes).

### 1.2 Percentiles y límite de latencia ($p_{50}$, $p_{95}$, $p_{99}$, $\max$)

Sobre el arreglo ordenado de tiempos de respuesta exitosos $T = [t_1, t_2, \dots, t_N]$ con $t_1 \le t_2 \le \dots \le t_N$:

$$i_p = \lceil N \times p \rceil - 1, \quad p \in \{0.50, 0.95, 0.99\}$$

- Para $N = 100$ solicitudes (indexación base $0$): $i_{0.50} = 49$, $i_{0.95} = 94$, $i_{0.99} = 98$.
- **Meta SLA por transacción estándar:** $\max(T) \le 2.000\text{ s}$.

### 1.3 Objetivo de Tiempo de Recuperación ($\text{RTO}$)

$$\text{RTO} = t_{\text{servicio\_verificado}} - t_{\text{inicio\_recuperación}}$$

En el simulacro aislado de base de datos:

$$\text{RTO}_{\text{lab}} = t_{\text{respaldo}} + t_{\text{restauración + verificación}}$$

- **Meta propuesta:** $\text{RTO} \le 15\text{ min}$ ($900\text{ s}$).

### 1.4 Objetivo de Punto de Recuperación ($\text{RPO}$)

$$\text{RPO} = t_{\text{incidente}} - t_{\text{último\_punto\_recuperable\_verificado}}$$

- **Meta propuesta:** $\text{RPO} \le 24\text{ h}$ mediante respaldos exitosos no más antiguos que 24 horas. El módulo web ya crea completos físicos e incrementales con cadena y cambios de adjuntos; aún falta ejecutar el ensayo integrado de restauración sobre PostgreSQL 19 antes de medir RPO/RTO operativos. El cron CLI sigue siendo una copia física completa diaria.

### 1.5 Uso de disco y recursos (`scripts/monitor-resources.py`)

El script `scripts/monitor-resources.py` calcula el porcentaje de disco utilizado y el espacio libre en `/` mediante `shutil.disk_usage("/")`:

$$\text{disk\_free\_gb} = \operatorname{round}\!\left(\frac{\text{disk.free}}{1024^3},\ 2\right), \qquad \text{disk\_used\_pct} = \operatorname{round}\!\left(\frac{100 \times \text{disk.used}}{\text{disk.total}},\ 2\right)$$

Para los contenedores `residencia-v2-*`, consulta `docker stats --no-stream --format "{{json .}}"` y extrae `CPUPerc`, `MemUsage`, `MemPerc`, `NetIO` y `PIDs`.

---

## 2. Resultados de Pruebas de Disponibilidad, Latencia y Continuidad

### 2.1 Carga concurrente HTTPS (SLA)

- **Método:** $100$ solicitudes HTTPS concurrentes en $10$ hilos (`ThreadPoolExecutor`).

| Endpoint | Exitosas / Total | Disponibilidad (%) | $p_{50}$ | $p_{95}$ | $p_{99}$ | $\max$ | Meta $\le 2.000\text{ s}$ |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `SPA /` | `100/100` | `100.0 %` | `0.007 s` | `0.091 s` | `0.091 s` | `0.092 s` | Cumple |
| `/api/v1/openapi.json` | `100/100` | `100.0 %` | `0.017 s` | `0.090 s` | `0.094 s` | `0.094 s` | Cumple |

### 2.2 Rolling update sin caída y failover de alta disponibilidad (HA)

- **Condición previa verificada:** `primaryDb = True`, `readReplica = True`.
- **Failover HA:** Deteniendo el contenedor `residencia-v2-backend-2` bajo tráfico HTTPS a `/api/v1/health`:
  - Resultado: **`20/20` HTTP `200`** (`100.0 %` de disponibilidad).
- **Rolling update sin caída:** Recreación de `backend` y `backend-2` con `nginx -s reload` bajo tráfico HTTPS continuo a `/api/v1/health`:
  - Resultado: **`75/75` HTTP `200` (`0` fallos)** en **`13.32 s`** (`100.0 %` de disponibilidad durante la ventana).
  - Latencias medidas durante la actualización: `min = 0.004 s`, `avg = 0.027 s`, `max = 1.051 s` ($\le 2.000\text{ s}$).

*(Nota de alcance: las mediciones puntuales de disponibilidad en laboratorio no sustituyen el monitoreo mensual continuo en producción ni las pruebas E2E en navegador con `LoginControl`.)*

---

## 3. Resultados de Respaldo, Replicación, Cron y Simulacro DR

| Prueba | Comando / Método | Cuentas y resultado observado |
| --- | --- | --- |
| **Simulacro DR aislado (RTO)** | `backup-db.sh --docker -y` + restauración en `dr_drill_tmp` (`database/scripts/restore-db.sh`) + verificación + limpieza | Respaldo: **`0.21 s`** (`12,822` bytes).<br>Restauración y verificación (`roles=8`, `eligibility_requirements=4`): **`4.87 s`**.<br>**RTO total observado:** **`5.30 s`** (meta $\le 900\text{ s}$ / $15\text{ min}$). |
| **Copia física con WAL** | `./database/scripts/backup-incremental.sh` | **OK como copia completa.** Archivo histórico `wal_incremental_postgre_recidencias_20261202_165202.tar.gz` de **`3.9M`**, validado con `gzip -t`; no prueba delta ni restauración física. |
| **Replicación streaming PostgreSQL** | `pg_stat_replication` en `residencia-v2-db` y `pg_is_in_recovery()` en `residencia-v2-db-replica` | Maestro: `172.30.0.4 \| streaming \| async`.<br>Réplica: `pg_is_in_recovery = t`, `roles = 6`. |
| **Programación Cron (`--dry-run`)** | `bash scripts/install-backup-cron.sh --dry-run` | **OK** (sin modificar `crontab`): respaldo SQL completo semanal, copia física diaria y mantenimiento mensual de particiones. |

*(Pendiente operativo documentado en `docs/operations/integrator-remediation.md`: ejecutar `scripts/install-backup-cron.sh` sin `--dry-run` en el servidor Debian destino para activar las entradas en `crontab`.)*

---

## 4. Pruebas Unitarias, Build Frontend y Verificaciones Técnicas

| Categoría | Comando / Método | Resultado observado |
| --- | --- | --- |
| **Pruebas unitarias Backend** | `DOTNET_ROLL_FORWARD=Major dotnet test tests/backend/RTecNM_V2_Backend.Tests.csproj --no-restore` | **`66/66` pasaron** (`Failed: 0, Skipped: 0, Duration: 1 s`). Incluye `ExternalRequirementsServiceTests` y pruebas sin tabla `users`. |
| **Pruebas unitarias Frontend** | `pnpm --dir tests/frontend test -- --run` | **`10/10` archivos, `47/47` pasaron** (`Failed: 0`, con `stores/auth.test.js` corregido con JWT `exp` válido). |
| **Build Frontend (Vite)** | `pnpm --dir frontend run build` | **OK:** `225` módulos transformados (`built in 868ms`). |
| **Seguridad Red y Secretos Compose** | `python3 scripts/test-compose-network.py` y `python3 scripts/test-secret-guards.py` | **OK:** puertos limitados a `127.0.0.1`, red `tecnm_internal` interna y guardas de secretos válidas. |
| **Proxy TLS / Redirección HTTPS** | `curl -I http://127.0.0.1:8080/`, `curl -k -I https://127.0.0.1:8443/`, `curl -k .../api/v1/students` | `:8080` $\to$ HTTP `301` a HTTPS; `:8443/` $\to$ HTTP `200`; `:8443/api/v1/students` sin JWT $\to$ HTTP `401`. |
| **Esquema PostgreSQL y Vistas** | `psql` sobre `residencia-v2-db` (`information_schema.tables` y `views`) | Tabla `users` ausente; `eligibility_requirements` (`4` códigos) y **`10/10` vistas `vw_search_*`** consultadas sin error (verificadas también en réplica). |
| **OpenAPI 3.0 y Docs UI** | `GET https://127.0.0.1:8443/api/v1/openapi.json` y `/api/docs` | `openapi.json`: HTTP `200`, `paths=129`, `securitySchemes=['Bearer']` (incluye `/api/v1/students/{id}/sync-requirements`); `/api/docs`: HTTP `200`. |
| **Hardening Postgres y Auth/SignalR** | `psql -v` transaccional con contraseña `P@ss'"$\;:!# 123`; `bash -n`; `curl` a `callback`, `authorize`, `negotiate` y `sync-requirements` | Creación de rol transaccional **OK**; `callback` genera `302` + cookie `httponly` y rechaza `state` inválido; `authorize`, `negotiate` y `sync-requirements` sin JWT devuelven HTTP `401`. |

---

## 5. Consumo de CPU, RAM y Estado de Recursos (`scripts/monitor-resources.py`)

Captura ejecutada mediante `python3 scripts/monitor-resources.py --json` (`timestamp`: `2026-12-02T23:32:18.993062+00:00`):

- **Disco `/`:** `96.42%` usado (`15.25 GB` libres).
- **Endpoint de salud (`https://127.0.0.1:8443/api/v1/health`):** HTTP `200`, `status: "healthy"`, `instance: "fc123e2a94b8"`, `primaryDb: true`, `readReplica: true`.

| Contenedor | CPU (%) | RAM usada / límite | RAM (%) | Red I/O (RX / TX) | PIDs |
| --- | --- | --- | --- | --- | --- |
| `residencia-v2-backend` | `0.03%` | `120.7MiB / 768MiB` | `15.71%` | `198kB / 228kB` | `21` |
| `residencia-v2-backend-2` | `3.55%` | `124.8MiB / 768MiB` | `16.25%` | `164kB / 115kB` | `20` |
| `residencia-v2-db` | `0.01%` | `44.95MiB / 512MiB` | `8.78%` | `927kB / 81.6MB` | `12` |
| `residencia-v2-db-replica` | `0.00%` | `39.89MiB / 384MiB` | `10.39%` | `45.7MB / 455kB` | `10` |
| `residencia-v2-frontend` | `0.00%` | `13.22MiB / 256MiB` | `5.17%` | `82.4kB / 170kB` | `17` |
| `residencia-v2-proxy` | `0.00%` | `15.65MiB / 128MiB` | `12.23%` | `9.61MB / 10.5MB` | `17` |

- **Suma de memoria RAM consumida en la captura:** $120.7 + 124.8 + 44.95 + 39.89 + 13.22 + 15.65 = 359.21\text{ MiB}$.
- **Suma de límites de memoria asignados:** $768 + 768 + 512 + 384 + 256 + 128 = 2,816\text{ MiB}$ ($12.76\,\%$ de uso agregado respecto al límite total).
