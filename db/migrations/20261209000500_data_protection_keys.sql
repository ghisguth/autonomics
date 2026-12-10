-- migrate:up

-- ASP.NET Core Data Protection key ring (docs/architecture/DATA-MODEL.md §5), written only by the Data Protection
-- library (PersistKeysToDbContext). The key XML is stored unencrypted, so a dump of this table opens what it protects.
CREATE TABLE data_protection_keys (
    id             serial  PRIMARY KEY,
    friendly_name  text,
    xml            text    NOT NULL
);

-- migrate:down

DROP TABLE data_protection_keys;
