-- migrate:up

-- The ORIGINAL Garmin download of each activity (a zip holding the .fit), kept outside the main database so the bulky,
-- rarely read bytes can be dumped, restored or dropped on their own (docs/architecture/DATA-MODEL.md §3). Filled from
-- task M0.6 on.
CREATE TABLE activity_fit_blobs (
    activity_id  bigint      PRIMARY KEY,
    sha256       text        NOT NULL,
    zip_bytes    bytea       NOT NULL,
    created_at   timestamptz NOT NULL DEFAULT now()
);

CREATE UNIQUE INDEX activity_fit_blobs_sha256_idx ON activity_fit_blobs (sha256);

-- migrate:down

DROP TABLE activity_fit_blobs;
