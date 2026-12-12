-- migrate:up

-- Two activities may carry byte-identical zips, so the hash is looked up, never a key: the index stays, no longer unique.
DROP INDEX activity_fit_blobs_sha256_idx;
CREATE INDEX activity_fit_blobs_sha256_idx ON activity_fit_blobs (sha256);

-- migrate:down

-- Restores the unique index; it fails loudly when two rows already share a hash.
DROP INDEX activity_fit_blobs_sha256_idx;
CREATE UNIQUE INDEX activity_fit_blobs_sha256_idx ON activity_fit_blobs (sha256);
