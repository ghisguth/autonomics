-- migrate:up

-- Where the zip came from, so blob-sync can leave the mock ones out of data/ (docs/architecture/DATA-MODEL.md §3). Existing rows
-- came from the archive.
ALTER TABLE activity_fit_blobs ADD COLUMN source text NOT NULL DEFAULT 'archive' CHECK (source IN ('archive', 'sync', 'mock'));

-- migrate:down

DELETE FROM activity_fit_blobs WHERE source = 'mock';
ALTER TABLE activity_fit_blobs DROP COLUMN source;
