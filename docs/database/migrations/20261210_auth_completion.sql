BEGIN;
CREATE TABLE IF NOT EXISTS login_control_completions (
    lookup_hash varchar(64) PRIMARY KEY,
    encrypted_payload bytea NOT NULL,
    expires_at timestamptz NOT NULL
);
CREATE INDEX IF NOT EXISTS ix_login_control_completions_expires_at
    ON login_control_completions (expires_at);
-- Bound per-issuance cleanup and skip rows being redeemed by concurrent requests.
CREATE OR REPLACE FUNCTION purge_expired_login_completions() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    DELETE FROM login_control_completions WHERE lookup_hash IN (
        SELECT lookup_hash FROM login_control_completions WHERE expires_at <= statement_timestamp()
        ORDER BY expires_at LIMIT 64 FOR UPDATE SKIP LOCKED
    );
    RETURN NULL;
END;
$$;
DROP TRIGGER IF EXISTS tr_purge_login_completions ON login_control_completions;
CREATE TRIGGER tr_purge_login_completions AFTER INSERT ON login_control_completions
    FOR EACH STATEMENT EXECUTE FUNCTION purge_expired_login_completions();
COMMIT;
