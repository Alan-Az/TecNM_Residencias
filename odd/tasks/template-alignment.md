# Template alignment

Objective: align Residencias with Template `a158acf` from branch baseline `5422f3e`.
Delivery: local Conventional Commits by work unit. Runners: .NET, Vitest, npm build, Compose, PostgreSQL, and shell smoke checks.

## Specs

- S1 — Preserve LoginControl as the entry point. Complete sign-in once across replicas within the existing two-minute window. Validate HTTPS through the trusted proxy. Store one canonical career-head role and preserve advisor permissions and assignment scope.
- S2 — Move runtime SQL into managed database scripts or EF-mapped views, separate migrations from app startup, return controlled API errors, and prevent concurrent duplicate active proposals using the current status rules.
- S3 — Align frontend with strict TypeScript, module routes and public exports, shared HTTP, UiBasePage, reusable components, dual themes, independent shell options, public 404, and mutation reentrancy guards.
- S4 — Add the public Template health contract and preserve readiness, secure internal transports, isolate PostgreSQL in default Compose, keep the confirmed opt-in loopback development override, and provide port and smoke checks.
- S5 — Align repository guidance and setup documentation, remove tracked bytecode, and record tests and remaining gaps. Keep LoginControl and Template read-only.

## Tasks

- [x] T1 — S1 — delegated — Federated session and career-head roles. Commit 327a6fb.
- [x] T2 — S2 — delegated — Persistence, controlled errors, and proposal integrity. Commit fb0606e.
- [ ] T3 — S3 — delegated — Frontend architecture and component migration. Commit 4baa223. Toolchain and browser checks pending.
- [ ] T4 — S4 — delegated after startup handoff — Infrastructure and setup. Commit 8bb2175. Container TLS smoke pending.
- [x] T5 — S5 — delegated — Guidance, generated files, and final verification. Delivery and verification recorded below.

## Log

- L1 — User authorized the reviewed plan: “Implement the plan.” The user asked that workers be assigned by complexity, that the coordinator wait for completion notifications, and that corrections go back to the responsible worker.
- L2 — Starting branch `feat/proyecto-integrador-vii`, baseline `5422f3e`, clean. PostgreSQL loopback is optional for host development as explicitly selected.

- L3 — Writers stopped at the usage limit. T1–T3 left partial uncommitted diffs; T4–T5 have not been completed. Parent registered the completion store and EF mapping, added its SQL migration and public liveness endpoint. Backend build exit 0. Frontend build blocked because vue-tsc is not installed. No task checked off.

- L4 — Resumed on `feat/proyecto-integrador-vii` at `5422f3e`, preserving the partial changes. Template verified at `a158acf`. Delegated disjoint auth, persistence and frontend surfaces, then independently audited fixes. `ub-skill` and the project skill registry were unavailable.
- L5 — T1. PostgreSQL 18.3 disposable schema plus auth migrations passed. Two distinct ASP.NET processes with a stub LoginControl exchange shared the database. Callback on A and completion on B succeeded with 200, replay returned 401, simultaneous consumption returned 200/401, and a forced-expired completion returned 401. The session preserved career/advisor scope and grading permission. Role-only promotion reproduced a stored role without its profile before the fix. The fixed service rejected role-only promotion and demotion with 400 and kept the assignment. PostgreSQL rejected mixed active roles by email or central UUID and the admin bit. Standard xUnit restore failed with missing cached packages, including xUnit and Moq. Real LoginControl integration remains unverified.
- L6 — T2. Offline backend build passed with existing CS8601 in NotificationService. Five persistence test bodies ran through a standalone harness and passed on isolated PostgreSQL 18.3. All ten EF search views returned successfully. Checks covered rollback on conflicting proposals, concurrent uniqueness, controlled HTTP 409 mapping, settings deadline propagation and search filters. A local-time deadline reproduced an Npgsql timestamptz failure before normalization and passed after normalizing to UTC. Normal xUnit restore unavailable. Historical migrations failed on retired objects, so the manifest starts after the baseline SQL snapshot.
- L7 — T3. Static parse and import checks passed for 110 scripts. The 22 business routes retained baseline permissions and redirects. A focused reentrancy probe verified duplicate suppression and lock release after success or failure. Independent audit found 49 added references to undefined CSS variables and poor dark-mode contrast. Frontend worker fixed both. Independent recheck found zero added unresolved variables. Build, Vitest, and 375 px/dual-theme browser verification remain pending. Offline npm failed ENOTCACHED for vue-tsc, regular npm returned EACCES, and offline pnpm lacked metadata. Source committed for handoff.
- L8 — T4. Compose base/override checks, the development port probe, fail-fast migration test, Bash syntax and PowerShell UTF-8 parse all passed. Manifest ran twice successfully on a new disposable PostgreSQL 18.3 database and yielded ten search views. Independent audit found HTTP portal links incompatible with HTTPS. Fixed and rechecked both replicas with a custom proxy port. Compiled API returned liveness 200, readiness 200/503 with reachable/unreachable DB, unknown API route 404, and accepted X-Forwarded-Proto only on the configured proxy path. Two processes sharing a content root generated three readable Excel workbooks. Direct Kestrel TLS on Windows encountered sandbox restrictions. Docker engine is unavailable, so container builds, Nginx TLS hops and the end-to-end HTTPS smoke remain pending.
- L9 — T5. Updated project guidance and the local setup/verification path. Removed six tracked Python bytecode files and added ignore rules. Local commits only. No publication or deployment.
