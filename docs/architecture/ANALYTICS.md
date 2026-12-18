# Autonomics — Analytics

What `Autonomics.Analytics` computes and from which fields. Calculators are pure: rows in, rows out, no I/O, time from
`TimeProvider`. Every rule that a person might tune is data in `app_settings` or `hr_zone_profiles`, not code. The POC
behaviour each piece replaces is cited (`script.py:line` in the POC checkout); see also
[POC-PORTING.md](POC-PORTING.md).

## 1. Daily wellness projection (`garmin_daily_raw` → `daily_wellness`)
Field paths as the POC reads them (`export_metrics.py:138-235`); `[0]` means "first element when the payload is a
list", and the POC tries both shapes where Garmin returns either.

| Column | Endpoint | Path | Note |
| :-- | :-- | :-- | :-- |
| `bp_systolic`, `bp_diastolic` | `blood_pressure` | `measurementSummaries[0].systolic / diastolic` | |
| `resting_hr_bpm` | `rhr_day` | `allMetrics.metricsMap.WELLNESS_RESTING_HEART_RATE[0].value` | |
| `max_hr_bpm` | `stats_and_body` | `maxHeartRate` | |
| `spo2_avg_percent`, `spo2_lowest_percent`, `spo2_sleep_avg_percent` | `spo2` | `averageSpO2`, `lowestSpO2`, `avgSleepSpO2` | |
| `respiration_waking_avg`, `respiration_sleep_avg` | `respiration` | `avgWakingRespirationValue`, `avgSleepRespirationValue` | |
| `readiness_score` | `training_readiness` | `[0].score` | `[0]` is the entry with the greatest `timestamp`, not the first in the list |
| `recovery_time_h` | `training_readiness` | `[0].recoveryTime` | **minutes in the payload** (5040 = 84 h, 1234 = 20.6 h); the POC stored it as hours |
| `hrv_last_night_ms`, `hrv_7d_avg_ms`, `hrv_status` | `hrv` | `hrvSummary.lastNightAvg`, `.weeklyAvg`, `.status` | |
| `sleep_score` | `sleep` | `dailySleepDTO.sleepScores.overall.value` | |
| `sleep_s` | `sleep` | `dailySleepDTO.sleepTimeSeconds` | |
| `sleep_deep_percent`, `sleep_rem_percent` | `sleep` | `dailySleepDTO.sleepScores.deepPercentage.value`, `.remPercentage.value` | |
| `sleep_stress_avg` | `sleep` | `dailySleepDTO.avgSleepStress` | a negative value (Garmin's -1/-2 "no reading") is `null` (projector Version 3) |
| `stress_avg` | `stress` | `avgStressLevel` | rounded first; a negative value (Garmin's -1/-2 "no reading") is `null`, a real 0 stays 0 (projector Version 3) |
| `body_battery_charged`, `body_battery_drained` | `body_battery` | `[0].charged`, `[0].drained` | |
| `vo2_max` | `max_metrics` | `[0].generic.vo2MaxPreciseValue` or `generic.vo2MaxPreciseValue` | 1 decimal |
| `fitness_age` | `fitnessage` | `fitnessAge` | 1 decimal |
| `heat_acclimation_percent`, `altitude_acclimation_percent` | `max_metrics` | `[0].heatAltitudeAcclimation.heatAcclimationPercentage`, `.acclimationPercentage` | |
| `load_aerobic_low`, `load_aerobic_high`, `load_anaerobic` | `training_status` | `mostRecentTrainingLoadBalance.metricsTrainingLoadBalanceDTOMap.<device>.monthlyLoad…` | see device rule |
| `load_aerobic_low_target_min`, `_max`, `load_aerobic_high_target_min`, `_max`, `load_anaerobic_target_min`, `_max`, `load_balance_feedback` | `training_status` | `mostRecentTrainingLoadBalance.metricsTrainingLoadBalanceDTOMap.<device>.monthlyLoadAerobicLowTargetMin`, `…Max`, `monthlyLoadAerobicHighTarget…`, `monthlyLoadAnaerobicTarget…`, `trainingBalanceFeedbackPhrase` | Garmin's monthly load-focus target range per load type; the phrase is kept as delivered (text); see device rule |
| `acute_load`, `chronic_load`, `acute_load_optimal_min`, `_max`, `acwr_status` | `training_status` | `mostRecentTrainingStatus.latestTrainingStatusData.<device>.acuteTrainingLoadDTO.dailyTrainingLoadAcute`, `.dailyTrainingLoadChronic`, `.minTrainingLoadChronic`, `.maxTrainingLoadChronic`, `.acwrStatus` | the acute-load optimal band is `[min, max]`; Garmin sends min = 0.8 and max = 1.5 times the chronic load and `acwrStatus` is `OPTIMAL` when the acute load lies inside. The stored values are used, never recomputed |
| `hrv_baseline_low_upper_ms`, `hrv_baseline_balanced_low_ms`, `hrv_baseline_balanced_upper_ms` | `hrv` | `hrvSummary.baseline.lowUpper`, `.balancedLow`, `.balancedUpper` | integer ms, rounded like the other integers; the gauge `markerValue` is not projected |
| `acwr`, `training_status`, `fitness_trend` | `training_status` | `mostRecentTrainingStatus.latestTrainingStatusData.<device>.acuteTrainingLoadDTO.dailyAcuteChronicWorkloadRatio`, `.trainingStatus`, `.fitnessTrend` | status codes 0–9, trend 1–3 (labels in `export_progress.py:24-43`) |
| `steps`, `vigorous_minutes`, `active_kcal`, `bmr_kcal` | `stats_and_body` | `totalSteps`, `vigorousIntensityMinutes`, `activeKilocalories`, `bmrKilocalories` | |
| `step_goal` | `stats_and_body` | `dailyStepGoal` | Garmin's step goal for the day (projector Version 4); `null` when the payload carries none or none that is a number |
| `hydration_ml`, `sweat_loss_ml` | `hydration` | `valueInML`, `sweatLossInML` | |

- **Device rule**: the POC takes the *first* device id in the maps (`export_metrics.py:203,210`); with two devices the
  answer depends on JSON order (and `jsonb` sorts keys). Autonomics picks one device per day for both maps: the entry
  flagged `primaryTrainingDevice`, else the one with the latest `calendarDate`, else the smallest id (among several
  flagged entries the same two tie-breaks apply), and records it in `training_device_id`.
- **Target ranges**: each field is read on its own and is `null` when its endpoint has no row, an object on the path is
  `null` or absent, the key is absent or the value is of the wrong JSON kind; a partial `hrvSummary.baseline` keeps the
  keys it has, an inverted band is stored as delivered. Devices before February 2024 have no load-balance map and no
  `acuteTrainingLoadDTO` (the twelve `training_status` range fields are `null`, status and trend still project); their
  weekly `loadTunnelMin`, `loadTunnelMax` and `weeklyTrainingLoad` are a different metric and not projected. The HRV
  baseline is `null` for the first days of an HRV history (baseline being established).
- **Numbers**: integer columns round half away from zero (Garmin sends `52.0` for whole values); a value of the wrong
  JSON kind or out of range is `null`, and a real 0 stays 0 (the POC turned a 0 into missing).
- **Missing values stay `null`**; a day exists when any endpoint has data for it (the POC keyed days on
  `stats_and_body` files only).

## 2. Body measurements (`fitindex_uploads` → `body_measurements`)
Scale CSV header:
```
Time of Measurement, Weight(kg), BMI, Body Fat(%), Fat-free Body Weight(kg), Subcutaneous Fat(%), Visceral Fat,
Body Water(%), Skeletal Muscle(%), Muscle Mass(kg), Bone Mass(kg), Protein(%), BMR(kcal), Metabolic Age, Remarks
```
The tape CSV has `Neck(cm)`, `Shoulder(cm)`, `Chest(cm)`, `Waist(cm)`, `Abdomen(cm)`, `Hip(cm)`, `L-`/`R-Biceps(cm)`,
`L-`/`R-Thigh(cm)`, `L-`/`R-Calf(cm)` and `Waist–Hip Ratio` (the dash is U+2013, an en dash). Dates are
`MM/DD/YYYY, HH:MM:SS` (local), files start with a UTF-8 BOM, `--` means missing. **Every reading is kept** with its
timestamp (the POC kept the first row per day, `export_metrics.py:57`); daily views take the last reading of the day,
trends use all of them.

- **Parser** (`FitIndexCsvParser`, pure, no time zone): strips one leading BOM, reads RFC 4180 fields (quotes, `""`, a
  quoted comma such as the timestamp's) with LF or CRLF, ignores trailing blank lines. The header must be exactly one
  kind's column set (`Weight(kg)` marks a scale, `Neck(cm)` a tape; both or neither is an error), the timestamp must
  parse as `MM/dd/yyyy, HH:mm:ss` (no date-only fallback, Kind Unspecified), a cell is `--`, empty or a decimal
  (invariant culture). An error names the line and the column, never the cell text or a file name. The POC's per-row
  swallowed exceptions and substring header detection are not ported.
- **Key**: `(kind, measured_local, seq)` with `measured_local` the timestamp *as written* (no conversion).
  Within one file, rows equal in every cell collapse into one; different readings that share a second are all kept,
  numbered `seq` 0, 1, ... in file order.
- **Overlapping uploads** (`BodyMeasurementProjector`, `Version = 2`): exports usually hold the whole history, so files
  overlap. Per kind, each file has a *span* (its first to its last reading). Files are ranked by their last reading,
  later first, then by `sha256` (ordinal), greater first; `uploaded_at` and `id` depend on insertion order and take no
  part, so the same stored files always give the same rows (API upload, db-seed after db-sync, a restore). The
  highest-ranked file whose span covers a reading decides it: present there, the reading is projected with that file's
  values and `upload_id` (the whole row, no cell merge, so a newer `--` is a `null`); absent there, it is dropped (a
  reading deleted in FitIndex disappears). A reading outside the span of every higher-ranked file comes from the
  highest-ranked older file that covers it, so a partial export cannot delete older data. The raw CSVs always stay
  stored.
  - *Consequence*: a file that ends later wins, whatever it was exported or inserted when. A deletion of the newest
    reading, or any deletion exported before a newer weigh-in, is undone by an older export that still holds it, until
    an export with a later reading arrives (it self-heals at the next normal export; equal last readings fall to the
    hash, arbitrarily). A partial export of an older range no longer overrides a later-ending full export.
  - *Spans*: the intervals of higher-ranked files are merged into disjoint closed intervals (merged only when they
    overlap or touch at the same instant, never across a gap). `fitindex_uploads.first_reading_local` and
    `last_reading_local` cache each file's span, so a projection reads and parses only the files whose span is not
    inside one merged interval of the higher-ranked spans, plus any file whose span is still `NULL` (it is parsed once
    and the columns are backfilled).
- Output is sorted by (kind, `measured_local`, `seq`); `date` is the date part; the result is a pure function of the
  stored uploads.

## 3. Activities and strength (`garmin_activity_raw` + FIT → `activities`, `strength_sets`)
- From the meta JSON (`export_progress.py:582-660`): distance, moving duration, elevation gain, average/max HR,
  average speed, power (`avgPower`, `normPower`), cadence, training load, aerobic/anaerobic training effect, VO2 max,
  respiration, fastest splits (`fastestSplit_1000`, `fastestSplit_5000`), swim fields, `summarizedExerciseSets`.
- From the FIT file: HR zone seconds **against the `hr_zone_profiles` row valid on the activity date** (the POC used
  Garmin's `hrTimeInZone_*` in the report and a hard-coded `MAX_HR = 185` with 50/60/70/80/90% bands in
  `extract_activities.py:17-90`); aerobic decoupling (pace:HR drift between halves, `extract_activities.py:92`);
  `hr_source` from device info (`device_type == 120` → strap, `extract_high_intensity_runs.py:13`).
- **Precedence** (`ActivityProjector`, `Version = 2`; the table is in DATA-MODEL.md §4). The FIT wins for values
  derived from its records: `fastest_1k_s` and `fastest_5k_s` (the meta's `fastestSplit_*` rounded to one decimal,
  away from zero, only when the FIT has none). The meta wins for session summaries: `avg_hr_bpm` and `avg_power_w`
  (the FIT session fills a missing one) and `w_per_bpm` = meta `avgPower / averageHR`, unrounded inputs, both above 0,
  two decimals (else the FIT's). FIT only: zone seconds, `zone_profile_id` (set exactly when the zones were computed,
  so `.gpx`-only, no-FIT and no-HR activities have both null even with a profile in force), `decoupling_percent` (every
  sport) and `hr_source` (no FIT: `unknown`). `max_hr_bpm`, distance, durations, load and effects are meta only; a
  missing value is `null`, never 0 (the POC's `or 0` is not ported).
- The FIT rules (`Autonomics.Garmin.Fit`, rule version 3; inputs are the file's records in order, its timer start
  and stop events and the profile in force):
  - Zone seconds: each record's HR holds until the next record or the next timer stop, whichever comes first
    (sample-and-hold, a named deviation from the POC's gap-before: it is closer to Garmin's `time_in_zone`); a
    record taken while the timer is stopped holds nothing, so a pause counts in no zone; a hold over 300 s is
    skipped. Zone n is the highest n with HR at or above its floor, below the zone 1 floor counts in none. No
    profile or no HR: zones and profile id null.
  - `hr_source`: strap when any `device_info` has `device_type` 120, else optical when a record has HR, else unknown.
  - Fastest 1 km / 5 km: records with a distance never below the running maximum; for each start the first record
    that is a length further, end time interpolated linearly; the minimum, one decimal; null when never reached.
  - Decoupling: ratio of power to HR per record with HR above 0 (speed instead unless at least 100 records carry both
    power and HR), at least 100 records, halves by record count, `(first - second) / first * 100`, two decimals, for
    every sport.
  - Session: exactly one session gives average HR, average power and `w_per_bpm` (two decimals, only when
    both averages are above 0); otherwise null.
- Strength sets: one row per `summarizedExerciseSets` entry of any activity, with `exercise` = non-empty
  subcategory, else category, else `UNKNOWN`, split on `_` and title-cased (`export_progress.py:245-282`). One unit:
  Garmin stores **grams** whatever the display unit, so kg = grams / 1000 as a `decimal`, never rounded and never
  rescaled by a guessed unit (a guess would turn a real lift into a fake one and hide it from the outlier rule, M1.10).
  `maxWeight` or `volume` that is missing, 0, negative or not a number is `null`, so a no-load entry never becomes a
  0 kg baseline. `volume_kg` is the entry's tonnage; a session's tonnage is the sum of its rows. `UNKNOWN` entries are
  kept but excluded from progression.
- **Strength set breakdown** (`GET /api/activities/{activityId}`): the FIT `set` messages of the stored zip are
  decoded at read time (no stored table, no projector change): every active set in file order, named with the SDK's
  exercise constants. The detail leaves out the `Cardio`, `UNKNOWN` and `null` category sets and the exercise
  `Unknown` (the matrix rule above), groups the rest by exercise in first-appearance order and numbers the sets from
  1. The top set of an exercise is exactly one: the greatest weight (a weighted set beats a bodyweight one), then the
  most repetitions, then the earliest. A weight of 0 or less is a bodyweight set (`weightKg` null). The zones come
  from the stored seconds and the profile the session was projected with.

## 4. Run classification (replaces name substrings)
The POC classified by activity name (`export_progress.py:181-235`: "threshold", "interval", "long" ...), which dumped
21–25 km trail long runs into "Other Runs". Autonomics evaluates an ordered rule list from
`app_settings.run_classification` while it projects `activities`, and stores the type (`workout_type`, wire names
`threshold`, `intervals`, `vo2max`, `sprint`, `longZ2`, `baseRecovery`, `trail`, `treadmill`, `other`) and the name of
the rule that gave it (`workout_rule`). Hard types (threshold, intervals, vo2max, sprint) are compared on the
effort-matched peak; the rest on steady state.
- **Which activities**: a run is `activityType.typeKey == "running"` or an `activityType.parentTypeId` of 1
  (`trail_running`, `treadmill_running`). Anything else gets null `workout_type` and `workout_rule`.
- **Treadmill first** (`ActivityProjector`, `RunClassifier`, M4.63): `typeKey == "treadmill_running"` or a FIT session
  with `SubSport.Treadmill` is `treadmill` before any user rule, with a null rule — a treadmill is a place, not a
  workout, and no rule may pull it into an outdoor type. Its decoupling stays computed by the extraction (an M4.46
  override of a mislabelled run restores it) but the projection nulls it, and its pace never enters a verdict (§5).
- **Manual override first** (`ActivityProjector`, M4.46): a run's user override (`activity_workout_overrides`,
  DATA-MODEL.md §5) wins over both the rules and the treadmill check; `workout_rule` is then `Manual override`
  (`RunClassifier.ManualOverrideRule`). Overriding a treadmill run to an outdoor type restores its decoupling, an
  override to `treadmill` keeps it hidden. A non-run ignores any override and stays without a type, and an override
  survives every reprocess and rule edit.
- **Matching**: a rule matches when every predicate it sets holds; the first match wins. A run no rule matches is
  `other` with a null rule. `typeKeys` empty means any run. Distance, duration and elevation ranges are inclusive;
  elevation per km is `elevation_gain_m / (distance_m / 1000)`; a null input (and a null or 0 distance for elevation)
  fails the predicate that needs it, it is never read as 0. `zone` + `minZoneS` needs `z<zone>_s >= minZoneS`: a run
  without FIT zones fails. `namePattern` is a .NET regex (`RegexOptions.None`, 100 ms timeout) tested against the name;
  a missing name fails and a timeout counts as no match.
- **Structured workout**: `structuredWorkout` is true when the raw meta has a non-null `workoutId`. It is not derived
  from `hasIntensityIntervals` or from `splitSummaries` (run/walk splits carry `INTERVAL_ACTIVE` without a workout).
- **Default list** (`RunClassificationSettings.Rules`, used until a PUT saves another): Sprint, VO2 max, Intervals,
  Threshold, Long run (named), Base / recovery, then `longZ2` from 18 km and `trail` for `trail_running`. Name rules
  come first because 166 of the 173 runs the POC labelled carry a structured-workout name; distance and type follow.
  Name patterns are word-bounded (`\bthreshold\b`, `intervals?`) so place names and words like "baseline" do not match.
  Long run (named) needs the words "long run" (`\blong[ -]?run\b`: "Long Run", "long-run"), so an auto-name such as
  "Long Beach Running" is not a long run by name.
- **Cadence lock** (M4.63): on an outdoor run, a FIT record with `HeartRate > cadenceLockHrBpm` and a speed of at
  least 1 m/s whose pace `1000 / speed` is slower than `cadenceLockPaceSPerKm` is the watch multiplying a stumble or
  a stopped minute into a fake effort. Such a record is treated like a missing heart rate (a break in the hold) for
  the zone seconds and the decoupling, and its held seconds (same hold and timer-stop rules) are stored in
  `activities.cadence_lock_excluded_s` (`FitActivityScalars.Version` 4). A sample below 1 m/s is never cadence lock
  (GPS drift at a light), a treadmill run is never filtered, and non-runs are untouched. The two thresholds are
  settings (`cadenceLockHrBpm` 100..250, default 162; `cadenceLockPaceSPerKm` 180..900, default 390 = 6:30/km).
- **Rule changes**: the classification is part of the projection (`ActivityProjector.Version` 3). A saved change of
  the rules or of the cadence-lock thresholds reprojects the activities during the save
  (`SettingsController.PutAsync` runs the activities reprocess when they changed), like an HR zone profile write,
  which reprojects the dates the written profile covers; `POST /api/reprocess` stays the manual path. When the
  reprocess after a stored write fails, the write stays stored and the save answers `500` (reprocess-integrity);
  the client refreshes and points to Apply to activities.

## 5. Like-for-like run comparisons
Per workout type (`workout_type` of a run, M1.7) — long Z2 per route (M4.67, below) — a table over the range (date,
distance, average pace, fastest 1 km, fastest 5 km, average HR, max HR, Z4 minutes, respiration, average power, W/bpm,
decoupling, load) and a first → latest
verdict (`GET /api/runs/comparisons`, API.md §6):

The rule the sessions matched is named once in the group header, or under each date when the group mixes rules
(`No rule matched` for Other).

- **Hard types** (`threshold`, `intervals`, `vo2max`, `sprint`, basis `peak`): judged on the peak portion, the fastest
  1 km at the max heart rate — a faster fastest split at equal or lower max HR is improvement, whatever the session
  average says (average pace mostly reflects how much easy running padded the session) —
  `export_progress.py:1040-1110`. Session-average pace and HR are reported in the deltas as context only.
- **Easy/long types** (`longZ2`, `baseRecovery`, `trail`, `other`, basis `steadyState`): steady-state pace at equal HR,
  HR at equal pace, and slower pace at a clearly lower HR or respiration.
- **Treadmill** (`treadmill`, basis `heartRate`, M4.63): kept out of the outdoor like-for-like comparisons in its own
  group — foot-pod pace never enters a verdict, so the group is never judged (`insufficientData`, no summary) and its
  pace deltas (`avgPaceSPerKm`, `fastest1kS`, `fastest5kS`) are null while the HR, Z4, respiration, power and load
  deltas still compare. The UI shows the HR, Z4 and load deltas and hides the pace figures; fewer than six treadmill
  runs give no deltas.
- **HR source flag** (M4.63, wording M4.69): a session of an `intervals`, `threshold` or `vo2max` type recorded with
  optical heart rate (`hrSource == "optical"`) carries `hrSourceFlagged: true`, a visible warning on the Runs page
  and `(no strap)` in the Markdown export; a hard session's optical HR is not peak evidence. An unknown source is
  never flagged; it keeps the `HR source unknown` marker.
- **Planned-Z2 grading** (M4.56): a `longZ2` session whose `avgHrBpm` exceeds `z2MaxAvgHrBpm` (80..220, default 130)
  or whose cadence-lock-cleaned `z4_s / 60` exceeds `z2MaxZ4Min` (0..120, default 5; 0 allows no Z4 at all) keeps its
  `longZ2` type but carries `z2ComplianceFlag`, each part naming the measured value and its limit ("planned Z2,
  avg HR 138 bpm (limit 130)", "planned Z2, Z4 12.5 min (limit 5)", or both; a limit of 0 reads `(limit 0)`) —
  a visible warning on the Runs page and a `Z2 flag` column in the Markdown export — and leaves the group: only
  compliant sessions enter the `longZ2` deltas and verdict. A null `avgHrBpm` or `z4_s` never counts as a violation,
  and the limits are graded on read, so changing them never reprocesses activities.
- **Per-route long Z2** (M4.67): the `longZ2` runs split by the user-defined route rules of
  `run_classification.routes`: the first rule whose `namePattern` matches the activity name and whose inclusive total
  elevation gain band (`minElevationGainM`..`maxElevationGainM`; a null gain fails a bounded band, both null match any
  climb) wins, and the unmatched runs stay in one unrouted group. The groups are listed with the unrouted one first and
  then the routes in rule order, each carrying its display name in `route`; each route compares only with itself and its
  own band, so a flat and a hilly long run never pollute each other's deltas or verdict. Matching happens on read, so
  changing the rules never reprocesses activities, and the raw Garmin activity name is only ever matched against, never
  shown: the API, the export and the UI carry the display name alone. The weekly digest keeps pooling every compliant
  `longZ2` session across routes.
- **Windows**: fewer than 6 eligible sessions give no deltas and the verdict `insufficientData` (two single sessions
  are not a comparison); from 6 on, the median of the first and of the last window of `max(3, N / 3)` sessions
  (3 for 6–11 sessions, `N / 3` from 12). A delta is `median(last) - median(first)` over the non-null values of each
  window, `null` when a window has none, rounded on output only. A group is always listed with all its sessions, even
  when it has no deltas.
- **Verdict** from the unrounded deltas `d` (a null delta compares false). Peak: `insufficientData` when `fastest1kS`
  is null; `improving` when `fastest1kS <= -2` and `maxHrBpm` did not rise by more than 2, or `|fastest1kS| < 2` and
  `maxHrBpm <= -3`; `regressing` when `fastest1kS >= 2` and `maxHrBpm` did not fall by more than 2, or
  `|fastest1kS| < 2` and `maxHrBpm >= 3`; else `mixed`. Steady state: `insufficientData` when `avgPaceSPerKm` is null;
  `improving` when pace `< -2` and `avgHrBpm` did not rise by more than 2, or `|pace| <= 2` and `avgHrBpm <= -2`;
  `easierAtSlowerPace` when pace `> 2`, `avgHrBpm < 2` and (`avgHrBpm <= -1` or `avgRespiration <= -1`); `regressing`
  when pace `> 2` and `avgHrBpm >= 2`, or `|pace| <= 2` and `avgHrBpm >= 3`; else `mixed`.
- **POC defects not carried**: (1) a run without FIT zone seconds has `z4Min: null`, not 0 (the POC's
  `get("Z4", 0) or 0`); (2) first/last single-session comparisons below 6 sessions (no verdict there at all now);
  (3) a hard type with null peak data stays `peak` with `insufficientData`, it is never judged on session averages;
  (4) a type with a single run is listed (the POC hid types with fewer than 2); (5) "HR at equal pace" is `improving`
  (the POC called it `mixed`).

## 6. Strength progression
`GET /api/strength` (API.md §6) groups the strength sessions of a range (`ActivityKinds.Of` is strength) by routine,
the trimmed activity name (`Strength` when empty): session tonnage and an exercise × session matrix of max weight.
- **Session numbers** sum **every** `strength_sets` row of the session, the noise categories included, so sets and reps
  equal Garmin's `totalSets`/`totalReps` (22 of 22 archive sessions) and tonnage equals the sum of the unrounded
  `volume_kg` (247,128.125 kg over 22 sessions; the POC printed 247,128 kg). Only the matrix leaves out category
  `UNKNOWN`, `CARDIO`, `REST` (case-insensitive; a null category stays) and the exercise `Unknown`.
- **Cells** are keyed by activity id. A cell's weight is the largest positive `max_weight_kg` of the session's entries
  of that exercise, its volume the sum of the positive `volume_kg`; no weight but an entry is body weight (`performed`,
  `maxWeightKg: null`), no entry is absent. Its `sets` and `reps` sum the entries' counts (`null` when none has one);
  the heaviest set's own reps are not stored, so the SPA shows the average `round(reps / sets)`, never a top set.
- **Rates**: `setsPerWeek` and `workMinutesPerWeek` (`movingS` / 60 only) divide the sessions' sums by the requested
  range's days / 7, like `sessionsPerWeek`; a session without a value, or with a moving time of 0, adds nothing,
  and none gives `null`.
- **Planned vs done** (M4.59, against `app_settings.targets`, read on the spot): `plannedSessionsPerWeek` is the
  stored `plannedStrengthSessionsPerWeek` (default 3), `plannedSessions` the range's days / 7 times it (1 decimal) and
  `compliancePercent` done over planned times 100 (1 decimal) — `0` for a range without a session, `null` only when
  nothing is planned.
- **Double-progression advice** (M4.62, against `app_settings.strength`): for each configured exercise, the latest
  session of the range whose FIT sets carry it (the names meet case-insensitively: the matrix shows the projected words
  of the Garmin constant, the FIT the SDK's), read through the zip the controller decodes for that session alone. Sets
  with no reps are ignored; on a weighted exercise (a positive `weight_kg` exists) a warm-up is a set below 80 % of
  the session's top working weight or without a weight, and on a bodyweight exercise every set with reps is working.
  Every working set at the top of the range is `addLoad`, every one two reps over it `tooLight`, else `hold` (the
  watch records no RIR, so the ≤1 RIR check stays the user's and the advice says so). `suggestedWeightKg` is the top
  plus one increment (`addLoad`) or two (`tooLight`), `null` for `hold`, a bodyweight exercise or no increment. The
  advice is `null` when the exercise is unconfigured, its session has no readable FIT zip or no working set remains.
- **Outliers**, per `(routine, exercise)` over the requested range only (storing a flag would make scoped reprocessing
  non-deterministic, and over years a real progression would sit far from the all-time median): with `n >= 3` weighted
  cells, a cell is an `outlier` when `|x - median| > max(3 * MAD, 0.35 * median)`, `MAD = median(|v - median|)`. The
  floor is needed because quantised gym plates give `MAD = 0` on most exercises (9 of 15 on Full Body A/B), and a bare
  `3 * MAD` flagged 7 real progressions on the archive; the floor keeps the unit slips (a 77.0 kg split squat among
  27 to 32 kg, lb/kg, one or two dumbbells). A candidate that recurs is progress, not a slip: when another candidate
  of the same series is within 10 % of it (`|a - b| <= 0.10 * max(a, b)`), both lose the flag, so a sustained
  step-up after a plateau (`20 x6, 30 x4`) shows as Δ 10 and a step taken in one session only, like a single session
  at a new weight, stays flagged until it recurs. A candidate at `>= 1.8x` or `<= 0.55x` the median (the lb/kg and
  dumbbell factors) keeps its flag even when it recurs, so a one-vs-two-dumbbell doubling stays a slip, and it can
  neither un-flag itself nor rescue a neighbour. A narrower range can have fewer than 3 weighted cells and so flag
  nothing.
- **Thirds**: over the `c` remaining weighted cells in session order, `c < 2` gives `null` thirds and delta; else
  `k = max(1, c / 3)` (rounded down), `first = median(first k)`, `last = median(last k)`, `delta = last - first`
  (even count: mean of the middle two), all rounded on output only (1.25 shows as 1.3).
- **POC defects not carried**: (1) `last - first` of single sessions, which turned a 77.0 kg slip into -45.3 kg; (2)
  matrix columns keyed by date, colliding for two sessions of one day; (3) each session's tonnage rounded to whole kg
  before summing.

## 7. Executive summary and weekly rollups
- **Weeks are Monday–Sunday** (the POC's report used Monday weeks, `export_progress.py:1301`, while
  `aggregate_metrics.py` used pandas `W-MON`, which *ends* weeks on Monday — that inconsistency is not carried).
- Aggregation per metric (`aggregate_metrics.py:22-41`): **mean** for RHR, HRV, stress, sleep score, readiness, body
  battery, loads; **sum** for steps, active kcal, vigorous minutes, sleep seconds; **last** for body composition, tape
  measures and VO2 max. Plus per week: run km, run sessions, strength sessions, total training load.
- Summary cards: VO2 max start → latest, average HRV, RHR, sleep score, readiness, stress, run sessions/km/time,
  strength sessions, swim sessions, total load (`export_progress.py:1349`).
- **Training block calendar** (M4.64, against `app_settings.training_calendar`): `TrainingCalendar.Resolve` maps one day
  onto the block that covers it — the 1-based week number counted from the block's first day, and that week's role from
  the block's own `waveWeeks` (default: build, build, build, deload, push, push, push, test repeating from the start).
  The summary resolves the range's last day, never the system clock: `daysUntilRetest` counts down to the block's
  optional re-test date (0 on the day, `null` once it has passed), and no block covering the day means no
  `trainingCalendar`.
- **Clipping**: a week is clipped to the requested range (the POC's first week, 2026-08-10, holds 08-14 to 08-16);
  each week reports the days it covers and how many have a daily row. Every week that overlaps the range is listed.
- **Zero versus null**: activity counts and sums are over the activities that exist (a week without runs has 0 km); a
  daily mean, sum or last value is `null` when no day has it. A null activity distance or load is skipped.
- **Activity kinds** (`ActivityKinds.Of`): a run is an activity with a stored `workout_type` (M1.7 sets it for exactly
  the runs, `other` included), else `strength` when the type key contains `strength`, a swim when it contains
  `swimming`, else other. No activity name is read. `totalLoad` sums `training_load` over all activities.
- **POC defects not carried**: (2) a sum over a week without data is `null`, not 0 (pandas `sum` gave 0 steps);
  (3) a week with activities but no daily row is still listed (the POC built weeks from daily rows only);
  (4) a VO2 max of 0 is a value, not missing (the POC's `if r["vo2_max"]`). Defect (1), `W-MON` weeks, is above.
- **Weekly digest** (`WeeklyDigest.Calculate`, computed on read from the weekly values and the run sessions the
  routes already return; nothing is stored, so the raw-first invariant does not apply): `GET /api/weekly` also
  answers `digestWeekStart` — the Monday of the digest week W, the last full week with data (`Days == 7` and not
  `WeeklyRollups.IsEmpty`), null without one — and `digest`, at most five one-sentence observations in the fixed
  order `hrv`, `restingHr`, `load`, `longRun`, `weight`, each fired alone when its signal clears its threshold
  against the baseline B, the up to 4 full weeks with data right before W (empty weeks are skipped for W and B;
  full weeks are contiguous; only the first and last week of a range are clipped). No W, or fewer than 2 B weeks:
  no observation. Thresholds compare unrounded decimals; sentence numbers are rounded away from
  zero (`Rounding.Round`), percents whole; "previous 4 weeks" and "4-week average" say the real B count (2 to 4).
  A full week that ends on the range's last day has a partial last day; accepted.
- **Digest wellness topics** (`hrv`, `restingHr`): need `W.DaysWithData >= 4`, the value in W and at least 2 B
  weeks with a value; the baseline is the plain mean of those weekly values — a mean of up to 4 weekly means, not
  of 28 days, traceable to the table by design. `hrv` fires on `|v - base| / base >= 10 %`, is skipped when the
  baseline is not above 0, and its sentence carries the load clause (`higher`/`lower`, `unchanged` when the
  percent rounds to 0, left out when the B load mean is 0). `restingHr` fires on `|v - base| >= 2.0 bpm`.
- **Weekly template adherence** (M4.59/M4.65, `WeeklyAdherenceDto`, read on the spot from `app_settings.targets`):
  every week gets an `adherence` — or `null` while it is in progress: only a week of 7 days inside the range that
  **ended before today** (the caller's local today) is scored, so a clipped first week and the current week show as
  in progress, never as a missed template. A week scores three slots of the plan: quality runs (`threshold` or
  `intervals`, target `plannedQualityRunsPerWeek`), **compliant** long runs (`longZ2` within the M4.56 Z2 ceilings,
  `z2MaxAvgHrBpm` and `z2MaxZ4Min` — a run over a ceiling counts in `longRuns` but not `compliantLongRuns`, target
  `plannedLongRunsPerWeek`) and strength (`strengthSessions >= plannedStrengthSessionsMin`, so 2–3 sessions pass by
  default). `baseRecovery` runs and rest days feed no slot; a slot with target 0 is off and counts in neither
  `slotsMet` nor `slotsTotal`. One classification pass feeds both the digest and the slots, so the Z2 compliance flag
  has a single source of truth (`RunComparisons`).
- **Weekly review** (`WeeklyReview.Calculate`, computed beside the digest from the same weeks): `GET /api/weekly`
  also answers `review` — `weekStart` (W, the last full non-empty week), `baselineWeeks` (the up to 4 full non-empty
  weeks right before W, W never in it) and six metrics (`totalLoad`, `runDistanceKm`, `strengthSessions`,
  `hrvLastNightMs`, `sleepS`, `weightKg`), each with `value` (W's), `change` (W minus the prior full week) and `mean`
  (the mean of the baseline weeks' present values); null when the range holds fewer than two full non-empty weeks.
  Numbers are rounded away from zero (`Rounding.Round`, 1 decimal, sleep seconds whole). Nightly sleep is the week's
  `SleepS` sum over the days whose `SleepS` is non-null, divided by that day count — never over `DaysWithData` — and
  its mean is the mean of the weekly nightly means (null weeks skipped), never pooled nights. W and the baseline use
  the same window rule as the digest (`WeeklyRollups.Window`, the `WeeklyRollups.IsEmpty` rule).
- **Digest load topic**: fires on B mean > 0 and `v / base >= 1.5` or `<= 0.5`; not shown when `hrv` fired (that
  sentence carries it).
- **Digest long-run topic** (`longRun`, decision B 2026-12-12): reads the stored `longZ2` workout type's sessions
  from `RunComparisons.Calculate` (never the editable rule names; the group's thirds deltas are a range comparison
  and are not used), so its numbers match the Runs page. W runs: the `longZ2` sessions dated in W; B runs: the
  `longZ2` sessions dated in the same B weeks whose distance is within 0.75 to 1.25 times the median W distance
  (HR drifts with duration), each with non-null pace, HR and distance — a run missing one is skipped, never read
  as 0; needs >= 1 W run and >= 2 B runs, else silent. The metric is distance per heartbeat,
  `E = 60000 / (pace s/km x HR bpm)` metres per beat (speed over HR, like TrainingPeaks' efficiency factor), from
  the unrounded medians of the session values; it fires on `|(E(W) - E(B)) / E(B)| >= 5 %`. The pace text is m:ss
  from whole seconds rounded once (459.5 s is `7:40`, 479.6 s is `8:00`, never `7:60`); the percent comes from the
  two pace/HR pairs the sentence prints (the efficiency of the medians), not a median of per-run efficiencies, so
  a reader can recompute it. `Value` and `Baseline` are `E(W)` and `E(B)`, 3 decimals.
- **Digest weight topic**: needs 8 full weeks with data ending at W; L = W and the 3 before, P = the 4 before L,
  each with >= 2 `WeightKg`; fires on `|mean(L) - mean(P)| >= 1.0 kg`. The kg/week rate prints unsigned (the word says
  above or below); the fat-free clause appears only when both halves have >= 2 `FatFreeKg`, as a number, never
  "holding" (FitIndex derives fat-free mass from weight, so "holding" would claim what the scale cannot measure),
  and a change of 0.00 prints `0.00 kg` without a sign.
- **Digest calibration** (local deploy, read-only): hrv fires 15 of 47 full weeks 2025-12-29..2026-11-16 (the
  October trough four in a row), restingHr 4, load 12 before suppression, weight 8 of 30 evaluable windows;
  long-Z2 (52 runs 2025-06-01..2026-12-12, about one a week): 28 of 69 weeks evaluable, fires on 8 (12 % of all
  weeks; 4 better, 4 worse) — 4 % would fire 9, 6 % 6, 8 % 5 — catching 2026-08-31 (8:55/km at 139 bpm, -21 %)
  and 2026-08-17 (+8 %).

## 8. Readiness Throttle
Three signals, each judged **against the user's own baseline**, computed on read from `daily_wellness` for any day
(`GET /api/throttle`, API.md §6). Every number below is a key of `app_settings.throttle`, so tuning is a settings `PUT`:

| Signal | Default rule (starting point, tuned by backtest) |
| :-- | :-- |
| HRV | 7-day average below the 60-day baseline ending 28 days before D by more than 1 SD, or `hrv_status` in (`LOW`, `UNBALANCED`, `POOR`) for ≥ 3 of the last 5 days |
| Sleep | 3-day average sleep score below the personal floor (the 20th percentile of the 60 days ending 28 days before D) |
| Readiness | 3-day average readiness below the personal floor (20th percentile of the 60 days ending 28 days before D) **and** falling |
| Short sleep | Non-voting: any night of the last 2 (`shortSleepNights`) with `sleep_s` strictly under 5.0 h (`shortSleepHours`) |
| HRV falling | Non-voting: the 7-day HRV average fell by more than `hrvFallingSdMultiplier` (0.5) × the baseline SD over the last `hrvFallingDays` (5) days and last night's HRV is below the HRV floor |

- **Windows**: the evaluation windows (the HRV, sleep and readiness averages, the status window, short sleep) end on the
  judged day D, inclusive; the HRV-falling previous average ends `hrvFallingDays` (5) days before D; the baseline
  window ends `baselineGapDays` (28) days before D. A day without a `daily_wellness` row, and a null cell, is skipped,
  never read as 0 (a day without a row still gets a verdict while its windows hold data).
- **Baseline**: the values of the signal's daily column over `baselineDays` (60) days, D-(baselineGapDays+59) to
  D-baselineGapDays, ending `baselineGapDays` (28) days before D, so a sustained two-to-three-week trough cannot pull
  its own baseline and floor down into itself (`baselineGapDays` 0 restores the old rule of a baseline ending on the
  judged day; range 0 to 365; see the November note below). Fewer than `minimumBaselineDays` (21) values, or fewer
  than 2, and there is no baseline: no threshold, verdict `noData`. `baseline` is the mean of those values. HRV uses
  `hrv_last_night_ms` (Garmin's own `hrv_7d_avg_ms` stays unused); sleep `sleep_score`; readiness `readiness_score`.
- **Excluded days**: days carrying a tag in `baselineExcludedTags` (default `[]`, the `day_tags` of DATA-MODEL.md) leave
  the HRV and floor baseline windows only; the averages, the status and short sleep keep them. `baselineCount` drops by
  those days and `minimumBaselineDays` still guards; the window is not extended to refill 60 days. Worked example (88
  nights, the flu nights D-40..D-36 tagged `illness`, the last 7 at 60): kept, the baseline is 3774/60 = 62.9, the
  threshold 55.54, the count 60, the 7-night 60 is clear and the day Green; excluded, it is 3574/55 = 64.98, the
  threshold 62.48, the count 55 and the 60 fires, Red.
- **HRV**: `value` is the mean of `hrv_last_night_ms` over `hrvAverageDays` (7); `threshold` is the baseline minus
  `hrvSdMultiplier` (1.0) × the sample standard deviation (n - 1) of the baseline values; the average rule fires on
  `value < threshold`. The status rule fires when at least `hrvStatusMinimumDays` (3) of the `hrvStatusDays` (5) days
  have a status of `LOW`, `UNBALANCED` or `POOR`; `NONE` and null are no status. `lowStatusDays` is the count of low
  days among the window's days with a status (`null` when none has one). The verdict is `fired` if either rule fires,
  else `clear` if the average rule could be evaluated, else `noData`. The status rule needs no baseline.
- **Sleep**: `value` is the mean `sleep_score` over `sleepAverageDays` (3); `threshold` is the
  `sleepFloorPercentile` (20) of the baseline values; fires on `value < threshold`.
- **Readiness**: `value` is the mean `readiness_score` over `readinessAverageDays` (3); `previousValue` is the same mean
  ending on D-1; `threshold` is the `readinessFloorPercentile` (20) of the baseline values; fires when the
  value is below the threshold **and** below `previousValue` ("falling"; no `previousValue` is not falling).
- **Short sleep** (non-voting): inspects `daily_wellness.sleep_s` over the `shortSleepNights` (2, range 1–7) nights
  D-(n-1)..D, dated by wake-up day. Missing days and null cells are skipped, never read as 0. `nightsInWindow` counts
  the nights with a value and `shortestSleepS` is their minimum (`null` when none). Fires on strict `<`
  (`shortestSleepS < shortSleepHours × 3600`, default 5.0 h, range 2–10 h, so 18000 s at 5.0 h is not short). The
  verdict is `fired` if any night is short, `clear` when every night in the window has a value and none is short, and
  `noData` when no night is short and at least one night in the window is missing (partial or empty window).
- **HRV falling** (non-voting): `previousValue` is the mean of `hrv_last_night_ms` over `hrvAverageDays` (7) days
  ending D-`hrvFallingDays` (5, range 1–30); `dropThreshold` is `hrvFallingSdMultiplier` (0.5, range 0–5) × the
  sample standard deviation (n - 1) of the HRV baseline window (the same one, and the same `baselineExcludedTags`
  exclusions, as the HRV signal); `lastNightMs` is the judged day's own `hrv_last_night_ms`. Fires on strict `>` and
  strict `<` — `(previousValue - value) > dropThreshold` and `lastNightMs < threshold` — and is `noData` while any of
  the five inputs (the HRV value and threshold, `previousValue`, `lastNightMs`, `dropThreshold`) is missing. The
  optional coach floor `hrvIntervalsFloorMs` (default `null` = off; 1–300 ms when set) holds intervals on a Green day
  while the 7-day average is strictly below it; `null` keeps the old cleared directive. Neither gate votes: `hrvFalling`
  never counts toward `minimumSignals` and never makes a day Red. Backtest (2025-12-01..2026-11-18, 353 days): fired on
  24 (11 Green — 7 new interval holds plus 4 already held by short sleep — and 13 Red), 324 Clear, 5 NoData; the
  `hrvIntervalsFloorMs` 54 floor would gate 27 Green days.
- **Percentile**: linear between closest ranks, h = (n - 1) × p / 100 (numpy's default). Every comparison is strict.
- **Condition**: `unknown` (no directive) when fewer than `minimumSignals` (2) of the three voting signals (HRV, sleep,
  readiness) are not `noData` — `shortSleep` and `hrvFalling` never count toward `minimumSignals` and never make Red;
  else **Red** when the HRV signal fires, or when both sleep and readiness fire; otherwise **Green**. Directives:
  Green — "Z4/Z5 work cleared, 100% strength volume.", or, built from clauses in a fixed order (short sleep, HRV
  falling, HRV below interval floor), "Threshold and 100% strength cleared; hold intervals (<reasons>).", so a single
  short night still reads "(short sleep)" verbatim; Red — "Z1/Z2 cardio only, about 30% fewer working sets (3 to 2) at
  the same working weights." The API returns each voting signal's value, baseline, threshold and verdict plus
  `shortSleep` and `hrvFalling`, so the card shows exactly which signal triggered.
- **Deload weeks** (M4.64, against `app_settings.training_calendar`): a day the training block calendar resolves to a
  `deload` week replaces the strength-volume clause instead of contradicting it — Green reads "Z4/Z5 work cleared;
  deload week (2 sets, 3–4 RIR).", with holds "Threshold cleared, hold intervals (<reasons>); deload week
  (2 sets, 3–4 RIR).", and Red "Z1/Z2 cardio only; deload week (2 sets, 3–4 RIR).". Every other week keeps the
  directives verbatim and `unknown` stays `null`.

**Calibration evidence** (from the POC's 2026-08-14 → 2026-11-18 report): average sleep score 57/100 and average
readiness 25/100 (often 1–30 after normal sessions, because Garmin assigns 40–84 h recovery), while the 7-day HRV
average moved from 65–75 ms (`BALANCED`) in September to 50–54 ms (`LOW`/`UNBALANCED`) in October–November. Textbook
cutoffs (sleep < 70, readiness < 50) would read red every day. The backtest target: September stays mostly Green,
the October autonomic trough turns Red. The historical strip (`/api/throttle/history`) exists to check exactly that.

**Backtest note (Dec 2025 – Dec 2026, readiness floor rejected)**: across a full year, HRV fired on 90 days, sleep on
25, and readiness on 18, producing 92 Red days of which 90 were HRV alone. The readiness 20th-percentile floor ranged
from 1 to 25 (median 8.2). The throttle is HRV-led by design (the causal chain is stress → sleep → HRV); a fixed
readiness floor was tested and rejected because it would add at most 7 Red days a year, mostly the day after a long
run or intervals, which the training schedule already keeps easy. The readiness rule stays unchanged, and acute sleep
loss is handled instead by the non-voting `shortSleep` gate on Green days.

**November note (why the baseline leaves out the last 28 days)**: the old rule ended every window, the baseline
included, on the judged day, so a long trough became part of its own baseline: in the October trough the HRV average
rule fired on 3 days in 11-01..09 and on 0 days in 11-10..18, while the baseline-independent `hrv_status` rule fired
on 9 days in both spans (M1.11). In the worked example — 60 normal nights, then a 21-night trough held at 53 —
the old rule turns Green on trough day 21, 12 ms below the earlier normal; leaving out each signal's own average window
only moves that to day 26, because the older trough days still pull the baseline down; leaving out the last 28 days
(`baselineGapDays`, default 28) keeps the trough Red through day 46, Green from day 47. Chosen rule:
`baselineGapDays`, default 28, range 0 to 365, 0 restoring the old rule; the status rule needs no baseline and stays
the backstop.

## 9. VO2 max trend (wellness charts)
`GET /api/wellness` (API.md §6) carries the trend when `vo2Max` is selected: the 28-day rolling mean, its first
derivative, and phases of improvement, decline and plateau with short phases absorbed into their neighbours, annotated
with load, stress and HRV for the phase. The source is `daily_wellness.vo2_max` (the projection of the raw payload),
read over the whole history. The algorithm is `analyze_vo2.py:28-61` (merge and absorb) and `:122-167` (series and
phases); `:63-104` is `classify_activity`, a run type from name substrings, which is not ported (§4).
- **Series**: a dense calendar from the first to the last day with a `vo2_max`, interior gaps interpolated linearly by
  day. The mean is over the last 28 calendar days (fewer at the start, `min_periods=1`); the slope is the day's mean
  minus the previous day's, 0 on the first day.
- **Phases**: runs of equal slope sign. A positive run whose mean rose by at least 0.5 (end minus start) is an
  `improvement`, a negative run whose mean fell by at least 0.5 a `decline`, everything else a `plateau`. A phase of
  fewer than 5 days takes the type of the longer neighbour (a tie goes left), equal neighbours merge, repeated until
  stable. All of it runs in `decimal` on full-precision values, so a change of exactly 0.5 counts.
- **Annotations**: the mean over the phase's days of `load_aerobic_high`, `load_aerobic_low`, `stress_avg` and
  `hrv_last_night_ms`, skipping days without a value; `null` when none has one. The POC's weight, muscle and activity
  zone annotations are not ported.
- **POC defects not carried**: (1) `interpolate` and `rolling(window=28)` count rows, not days, so a gap shortened the
  window and flattened the interpolation; (2) pandas forward-fills a trailing gap and leaves a leading one as a
  zero-slope plateau, so VO2 was invented outside the readings. The port never extends the series past a real reading.

## 10. Weight trend (body charts)
`GET /api/body` (API.md §6) carries `weightTrendKg` on every scale reading with a weight: a smoothed weight the Body
page draws as the "Trend" line over the raw readings. The source is `body_measurements.weight_kg`, the verbatim CSV
value (§2), read like §9 over the whole history up to the range end.
- **Formula**: a time-decayed exponential moving average over the readings in time order. `T(1) = W(1)` and
  `T(i) = T(i-1) + a(i) * (W(i) - T(i-1))` with `a(i) = 1 - 2^(-dt(i) / HalfLifeDays)`, where `dt(i)` is the
  fractional number of days between consecutive reading instants (`measured_local`, no time zone; a DST hour is
  accepted). `HalfLifeDays = 14`: a reading's weight in the trend halves every 14 days of time, not every reading.
  A reading 14 days after the last moves the trend half way, one 10 days later 39 %.
- **Gaps**: after a 3-month gap `a` is 99 %, so the trend restarts near the reading and never bridges a long gap with
  stale weight. The trend exists only at readings, never extended or interpolated.
- **Same instant**: readings that share a `measured_local` (different `seq`) are averaged into one observation, so
  input order never matters.
- **Scope**: the whole history up to the end of the range, so the first reading of a range is not cold-started and a
  zoom never changes a value (each value depends only on earlier readings).
- **Rounding**: the running value stays unrounded in `decimal` across every step; each reading's `weightTrendKg` is
  rounded once to 2 decimals away from zero (API.md §6). Tape readings and weightless scale readings have `null`.

## 11. Goal and cut tracker
`GET /api/body/goal` (API.md §6) answers the cut tracker verdict as of one date: where the smoothed weight stands
against the stored target band (`app_settings.targets`, DATA-MODEL.md §5), how fast it moves and when it reaches the
band, and where the smoothed fat-free mass stands against the lean-mass floor. The source is `body_measurements` (§2):
scale readings with a weight up to the date. Nothing is stored; the verdict is computed on read.
1. **Readings**: keep the scale readings whose date part is at or before `date`; without one, every value is `null`
   and both verdicts are `unknown`. `lastReadingDate` is the date of the last reading kept.
2. **Trends**: `weightTrendKg` is the §10 trend at the last reading kept; `fatFreeTrendKg` the §10 trend over the
   fat-free values at the last reading that has one, `null` without.
3. **Rate**: the least-squares slope of the raw readings (readings that share an instant averaged), keeping the
   observations within 28 days before the last reading; at least 4 observations spanning at least 14 days are needed,
   else `null`. The slope is least squares in `decimal`, times 7 for kg per week; weight and fat-free rates use the
   same anchor.
4. **Band**: `above` when the trend is over the maximum, `below` when it is under the minimum, else `inBand`; a
   missing edge drops that side, no edge or no trend is `unknown`. `bandDistanceKg` is the kilograms to the edge
   crossed (`trend − max` above, `min − trend` below), `0` inside, `null` when unknown. `bandEta` is
   `lastReadingDate + ceil(distance / |rate| × 7)` days when above and falling or below and rising, else `null`, and
   `null` when the projection exceeds 3650 days.
5. **Floor and share**: `floorMarginKg` is the fat-free trend minus the floor, `null` without either. `leanShare` is
   the fat-free rate divided by the weight rate while the weight rate is at most −0.25 kg/week and the fat-free rate
   exists, else `null`.
6. **Lean status**, first match wins: no fat-free trend → `unknown`; trend under the floor → `belowFloor`; floor set,
   fat-free rate negative and `margin / −rate` at most 8 weeks → `nearFloor`; share at least 0.50 → `losingLean`;
   floor and share both `null` → `unknown`; else `ok`.
7. **Thresholds and rounding**: thresholds compare unrounded values; the reported rates, share, distance and margin
   are rounded to 2 decimals away from zero, and the targets enter as the `decimal` of the stored `double`.
- **BIA caveat**: a BIA scale partly derives body fat from weight. With body fat steady at 18 %, 1.0 kg of loss reads
  as 0.82 kg fat-free loss (share 0.82), so the 0.50 share threshold is the guard; the quarter-of-the-loss rule of
  thumb (0.25) would fire on nearly every cut.

## 12. Hypothesis engine (F-403)
`Autonomics.Analytics/Hypotheses/` ports the POC's `analyze_hypotheses.py` statistical tests: 14 weekly questions
("does stress this week lower sleep duration?", "does 3-week rolling high-aerobic load predict VO2 max gains a week
later?") with first-differenced outcomes, Newey-West HAC standard errors, Quenouille effective sample size and
Benjamini-Hochberg FDR verdicts; the fit numbers match the POC to 1e-9 relative. M4.60 departs from the POC on
purpose (see item 7). The engine is a pure calculator (`HypothesisEngine.Run` over dense weeks);
`GET /api/hypotheses` and the `/hypotheses` page run it over the whole history on read, nothing stored.
1. **Inputs and weekly series**: `HypothesisWeeks.Build` turns `daily_wellness` days and `body_measurements`
   readings into one row per Monday-Sunday week, dense from the earliest to the latest reading (empty weeks
   included, so a lag is a row shift): per wellness column the `decimal` mean of the days that have a value (a 0
   is a value; steps are summed, null without any day; sleep seconds are divided by 3600 into
   `sleepDurationHours`), VO2 max the value of the latest day of the week that has
   one, weight and body fat the last non-null value of the week's readings ordered by time then seq (a tape
   reading carries neither). `Acwr` is read as stored.
2. **Derived series**: lean ratio (1 − body fat / 100 when body fat is over 1), total load (the three loads added
   low, high, anaerobic in that order, null when all three are missing), the trailing 3-week mean of the high
   aerobic load (null until all 3 weeks have one), the first differences of VO2 max,
   resting heart rate, HRV, lean ratio and weight (null when either week is missing), and the weight-loss week
   flag (1 when weight fell, 0 when it did not, null without a difference).
3. **The 14 tests** (`HypothesisEngine.Definitions`, POC order; signs from the POC's `HYPOTHESIS_META`):

| Key | Predictor | Outcome | Lag weeks | Expected sign |
| :-- | :-- | :-- | :-- | :-- |
| H1 | LeanRatioChange | Vo2MaxChange | 0 | +1 |
| H2 | SleepScore | Vo2MaxChange | 1 | +1 |
| H2b | SleepDurationHours | HrvLastNight | 0 | +1 |
| H3 | HrvLastNight | Vo2MaxChange | 1 | +1 |
| H4 | LoadAerobicHigh3WeekMean | Vo2MaxChange | 1 | +1 |
| H5 | LoadAnaerobic | Vo2MaxChange | 1 | +1 |
| H6a | Acwr | RestingHrChange | 1 | +1 |
| H6b | Acwr | HrvChange | 1 | −1 |
| H7 | RestingHrChange | Vo2MaxChange | 1 | −1 |
| H8 | TotalLoad | Vo2MaxChange | 1 | −1 |
| H9a | WeightLossWeek | SleepScore | 1 | −1 |
| H9b | WeightLossWeek | HrvLastNight | 1 | −1 |
| H10 | StressAvg | SleepDurationHours | 0 | −1 |
| H10b | Steps | HrvLastNight | 0 | −1 |

4. **Fitting** (the POC's `run_simple`): the lag shifts the predictor k rows; the rows with both values are kept
   in row order. Fewer than 15 kept pairs is `InsufficientData`; a predictor with variance at most 1e-12 is
   `ConstantPredictor` and stays out of the BH family (the POC fitted it with `pinv` at slope 0 and p 1,
   inflating m). The fit is OLS with Bartlett Newey-West HAC standard errors, bandwidth
   `floor(4·(n/100)^(2/9))`, the POC's `ols_newey_west` unrolled to its two columns with the operation order
   kept; the Quenouille effective n is `n·(1 − r₁ₓ·r₁ᵧ)/(1 + r₁ₓ·r₁ᵧ)` from the two lag-1 autocorrelations over
   the kept pairs, at least 3, rounded half to even and capped at n (M4.60; display only, the p values do not
   use it).
5. **BH and verdicts**: Benjamini-Hochberg across the fitted tests in definition order — on the rank-sorted p
   values `min(1, p·m/r)`, then a backward pass enforcing monotonicity; `Holds` when the adjusted p is under
   0.05, else `Suggestive` when the raw p is under 0.05, else `Weak` under 0.10, else `NoEffect`; a failed fit
   is `InsufficientData` with no adjusted p, and `SignAsExpected` compares the coefficient's sign to the
   expected sign. The p values are two-sided Student's t with `n − 2` degrees of freedom (M4.60), the regularized
   incomplete beta `I(df/(df + t²), df/2, 1/2)` in pure C#: a Lentz continued fraction with the symmetry transform
   and a log-space (Lanczos log-gamma) prefactor, exact to 1e-9 relative against the closed forms for df 1 and 2
   and the 0.05 quantiles for df 4 and 40.
6. **POC defects not carried**: (1) `W-MON` weeks (Tuesday-Monday, labelled by the ending Monday) become
   Monday-Sunday weeks labelled by their Monday; (2) `ZERO_TO_NAN` is dropped — a stored 0 stays a value, a
   missing value is already null; (3) an empty week's steps sum is null, not 0; (4) weight and body fat read
   every timestamped reading, last of the week (the POC took the first FitIndex reading per day); (5) a constant
   predictor is reported, not fitted, and stays out of the BH family; (6) the report prose (prior claims,
   interpretation notes quoting one past dataset) and `datetime.now()` are not ported. The POC's
   autocorrelation and missingness tables are not ported either: the per-test n, n_eff and window carry the
   caution. The golden numbers stay in the tests, not here.
7. **Deliberate departures from POC parity (M4.60, external review 2026-12-16)**: (1) the p values are Student's
   t with `n − 2` df, not the normal approximation through `erfc`, so small-n tests are conservative; (2) the
   Quenouille effective n never exceeds n; (3) H4 is one pre-specified predictor (the trailing 3-week mean of the
   high aerobic load at lag 1), not a 1-10 lag minimum-p scan — the scan's smallest-p pick is biased toward
   significance; (4) H2b and H10 test sleep duration, not Garmin's HRV-derived sleep score, so the circular
   sleep score does not drive the recovery chain; the BH family stays 14.
