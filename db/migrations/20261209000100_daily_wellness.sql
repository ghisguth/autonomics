-- migrate:up

-- Derived layer (docs/architecture/DATA-MODEL.md §4): one row per local day, projected from garmin_daily_raw by the
-- versioned DailyWellnessProjector. The table is dropped and rebuilt by POST /api/reprocess; nothing here is edited by hand.
CREATE TABLE daily_wellness (
    date                          date          PRIMARY KEY,
    bp_systolic                   integer,
    bp_diastolic                  integer,
    resting_hr_bpm                integer,
    max_hr_bpm                    integer,
    spo2_avg_percent              numeric,
    spo2_lowest_percent           integer,
    spo2_sleep_avg_percent        numeric,
    respiration_waking_avg        numeric,
    respiration_sleep_avg         numeric,
    readiness_score               integer,
    recovery_time_h               numeric(4,1),
    hrv_last_night_ms             integer,
    hrv_7d_avg_ms                 integer,
    hrv_status                    text,
    sleep_score                   integer,
    sleep_s                       integer,
    sleep_deep_percent            integer,
    sleep_rem_percent             integer,
    sleep_stress_avg              numeric,
    stress_avg                    integer,
    body_battery_charged          integer,
    body_battery_drained          integer,
    vo2_max                       numeric(4,1),
    fitness_age                   numeric(4,1),
    heat_acclimation_percent      integer,
    altitude_acclimation_percent  integer,
    load_aerobic_low              numeric,
    load_aerobic_high             numeric,
    load_anaerobic                numeric,
    acwr                          numeric,
    training_status               integer,
    fitness_trend                 integer,
    training_device_id            bigint,
    steps                         integer,
    vigorous_minutes              integer,
    active_kcal                   numeric,
    bmr_kcal                      numeric,
    hydration_ml                  numeric,
    sweat_loss_ml                 numeric,
    source_endpoints              text[]        NOT NULL,
    projector_version             integer       NOT NULL,
    projected_at                  timestamptz   NOT NULL
);

-- migrate:down

DROP TABLE daily_wellness;
