# Backups and restore

## Backups (production)
The CronJob `postgres-backup` (namespace `autonomics-storage`, `0 3 * * *`, `America/Los_Angeles`,
`concurrencyPolicy: Forbid`) dumps both databases with `pg_dump -Fc --compress=6 --no-owner --no-acl` into
`/data/k3s-pv/autonomics-backups` on the production machine's disk:
1. warn when free space is low; delete leftover `*.partial` files and staged `restore-from-*` files older than 60
   minutes (a younger one may be a backup or restore running now);
2. dump each database to `<db>-<timestamp>.dump.partial`, verify it with `pg_restore --list`;
3. publish all dumps together by renaming (`mv`);
4. delete dumps older than 14 days, always keeping the newest of each database.
One image (`postgres:17`, the same as the server) is used for the server, the backup and the restore pod, so the dump
and restore tools always match the server version.

`make db-backup` runs the CronJob now (`kubectl create job --from=cronjob/postgres-backup`), waits, prints the log.
It refuses first (`deploy/scripts/backup-guard.sh`, exit 1) while a backup Job is still active, because
`concurrencyPolicy: Forbid` does not cover a Job created by hand.

**Same-disk risk.** The dumps are written to `/data/k3s-pv/autonomics-backups`, on the same disk as the database
volume (`/data/k3s-pv/autonomics-postgres`). One disk failure loses the database and every backup together. These
backups protect against a bad migration or a deleted row, not against losing the disk. The off-host copy (M3.9, below)
is the fix, and it is manual: nothing runs it for you.

## Off-host copy (manual)
`make backup-pull` copies the newest complete dump pair from the production machine to this Mac. The dumps are
root-owned (mode 600), so it reads them through a temporary `postgres:17` pod with the backup folder mounted read-only
(the `db-restore` pattern, over the production context, `AUTONOMICS_PROD_CONTEXT`; no host name, user or key is
involved). It holds the `prod` lock and:
1. picks the newest STAMP that has a published `.dump` for every database in `BACKUP_DATABASES`; a newer lone dump or
   a `*.partial` is ignored;
2. when `<dir>/<STAMP>/` exists and passes `shasum -a 256 -c SHA256SUMS`, prints `up to date <STAMP>` and copies
   nothing; a damaged folder is pulled again;
3. copies each dump into `<dir>/<STAMP>.partial/`, then checks size and sha256 against the pod and
   `pg_restore --list` through `docker run postgres:17` (the server's version);
4. writes `SHA256SUMS`, and only then renames the folder to `<dir>/<STAMP>/`; any failure removes the partial folder
   and exits non-zero with the reason;
5. keeps the newest `BACKUP_PULL_KEEP` stamp folders, deletes older ones and stale `*.partial` folders, and prints one
   line per file copied and per folder pruned.

- `BACKUP_PULL_DIR` (default `$HOME/Backups/autonomics`): an absolute path, canonicalised (symlinks resolved); a
  relative path or one inside the repository is refused, so a dump can never be committed.
- `BACKUP_PULL_KEEP` (default `7`): stamp folders kept, about 900 MB at 16 MB + 113 MB per pair.

Nothing runs it automatically: no CronJob, launchd job or git hook calls it, and a test keeps it that way. The habit:
run it after `make db-backup` and at least weekly, then glance at the `up to date` or `pulled` line.

The pulled folder is a secret (every health record, `data_protection_keys`, `garmin_auth_state`): the script creates it
owner-only (`umask 077`, folder mode 700), and it stays out of synced folders (cloud drives, shared disks).

**Restore from the Mac copy.** `make db-restore FROM=<dir>/<STAMP>/<file>.dump` refuses before any pod exists when
`DUMP` is also set, when `FROM` is not a readable file, or when the `SHA256SUMS` beside it has no entry for it. It then
streams the file into the pod's `/backups` as `restore-from-<pid>-<name>` (`.partial`, then `mv`), checks its sha256
against `SHA256SUMS`, restores it exactly as `DUMP=` does (scratch `TARGET_DB` by default, `ALLOW_LIVE_RESTORE=1`
rules unchanged) and removes the staged file in its exit trap.
- Check a copy: `make db-restore FROM=$HOME/Backups/autonomics/<STAMP>/autonomics-<STAMP>.dump` restores into
  `autonomics-restore-check`.
- After a disk loss: `make initialize-prod`, then `make db-restore FROM=… TARGET_DB=autonomics ALLOW_LIVE_RESTORE=1`
  and the same for `autonomics-blobs`, then `make migrate-prod` and `make deploy-prod` (it needs the `check-batch`
  stamp, or `WHY='…'` on the user's word), only with the user's go-ahead. The app is not deployed yet during the
  restores; `db-restore.sh` notes that and skips the scale.

## Restore
`make db-restore` starts a temporary pod with the backup folder mounted:
- without arguments it lists the dumps (`ls -lht /backups`);
- `make db-restore DUMP=<file>` restores into **`autonomics-restore-check`** (the default `TARGET_DB`), drops and
  recreates it, runs `pg_restore --no-owner --no-acl --exit-on-error`, and prints the largest tables;
- restoring over a live database (`TARGET_DB=autonomics` or `autonomics-blobs`) refuses unless
  `ALLOW_LIVE_RESTORE=1`, and only with the user's go-ahead;
- a dump that `pg_restore --list` cannot read, or that lists 0 entries, is refused before anything is dropped;
- `DUMP=` holds the `prod` lock, refuses while a backup Job runs (`backup-guard.sh`) and stops at the first failing
  step; the plain listing takes no lock;
- a live restore of either database stops the app first (`scale --replicas=0`; skipped when `deploy/autonomics` does
  not exist), restores, and starts it again, also on a failure before the DROP; the app is down for the whole restore.
  A failure after `DROP DATABASE` (exit 3) leaves the target empty or partial, so the app **stays down** and the script
  prints the scale command to run by hand once the restore is fixed. The logic is in `deploy/scripts/db-restore.sh`.

### After a killed restore
The exit trap of `db-restore.sh` does not run when the process is killed with SIGKILL (a closed terminal that
escalates, `kill -9`, a power loss). Then check by hand, read-only first. Set the context first, from the
repo root, the way the scripts read `deploy/site.env` (`docs/infra/DEPLOY.md`, "Site settings"; never `source` the
file):

```bash
AUTONOMICS_PROD_CONTEXT=$(bash -c '. deploy/scripts/site.sh && site_value AUTONOMICS_PROD_CONTEXT')
```

```bash
kubectl --context="$AUTONOMICS_PROD_CONTEXT" -n autonomics-storage get cronjob postgres-backup
kubectl --context="$AUTONOMICS_PROD_CONTEXT" -n autonomics get deploy autonomics
kubectl --context="$AUTONOMICS_PROD_CONTEXT" -n autonomics-storage get pods
```

Fix what the output shows:

- CronJob `SUSPEND` is `True` and it was not suspended on purpose before the restore: resume it (first command
  below). A CronJob suspended before the restore stays suspended.
- The app shows `0/1` after a live restore: scale it back (second command).
- A pod `aut-pg-restore-<pid>` is left over: remove its staged `restore-from-<pid>-*` file and `.partial` from
  `/backups` with `kubectl exec` into it, then delete the pod (third command).

```bash
kubectl --context="$AUTONOMICS_PROD_CONTEXT" -n autonomics-storage patch cronjob postgres-backup \
  -p '{"spec":{"suspend":false}}'
kubectl --context="$AUTONOMICS_PROD_CONTEXT" -n autonomics scale deploy/autonomics --replicas=1
kubectl --context="$AUTONOMICS_PROD_CONTEXT" -n autonomics-storage delete pod aut-pg-restore-<pid>
```

If `pg_restore` is still running in the left-over pod (killing the local `kubectl exec` does not stop it), deleting
the pod stops it. Then run the restore again. The nightly backup sweeps `restore-from-*` files older than an hour from
the backup folder, so a staged copy that nobody removed does not stay. A lost `kubectl exec` connection after the DROP
exits 1 like a refusal, so the app is then scaled back up: check the restored database before trusting it.
Never start these changes without the user's go-ahead.

The restore drill (task M0.10) restores the latest dumps into `autonomics-restore-check` and compares row counts with
the live database, including `data_protection_keys` like any table. The drill also restores the newest Mac copy
(`make db-restore FROM=…`) into `autonomics-restore-check`. The `autonomics` dump carries the Data Protection key ring
(see [SECRETS.md](SECRETS.md)), so restored Garmin tokens decrypt again. A restore over the live database costs at
most one re-auth: the running pod may hold a newer key than the dump.
The app restarts on the restored key ring, so a token encrypted after the dump needs one re-auth.

## Restore drill, measured 2026-12-10
The user ran the drill in production on 2026-12-10 (task M0.10); the evidence is the second run, backup
`20261210-155148`:
- Backup (`make db-backup`): 21 s from the lock to exit 0 (07:51:45 to 07:52:06 local, 15:51 UTC). Dump sizes:
  `autonomics` 16 MB, `autonomics-blobs` 113 MB. An earlier run the same day (backup `20261210-154530`) took 19 s.
- Both dumps restored into `autonomics-restore-check` without error (`pg_restore --exit-on-error`). **The restore
  timing was not measured.**
- The restored `activity_fit_blobs` matched the live database by count (1493) and by
  `md5(string_agg(sha256, ',' ORDER BY activity_id))`. The `autonomics` restore was replaced by the blobs restore (one
  scratch database), so only its `n_live_tup` estimates were compared with exact live counts, not every table.
  `data_protection_keys` is absent because the dump predates its migration.
- The scratch database was dropped afterwards. Evidence: `docs/features/reports/M0.10.md`.
