# Autonomics — Porting the FitnessHealth POC

The POC checkout (`POC_DIR`) is a flat folder of Python scripts (about 5,500 lines, no tests) run by `update.sh`. This
page maps each script to its Autonomics home and lists the POC defects the port must not carry. Read the POC source
when a brief ports behaviour; cite `script.py:line`.

## 1. The POC pipeline (`update.sh`)
1. `export_garmin.py` — log in (`garminconnect` 0.3.3, MFA prompt, token cache), download activity meta + ORIGINAL
   zips (last 60 days, or `--all`), profile payloads, and 20 daily endpoints per day into `data/garmin/`.
2. `convert_garmin.py` — unzip each activity, decode FIT `record_mesgs` (garmin-fit-sdk), write one CSV per activity.
3. `export_metrics.py` — flatten ~56 daily fields + FitIndex CSVs into `data/historical_metrics.json`.
4. `aggregate_metrics.py` — weekly and monthly CSVs.
5. `analyze_vo2.py` — VO2 phases into `data/vo2_trends.md`.
6. `export_progress.py --since=…` — the main product: a ~3,000-line Markdown progress report read straight from the
   raw files (it does not use steps 3–5).

## 2. Script → Autonomics

| POC script | Autonomics | Milestone |
| :-- | :-- | :-- |
| `export_garmin.py` | `Autonomics.Garmin` (auth, Connect client) + `SyncService` + CronJobs | M2 |
| `export_garmin.py` archive layout | `tools/Autonomics.Seeder` (`seed`/`sync`), `make data-import` | M0 |
| `convert_garmin.py` | FIT scalar extractor in `Autonomics.Garmin` (in memory; no CSVs) | M1 |
| `export_metrics.py` | daily wellness + body measurements projectors in `Autonomics.Analytics` | M1 |
| `aggregate_metrics.py` | weekly rollups calculator | M1 |
| `analyze_vo2.py` | VO2 trend phases for the wellness charts | M1 |
| `export_progress.py` | the read endpoints + SPA views (summary, weekly, runs, strength, wellness, body) | M1 |
| `extract_activities.py` | zone seconds + decoupling in the FIT extractor (against zone profiles) | M1 |
| `extract_strength.py` | strength sets projection + progression | M1 |
| `extract_high_intensity_runs.py`, `test_device_info.py` | `hr_source` (strap vs optical) in the FIT extractor; block diagnostics → FIT inspector | M1 / M4 |
| `analyze_hypotheses.py` | hypothesis engine (C# port) | M4 |
| `causal_fitness_analyzer*.py`, `inspect_treadmill.py`, `test_extract.py` | exploratory; not ported (ideas feed M4 items) | — |
| `data/exercise_catalog.json` (named routes) | run classification rules may reference routes | M1 |
| `data/strength_input.md`, `recommendations.md`, reports | context for briefs; not data | — |

## 3. POC defects not to carry
| Defect | Where | Autonomics rule |
| :-- | :-- | :-- |
| Partial days frozen forever (a day stuck at 66 steps, 1 kcal) | `export_garmin.py:180-205` skips existing files | rolling 7-day re-fetch window, upserts |
| `recoveryTime` stored as hours | `export_metrics.py:149` | minutes → `recovery_time_h` |
| First FitIndex reading per day only | `export_metrics.py:57,83` | every timestamped reading kept |
| First device id in training-status maps | `export_metrics.py:203,210` | primary device, recorded |
| Hard-coded `MAX_HR = 185`, fixed % bands | `extract_activities.py:17` | versioned `hr_zone_profiles` |
| Run types from name substrings | `export_progress.py:181-235` | rule list in `app_settings` |
| Weekly CSV weeks end on Monday (`W-MON`) | `aggregate_metrics.py:51` | Monday–Sunday weeks everywhere |
| `date.today()` / `datetime.now()` everywhere | all scripts | `TimeProvider` |
| Swallowed exceptions (`except: pass`) | `export_metrics.py`, `export_garmin.py` | errors surface in `sync_runs` and logs |
| FIT/FitIndex/`safe_get` code duplicated in 5 files | many | one parser per format |
| Credentials and personal data in the repo (`update.sh`, `data/`) | `update.sh` | Secret for the e-mail, password never stored, data gitignored |
| Derived CSVs next to raw files (450 MB of the 1 GB archive) | `convert_garmin.py` | decode FIT in memory, store no time series |

## 4. The archive
`$POC_DIR/data/garmin/`: `metrics/<endpoint>/<YYYY-MM-DD>.json` (20 endpoints × 3,438 days, 2017-06-21 →
2026-11-18, ~453 MB), `metrics/{user_profile,devices,personal_records,gear}.json`,
`activities/<id>.zip` + `<id>_meta.json` (~1,490 activities, ~114 MB) and derived `<id>.csv` (not imported);
`data/fitindex/*.csv` (scale and tape). Import and export rules: [../infra/DATA.md](../infra/DATA.md).

## 5. Parity check
`make parity` (`tools/poc_parity.py`) is the M1 exit's "parity check passes": it reads the POC report for the same
period (`REPORT=`, or `POC_DIR=` for `$POC_DIR/data/progress_report_2026-11-18.md`; no default; personal data, never
copied into the repository), asks the local API for the report's own `**Period:**` (`BASE_URL=`, default
`https://localhost/autonomics`, loopback hosts only, GET only) and prints every value that differs.
- **Compared**: Executive Summary against `GET /api/summary`, Weekly Summary against `GET /api/weekly` (by week start),
  Run Workout Comparison against `GET /api/runs/comparisons` (by date across all groups; group, deltas and verdict
  as values of their own) and Strength Progression against `GET /api/strength` (by routine, session position and
  exercise). The seven daily tables compare by date against `GET /api/wellness` (VO2 and Training Status, Training
  Load, HRV and Recovery, Sleep, Cardiovascular, Energy) and `GET /api/body` (Smart Scale, Tape). A report date the API
  lacks reads as all null (a dash row matches); a date only the API has is one `presence` line. A day with several
  body readings compares the **last** one (greatest `measuredLocal`, then `seq`, ANALYTICS.md §2), and the scale table's
  Fitness Age comes from `/api/wellness`. Two kinds parse the POC's own rounding: `recovery` (the POC prints Garmin's
  minutes as hours, so the report value / 60 rounded to 0.1 is compared) and `acwr` (the POC rounds to 0.1 and prints
  two decimals). A column with no API field prints as `not compared: <section> / <column> (<reason>)`, and every
  other report section (the per-activity details) as `not compared: <section> (<reason>)`. A report with weights and
  an API with no scale reading in the period is exit 2 (`make db-seed`, then `POST /api/reprocess`).
- **Outcomes**: `match` (the API value rounded half away from zero to the report's precision, or truncated for a pace
  and a `0h 24m` duration, equals it) is not printed. `rounding`: the values are within half a report unit plus half
  an API unit. `explained`: a rule in `tools/poc_parity.yaml` covers it, and the line ends with `<kind>: <why>`.
  `unexplained`: the check fails (exit 1). Exit 2 is a usage or preflight error (non-loopback host, API down, no
  report, no days with data, no HR zone profile).
- **Add an explanation** only for a cause you verified: an entry `{section, metric, key?, kind, why}` with `kind` one of
  `poc-bug`, `deliberate`, `rounding` and a `why` that cites the source (`ANALYTICS.md §6`, `export_progress.py:258`).
  No `key` covers every key of the metric, which is for rules that changed by design (run group, Z4 minutes, deltas,
  verdicts); a `delta` metric also covers `delta.<field>`. A rule that covers no difference is an
  `unused explanation` and fails the check, so stale rules are removed with the cause.
