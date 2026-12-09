-- migrate:up

-- Sync history (docs/architecture/DATA-MODEL.md §5). Created in its final shape; the bootstrap stub endpoint writes
-- rows with status 'stub' until the real Garmin sync (M2) replaces it.
CREATE TABLE sync_runs (
    id                bigserial PRIMARY KEY,
    trigger           text        NOT NULL CHECK (trigger IN ('schedule', 'manual', 'catch_up')),
    status            text        NOT NULL CHECK (status IN ('running', 'succeeded', 'failed', 'skipped', 'stub')),
    started_at        timestamptz NOT NULL,
    finished_at       timestamptz,
    auth_status       text,
    window_from       date,
    window_to         date,
    daily_upserts     integer     NOT NULL DEFAULT 0,
    activities_added  integer     NOT NULL DEFAULT 0,
    error             text
);

CREATE INDEX sync_runs_started_at_idx ON sync_runs (started_at DESC);

-- migrate:down

DROP TABLE sync_runs;
