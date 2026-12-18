-- migrate:up

-- The double-progression advisor (M4.62): per-exercise rep ranges and optional load increments on the Strength page.
-- Like the other sections it may be '{}': an unconfigured exercise gets no advice. Saving it never reprocesses activities.
ALTER TABLE app_settings ADD COLUMN strength jsonb NOT NULL DEFAULT '{}'::jsonb;

-- migrate:down

ALTER TABLE app_settings DROP COLUMN strength;