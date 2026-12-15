-- migrate:up

-- Day tags: user input with no raw source; no projection or reprocess touches it (docs/architecture/DATA-MODEL.md §5).
-- The CHECK keeps the stored text of the DayTag enum (wire text = database text); adding a tag later needs a migration.
CREATE TABLE day_tags (
    date  date  NOT NULL,
    tag   text  NOT NULL CHECK (tag IN ('illness', 'travel', 'alcohol', 'injury', 'race', 'fast')),
    PRIMARY KEY (date, tag)
);

-- migrate:down

DROP TABLE day_tags;
