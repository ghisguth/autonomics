-- migrate:up

-- The first and the last reading of raw_csv as written in the file (local time, no zone, like body_measurements.measured_local). A cache of the
-- parsed raw_csv: the upload fills it and any body projection backfills a NULL, so an unchanged file is never parsed to find out whether a newer
-- file covers it (docs/architecture/ANALYTICS.md section 2). NULL: not parsed yet, or a file with no readings.
ALTER TABLE fitindex_uploads ADD COLUMN first_reading_local timestamp;
ALTER TABLE fitindex_uploads ADD COLUMN last_reading_local timestamp;

-- migrate:down

ALTER TABLE fitindex_uploads DROP COLUMN last_reading_local;
ALTER TABLE fitindex_uploads DROP COLUMN first_reading_local;
