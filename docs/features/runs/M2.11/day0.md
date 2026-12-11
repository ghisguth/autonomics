# M2.11 day 0 (2026-12-10, 16:07 PST), read-only checks by the orchestrator

User: `make db-backup` OK (backup 20261211-000159); `make deploy-prod` exit 0 at HEAD de7b6414 (check-batch.pass
covered HEAD; 1451 tests, migration Jobs completed, rollout done, in-cluster e2e 3/3). No new login: the user logged in
with MFA on 2026-12-10 (catch-up run 15).

- `curl -sk https://autonomics.example/autonomics/api/status`: Production, database and blobDatabase reachable, version field
  `1.0.0` (not a sha). The app pod was created 2026-12-11T00:03:22Z, after the deploy; image `latest@sha256:abb5d9ab…`.
- `curl -sk https://autonomics.example/autonomics/api/auth/garmin/status`: `connected`, updatedAt 2026-12-10T16:27:48Z, no
  lastError. `garmin_auth_state`: `Connected`, no last_error.
- `kubectl get cronjobs,jobs`: both CronJobs `SUSPEND False`; the six kept Jobs all `Complete 1/1` (3-4 s each).
- `sync_runs` (source 'sync', newest first; requests = `counts->'requests'`):

| id | trigger | status | auth | window | requests | error |
| :-- | :-- | :-- | :-- | :-- | :-- | :-- |
| 20 | schedule | succeeded | Connected | 2026-12-09..2026-12-10 | 46 | |
| 19 | manual | succeeded | Connected | 2026-12-09..2026-12-10 | 48 | |
| 18 | manual | succeeded | Connected | 2026-12-09..2026-12-10 | 46 | |
| 17 | schedule | failed | Connected | 2026-12-09..2026-12-10 | 29 | Cancelled |
| 16 | schedule | succeeded | Connected | 2026-12-09..2026-12-10 | 46 | |
| 15 | catch_up | succeeded | Connected | 2026-11-18..2026-12-10 | 476 | |
| 1-14 | schedule | stub | | | | |

- `garmin_daily_raw` (source 'sync'): 19-20 rows per day for every day 2026-11-29..2026-12-10.

All of runs 15-20 ran on the build before this deploy. The week starts with the first scheduled run on de7b6414, the
17:00 PST tick (2026-12-11T01:00Z): not yet run at the time of these checks.

Observation: run 17 (the 12:00 PST tick on the old build) ended `failed` / `Cancelled` after 29 requests and 34 s;
the user's manual run 18 two minutes later succeeded. Cause not found (the old pod's logs are gone). Watch whether a
`Cancelled` recurs during the week; if it does, it is a finding for a new row.
