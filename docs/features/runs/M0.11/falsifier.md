# M0.11 — falsifier

## Round 1 — ca05e186 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I queried live production read-only with an out-of-range empty window
(`GET /api/summary?from=2010-01-01&to=2010-01-02`) alongside all 7 POC-window endpoints
(`?from=2026-08-14&to=2026-11-18`), live M1.49 `throttle/history?from=2026-12-06&to=2026-12-10`,
`job/postgres-backup-manual` logs, and `sync/runs?limit=5`, and tested the strongest other reading of
Done-when item 4 (brief expects `expired`, live returns `connected`); I expected any empty/stubbed projection,
stale backup/pod, post-deploy failed sync, or unjustified auth mismatch to fail the claim; the empty window
returned `daysWithData: 0` while all 7 POC endpoints returned structured non-empty data matching the report byte
counts (`daysWithData: 97/97`, `weeks: 15`, `totalRuns: 36`, `sessions: 22`, `metrics: 38`, `body: 17`,
`throttle/history: 97`), M1.49 Dec 7-9 short-sleep rules matched verbatim, backup job logs confirmed both
`20261210-210357` dumps (16M / 115M), `pod/autonomics-95595cdc6-pmh6j` was `1/1 Running` (0 restarts, 6m age,
no `mock-garmin`), and `connected` (`updatedAt: 2026-12-10T16:27:48Z`) plus `sync_runs` id 15 (`catchUp`,
`activitiesAdded: 10`, explaining `1,493 -> 1,503`) confirmed live Garmin login predated M0.11.
### Findings
none
### Done-when
- Backup and deploy outputs (`make db-backup`, `make deploy-prod`) — met:
  `kubectl -n autonomics-storage logs job/postgres-backup-manual` confirms `autonomics-20261210-210357.dump` (16M)
  and `autonomics-blobs-20261210-210357.dump` (115M) published; `kubectl -n autonomics get pods,deploy,svc` confirms
  fresh `pod/autonomics-95595cdc6-pmh6j` `1/1 Running` (0 restarts) and no `mock-garmin`; report records migration
  Jobs, rollout, 1,440/1,440 tests, and 3/3 in-cluster E2E passing under explicit user approval.
- Migrations applied, raw/blob baseline equal, zero `mock` rows — met: `db/migrations/*.sql` (13) and
  `db/blobs/migrations/*.sql` (2) match reported `schema_migrations` (13/13, 2/2); report records matching
  pre/post counts (`61,320 / 1,503 / 4 / 3 / 1,503`) and 0 `source = 'mock'` rows across all 4 raw/blob tables
  (direct DB `SELECT` not re-run because the user's port-forward was closed; see Not reviewed).
- Reprocess response non-zero, matching 2026-12-09 or explained — met: report quotes
  `{"from":null,"to":null,"dailyWellnessRows":3460,"bodyMeasurementRows":757,"activityRows":1503}`; delta vs Dec 9
  (`3,438 / 754 / 1,493`) is explained by post-Dec-9 live syncs and FitIndex upload, independently corroborated by
  live `sync_runs` id 15 (`catchUp`, `activitiesAdded: 10`, `1,493 + 10 = 1,503`).
- Auth status, no `failed` sync after deploy, read APIs return POC data — met: `livez`/`readyz` HTTP 200;
  `GET /api/auth/garmin/status` returns `connected` (`2026-12-10T16:27:48Z`, 4.5h before deploy — report explains
  live login predated M0.11); `GET /api/sync/runs?limit=5` newest id is 18 (`manual`, `succeeded`, `20:02:59Z`,
  pre-deploy), zero post-deploy `failed` runs; all 7 POC read APIs returned 200 with verified non-empty payloads.
- Report quotes commands/outputs, no personal data, states who ran what — met: `docs/features/reports/M0.11.md`
  contains no personal data, passes <= 120-col and backtick checks, quotes commands/outputs, and attributes
  step-by-step user approvals, orchestrator execution, and implementer read-only verification.
- `make check` and `make check-task` green, no code changes — met for lane stage: `git diff BASE..HEAD` in lane
  `M0.11` is empty (`ca05e186`), `git status` is clean, and `make check` in lane `M0.11` returned `check: GREEN`
  (`make check-task` runs on main after `make land`).
### Observations
- `docs/features/reports/M0.11.md` does not explicitly mention `sync_runs` id 17 (`failed`, `Cancelled` at
  `20:00:01Z`, ~1h before deploy, followed by id 18 `succeeded`); this is pre-deploy so it does not affect the
  post-deploy claim, just an informational detail.
### Not reviewed
- Direct `SELECT` queries against production Postgres (`schema_migrations`, raw/blob counts, `source = 'mock'`
  checks) were not re-run because the user's port-forward (`localhost:5441`) was closed after post-deploy checks.
- `make check-task` (runs on main after `make land`).

## Round 2 — ca05e186 (NEW ROUND after make land)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I inspected `git log --stat ca05e186..main` (`8f50c00` touched only `tools/arg.py` and
`tools/tests/test_arg.py`, outside M0.11 scope), confirmed lane `M0.11` remains clean at `ca05e186` with empty
`git diff BASE..HEAD` and `make check` GREEN, and re-ran live read-only probes against production
(`kubectl -n autonomics get pods`, `livez`, `readyz`, `api/auth/garmin/status`, `api/sync/runs?limit=3`, and
empty-window vs POC-window `api/summary`); I expected any pod crash/restart, post-deploy failed sync, or
regression in the report or read APIs to surface; `pod/autonomics-95595cdc6-pmh6j` remained `1/1 Running`
(0 restarts, 24m age), `livez`/`readyz` returned `Healthy`, newest `sync_runs` id remained 18 (`manual`,
`succeeded`), empty-window summary returned `daysWithData: 0`, and POC-window summary returned `daysWithData: 97`
(`runSessions: 36`, `strengthSessions: 22`).
### Findings
none
### Done-when
- All 6 Done-when items remain met (verified in Round 1 and re-checked read-only at `ca05e186` after `8f50c00`
  landed on `main`; updated `docs/features/reports/M0.11.md` passes <= 120-col and backtick checks).
### Observations
none
### Not reviewed
- Direct Postgres `SELECT` queries (port-forward closed after post-deploy checks) and `make check-task` (runs on
  main after `make land`).
