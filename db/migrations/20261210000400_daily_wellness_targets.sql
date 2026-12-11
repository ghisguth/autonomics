-- migrate:up

-- The ranges Garmin Connect draws on its Training Status page, projected from the same raw payloads as the values they bound (docs/architecture/ANALYTICS.md
-- section 1): the monthly load-focus targets and feedback phrase, the acute load with its chronic load and optimal band, and the HRV baseline band. All
-- nullable and unchecked: an older device or a young HRV history has no range, and Garmin's text codes stay as delivered.
ALTER TABLE daily_wellness ADD COLUMN load_aerobic_low_target_min numeric;
ALTER TABLE daily_wellness ADD COLUMN load_aerobic_low_target_max numeric;
ALTER TABLE daily_wellness ADD COLUMN load_aerobic_high_target_min numeric;
ALTER TABLE daily_wellness ADD COLUMN load_aerobic_high_target_max numeric;
ALTER TABLE daily_wellness ADD COLUMN load_anaerobic_target_min numeric;
ALTER TABLE daily_wellness ADD COLUMN load_anaerobic_target_max numeric;
ALTER TABLE daily_wellness ADD COLUMN load_balance_feedback text;
ALTER TABLE daily_wellness ADD COLUMN acute_load numeric;
ALTER TABLE daily_wellness ADD COLUMN chronic_load numeric;
ALTER TABLE daily_wellness ADD COLUMN acute_load_optimal_min numeric;
ALTER TABLE daily_wellness ADD COLUMN acute_load_optimal_max numeric;
ALTER TABLE daily_wellness ADD COLUMN acwr_status text;
ALTER TABLE daily_wellness ADD COLUMN hrv_baseline_low_upper_ms integer;
ALTER TABLE daily_wellness ADD COLUMN hrv_baseline_balanced_low_ms integer;
ALTER TABLE daily_wellness ADD COLUMN hrv_baseline_balanced_upper_ms integer;

-- migrate:down

ALTER TABLE daily_wellness DROP COLUMN hrv_baseline_balanced_upper_ms;
ALTER TABLE daily_wellness DROP COLUMN hrv_baseline_balanced_low_ms;
ALTER TABLE daily_wellness DROP COLUMN hrv_baseline_low_upper_ms;
ALTER TABLE daily_wellness DROP COLUMN acwr_status;
ALTER TABLE daily_wellness DROP COLUMN acute_load_optimal_max;
ALTER TABLE daily_wellness DROP COLUMN acute_load_optimal_min;
ALTER TABLE daily_wellness DROP COLUMN chronic_load;
ALTER TABLE daily_wellness DROP COLUMN acute_load;
ALTER TABLE daily_wellness DROP COLUMN load_balance_feedback;
ALTER TABLE daily_wellness DROP COLUMN load_anaerobic_target_max;
ALTER TABLE daily_wellness DROP COLUMN load_anaerobic_target_min;
ALTER TABLE daily_wellness DROP COLUMN load_aerobic_high_target_max;
ALTER TABLE daily_wellness DROP COLUMN load_aerobic_high_target_min;
ALTER TABLE daily_wellness DROP COLUMN load_aerobic_low_target_max;
ALTER TABLE daily_wellness DROP COLUMN load_aerobic_low_target_min;
