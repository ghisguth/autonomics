-- migrate:up

-- A history backfill run (docs/architecture/GARMIN.md section 4, Backfill) is recorded with trigger 'backfill'; its window
-- lies below the oldest fetched day, and the sync cursor never reads it.
ALTER TABLE sync_runs DROP CONSTRAINT sync_runs_trigger_check;
ALTER TABLE sync_runs ADD CONSTRAINT sync_runs_trigger_check
    CHECK (trigger IN ('schedule', 'manual', 'catch_up', 'backfill'));

-- migrate:down

DELETE FROM sync_runs WHERE trigger = 'backfill';
ALTER TABLE sync_runs DROP CONSTRAINT sync_runs_trigger_check;
ALTER TABLE sync_runs ADD CONSTRAINT sync_runs_trigger_check
    CHECK (trigger IN ('schedule', 'manual', 'catch_up'));
