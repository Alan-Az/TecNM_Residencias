# Contribuir a Residencias

1. Lee las reglas del repositorio y del área. Revisa el diff existente y la especificación afectada.
2. Si cambia un contrato, actualiza la especificación y añade una regresión que reproduzca el problema cuando exista un runner aplicable.
3. Implementa la unidad más pequeña que cubra el cambio, sus consumidores y documentación.
4. Verifica en un entorno local aislado y registra resultados reales. Usa commits convencionales por unidad cuando estén autorizados.

| Área | Verificación |
| --- | --- |
| Backend | `dotnet build src/backend/TecNM.Residency.csproj` y `dotnet test tests/backend/RTecNM_V2_Backend.Tests.csproj` |
| Frontend | `npm --prefix src/frontend ci`, `npm --prefix src/frontend run build` y Vitest según [tests/frontend/README.md](tests/frontend/README.md) |
| Compose | `python3 scripts/test-compose-network.py`, `python3 scripts/test-migration-failure.py` y `python3 scripts/test-control-replicas.py`. Ejecuta también el smoke HTTPS descrito en la [guía local](docs/operations/local-deployment-verification.md) |
| Persistencia | Verifica esquema nuevo y migración sobre una copia aislada del esquema de origen. Comprueba datos, fallos y reintentos pertinentes. |

Para trabajo de varias sesiones usa [odd/tasks](odd/tasks). Registra el objetivo, las especificaciones, las tareas, el commit y la evidencia de cada comprobación.
