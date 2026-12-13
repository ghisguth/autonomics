# Database migrations (dbmate)

dbmate owns every table. EF Core maps existing tables and never creates or alters them.

- Main database `autonomics`: `db/migrations/`. Blob database `autonomics-blobs`: `db/blobs/migrations/`.
- File name `YYYYMMDDHHMMSS_<snake_name>.sql`, two sections:
  ```sql
  -- migrate:up
  CREATE TABLE ...;

  -- migrate:down
  DROP TABLE ...;
  ```
  Every migration has a working `down`. Never edit a migration that has run in production; add a new one.
- The image `autonomics-migration` (`db/Dockerfile`, a pinned dbmate; in the `AUTONOMICS_REGISTRY` registry) carries
  both folders. The Jobs
  `schema-migration` and `blobs-migration` run `dbmate up` (dbmate creates `autonomics-blobs` if it is missing).
- `make migrate` (local) / `make migrate-prod` delete and re-create the Jobs and wait for completion; `make deploy`
  runs them before every rollout.
- There is no hand-maintained `schema.sql` (it went stale in LetUsCook); the migrations are the schema. To inspect:
  `PGPASSWORD="$(bash deploy/scripts/db-secret.sh password <ctx>)"` in front of
  `psql -h localhost -p 5440 -U postgres autonomics -c '\d+ <table>'` (`<ctx>` is the local kube context of
  `deploy/site.env`; the password is in the Secret `postgres-credentials`).
- A schema change is a contract change: name it in the brief, update [../architecture/DATA-MODEL.md](
  ../architecture/DATA-MODEL.md) in the same task, and map it in `Autonomics.Storage`.
