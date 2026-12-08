# Control dependency preflight

Branch `feat/proyecto-integrador-vii`. No commits, pushes or changes to main. Run isolated control mocks and Compose rendering.

## Specs

- S1 — “si se recrean los servicios o se incian nececito que primeor verifique todas las deponedencias necesarias en todos los sentidos”
- S2 — “si no tienen una que la descarge”

## Tasks

- [x] T1 — S1–S2 — Delegated Bash panel preflight and focused regression.
- [x] T2 — S1–S2 — Delegated PowerShell panel preflight and focused regression.
- [x] T3 — S1–S2 — Inline documentation, integrated checks and independent verification.

## Log

- L1 — quiero que agreges algo en ambos control si se recrean los servicios o se incian nececito que primeor verifique todas las deponedencias necesarias en todos los sentidos si no tienen una que la descarge
- L2 — Preserve existing local controls, SQL and infrastructure changes. No real host installs or daemon actions during verification.
- L3 — Completed preflight coverage across `control.sh` (`action_recreate_db` and `action_switch_db` copy path added to existing `control_prepare_dependencies` in `action_start`, `action_recreate_services`, `action_recreate_all_nocache`) and `control.ps1` (`Action-RecreateServices` credential guard and `Action-RecreateDb` Docker/local preflight with `-InstallMissing` via `winget`).
- L4 — Verified with `py scripts/test-control-replicas.py`, `pwsh -NoProfile -File scripts/test-control-powershell.ps1`, `bash -n control.sh`, `scripts/test-compose-network.py`, `scripts/test-secret-guards.py`, `scripts/test-server-ops.py`, and `git diff --check`. Real Docker daemon actions and real `winget`/`apt`/`pacman`/`dnf` package installs remain unverified in this environment.
