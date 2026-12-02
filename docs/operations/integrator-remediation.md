# Seguimiento de la auditoría del Proyecto Integrador

Estado: trabajo en curso. La instalación real y sus bases no se modifican como pruebas.

| Área | Estado y ubicación | Motivo / evidencia |
| --- | --- | --- |
| Restauración | Implementado en `database/scripts/restore-db.sh`; simulacro real aislado verificado en `docs/operations/sla-dr-evidence.md`. | Respaldo completo (`0.21 s`) y restauración aislada en `dr_drill_tmp` (`4.87 s`, RTO total `5.30 s`) con verificación de tablas `roles` y `eligibility_requirements`. |
| Red, HTTPS y continuidad | Puertos de Compose limitados a `127.0.0.1` (`scripts/test-compose-network.py` OK); TLSv1.2/TLSv1.3 activo en `docker/nginx/reverse-proxy.conf` (`:8443`) con redirección `301` desde `:8080`; *rolling update* de `backend` y `backend-2` verificado con `nginx -s reload` (**75/75 HTTP 200, 0 fallos** en `13.32 s`). | Listo para despliegue gradual en producción. |
| Identidad federada y 3FN | Tabla `users` eliminada; identidad por `email` y `login_control_user_id`; requisitos normalizados en `eligibility_requirements` y `student_requirement_statuses`; `66/66` tests backend OK. | Falta probar el flujo completo en navegador con `LoginControl` bajo TLS institucional. |
| Respaldos incrementales y réplica | Replicación streaming activa en Compose (`postgres` → `postgres_replica` en estado `streaming/async`), `AppReadDbContext` para reportes/métricas, `database/scripts/backup-incremental.sh` verificado (`3.9M`) e instalador idempotente `scripts/install-backup-cron.sh` (`--dry-run` verificado). | Falta ejecutar `scripts/install-backup-cron.sh` sin `--dry-run` en el servidor Debian destino para activar las entradas en `crontab`. |
| API, SignalR y OpenAPI | OpenAPI 3.0 en `/api/v1/openapi.json` (`129` rutas, `Bearer` JWT, incluye `sync-requirements`) y UI interactiva offline en `/api/docs`; `10` vistas `vw_search_*` verificadas también en réplica; `negotiate` de SignalR protegido (`401` sin JWT). | Falta prueba E2E autenticada en navegador con OAuth real de `LoginControl` para validar eventos SignalR tras intercambio. |
| Servicio, BPMN y SLA | Catálogo y BPMN 2.0 en `docs/operations/service-catalog-sla-bpmn.md`; carga concurrente HTTPS (`100/100`, `max=0.094s`) y DR documentados en `docs/operations/sla-dr-evidence.md`. | Falta validar BPMN con el área académica y medir disponibilidad mensual continua en producción. |
| Plantilla institucional | Estructura alineada a `TecNM_Project_Template` (`backend/`, `frontend/`, `tests/`, `Ui*`, `MainLayout`, tokens Light/Dark). | `47/47` pruebas frontend y build de `225` módulos verificados. |
| Servicio externo de negocio | Cliente B2B `ExternalRequirementsService` + `POST /api/v1/students/{id}/sync-requirements` con `Authorization: Bearer` y respaldo local. | Listo para conectar URLs/API keys reales de Servicio Social, Complementarias y Control Escolar. |

La configuración de firma JWT exige un secreto explícito de al menos 32 bytes y rechaza los valores de ejemplo conocidos. Cambiar la clave invalida las sesiones emitidas anteriormente. Antes de reconstruir los contenedores, configurar una nueva clave en `.env`; esta validación no cambia el archivo ni las credenciales de PostgreSQL.

La preparación de PostgreSQL conserva la contraseña de los roles existentes y requiere que `DB_PASSWORD` coincida con la contraseña vigente; no realiza rotaciones automáticas. Los scripts `database/scripts/setup-local-postgres.sh` y `database/scripts/setup-replication.sh` fueron endurecidos mediante variables `psql -v` (`:'param'` / `:"ident"`) y `env ... su -m postgres` para manejar caracteres especiales de forma segura (verificado en prueba transaccional y `bash -n`).

PostgreSQL 18 nativo en Debian es la modalidad elegida. La réplica será una segunda instancia local. El despliegue de cambios y la migración de datos existentes se harán solo tras validación y respaldo; la segunda instancia local no constituye alta disponibilidad entre equipos.
