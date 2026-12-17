-- migrate:up

-- Manual workout-type overrides (M4.46, F-401): user input with no raw source, applied inside the activity
-- projection (M4.46). Never deleted by a reprocess: `activities` rows are rebuilt around this table, not through
-- it, so there is no FK to `activities`. The CHECK keeps the wire names of the WorkoutType enum; adding a type
-- later needs a migration.
CREATE TABLE activity_workout_overrides (
    activity_id bigint PRIMARY KEY,
    workout_type text NOT NULL CHECK (workout_type IN ('threshold', 'intervals', 'vo2max', 'sprint', 'longZ2', 'baseRecovery', 'trail', 'treadmill', 'other')),
    updated_at timestamptz NOT NULL
);

-- migrate:down

DROP TABLE activity_workout_overrides;
