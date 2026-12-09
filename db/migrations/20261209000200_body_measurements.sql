-- migrate:up

-- Derived layer (docs/architecture/DATA-MODEL.md §4): one row per FitIndex reading, projected from fitindex_uploads by the
-- versioned BodyMeasurementProjector. measured_local is the timestamp as written in the CSV (no zone, so DST cannot split
-- or merge readings); seq is 0 unless two different readings of one kind share a second (file order). The table is rebuilt by
-- POST /api/reprocess and by every upload; nothing here is edited by hand.
CREATE TABLE body_measurements (
    kind                      text         NOT NULL CHECK (kind IN ('scale', 'tape')),
    measured_local            timestamp    NOT NULL,
    seq                       integer      NOT NULL,
    date                      date         NOT NULL,
    upload_id                 bigint       NOT NULL REFERENCES fitindex_uploads (id),
    weight_kg                 numeric,
    bmi                       numeric,
    body_fat_percent          numeric,
    fat_free_kg               numeric,
    subcutaneous_fat_percent  numeric,
    visceral_fat              numeric,
    body_water_percent        numeric,
    skeletal_muscle_percent   numeric,
    muscle_mass_kg            numeric,
    bone_mass_kg              numeric,
    protein_percent           numeric,
    bmr_kcal                  numeric,
    metabolic_age             numeric,
    neck_cm                   numeric,
    shoulder_cm               numeric,
    chest_cm                  numeric,
    waist_cm                  numeric,
    abdomen_cm                numeric,
    hip_cm                    numeric,
    biceps_left_cm            numeric,
    biceps_right_cm           numeric,
    thigh_left_cm             numeric,
    thigh_right_cm            numeric,
    calf_left_cm              numeric,
    calf_right_cm             numeric,
    waist_hip_ratio           numeric,
    projector_version         integer      NOT NULL,
    projected_at              timestamptz  NOT NULL,
    PRIMARY KEY (kind, measured_local, seq)
);

CREATE INDEX body_measurements_date_idx ON body_measurements (date);

-- migrate:down

DROP TABLE body_measurements;
