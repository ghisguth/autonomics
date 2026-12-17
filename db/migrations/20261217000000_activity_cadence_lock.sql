-- migrate:up

-- Seconds of an outdoor run held out of the HR zone seconds and the aerobic decoupling as cadence lock: a high heart
-- rate at a slow pace, where the watch multiplies a stumble or a stopped minute into a fake effort (M4.63). Null
-- means no FIT file or a treadmill run, where foot-pod pace never counts as cadence lock.
ALTER TABLE activities ADD COLUMN cadence_lock_excluded_s integer;

-- migrate:down

ALTER TABLE activities DROP COLUMN cadence_lock_excluded_s;