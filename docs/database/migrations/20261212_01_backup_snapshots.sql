BEGIN;

CREATE TABLE IF NOT EXISTS backup_snapshots (
    id BIGSERIAL PRIMARY KEY,
    snapshot_type VARCHAR(32) NOT NULL,
    trigger_source VARCHAR(24) NOT NULL,
    status VARCHAR(24) NOT NULL,
    file_name VARCHAR(255) NULL,
    relative_path VARCHAR(500) NULL,
    attachments_file_name VARCHAR(255) NULL,
    size_bytes BIGINT NOT NULL DEFAULT 0,
    sha256_checksum VARCHAR(64) NULL,
    duration_ms BIGINT NOT NULL DEFAULT 0,
    started_at TIMESTAMPTZ NULL,
    completed_at TIMESTAMPTZ NULL,
    verified_at TIMESTAMPTZ NULL,
    verification_status VARCHAR(24) NULL,
    notes VARCHAR(500) NULL,
    error_summary VARCHAR(500) NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    is_visible BOOLEAN NOT NULL DEFAULT TRUE,
    display_order INT NOT NULL DEFAULT 0,
    created_by VARCHAR(150) NULL,
    updated_by VARCHAR(150) NULL,
    deleted_by VARCHAR(150) NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    deleted_at TIMESTAMPTZ NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_backup_snapshots_single_running
    ON backup_snapshots ((1))
    WHERE status = 'running' AND is_active = true;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'residency_app') THEN
        GRANT SELECT, INSERT, UPDATE ON TABLE public.backup_snapshots TO residency_app;
        GRANT USAGE, SELECT ON SEQUENCE public.backup_snapshots_id_seq TO residency_app;
    END IF;
END $$;

COMMIT;
