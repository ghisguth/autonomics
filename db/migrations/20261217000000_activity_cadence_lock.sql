-- migrate:up

-- Seconds of an outdoor run held out of the HR zone seconds and the aerobic decoupling as cadence lock: a high heart
-- rate at a slow pace, where the watch multiplies a stumble or a stopped minute into a fake effort (M4.63). Null
-- means no FIT file or a treadmill run, where foot-pod pace never counts as cadence lock.
ALTER TABLE activities ADD COLUMN cadence_lock_excluded_s integer;

-- The treadmill run keeps its own workout type (M4.63): a place, not a workout, never a user rule's verdict.
ALTER TABLE activities DROP CONSTRAINT activities_workout_type_check;
ALTER TABLE activities ADD CONSTRAINT activities_workout_type_check
    CHECK (workout_type IN ('threshold', 'intervals', 'vo2max', 'sprint', 'longZ2', 'baseRecovery', 'trail', 'treadmill', 'other'));

-- migrate:down

ALTER TABLE activities DROP CONSTRAINT activities_workout_type_check;
ALTER TABLE activities ADD CONSTRAINT activities_workout_type_check
    CHECK (workout_type IN ('threshold', 'intervals', 'vo2max', 'sprint', 'longZ2', 'baseRecovery', 'trail', 'other'));
ALTER TABLE activities DROP COLUMN cadence_lock_excluded_s;