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

## 3a. Deliberate departures from `analyze_hypotheses.py` (M4.60)
Not defects the port missed — parity the port gave up on purpose (external review 2026-12-16; ANALYTICS.md §12
item 7): the p values are two-sided Student's t with `n − 2` df instead of the normal approximation through
`erfc`; the Quenouille effective n is capped at n; H4 is one pre-specified predictor (the trailing 3-week mean
of the high aerobic load at lag 1) instead of a 1-10 lag minimum-p scan; and H2b/H10 test sleep duration
(`sleep_s` / 3600) instead of Garmin's HRV-derived sleep score. The goldens move with these; the tests record
the new values.

## 4. The archive
`$POC_DIR/data/garmin/`: `metrics/<endpoint>/<YYYY-MM-DD>.json` (20 endpoints × 3,438 days, 2017-06-21 →
2026-11-18, ~453 MB), `metrics/{user_profile,devices,personal_records,gear}.json`,
`activities/<id>.zip` + `<id>_meta.json` (~1,490 activities, ~114 MB) and derived `<id>.csv` (not imported);
`data/fitindex/*.csv` (scale and tape). Import and export rules: [../infra/DATA.md](../infra/DATA.md).
