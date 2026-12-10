# Backups and restore

## Backups (production)
The CronJob `postgres-backup` (namespace `autonomics-storage`, `0 3 * * *`, `America/Los_Angeles`,
`concurrencyPolicy: Forbid`) dumps both databases with `pg_dump -Fc --compress=6 --no-owner --no-acl` into
`/data/k3s-pv/autonomics-backups` on prodserver's disk:
1. warn when free space is low; delete leftover `*.partial` files;
2. dump each database to `<db>-<timestamp>.dump.partial`, verify it with `pg_restore --list`;
3. publish all dumps together by renaming (`mv`);
4. delete dumps older than 14 days, always keeping the newest of each database.
One image (`postgres:17`, the same as the server) is used for the server, the backup and the restore pod, so the dump
and restore tools always match the server version.

`make db-backup` runs the CronJob now (`kubectl create job --from=cronjob/postgres-backup`), waits, prints the log.

## Restore
`make db-restore` starts a temporary pod with the backup folder mounted:
- without arguments it lists the dumps (`ls -lht /backups`);
- `make db-restore DUMP=<file>` restores into **`autonomics-restore-check`** (the default `TARGET_DB`), drops and
  recreates it, runs `pg_restore --no-owner --no-acl --exit-on-error`, and prints the largest tables;
- restoring over a live database (`TARGET_DB=autonomics` or `autonomics-blobs`) refuses unless
  `ALLOW_LIVE_RESTORE=1`, and only with the user's go-ahead.

The restore drill (task M0.10) restores the latest dumps into `autonomics-restore-check` and compares row counts with
the live database, including `data_protection_keys` like any table. The `autonomics` dump carries the Data Protection
key ring (see [SECRETS.md](SECRETS.md)), so restored Garmin tokens decrypt again. A restore over the live database costs
at most one re-auth: the running pod may hold a newer key than the dump.
