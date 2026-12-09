-- migrate:up

-- Settings (docs/architecture/DATA-MODEL.md §5): one row of tunable rules and a versioned HR zone profile history.
-- Each jsonb section may be '{}': a missing key takes the typed options default on read. updated_at is null until the
-- first PUT; instants have no default, callers set them from an injected TimeProvider.
CREATE TABLE app_settings (
    id                  integer     PRIMARY KEY CHECK (id = 1),
    throttle            jsonb       NOT NULL,
    run_classification  jsonb       NOT NULL,
    targets             jsonb       NOT NULL,
    updated_at          timestamptz
);

-- Nothing personal is seeded: the sections are empty and the first HR zone profile is entered through the API.
INSERT INTO app_settings (id, throttle, run_classification, targets) VALUES (1, '{}', '{}', '{}');

-- An activity uses the profile with the greatest valid_from on or before its date; history is never rewritten.
CREATE TABLE hr_zone_profiles (
    id              bigserial   PRIMARY KEY,
    valid_from      date        NOT NULL UNIQUE,
    max_hr_bpm      integer     NOT NULL,
    resting_hr_bpm  integer     NOT NULL,
    z1_floor        integer     NOT NULL,
    z2_floor        integer     NOT NULL,
    z3_floor        integer     NOT NULL,
    z4_floor        integer     NOT NULL,
    z5_floor        integer     NOT NULL,
    method          text        NOT NULL CHECK (method IN ('percent_max', 'hrr', 'garmin')),
    note            text
);

ALTER TABLE hr_zone_profiles ADD CONSTRAINT hr_zone_profiles_floors_check CHECK (
    resting_hr_bpm < max_hr_bpm
    AND 0 < z1_floor AND z1_floor < z2_floor AND z2_floor < z3_floor AND z3_floor < z4_floor AND z4_floor < z5_floor
    AND z5_floor <= max_hr_bpm);

-- migrate:down

DROP TABLE hr_zone_profiles;
DROP TABLE app_settings;
