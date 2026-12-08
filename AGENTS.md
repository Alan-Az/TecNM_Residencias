# Reglas de desarrollo de Residencias

Lee [README.md](README.md) y [CONTRIBUTING.md](CONTRIBUTING.md) antes de editar. Aplica también las reglas de [backend](src/backend/AGENTS.md) o [frontend](src/frontend/AGENTS.md) según el alcance.

- Conserva cambios existentes y revisa rama, estado y diff. Limita cada cambio a su unidad de trabajo.
- Define contratos y aceptación en [docs/specs](docs/specs). Registra trabajo de varias sesiones en [odd/tasks](odd/tasks).
- Respeta los límites entre módulos y reutiliza sus servicios y componentes. Mantén identificadores, archivos y rutas en inglés y objetos PostgreSQL en `snake_case`.
- Actualiza las especificaciones, el consumidor y las pruebas junto con cambios de contrato. Para persistencia, revisa SQL, EF, Compose y la [guía de entorno local](docs/operations/local-deployment-verification.md).
- Ejecuta verificaciones con recursos desechables. Conserva secretos, certificados privados, datos personales y respaldos fuera del repositorio.
- Registra los comandos, sus resultados y los bloqueos. Un build acredita compilación. Las pruebas de integración acreditan los escenarios que ejercitan.
