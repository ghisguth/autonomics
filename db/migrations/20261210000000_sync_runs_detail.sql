-- migrate:up

-- The real sync (docs/architecture/GARMIN.md §4) ends 'partial' when it reached the end with failures, and records how
-- many failures and what each endpoint did. counts holds numbers only, never a body (DATA-MODEL.md §5).
ALTER TABLE sync_runs DROP CONSTRAINT sync_runs_status_check;
ALTER TABLE sync_runs ADD CONSTRAINT sync_runs_status_check
    CHECK (status IN ('running', 'succeeded', 'partial', 'failed', 'skipped', 'stub'));
ALTER TABLE sync_runs ADD COLUMN failures integer NOT NULL DEFAULT 0;
ALTER TABLE sync_runs ADD COLUMN counts jsonb NOT NULL DEFAULT '{}'::jsonb;

-- migrate:down

ALTER TABLE sync_runs DROP COLUMN counts;
ALTER TABLE sync_runs DROP COLUMN failures;
UPDATE sync_runs SET status = 'failed' WHERE status = 'partial';
ALTER TABLE sync_runs DROP CONSTRAINT sync_runs_status_check;
ALTER TABLE sync_runs ADD CONSTRAINT sync_runs_status_check
    CHECK (status IN ('running', 'succeeded', 'failed', 'skipped', 'stub'));
