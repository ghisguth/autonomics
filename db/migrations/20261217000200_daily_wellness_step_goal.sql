-- migrate:up

-- Garmin's per-day step goal (`dailyStepGoal` beside `totalSteps` in `stats_and_body`, M4.66), projected by
-- `DailyWellnessProjector` Version 4. Null when the day's payload carries no goal, or none that is a number.
ALTER TABLE daily_wellness ADD COLUMN step_goal integer;

-- migrate:down

ALTER TABLE daily_wellness DROP COLUMN step_goal;
