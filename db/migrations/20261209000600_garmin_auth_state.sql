-- migrate:up

-- Garmin auth state (docs/architecture/DATA-MODEL.md §5): one row, the session of the one user. The two token columns
-- hold ASP.NET Core Data Protection ciphertext. Token material exists only while the status is Connected, and the
-- CHECK below enforces both halves. The seeded row is Expired ("no usable session, log in"), so a fresh install and a
-- rejected refresh look the same; updated_at stays null until the first transition and callers set it from a TimeProvider.
CREATE TABLE garmin_auth_state (
    id                 integer      PRIMARY KEY CHECK (id = 1),
    status             text         NOT NULL CHECK (status IN ('Connected', 'Expired', 'MfaPending', 'Failed')),
    access_token       text,
    refresh_token      text,
    client_id          text,
    access_expires_at  timestamptz,
    last_error         text,
    updated_at         timestamptz
);

ALTER TABLE garmin_auth_state ADD CONSTRAINT garmin_auth_state_tokens_check CHECK (
    (status = 'Connected' AND access_token IS NOT NULL AND refresh_token IS NOT NULL
        AND client_id IS NOT NULL AND access_expires_at IS NOT NULL)
    OR (status <> 'Connected' AND access_token IS NULL AND refresh_token IS NULL
        AND client_id IS NULL AND access_expires_at IS NULL));

INSERT INTO garmin_auth_state (id, status) VALUES (1, 'Expired');

-- migrate:down

DROP TABLE garmin_auth_state;
