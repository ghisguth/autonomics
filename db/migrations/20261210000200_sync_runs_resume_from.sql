-- migrate:up

-- The oldest day of a succeeded or partial run's window that had no successful daily call: the next full window starts there, so a
-- partial run never makes a later run skip days it did not fetch (docs/architecture/GARMIN.md section 4). NULL: every day was covered.
ALTER TABLE sync_runs ADD COLUMN resume_from date;

-- migrate:down

ALTER TABLE sync_runs DROP COLUMN resume_from;
