# M2.11 — falsifier

## Round 1 — d235aa47 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** NO-GO
**Experiment:** I cross-checked the brief's predicates and every number in the claim against
`docs/features/runs/M2.11/*`, `docs/infra/DEPLOY.md`, `registry.yaml`, and the codebase; I expected zero `manual` runs,
saved proof of `counts = {}` and `expired` auth status, and no sync between the reprocess hashes; instead I found 7
`manual` runs inside Dec 11–17, missing saved evidence for `counts = {}` / `expired` / reprocess JSON / `projected_at`
timestamps, and sync `#117` running between `before-hashes.txt` and `after-hashes.txt`.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Parsed `sync-runs.txt` for `trigger='manual'` in `2026-12-11..2026-12-17` and checked `SyncController.cs:65` | Done-when 1 | escaped: 7 `manual` ("Sync now") runs occurred in the week (`#29`, `#32` skipped `CoolingDown`, `#43`, `#51`, `#64`, `#73`, `#86`) plus `#105` on Dec 18; brief §1, Amendment 2, and the 2026-12-18 registry note still say no `manual` / Sync now run |
| E2 | Checked `sync-runs.txt` query output and `docs/features/runs/M2.11/*` for `counts = {}` on `#113`–`#115`, `expired` from `/api/auth/garmin/status`, reprocess response JSON, and `daily_wellness` `projected_at` timestamps | Done-when 1 | escaped: `sync-runs.txt` only shows blank `requests` (`counts->'requests'`), not `counts = {}`; both saved status snapshots show `connected`, not `expired`; the reprocess response JSON and `projected_at` breakdown timestamps are not saved in the run dir |
| E3 | Compared timestamps of `before-hashes.txt` (`16:58:15Z`), `#117` (`17:00:00Z`–`17:00:55Z`), and `after-hashes.txt` (`17:01:40Z`), and checked distinct `projected_at` counts | Done-when 1 | escaped: `#117` ran between the before- and after-hashes (brief asks for no sync in between); all four MD5 hashes match, but `daily_wellness` stayed at `2` distinct `projected_at` instead of collapsing to `1` |
| E4 | Cross-checked all 117 rows of `api-sync-runs.tsv` vs `sync-runs.txt`, tick times, ID contiguity `1..117`, request/duration stats, `daily-raw-counts.txt`, `k8s-cronjobs.txt`, and `M2.25` in `registry.yaml` | Done-when 1 | caught: 0 API/DB mismatches, 70/70 scheduled ticks fired on exact schedule (69 `succeeded`, `#31` `failed` tracked by `M2.25`, `#33` recovered), 19–20 daily raw rows every day Dec 09–19, requests min/median/max `20/46/154`, exact API durations `50.606/54.417/175.126 s`, `#15` and `#116` windows/counts match |
| E5 | Checked `docs/infra/DEPLOY.md` diff against `garmin_auth_state` migration (`20261209000600_garmin_auth_state.sql`), `GarminSessionService.cs:41,324`, `ReauthBanner.tsx:42`, `$AUTONOMICS_PROD_CONTEXT`, and scanned all files against `resources/redact.json` and PII patterns | fix: docs/infra/DEPLOY.md:160 | caught: SQL columns, CHECK values, `Rejected` reason, banner substring, and `$AUTONOMICS_PROD_CONTEXT` match; max line length 119; zero PII, tokens, emails, home paths, GPS coords, or `redact.json` hits |

### Findings
1. 7 `manual` ("Sync now") runs occurred inside the week 2026-12-11 to 2026-12-17 (`#29`, `#32` skipped
   `CoolingDown`, `#43`, `#51`, `#64`, `#73`, `#86`; plus `#105` on Dec 18) — `.venv/bin/python` parse of
   `docs/features/runs/M2.11/sync-runs.txt` and `src/Autonomics/Controllers/SyncController.cs:65` — contradicts brief
   §1 ("No `manual` run and no login inside the week"), Amendment 2 ("no Sync now and no login"), and the 2026-12-18
   registry note. None of them rescued a missed tick (`#32` was skipped by cool-down and `#33` recovered cleanly), so
   the smallest fix is an explicit user/architect decision recorded on `M2.11` (or Amendment 4 to the brief) waiving
   the 7 manual runs and stating whether a finding row is needed — or else a new clean 7-day window.
2. Three claimed drill/reprocess facts lack verbatim backing under `docs/features/runs/M2.11/`: (a) `counts = {}` on
   `#113`–`#115` is not proven by `sync-runs.txt` (it only projected `counts->'requests'`, which is blank for `NULL`,
   `{}`, or any object without `requests`); (b) no saved `/api/auth/garmin/status` output shows `expired`
   (`before-hashes.txt` and `after-hashes.txt` both show `connected`); (c) the `POST /api/reprocess {}` JSON response
   and the `daily_wellness` `projected_at` breakdown (`3467` at `16:58:35.551221+00`, `2` at `17:00:55.238705+00`) are
   not saved in the run dir — smallest fix: save read-only `SELECT id, counts FROM sync_runs WHERE id IN (113,114,115)`,
   the `projected_at` group-by query output, and the user's reprocess response JSON under `docs/features/runs/M2.11/`,
   and state explicitly if no `expired` GET snapshot was captured before re-auth.
3. The reprocess before/after hash pair straddles scheduled sync `#117`: `before-hashes.txt` (`2026-12-19T16:58:15Z`)
   precedes `#117` (`17:00:00Z`–`17:00:55Z`) and `after-hashes.txt` (`17:01:40Z`) follows it, contradicting the brief's
   "no sync in between" (after 09:00 finished, before 12:00) and leaving `daily_wellness` at `2` distinct
   `projected_at` values — smallest fix: either take a clean before-hash, user `POST /api/reprocess {}`, and after-hash
   between ticks (no sync in between) so all four tables have distinct `projected_at = 1`, or record an explicit
   waiver/amendment noting `#117` ran in between with identical MD5 hashes minus `projected_at`.

### Outside the change
none

### Done-when
- The four report sections above hold real output, with the dates of the week named — NOT met: 7 `manual` runs inside
  Dec 11–17 lack a waiver (Finding 1); `counts = {}`, `expired` status, reprocess JSON, and `projected_at` timestamps
  are not saved in `docs/features/runs/M2.11/` (Finding 2); before/after hashes straddle `#117` (Finding 3); report
  file itself is pending `make end-task`.
- Any finding (a failed tick, a missing day, a doc that disagrees) is a new row through `tools/arg.py add`, cited in
  the report — pending: `#31` is already tracked by `M2.25` (done); the manual-run / no-sync-in-between /
  missing-capture items need resolution before the report cites them.
- `make check` then `make check-task` green (docs only) — pending: `make check-task` runs after GO.

### Observations
- The report (when written) must name the build each run ran on per Amendment 2 and the 2026-12-18 registry note,
  plus the 2026-12-12 `09:05 PT` Postgres restart window. Note the request-count jump in `sync-runs.txt` from `46`
  (`#74`, Dec 15 `09:00 PT`) to `49` (`#75`, Dec 15 `12:00 PT`) and `146` (`#70`, Dec 15 `05:30 PT`) to `154`
  (`#81`, Dec 16 `05:30 PT`), which brackets the day-5 deploy (`5bb680d`).
- Duration median for the 70 week `schedule` runs: exact `api-sync-runs.tsv` timestamps give `54.417 s` (rounds to
  `54.4 s`, matching the claim), while the 0.1 s rounded `dur_s` column in `sync-runs.txt` gives `54.45 s` (midpoint
  of `54.4` and `54.5`).
- Run `#17` (`2026-12-10 12:00:01 PT`, `failed`, `Cancelled`, 29 requests) happened on day 0 on the pre-deploy build
  (recorded in `day0.md`) and did not recur during Dec 11–17.
- `kubectl --context="$AUTONOMICS_PROD_CONTEXT" -n autonomics-storage exec deploy/postgres -- psql -U postgres`
  matches `docs/infra/SECRETS.md:45` and `deploy/scripts/sync-e2e.sh:32` (Unix socket trust auth).

### Not reviewed
- `docs/features/reports/M2.11.md` (does not exist yet; created after GO for `make end-task`).
- Live production state (read-only evidence files only, per instructions; did not access production or call Garmin).
- `make check` / `make check-task` (not re-run; `make check-task` runs after falsifier GO).

## Round 2 — b0e9a34a (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I re-ran the Round 1 checks against `b0e9a34a` and the six new saved files in
`docs/features/runs/M2.11/`; I expected the owner waiver on `M2.11`, verbatim `counts = {}` / reprocess JSON /
`projected_at` proof, and a clean reprocess hash pair collapsing all four tables to `distinct projected_at = 1`;
every check passed with zero PII hits.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Inspected `git diff d235aa47..b0e9a34a` for `registry.yaml` commit `b0e9a34a` and confirmed no code or `DEPLOY.md` changes since Round 1 | Done-when 1 | caught: `b0e9a34a` records the owner's waiver of the 7 `manual` runs in Dec 11–17 (`#29`, `#32`, `#43`, `#51`, `#64`, `#73`, `#86`; plus `#105` Dec 18); only `registry.yaml` and `B015.md` changed since `d235aa47` |
| E2 | Read and verified `drill-counts.txt`, `reprocess-response.txt`, `projected-at.txt`, and `recovery-30-35.txt` against `sync-runs.txt` and `clean-after-hashes.txt` | Done-when 1 | caught: `#113`–`#115` have `counts = {}` and empty `req`; reprocess JSON matches all row counts (`3469`, `759`, `1510`); all 4 tables share `2026-12-19 18:16:45.881479+00`; `recovery-30-35.txt` matches `sync-runs.txt` 6/6 rows |
| E3 | Compared `clean-before-hashes.txt` (`17:05:40Z`), `projected-at.txt` (`18:16:45.881479+00`), and `clean-after-hashes.txt` (`18:19:26Z`), plus `nextScheduledSyncAt` | Done-when 1 | caught: both snapshots report `nextScheduledSyncAt = 2026-12-19T20:00:00+00:00` (no tick in between); all 4 MD5 hashes and counts match Round 1 and each other, and all 4 tables collapsed to `distinct projected_at = 1` |
| E4 | Scanned all 6 new files against email/token/path/GPS/prod-context regexes and `resources/redact.json` | fix: docs/infra/DEPLOY.md:160 | caught: zero PII, token, email, home path, GPS, hardcoded context, or `redact.json` hits across all 6 new files; `DEPLOY.md` unchanged since Round 1's verified diff |

### Findings
none

### Outside the change
none

### Done-when
- The four report sections above hold real output, with the dates of the week named — pending: report file
  `docs/features/reports/M2.11.md` is written for `make end-task` (all underlying evidence is now saved and verified:
  owner waiver in `b0e9a34a`, `drill-counts.txt`, `reprocess-response.txt`, `projected-at.txt`, `recovery-30-35.txt`,
  `clean-before-hashes.txt`, `clean-after-hashes.txt`; note honestly that no live `expired` GET snapshot was captured
  before re-auth).
- Any finding (a failed tick, a missing day, a doc that disagrees) is a new row through `tools/arg.py add`, cited in
  the report — met: `#31` is tracked by `M2.25` (done), and the owner waived the 7 manual runs in `b0e9a34a` (report
  to cite `M2.25`, `b0e9a34a`, and list all 8 manual runs).
- `make check` then `make check-task` green (docs only) — pending: `make check-task` runs after GO.

### Observations
- The report should note explicitly that no live `/api/auth/garmin/status` returning `expired` was captured before
  re-auth (`16:54:56Z`), and rely on the owner's banner confirmation plus `drill-counts.txt` (`#113`–`#115` with
  `auth_status = 'Expired'` and `counts = {}`).
- Carry forward Round 1's report reminders: name the build each run ran on (Amendment 2 / 2026-12-18 note), the
  2026-12-12 `09:05 PT` Postgres restart window, and the Dec 15 request-count jump (`#74: 46` -> `#75: 49`).
- Duration median remains `54.417 s` from exact `api-sync-runs.tsv` timestamps (`54.4 s` rounded).

### Not reviewed
- `docs/features/reports/M2.11.md` (created after GO for `make end-task`).
- Live production state (read-only evidence files only; did not access production or call Garmin).
- `make check` / `make check-task` (runs after falsifier GO).
