# Control startup and PostgreSQL runtime identity

Branch `feat/proyecto-integrador-vii`. No commit, push, main change, or real deployment. Runners: isolated Bash/PowerShell commands, Compose config, disposable PostgreSQL.

## Specs

- S1 — “verifca el script de control tanto sh como ps1 porque no esta levnatando ni descargadno los servicios”
- S2 — “el mismo script de sql genere un usario que solo pueda interactuar con esa base de datos”

## Tasks

- [x] T1 — S1 — Delegated Bash control and tests.
- [x] T2 — S1 — Delegated PowerShell control and tests.
- [x] T3 — S2 — Delegated SQL role provisioning and isolated authorization checks.
- [x] T4 — S1–S2 — Inline Compose/server integration, PostgreSQL host restrictions, documentation and verification.

## Log

- L1 — verifca el script de control tanto sh como ps1 porque no esta levnatando ni descargadno los servicios, ademas nececito que se tome esto en cuneta actualmente la base de datos se majea por el usaurio de rango mayor bueno ahora se tiene que mdificar eso por seguridad que el mismo script de sql genere un usario que solo pueda interactuar con esa base de datos porque puede llegar a ser demasiado resgioso
- L2 — Existing working changes to Bash/server scripts retained. Docker daemon unavailable at start.

- L3 — Bash RED reproduced missing explicit frontend build; PowerShell RED reproduced host PostgreSQL enumeration and incomplete/inaccurate Docker startup. Both panels now explicitly build both API instances and frontend, start image-only services with pull-if-missing, wait, and surface failures. PostgreSQL host access still requires the explicit development Compose override. Git Bash helpers were normalized to LF after reproducing a startup failure on CRLF content.
- L4 — Added SQL to manage an idempotent restricted role and managed HBA rules on the primary and the replica. Compose verified that both API strings take only application credentials. Native Linux setup provisions the role; native Windows requires a database prepared by its administrator.
- L5 — Disposable PostgreSQL 18.3 actual tests passed for combined SQL/HBA provisioning, reapply, SCRAM, target-database access, rejected cross-database connection, rejected permanent DDL/admin and audit deletion, and successful audited application CRUD/search. The independent verifier found environment-variable shadowing during Compose config; fixed it and passed the targeted exported-credential probe.
- L6 — Bash/PowerShell syntax and respective isolated startup mocks passed. Compose network, server lifecycle, migration failure and secret guard tests passed. Backend build exit 0 with pre-existing Notifications CS8601. Real Docker pull/build/start and replica health are pending because the Engine is inaccessible. All local work remains uncommitted.
