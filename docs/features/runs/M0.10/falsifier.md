# M0.10 — falsifier

## Round 1 — ac8f8c4 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** NO-GO
**Experiment:** I re-ran the claim's live checks myself, read-only (`PGOPTIONS='-c default_transaction_read_only=on'`,
localhost:5441, Makefile `PG_MAIN` connection) at 15:54 UTC, expecting the 10 counts to match and `\l` to have no
`autonomics-restore-check`; the counts matched exactly, but `\l` listed `autonomics-restore-check` (oid 40174, 112 MB,
`activity_fit_blobs` 1493 rows; its `PG_VERSION` modified 15:54:00 UTC) and it was still there at 15:54:36. A second
drill is running: Job `postgres-backup-manual` re-ran as backup `20261210-155148` (15:51:48 UTC) and restore pods
`aut-pg-restore-*` appeared at about 15:53 to 15:54 UTC.

### Findings
1. `autonomics-restore-check` exists on prodserver now, holding a restored copy of `autonomics-blobs` (every FIT zip). The
   claim's "it is gone" was true at most at 15:53 and is false now — `psql ... -d postgres -Atc` listing `pg_database`
   (15:54:36 UTC) — smallest fix: ask the user whether this new drill is theirs; the user drops the
   database (the log's `kubectl ... exec` `DROP DATABASE` command), then re-run the read-only `\l` and quote
   its time in the report.
2. The new run (backup `20261210-155148`) is a fresh drill, which the brief says not to ask for. If the user ran it on
   purpose, its output may replace or add to the 15:45 evidence (and could give the restore timing and the exact
   per-table comparison the report now calls not done). The report must say which drill it uses — ask the user; do
   not decide alone.
3. `BACKUP-RESTORE.md`: "382 MB for the whole backup folder (three days of dumps)" — the log's listing holds dumps
   from Dec 9 and Dec 10 only (four backups, two days), see the first log's `ls` listing.
   Smallest fix: "(four backups over two days)" or drop the parenthesis.

### Done-when (as amended 2026-12-10)
- Restored estimates vs live exact counts — met: my `count(*)` at 15:54:05 UTC: garmin_daily_raw 60896, daily_wellness
  3438, activities 1493, garmin_activity_raw 1493, strength_sets 1259, body_measurements 754, sync_runs 14,
  schema_migrations 7, garmin_profile_raw 3, fitindex_uploads 2; blobs activity_fit_blobs 1493, schema_migrations 1:
  all equal the log. Latest `sync_runs.started_at` is 15:30:00 UTC, before the backup, so no sync between.
  Live also has `app_settings` and `hr_zone_profiles` (not in the restore's top 10, so not compared) and no
  `data_protection_keys`, as the claim says.
- Not done stated plainly (exact restored-vs-live, sha256, data_protection_keys) — doc says so; the report is not
  written yet, so not verifiable.
- Timings — met against the log: 07:45:28 to 07:45:47 = 19 s; 16M and 113M; 07:45 PST = 15:45 UTC; restore not timed.
- `autonomics-restore-check` gone (`\l`) — NOT met at 15:54 UTC (finding 1).
- Personal data in the diff — clean (no e-mails, home paths, tokens; only the existing "Garmin tokens" prose).

### Observations
- The log shows the drop ran through `kubectl exec deploy/postgres`, not the port-forward `psql` the brief named; fine.
- The doc's "Evidence: docs/features/reports/M0.10.md" points at a file not yet written.

### Not reviewed
The report (not written). I did not look at the new restore pods' output (gone before I could read it).

## Round 2 — d91fa89 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I re-applied round 1's experiment, the read-only `pg_database` listing at 16:02:11 UTC, expecting
`autonomics-restore-check` to be gone if the drop really happened. It lists only autonomics, autonomics-blobs,
postgres, template0 and template1, and no `aut-pg-restore-*` pod is left. I then tried to break the digest claim by
recomputing it on live `autonomics-blobs` (`count(*)`, `md5(string_agg(sha256, ',' ORDER BY activity_id))`). I
expected a mismatch if a sync had added blobs or the value had been copied wrongly; I got
`1493|a8f4abd1cf587179bb66d1a3ad8b29d6`, the claimed value.

### Findings
none (round 1's findings 1–3 are resolved: the database was dropped, the user confirmed the second drill is the
evidence, and "three days of dumps" is gone)

### Done-when (as amended 2026-12-10, evidence now the second run)
- Doc against the second log: met. The lock-to-exit time 07:51:45 to 07:52:06 is 21 s; backup `20261210-155148`;
  dumps 16M and 113M; the first run's 19 s matches the first log. Restore timing is "not measured".
- `activity_fit_blobs` count and digest: met on the live side (recomputed above). I cannot check the restored side
  myself: the copy is dropped. At 15:54 UTC (round 1) I saw it held 1493 rows, so it rests on the implementer's 15:54
  reading.
- Estimates vs live counts for `autonomics`: met. The second log's 10 `n_live_tup` values equal round 1's exact live
  counts (15:54 UTC). `garmin_daily_raw` is still 60896 at 16:02, and the newest `sync_runs` is 15:30 UTC, before both
  backups.
- Scratch database gone (`\l`): met at 16:02:11 UTC.
- Personal data in the diff: clean. Lines are 120 columns or fewer.
- Not done items (exact per-table restored check, `data_protection_keys`): stated in the doc. The report is not
  written yet.

### Observations
- The digest compares the stored `sha256` column, not the blob bytes. The brief prescribed exactly that, so it is fine.
- The second log has no drop command. The report should quote the user's drop, or say the user dropped it, plus the
  16:01/16:02 `\l`.

### Not reviewed
The report (not written yet).
