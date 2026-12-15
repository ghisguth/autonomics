-- migrate:up

-- Each failed step of a run in the order it happened, at most the first 200 (failures counts every one): endpoint, day,
-- kind and HTTP status, never a body (docs/architecture/DATA-MODEL.md section 5). Older rows read as an empty list.
ALTER TABLE sync_runs ADD COLUMN failed_steps jsonb NOT NULL DEFAULT '[]'::jsonb;

-- migrate:down

ALTER TABLE sync_runs DROP COLUMN failed_steps;
