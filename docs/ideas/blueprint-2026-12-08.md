# Autonomics blueprint (2026-12-08)

> Verbatim copy of the architectural blueprint the user provided when the project started. Never edit it: it is the
> record of the original intent. Decisions that refine or change it are recorded in `docs/PROJECT.md`,
> `docs/ROADMAP.md`, `docs/architecture/` and `docs/features/DECISIONS.md`. This folder is exempt from the Markdown
> width check because it is verbatim.

---

```python?code_reference&code_event_index=1
print(5040 / 60)
print(round(4357 / 60, 1))
print(round(3343 / 60, 1))

```

```text?code_stdout&code_event_index=1
84.0
72.6
55.7

```

Using **Autonomics** as the working name (easy to rename before repo init), here is the locked architectural blueprint incorporating your answers and the LetUsCook operational model.

## System Topology (LetUsCook Pattern, Single-User)

| Component | Stack / Implementation | Responsibility |
| :--- | :--- | :--- |
| **Core API + SPA** | `.NET 11` Web API + React 19 / TypeScript / Tailwind CSS 4 (`src/Autonomics`) | Serves the SPA, REST `/api/**`, Garmin re-auth + sync endpoints, FitIndex CSV uploads, and metric reprocessing; single `NpgsqlDataSource` shared across EF Core and raw Npgsql queries |
| **Shared Libraries** | `Autonomics.Models`, `Autonomics.Garmin`, `Autonomics.Analytics`, `Autonomics.Storage`, `Autonomics.ServiceDefaults` | Wire DTOs (`wireContract.json` reflection-locked to TS), pure C# Garmin SSO/API + FIT extractor, Readiness Throttle & progress calculators, blob store, OTEL + `/health` `/livez` `/readyz` |
| **Sync Trigger** | k3s `CronJob` (every $N$ hours) | Calls `POST /api/sync/garmin` with `X-Autonomics-Token` (guarded by `ApiTokenMiddleware` on mutating/internal routes, mirroring LetUsCook); exits cleanly if auth is expired so it never hammers Garmin SSO |
| **CLI Tooling** | `tools/Autonomics.Seeder` (Generic Host) | `make db-seed` / `db-sync` and `blob-seed` / `blob-sync` with counted progress, before/after delta tables, and fixed-point round-trip tests; seeds local Rancher Desktop dev directly from `FitnessHealth/data/` |
| **Backup Job** | k3s `CronJob` (nightly) | `pg_dump -Fc` of both databases to the `prodserver.Home` HDD with 14-day retention and a tested `make db-restore` runbook from Day 1[cite: 35, 36, 38, 40] |

## Pure C# Garmin Auth, Token Lifecycle & Re-Auth Flow

Because unofficial C# Garmin Connect wrappers break frequently whenever Garmin changes SSO headers or Cloudflare rules—and exact current NuGet health needs live verification before pulling a dependency—the safest pure-C# path is a small, self-contained `Autonomics.Garmin` client porting `garth`'s OAuth1 + OAuth2 exchange directly over `HttpClient` + `CookieContainer`, paired with Garmin's official C# FIT SDK (verify current official NuGet package ID before wiring).

* **Token Storage:** Persist OAuth1 token/secret, OAuth2 access/refresh tokens, expiry timestamps, and `auth_status` (`Connected` | `Expired` | `MfaPending` | `Failed`) in a single-row `garmin_auth_state` table, encrypted at rest using ASP.NET Core Data Protection keys mounted from a k8s Secret / PV.
* **Cron Failure Handling:** When `POST /api/sync/garmin` cannot refresh the OAuth2 token (or receives `401`/`403` from Garmin), it flips `auth_status = Expired`, records `last_error` in `sync_runs`, and short-circuits subsequent cron ticks until you re-authenticate—preventing repeated failed logins from triggering a Cloudflare IP block.
* **Interactive UI Re-Auth:** The SPA checks `GET /api/sync/status` on load and renders a top warning banner whenever `auth_status != Connected` (all existing local data remains browsable). Clicking the banner opens a re-auth modal:
  1. `POST /api/auth/garmin/login` accepts email/password (never persisted to DB), runs the SSO ticket step, and either stores fresh tokens immediately or caches the in-flight `HttpClient`/CSRF state in an in-memory `ConcurrentDictionary` with a 5-minute TTL and returns `{ mfaRequired: true, challengeId }`.
  2. `POST /api/auth/garmin/mfa` submits `{ challengeId, code }`, completes the OAuth1 → OAuth2 exchange, saves encrypted tokens, flips `auth_status = Connected`, clears the banner, and kicks off an immediate catch-up sync.

## Dual-Layer Postgres Schema (Immutable Source + Recomputable Projections)

`dbmate` owns all DDL under `db/migrations` and `db/blobs/migrations`; EF Core maps onto existing tables and never owns migrations[cite: 38, 40].

* **Main DB (`autonomics`) — Raw Landing Layer:**
  * `garmin_daily_raw (date, endpoint, payload jsonb, fetched_at)` — stores all 20 daily endpoints verbatim; sync always re-fetches and upserts a rolling trailing window (e.g., last 7 days) to fix `export_garmin.py`'s frozen-partial-day bug (such as `2026-10-26` freezing at 66 steps / 1 kcal active).
  * `garmin_activity_raw (activity_id, meta jsonb, fit_sha256, fetched_at)` — immutable Garmin metadata JSON plus hash link to the binary `.zip`.
  * `fitindex_uploads (id, kind, filename, raw_csv text, uploaded_at)` — stores uploaded Smart Scale and Body Tape CSVs verbatim for full reprocessing.
* **Main DB (`autonomics`) — Normalized & Derived Layer:**
  * `daily_wellness` — flattened daily cardiovascular, sleep, HRV, load, and body-comp columns with explicit unit normalization (fixing `recoveryTime` returned by Garmin in minutes—e.g. `5040.0` = `84.0` hours—not hours).
  * `body_measurements` — timestamped FitIndex scale and tape readings so multiple weigh-ins on the same day are preserved rather than silently dropped.
  * `activities` & `strength_sets` — normalized activity metadata merged with scalar metrics extracted from `.fit` files in memory (aerobic decoupling, chest-strap vs. optical HR via `device_type == 120`, and HR zone minutes computed against versioned `hr_zone_profiles` rather than hardcoded `MAX_HR = 185`); `strength_sets` normalizes `summarizedExerciseSets` into queryable exercise/set/rep/max-weight/tonnage rows.
  * `app_settings` — single-row JSON/typed config holding HR zone history, Readiness Throttle thresholds, and run-classification rules (replacing brittle name-substring matching that dumped 21–25 km trail long runs into "Other Runs").
* **Blob DB (`autonomics-blobs`, separate droppable DB):**
  * `activity_fit_blobs (activity_id, sha256, zip_bytes bytea, created_at)` — stores raw `.zip`/`.fit` archives outside the main DB without storing 1Hz time-series rows in Postgres; `POST /api/reprocess` streams blobs through the C# FIT decoder in memory and re-projects `activities` and `daily_wellness` cleanly without touching Garmin's API[cite: 2, 3, 4, 5, 6, 26, 40].

## Readiness Throttle — Data Calibration Warning & Design

Looking at `progress_report_2026-11-18.md`, naive textbook cutoffs will misfire on your physiology. Across those 97 days (`2026-08-14` → `2026-11-18`), your average Sleep Score is **57/100** and average Training Readiness is **25/100** (frequently dropping to 1–30 after normal productive sessions because Garmin assigns 40–84h recovery times), while your 7-day HRV average shifted sharply from 65–75 ms (`BALANCED`) in September down to 50–54 ms (`LOW` / `UNBALANCED`) throughout October and November[cite: 26]. Standard cutoffs like "Sleep < 70" or "Readiness < 50" would lock the UI in permanent Condition Red.

* **Baseline-Relative Rules Engine:** Model the Readiness Throttle in `Autonomics.Analytics` as a transparent, configurable ruleset in `app_settings` evaluating all three inputs relative to your own rolling baselines (e.g., HRV 7d avg vs. 28/60d baseline and `hrv_status`, 3–7d rolling Sleep Score vs. personal floor, and Training Readiness floor/trend) rather than hardcoding static numbers.
* **UI Presentation:** Place a top-level **Readiness Throttle Card** at the top of the dashboard showing:
  * Current state (**Condition Green** vs. **Condition Red**) and its explicit session directive (Green: Z4/Z5 cleared + 100% strength volume; Red: Z1/Z2 cardio only + cut working sets ~30% e.g. 3→2 sets while maintaining heavy working weights).
  * Per-signal breakdown (HRV 7d vs. baseline, Sleep Score, Readiness) showing exactly which indicator triggered the throttle.
  * Historical Green/Red strip overlaid on the wellness timeline so you can backtest threshold tweaks against August–November (confirming September productive load stays Green while October's real autonomic trough flips Red).

## v1 Scope & Build Order

Following LetUsCook's deliberate build order (schema + seed → UX against real seeded data → live Garmin sync → tests/ops)[cite: 35]:

1. **M0 — Foundation & Seeder:** Repo structure, `docs/` (`PROJECT.md`, `ROADMAP.md`, `DATA-MODEL.md`, `API.md`), dbmate migrations for both DBs, and `Autonomics.Seeder` importing the existing `FitnessHealth/data/` archive + FitIndex CSVs into local Rancher Desktop Postgres.
2. **M1 — v1 Analytics & Report UX (Interactive `export_progress.py` Replacement):**
   * **Top status bar:** Garmin sync status + expired-token banner with click-to-reauth modal + FitIndex CSV upload button (scale + tape, triggers immediate re-projection).
   * **Readiness Throttle hero:** Today's Green/Red directive, contributing signal breakdown, and configurable rule thresholds in Settings.
   * **Executive & Weekly Rollups:** Date-range selector (default 60–90d), key summary cards, weekly table (`VO2 Max`, `HRV`, `RHR`, `Sleep`, `Readiness`, `Run km`, `Strength`, `Total Load`).
   * **Like-for-Like Run Comparisons:** Bucketed tables (Threshold, Intervals, Long Runs Z2, Base/Recovery, Trail) preserving the effort-matched peak-split verdict for hard sessions vs. steady-state pace/HR/power (`W/bpm`) for easy/long sessions.
   * **Strength Progression by Routine:** Session tonnage + per-exercise max-weight matrix across `Full Body A` / `Full Body B` (with outlier-safe deltas rather than naive latest-minus-first when a session logs a bad unit like the `77.0 kg` split-squat entry on `09-01`).
   * **Daily Wellness & Body Composition:** Interactive charts + filterable daily tables (VO2/ACWR, Load Balance, HRV/Recovery, Sleep Architecture, Vitals, Smart Scale + Tape progression)[cite: 4, 26].
3. **M2 — Pure C# Garmin Sync, `.fit` Reprocessing & k3s Cron:** `Autonomics.Garmin` SSO/MFA/API client, `Dynastream`/official FIT scalar extractor, `POST /api/sync/garmin` (rolling 7-day daily upsert + incremental activities), `POST /api/reprocess`, k3s `CronJob` manifest, and nightly `pg_dump` backup `CronJob`.
4. **M3 — Quality & Ops:** Unit + `WebApplicationFactory` component tests, `wireContract.json` C#↔TS lock, post-deploy `skaffold verify` E2E job, and OTEL/Grafana sync-health alerts.
5. **Backlog (Post-v1):**
   * Manual context annotations (illness, travel, fasts, sleep disruption, manual workout-type overrides) overlaid on charts.
   * Deep `.fit` telemetry inspector (cardiac drift curves, grade-adjusted pace, strap vs. optical HR block diagnostics).
   * Live statistical hypothesis engine (pure C# port of `analyze_hypotheses.py`: first-differencing, Newey-West HAC, Quenouille $n_{\text{eff}}$, Benjamini-Hochberg FDR)[cite: 16].
   * Goal/cut tracker (weight trend vs. 73–75 kg target and 60.0 kg lean-mass floor)[cite: 1, 28].
   * External export / Google Drive sync.
