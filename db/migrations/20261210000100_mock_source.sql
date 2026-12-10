-- migrate:up

-- A sync in the Development environment reaches only MockGarmin and tags what it writes 'mock' (docs/architecture/DATA-MODEL.md §1):
-- the guard on the sync's upserts keeps a mock payload from replacing a seeded 'archive' row, db-sync and blob-sync skip the
-- rows, and `make mock-clean` removes them. sync_runs gets a source too, so mock runs never move the real sync cursor.
ALTER TABLE garmin_daily_raw DROP CONSTRAINT garmin_daily_raw_source_check;
ALTER TABLE garmin_daily_raw ADD CONSTRAINT garmin_daily_raw_source_check CHECK (source IN ('archive', 'sync', 'mock'));
ALTER TABLE garmin_activity_raw DROP CONSTRAINT garmin_activity_raw_source_check;
ALTER TABLE garmin_activity_raw ADD CONSTRAINT garmin_activity_raw_source_check CHECK (source IN ('archive', 'sync', 'mock'));
ALTER TABLE garmin_profile_raw DROP CONSTRAINT garmin_profile_raw_source_check;
ALTER TABLE garmin_profile_raw ADD CONSTRAINT garmin_profile_raw_source_check CHECK (source IN ('archive', 'sync', 'mock'));
ALTER TABLE sync_runs ADD COLUMN source text NOT NULL DEFAULT 'sync' CHECK (source IN ('sync', 'mock'));

-- migrate:down

DELETE FROM sync_runs WHERE source = 'mock';
ALTER TABLE sync_runs DROP COLUMN source;
DELETE FROM garmin_profile_raw WHERE source = 'mock';
ALTER TABLE garmin_profile_raw DROP CONSTRAINT garmin_profile_raw_source_check;
ALTER TABLE garmin_profile_raw ADD CONSTRAINT garmin_profile_raw_source_check CHECK (source IN ('archive', 'sync'));
DELETE FROM activities WHERE activity_id IN (SELECT activity_id FROM garmin_activity_raw WHERE source = 'mock');
DELETE FROM garmin_activity_raw WHERE source = 'mock';
ALTER TABLE garmin_activity_raw DROP CONSTRAINT garmin_activity_raw_source_check;
ALTER TABLE garmin_activity_raw ADD CONSTRAINT garmin_activity_raw_source_check CHECK (source IN ('archive', 'sync'));
DELETE FROM garmin_daily_raw WHERE source = 'mock';
ALTER TABLE garmin_daily_raw DROP CONSTRAINT garmin_daily_raw_source_check;
ALTER TABLE garmin_daily_raw ADD CONSTRAINT garmin_daily_raw_source_check CHECK (source IN ('archive', 'sync'));
