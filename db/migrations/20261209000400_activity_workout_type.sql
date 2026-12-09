-- migrate:up

-- Run classification (docs/architecture/ANALYTICS.md §4): the type a run got from the ordered rules in
-- app_settings.run_classification, and the name of the rule that gave it. Both stay NULL for an activity that is not a run;
-- workout_rule stays NULL for a run no rule matched (workout_type 'other'). Rebuilt by POST /api/reprocess, never edited.
ALTER TABLE activities ADD COLUMN workout_type text
    CHECK (workout_type IN ('threshold', 'intervals', 'vo2max', 'sprint', 'longZ2', 'baseRecovery', 'trail', 'other'));
ALTER TABLE activities ADD COLUMN workout_rule text;

-- migrate:down

ALTER TABLE activities DROP COLUMN workout_rule;
ALTER TABLE activities DROP COLUMN workout_type;
