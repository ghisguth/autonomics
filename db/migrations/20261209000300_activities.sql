-- migrate:up

-- Derived layer (docs/architecture/DATA-MODEL.md §4): one row per Garmin activity, projected from garmin_activity_raw (the meta
-- summary) and the FIT scalars of its stored zip by the versioned ActivityProjector. Values are as delivered (no unit guessed);
-- zones are measured against hr_zone_profiles. The table is rebuilt by POST /api/reprocess; nothing here is edited by hand.
CREATE TABLE activities (
    activity_id         bigint       PRIMARY KEY REFERENCES garmin_activity_raw (activity_id),
    start_time_local    timestamp    NOT NULL,
    date                date         NOT NULL,
    type_key            text,
    name                text,
    distance_m          numeric,
    duration_s          numeric,
    moving_s            numeric,
    elevation_gain_m    numeric,
    avg_speed_mps       numeric,
    training_load       numeric,
    aerobic_te          numeric,
    anaerobic_te        numeric,
    avg_respiration     numeric,
    avg_hr_bpm          integer,
    max_hr_bpm          integer,
    avg_power_w         integer,
    w_per_bpm           numeric,
    decoupling_percent  numeric,
    fastest_1k_s        numeric,
    fastest_5k_s        numeric,
    hr_source           text         NOT NULL CHECK (hr_source IN ('strap', 'optical', 'unknown')),
    zone_profile_id     bigint       REFERENCES hr_zone_profiles (id),
    z1_s                integer,
    z2_s                integer,
    z3_s                integer,
    z4_s                integer,
    z5_s                integer,
    fit_sha256          text,
    fit_version         integer,
    projector_version   integer      NOT NULL,
    projected_at        timestamptz  NOT NULL
);

CREATE INDEX activities_date_idx ON activities (date);

-- One row per summarizedExerciseSets entry, in kilograms exactly as grams / 1000; ordinal is the 0-based array index.
CREATE TABLE strength_sets (
    activity_id        bigint       NOT NULL REFERENCES activities (activity_id) ON DELETE CASCADE,
    ordinal            integer      NOT NULL,
    category           text,
    sub_category       text,
    exercise           text         NOT NULL,
    sets               integer,
    reps               integer,
    max_weight_kg      numeric,
    volume_kg          numeric,
    projector_version  integer      NOT NULL,
    projected_at       timestamptz  NOT NULL,
    PRIMARY KEY (activity_id, ordinal)
);

-- migrate:down

DROP TABLE strength_sets;
DROP TABLE activities;
