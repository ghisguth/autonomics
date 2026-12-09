-- migrate:up

-- Raw landing tables (docs/architecture/DATA-MODEL.md §2): Garmin and FitIndex data stored verbatim, from task M0.5 on.
-- Instants have no default: callers set them from an injected TimeProvider.
CREATE TABLE garmin_daily_raw (
    date        date        NOT NULL,
    endpoint    text        NOT NULL CHECK (endpoint IN (
                    'summary', 'sleep', 'heart_rate', 'steps', 'training_status', 'stress', 'body_battery',
                    'blood_pressure', 'hydration', 'respiration', 'spo2', 'hrv', 'training_readiness', 'max_metrics',
                    'floors', 'weigh_ins', 'intensity_minutes', 'stats_and_body', 'rhr_day', 'fitnessage')),
    payload     jsonb       NOT NULL,
    fetched_at  timestamptz NOT NULL,
    source      text        NOT NULL CHECK (source IN ('archive', 'sync')),
    PRIMARY KEY (date, endpoint)
);

CREATE TABLE garmin_activity_raw (
    activity_id       bigint      PRIMARY KEY,
    meta              jsonb       NOT NULL,
    fit_sha256        text,
    start_time_local  timestamp   NOT NULL,
    fetched_at        timestamptz NOT NULL,
    source            text        NOT NULL CHECK (source IN ('archive', 'sync'))
);

CREATE INDEX garmin_activity_raw_start_time_local_idx ON garmin_activity_raw (start_time_local);

CREATE TABLE garmin_profile_raw (
    kind        text        PRIMARY KEY CHECK (kind IN ('user_profile', 'devices', 'gear', 'personal_records')),
    payload     jsonb       NOT NULL,
    fetched_at  timestamptz NOT NULL,
    source      text        NOT NULL CHECK (source IN ('archive', 'sync'))
);

CREATE TABLE fitindex_uploads (
    id           bigserial   PRIMARY KEY,
    kind         text        NOT NULL CHECK (kind IN ('scale', 'tape')),
    filename     text        NOT NULL,
    raw_csv      text        NOT NULL,
    sha256       text        NOT NULL UNIQUE,
    uploaded_at  timestamptz NOT NULL
);

-- migrate:down

DROP TABLE fitindex_uploads;
DROP TABLE garmin_profile_raw;
DROP TABLE garmin_activity_raw;
DROP TABLE garmin_daily_raw;
