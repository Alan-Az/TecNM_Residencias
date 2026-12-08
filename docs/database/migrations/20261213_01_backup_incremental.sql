BEGIN;

ALTER TABLE public.backup_snapshots
    ADD COLUMN IF NOT EXISTS backup_format VARCHAR(32) NULL,
    ADD COLUMN IF NOT EXISTS parent_snapshot_id BIGINT NULL;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'fk_backup_snapshots_parent_snapshot'
          AND conrelid = 'public.backup_snapshots'::regclass
    ) THEN
        ALTER TABLE public.backup_snapshots
            ADD CONSTRAINT fk_backup_snapshots_parent_snapshot
            FOREIGN KEY (parent_snapshot_id)
            REFERENCES public.backup_snapshots(id)
            ON DELETE RESTRICT;
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS ix_backup_snapshots_parent_snapshot_id
    ON public.backup_snapshots(parent_snapshot_id)
    WHERE parent_snapshot_id IS NOT NULL;

COMMIT;
