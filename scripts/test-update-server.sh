#!/usr/bin/env bash
set -euo pipefail
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
mkdir -p "$tmp/app/docs/database/migrations" "$tmp/bin" "$tmp/backups"
cp "$root/update-server.sh" "$tmp/app/"
printf 'SELECT 1;\n' > "$tmp/app/docs/database/migrations/03_test.sql"
cat > "$tmp/bin/docker" <<'MOCK'
#!/usr/bin/env bash
printf '%s\n' "$*" >> "$TEST_LOG"
case "$*" in
  'compose version'|'info') exit 0 ;;
  'compose config --format json') if [ "${TEST_FAIL:-}" = config ]; then printf '{"services":{"backend":{"environment":{"StartupMaintenance__Enabled":"true"}}}}'; else printf '{"services":{"backend":{"environment":{"StartupMaintenance__Enabled":"false"}}}}'; fi ;;
  'ps --format {{.Names}}') printf 'residencia-v2-db\n' ;;
  'exec residencia-v2-db pg_dump'*)
    [ "${TEST_FAIL:-}" != backup ] || exit 1
    printf '%s\n' 'backup'
    ;;
  'compose exec -T postgres pg_isready'*) [ "${TEST_FAIL:-}" != database ] ;;
  'compose exec -T postgres psql '*)
    [[ "$*" == *'BEGIN READ ONLY;'* ]] || { echo 'SQL sin protección de solo lectura' >&2; exit 1; }
    if [[ "$*" == *'WITH required'* ]] && [ "${TEST_FAIL:-}" = schema ]; then printf 'documents.score\n'; fi
    if [[ "$*" == *'company_agreements'* ]] && [ "${TEST_LEGACY:-}" = yes ]; then printf 'company_id\n'; fi
    ;;
  *) exit 0 ;;
esac
MOCK
cat > "$tmp/bin/curl" <<'MOCK'
#!/usr/bin/env bash
if [ "${TEST_FAIL:-}" = health ]; then exit 7; fi
case "$*" in *5185*) printf '401';; esac
MOCK
printf '#!/usr/bin/env bash\nexit 0\n' > "$tmp/bin/sleep"
chmod +x "$tmp/bin/"*
export PATH="$tmp/bin:$PATH" TECNM_BACKUP_DIR="$tmp/backups" TEST_LOG="$tmp/commands"
run_case() {
    local name=$1 expected=$2
    : > "$TEST_LOG"
    set +e
    bash "$tmp/app/update-server.sh" -y > "$tmp/output" 2>&1
    local actual=$?
    set -e
    if [ "$expected" = success ] && [ "$actual" -ne 0 ]; then cat "$tmp/output"; exit 1; fi
    if [ "$expected" = failure ] && [ "$actual" -eq 0 ]; then cat "$tmp/output"; exit 1; fi
    if grep -q 'compose up -d postgres' "$TEST_LOG"; then echo "Unexpected database recreation: $name"; exit 1; fi
    if [ "$name" = backup ] || [ "$name" = database ] || [ "$name" = schema ] || [ "$name" = config ]; then
        if grep -q 'compose up -d --no-deps backend' "$TEST_LOG"; then echo "Unexpected backend update: $name"; exit 1; fi
    fi
    printf '%s: %s\n' "$name" "$expected"
}
unset TEST_FAIL
run_case success success
export TEST_FAIL=backup
run_case backup failure
export TEST_FAIL=database
run_case database failure
export TEST_FAIL=schema
run_case schema failure
export TEST_FAIL=config
run_case config failure
unset TEST_FAIL
export TEST_LEGACY=yes
run_case legacy_confirmed success
: > "$TEST_LOG"
if bash "$tmp/app/update-server.sh" </dev/null > "$tmp/output" 2>&1; then echo 'Legacy warning did not abort noninteractive execution'; exit 1; fi
if grep -q 'compose up -d --no-deps backend' "$TEST_LOG"; then echo 'Backend updated without confirmation'; exit 1; fi
printf 'legacy_noninteractive: failure\n'
unset TEST_LEGACY
export TEST_FAIL=health
run_case health failure
