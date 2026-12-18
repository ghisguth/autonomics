-- migrate:up

-- The training block calendar (M4.64): the blocks, their 8-week waves and the re-test dates behind the Summary card
-- and the Throttle's deload guidance. Like the other sections it may be '{}': no block means no calendar context.
-- Saving it never reprocesses activities.
ALTER TABLE app_settings ADD COLUMN training_calendar jsonb NOT NULL DEFAULT '{}'::jsonb;

-- migrate:down

ALTER TABLE app_settings DROP COLUMN training_calendar;