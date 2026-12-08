# Server startup and update

Branch `feat/proyecto-integrador-vii`. Local working changes only. Bash and an isolated command recorder verify lifecycle and failure semantics.

## Specs

- S1 — “porque el control omite el bacjend 2 y la replica” — Explain the PowerShell startup path with evidence.
- S2 — “actyualiza los scripts de deploy y update para poder garantizar su funcionalidad total” — Update both entry points and verify the supported lifecycle and failure handling without deploying.

## Tasks

- [x] T1 — S2 — Delegated deploy, fresh stack and verified readiness.
- [x] T2 — S2 — Delegated update, backup, explicit migrations and both API replicas.
- [x] T3 — S1–S2 — Inline shared checks, documentation and integration verification.

## Log

- L1 — porque el control omite el bacjend 2 y la replica, y actyualiza los scripts de deploy y update para poder garantizar su funcionalidad total
- L2 — The prior instruction prohibits commits, pushes and changes to main. Working changes to Bash control and contribution guide were already present. Docker Engine is stopped in the sandbox. Use a disposable command recorder for failure tests.

- L3 — Bash PowerShell inspection: Win startup invokes postgres and backend only and bypasses dependencies for the proxy. This request authorizes server entry point changes. The Windows panel was reviewed and left outside implementation.
- L4 — Deploy driver now limits startup to fresh primary and replica storage. Update driver requires an existing primary, takes a private nonempty backup unless explicitly skipped, and preserves database containers. Shared runner applies only current.txt on update. Scripts check WAL, both backend APIs, frontend and proxy before success.
- L5 — Test-server-ops integration mocks passed for successful deployment and update, preexisting volumes, missing daemon or primary, failing backup/migration/WAL/HTTPS and redirect rejection. Compose network, Bash control replica and migration failure checks passed. Bash syntax/help and git diff --check passed. Independent recheck confirmed optimized Python rejects invalid health, WAL polling succeeds after a transient failure and otherwise stops at 15 attempts. HTTPS loopback fixture returned 0 for healthy, 1 for missing replica, and 1 for redirect.
- L6 — Real Compose lifecycle and LoginControl remain unverified in this environment. Native immutable review preflight returned immutable_review_transport_unsupported, and the independent recheck passed. No source commits or remote Git operations.
