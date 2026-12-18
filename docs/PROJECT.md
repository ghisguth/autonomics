# Autonomics — Project Specification

The source of truth for **what** we build. The order lives in [ROADMAP.md](ROADMAP.md) and the registry
(`docs/features/registry.yaml`, `make status`); **how** lives in [architecture/](architecture/). The original blueprint
is kept verbatim in [ideas/blueprint-2026-12-08.md](ideas/blueprint-2026-12-08.md); where this file refines it, this
file wins.

## 1. Product vision
One person trains for health and longevity — running first, strength to keep muscle with age, swimming new — and has
years of Garmin data plus smart-scale and tape-measure history. Autonomics keeps all of it in one place, verbatim,
syncs new data on its own, and answers the questions a training day starts with: *should I go hard today, am I
actually improving at the same workouts, is my strength progressing, where is my body composition heading?* It
replaces a set of Python scripts that wrote a 3,000-line Markdown report on demand with an always-current, interactive
app whose every number can be traced back to the raw payload it came from.

## 2. Principles and constraints
1. **Raw data is sacred.** Every Garmin payload, FIT archive and FitIndex CSV is stored verbatim; derived tables are
   projections that can be dropped and rebuilt (`POST /api/reprocess`). A parser bug is fixed by re-projecting, never
   by re-downloading.
2. **Baselines over textbooks.** Verdicts compare the user with their own rolling history (HRV vs. a 28/60-day
   baseline), not with population cutoffs that would read "red" every day for this athlete.
3. **Transparent rules.** Thresholds, HR zones and run-classification rules are data (`app_settings`,
   `hr_zone_profiles`), visible and editable in Settings, versioned where history matters.
4. **Never hammer Garmin.** Scheduled syncs stop when authentication expires and wait for the user; the password is
   only ever used to obtain new tokens and is never stored.
5. **Private by construction.** Single user, LAN-only deployment, no personal data in git (the archive and samples are
   handled per [infra/DATA.md](infra/DATA.md)), secrets only in k8s Secrets.
6. **Same engineering bar as LetUsCook.** Strict C# analyzers and formatting, strict Python tooling, three test tiers,
   declarative k8s, dbmate-owned schema, the agent workflow in [features/README.md](features/README.md).
7. **Fast first, strict later.** v1 ships working code with basic tests on both clusters; full strictness (every test
   tier mandatory, new tests failing at BASE for C#) switches on in M3.

## 3. User and devices
- **The owner** — the only user. Runner (comfortable long runs in zone 3, threshold/interval sessions, trail long runs),
  two full-body strength routines, occasional swimming and cycling. Personal targets (weight band, lean-mass floor,
  max heart rate) are settings, not code.
- **Devices and sources** — Garmin watch (optical HR) and chest strap, Garmin Connect (daily wellness, activities, FIT
  files), FitIndex smart scale (weight, body fat, muscle, water, …) and FitIndex body tape (circumferences), both
  exported as CSV.
- **Clients** — the SPA in a desktop browser on the LAN; usable on a phone browser. No native app.

## 4. Feature catalog
Feature ids are stable; the registry tasks that build them name them in their notes.

### v1 — M0 Foundation & seeder
- **F-001 Repository and workflow** — layout, configs, agent workflow, registry, checks. *(bootstrap)*
- **F-002 Stub services** — API, SPA, CronJobs, Postgres, migrations, backups deployable on both clusters. *(bootstrap)*
- **F-003 Raw landing schema** — tables for daily Garmin payloads, activity metadata, profile payloads, FitIndex
  uploads, FIT blobs.
- **F-004 Archive import/export** — `make data-import` from the POC archive, `make data-export` back to it.
- **F-005 Seeder** — `db-seed`/`blob-seed` load the archive with counted progress and before/after tables;
  `db-sync`/`blob-sync` write the database back to files as a fixed point.
- **F-006 Samples and privacy** — scrubbed sample payloads for tests and the mock; a PII check on committed data.
- **F-007 Backups and restore** — nightly production dumps of both databases, 14-day retention, a rehearsed restore.

### v1 — M1 Analytics and report UX (the interactive replacement of `export_progress.py`)
- **F-101 Daily wellness projection** — one row per day: cardiovascular, recovery, sleep, load, activity, energy
  (unit-normalised: Garmin `recoveryTime` is minutes).
- **F-102 Body measurements** — every timestamped scale and tape reading, several per day allowed; FitIndex CSV upload
  in the UI triggers re-projection.
- **F-103 Activity projection** — activities with FIT-derived scalars (HR zones against the zone profile in force on
  that date, aerobic decoupling, strap vs. optical HR, fastest 1 km / 5 km, power, W/bpm) and normalised strength sets
  (exercise, sets, reps, max weight, tonnage).
- **F-104 Settings** — HR zone profiles (versioned), Readiness Throttle thresholds, run-classification rules, personal
  targets.
- **F-105 Run classification** — rule-based workout types (threshold, intervals, VO2 max, sprint, long run Z2, base /
  recovery, trail, other) replacing name substrings.
- **F-106 Executive summary and weekly rollups** — date-range selector (default 60–90 days), key cards, weekly table
  (VO2 max, HRV, RHR, sleep, readiness, run km, strength sessions, total load).
- **F-107 Like-for-like run comparisons** — per workout type; hard sessions judged on the effort-matched peak (fastest
  split, max HR, Z4 dose), easy/long ones on steady-state pace, HR and power.
- **F-108 Strength progression** — per routine (Full Body A / B): session tonnage and a per-exercise max-weight matrix
  with outlier-safe deltas (a mis-logged unit does not become "progress").
- **F-109 Readiness Throttle** — today's Condition Green / Red with its directive (Green: Z4/Z5 cleared, full strength
  volume, and after a short night, a falling HRV or an HRV average under the optional interval floor Green holds
  intervals; Red: Z1/Z2 only, ~30% fewer working sets at the same weights), the per-signal breakdown (HRV 7d vs.
  baseline, sleep, readiness, short sleep, HRV falling), and a historical strip for backtesting thresholds.
- **F-110 Wellness and body charts** — VO2/ACWR, load balance, HRV/recovery, sleep architecture, vitals, scale and tape
  progression, each with a filterable daily table.
- **F-111 App shell** — layout, tokens, status bar (sync status, re-auth banner, FitIndex upload), routing, API client,
  wire contract.
- **F-112 POC parity** — a check that the new numbers agree with the POC report for a fixed period.

### v1 — M2 Garmin sync, reprocess and cron
- **F-201 Mock Garmin** — local stand-in for Garmin SSO, OAuth, MFA, Connect endpoints and FIT downloads.
- **F-202 Garmin auth** — DI-OAuth2 access and refresh tokens (reference: `garminconnect` 0.3.3, not `garth`),
  encrypted at rest; the initial login is a pluggable provider whose implementation the M2.1 spike decides (a manual
  token import in the re-auth modal is an option the spike decides); status machine
  `Connected | Expired | MfaPending | Failed`.
- **F-203 Garmin Connect client** — the 20 daily endpoints, activity list and FIT download, profile endpoints.
- **F-204 Sync** — scheduled (Pacific time, quiet 23:00–05:00) and on demand; rolling re-fetch window for daily data,
  incremental activities, `sync_runs` history, short-circuit when auth is not `Connected`.
- **F-205 Re-auth UX** — banner, login + MFA modal, "Sync now".
- **F-206 Reprocess** — rebuild every projection from raw tables and FIT blobs without calling Garmin.

### v1 — M3 Quality and ops
- **F-301 Full strictness** — every test tier mandatory; new C# tests must fail at BASE.
- **F-302 Test coverage** — component tests for every endpoint, API golden snapshots, the end-to-end suite.
- **F-303 Observability** — sync metrics, a Grafana dashboard, alerts on expired auth and stale data.

### Post-v1 backlog (M4)
- **F-401 Context annotations** — illness, travel, fasts, sleep disruption, manual workout-type overrides on charts.
- **F-402 FIT telemetry inspector** — cardiac drift, grade-adjusted pace, strap vs. optical diagnostics; the detail
  drawer slice is the activity read API (M4.2) and the drawer (M4.47).
- **F-403 Hypothesis engine** — a C# port of `analyze_hypotheses.py` (first-differencing, Newey-West HAC, effective
  sample size, Benjamini-Hochberg FDR).
- **F-404 Goal and cut tracker** — weight trend against the target band and the lean-mass floor.
- **F-405 Export** — files or Google Drive. The Markdown download and copy of the range exist (header button,
  `GET /api/export/markdown`); F-405 is the later destinations (M4.5).

## 5. Cross-cutting requirements
- **Time**: all day boundaries are the user's local calendar days as Garmin reports them, in the
  configured zone (`Calendar:TimeZone`); CronJob schedules carry their own `timeZone`, set to the same zone per
  deployment; code takes time from `TimeProvider`. The app's "today" — the throttle card, the export's Today, every
  range end and the picker's last day — is the current day: today in that zone, or the next day once
  `garmin_daily_raw` holds a row dated exactly that next day, so an eastward trip does not lag a day all morning.
- **Units**: SI internally (kg, m, s, ms, bpm, W); display formats per metric (pace min/km, durations h:mm).
- **Traceability**: every derived row knows its source (raw table key, FIT sha256) and the projection version.
- **Availability**: a sync or Garmin outage never blocks browsing existing data.
- **Accessibility**: charts have accessible summaries; colours come from tokens in both themes.

## 6. Out of scope (for now)
Multiple users or accounts, public internet exposure, native mobile apps, writing data back to Garmin, nutrition
tracking (LetUsCook covers food), medical advice.

## 7. Glossary
- **Raw layer** — verbatim payloads (`garmin_daily_raw`, `garmin_activity_raw`, `garmin_profile_raw`,
  `fitindex_uploads`, `activity_fit_blobs`).
- **Projection** — a derived table rebuilt from the raw layer by a versioned projector.
- **Readiness Throttle** — the daily Green/Red training directive from baseline-relative rules.
- **ACWR** — acute:chronic workload ratio, from Garmin training status.
- **Effort-matched peak** — comparing hard sessions on their hardest comparable portion, not the session average.
- **POC** — the Python proof of concept this project replaces; its checkout is `POC_DIR`.
