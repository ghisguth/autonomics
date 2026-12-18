# Autonomics — Data Model

Two Postgres 17 databases on one server: **`autonomics`** (raw landing layer, derived layer, settings, auth, sync
history) and **`autonomics-blobs`** (FIT archives). **dbmate owns all DDL** (`db/migrations/`,
`db/blobs/migrations/`); EF Core maps the existing tables and never migrates. A migration is
`YYYYMMDDHHMMSS_<name>.sql` with `-- migrate:up` / `-- migrate:down`.

Status of each table: **exists** (migrated today) or **planned** (the milestone task that adds it).

## 1. Layers and rules
1. **Raw layer — immutable source.** Payloads are stored verbatim as Garmin or FitIndex delivered them. Rows are
   upserted (a re-fetch of a still-changing day replaces the payload and bumps `fetched_at`), never edited by hand.
2. **Derived layer — recomputable projections.** Built only from the raw layer by versioned projectors in
   `Autonomics.Analytics`; each row carries `projector_version` and its source key. Dropping and rebuilding a derived
   table (`POST /api/reprocess`) must give identical rows.
   The raw tables carry one of three sources: `archive` (seeded from files), `sync` (the real Garmin sync) and `mock`
   (a sync in Development, which reaches only MockGarmin; the app refuses `mock` anywhere else). A mock write never
   replaces an `archive` or `sync` row: its upsert updates a conflicting row only when that row is itself `mock`.
   `db-sync` and `blob-sync` skip `mock` rows, `db-seed` replaces them, and `make mock-clean` deletes them.
3. **Settings and state** — single-row configuration, versioned HR zone profiles, Garmin auth state, sync history.
4. **Dates** are the user's local calendar dates as Garmin reports them (`date`); instants are `timestamptz` in UTC.
5. **Units** are SI and named in the column (`_kg`, `_m`, `_s`, `_ms`, `_bpm`, `_w`, `_kcal`, `_percent`).

## 2. Raw layer (`autonomics`)

### `garmin_daily_raw` — exists
| Column | Type | Notes |
| :-- | :-- | :-- |
| `date` | `date` | local calendar day; PK part |
| `endpoint` | `text` | one of the 20 daily endpoints in [GARMIN.md](GARMIN.md) (`sleep`, `hrv`, `stats_and_body`, ...); PK part |
| `payload` | `jsonb` | the response body, verbatim |
| `fetched_at` | `timestamptz` | last fetch (upsert updates it) |
| `source` | `text` | `archive` (seeded from files), `sync` or `mock` (§1) |

### `garmin_activity_raw` — exists
| Column | Type | Notes |
| :-- | :-- | :-- |
| `activity_id` | `bigint` | Garmin activity id; PK |
| `meta` | `jsonb` | the activity summary JSON (`<id>_meta.json` in the archive) |
| `fit_sha256` | `text` null | sha256 of the original zip in `activity_fit_blobs`; null when Garmin had no file |
| `start_time_local` | `timestamp` | copied from `meta` for indexing |
| `fetched_at`, `source` | | as above |

### `garmin_profile_raw` — exists
Profile-level payloads that are not per day: `user_profile`, `devices`, `gear`, `personal_records`.
| Column | Type | Notes |
| :-- | :-- | :-- |
| `kind` | `text` | PK |
| `payload` | `jsonb` | verbatim |
| `fetched_at`, `source` | | as above |

### `fitindex_uploads` — exists
| Column | Type | Notes |
| :-- | :-- | :-- |
| `id` | `bigserial` | PK |
| `kind` | `text` | `scale` or `tape`, detected from the header |
| `filename` | `text` | neutral name `<kind>-<first 12 hex of sha256>.csv`, never the uploaded name (it carries a real name) |
| `raw_csv` | `text` | verbatim, including the UTF-8 BOM if present |
| `sha256` | `text` | unique: re-uploading the same file is a no-op |
| `uploaded_at` | `timestamptz` | when the row was inserted; never ranks a file (ANALYTICS.md §2) |
| `first_reading_local`, `last_reading_local` | `timestamp` (no zone), nullable | the first and last reading of `raw_csv` as written: a cache derived from it, filled by the upload and backfilled by any body projection; `NULL` until parsed or for a file with no readings (M1.33) |

## 3. Blob database (`autonomics-blobs`)

### `activity_fit_blobs` — exists (filled by `make blob-seed`, M0.6)
| Column | Type | Notes |
| :-- | :-- | :-- |
| `activity_id` | `bigint` | PK |
| `sha256` | `text` | of `zip_bytes`; matches `garmin_activity_raw.fit_sha256`; plain index, two activities may share bytes |
| `zip_bytes` | `bytea` | the ORIGINAL download (a zip holding the `.fit`) |
| `created_at` | `timestamptz` | |
| `source` | `text` | `archive` (default: seeded from files), `sync` or `mock` (§1); `blob-sync` skips `mock`, `blob-seed` retags a row `archive` |

No 1 Hz time series is stored in Postgres: FIT files are decoded in memory when projecting and, for the strength set
breakdown, when `GET /api/activities/{id}` is read.

## 4. Derived layer (`autonomics`)

### `daily_wellness` — exists
One row per local `date` (primary key), projected from `garmin_daily_raw` by `DailyWellnessProjector` (field paths and
unit fixes in [ANALYTICS.md](ANALYTICS.md) §1). A date has a row when any of the 14 endpoints the projector reads has a
raw row (`blood_pressure`, `body_battery`, `fitnessage`, `hrv`, `hydration`, `max_metrics`, `respiration`, `rhr_day`,
`sleep`, `spo2`, `stats_and_body`, `stress`, `training_readiness`, `training_status`); every value column is null when
the raw day does not carry it, and a stored 0 stays 0.
| Columns | Type |
| :-- | :-- |
| `bp_systolic`, `bp_diastolic`, `resting_hr_bpm`, `max_hr_bpm`, `spo2_lowest_percent`, `readiness_score`, `hrv_last_night_ms`, `hrv_7d_avg_ms`, `sleep_score`, `sleep_s`, `sleep_deep_percent`, `sleep_rem_percent`, `stress_avg`, `body_battery_charged`, `body_battery_drained`, `heat_acclimation_percent`, `altitude_acclimation_percent`, `training_status`, `fitness_trend`, `steps`, `step_goal`, `vigorous_minutes` | `integer` (a fractionless JSON number such as `52.0` is accepted; midpoints round away from zero) |
| `recovery_time_h`, `vo2_max`, `fitness_age` | `numeric(4,1)` (`recovery_time_h` = Garmin's minutes / 60, one decimal) |
| `spo2_avg_percent`, `spo2_sleep_avg_percent`, `respiration_waking_avg`, `respiration_sleep_avg`, `sleep_stress_avg`, `load_aerobic_low`, `load_aerobic_high`, `load_anaerobic`, `load_aerobic_low_target_min`, `load_aerobic_low_target_max`, `load_aerobic_high_target_min`, `load_aerobic_high_target_max`, `load_anaerobic_target_min`, `load_anaerobic_target_max`, `acwr`, `acute_load`, `chronic_load`, `acute_load_optimal_min`, `acute_load_optimal_max`, `active_kcal`, `bmr_kcal`, `hydration_ml`, `sweat_loss_ml` | `numeric`, as delivered |
| `hrv_baseline_low_upper_ms`, `hrv_baseline_balanced_low_ms`, `hrv_baseline_balanced_upper_ms` | `integer` (Garmin's HRV baseline band) |
| `hrv_status`, `load_balance_feedback`, `acwr_status` | `text`, as delivered (Garmin's codes) |
| `training_device_id` | `bigint` null: the device the load, `acwr`, status and trend values were read from |
| `source_endpoints` | `text[]` not null: the endpoints that had a raw row for the day, sorted; lets read models tell `notSynced` from `noData` |
| `projector_version` | `integer` not null (2) |
| `projected_at` | `timestamptz` not null: when the run projected the row; the only column two runs over the same raw data may differ in |

`POST /api/reprocess` replaces the rows of its range inside one transaction under a table lock; see
[API.md](API.md) §5.

### `body_measurements` — exists
One row per timestamped FitIndex reading (several per day are kept). The **key** is `(kind, measured_local, seq)`
(`PRIMARY KEY`); there is no `id`, since a serial would change on every rebuild (rule 2).
| Column | Type | Notes |
| :-- | :-- | :-- |
| `kind` | `text` | `scale` or `tape`; key part 1 |
| `measured_local` | `timestamp` | the time exactly as written in the CSV (`MM/DD/YYYY, HH:MM:SS`): local, **no zone and no conversion**, so DST can neither split nor merge readings (the gap `02:30` and the repeated `01:30` are plain values); key part 2. A timestamptz is deliberately absent, as for `start_time_local` |
| `seq` | `integer` | 0 unless two *different* readings of one kind share a second; then 0, 1, ... in file order; key part 3 |
| `date` | `date` | the date part of `measured_local`; indexed |
| `upload_id` | `bigint` | `fitindex_uploads.id` of the upload whose values the row carries |
| `weight_kg`, `bmi`, `body_fat_percent`, `fat_free_kg`, `subcutaneous_fat_percent`, `visceral_fat`, `body_water_percent`, `skeletal_muscle_percent`, `muscle_mass_kg`, `bone_mass_kg`, `protein_percent`, `bmr_kcal`, `metabolic_age` | `numeric` null | scale columns, as written (`--` or empty is `null`); `Remarks` is free text and not projected |
| `neck_cm`, `shoulder_cm`, `chest_cm`, `waist_cm`, `abdomen_cm`, `hip_cm`, `biceps_left_cm`, `biceps_right_cm`, `thigh_left_cm`, `thigh_right_cm`, `calf_left_cm`, `calf_right_cm`, `waist_hip_ratio` | `numeric` null | tape columns; a scale row has them `null` and the other way round |
| `projector_version` | `integer` | `BodyMeasurementProjector.Version` (2) |
| `projected_at` | `timestamptz` | when the run projected the row; the only column two runs over the same uploads may differ in |

Uploads overlap (an export holds the whole history), so rows are merged across files by the rule in
[ANALYTICS.md](ANALYTICS.md) §2. `POST /api/reprocess` (scope `body`) and every upload replace the rows of their range
inside one transaction under `LOCK TABLE body_measurements IN SHARE ROW EXCLUSIVE MODE`, taken before the uploads are
read. A stored file that no longer parses fails the run (500 naming the upload id); it is never skipped.

### `activities` — exists
One row per `garmin_activity_raw` row (M1.6): the meta summary plus the FIT scalars of the stored zip, projected by
`ActivityProjector` (version 2). Values are as Garmin delivers them (no unit is guessed); a column is `null` when the
sources do not support it.

| Column | Type | Meaning |
| :-- | :-- | :-- |
| `activity_id` | `bigint` PK | `garmin_activity_raw.activity_id` (foreign key) |
| `start_time_local`, `date` | `timestamp`, `date` | the raw row's local start and its date part; `date` is indexed |
| `type_key`, `name` | `text` null | meta `activityType.typeKey`, `activityName` |
| `distance_m`, `duration_s`, `moving_s`, `elevation_gain_m`, `avg_speed_mps`, `training_load`, `aerobic_te`, `anaerobic_te`, `avg_respiration` | `numeric` null | meta `distance`, `duration` (timer), `movingDuration`, `elevationGain`, `averageSpeed`, `activityTrainingLoad`, `aerobicTrainingEffect`, `anaerobicTrainingEffect`, `avgRespirationRate`; a 0 stays 0 |
| `avg_hr_bpm`, `max_hr_bpm`, `avg_power_w` | `integer` null | meta `averageHR`, `maxHR`, `avgPower` rounded away from zero; `avg_hr_bpm` and `avg_power_w` fall back to the FIT session |
| `w_per_bpm`, `decoupling_percent`, `fastest_1k_s`, `fastest_5k_s` | `numeric` null | see ANALYTICS.md §3 for the source of each |
| `hr_source` | `text` | `strap`, `optical` or `unknown` (no FIT file counts as `unknown`) |
| `zone_profile_id` | `bigint` null | `hr_zone_profiles.id` the zone seconds were computed against; null exactly when `z1_s` is null |
| `z1_s` … `z5_s` | `integer` null | seconds in each zone, from the FIT |
| `cadence_lock_excluded_s` | `integer` null | seconds held out of the zone seconds and the decoupling as cadence lock (ANALYTICS.md §4, M4.63); null without a FIT file or for a treadmill run |
| `workout_type`, `workout_rule` | `text` null | run classification (ANALYTICS.md §4): the type as its wire name (`longZ2`) and the name of the rule that gave it; both null for a non-run (so a run is exactly `workout_type IS NOT NULL`), `workout_rule` null for a run no rule matched (`other`); `workout_type` is checked against the 9 wire names |
| `fit_sha256`, `fit_version` | `text`, `integer` null | the zip the FIT values came from and the extractor rule version; null without a stored file |
| `projector_version`, `projected_at` | `integer`, `timestamptz` | `ActivityProjector.Version` (3); the only column two runs may differ in |

`outlier` (strength) is not stored: it is a statistic over the sessions of a requested range, computed at read time by
`GET /api/strength` (ANALYTICS.md §6), so the per-activity projector stays pure and a scoped reprocess deterministic.

### `strength_sets` — exists
One row per `summarizedExerciseSets` entry of any activity (M1.6). Primary key (`activity_id`, `ordinal`);
`activity_id` references `activities` with `ON DELETE CASCADE`.

| Column | Type | Meaning |
| :-- | :-- | :-- |
| `ordinal` | `integer` | 0-based index in the array (stable: `jsonb` keeps array order); a skipped non-object entry leaves a gap |
| `category`, `sub_category` | `text` null | verbatim |
| `exercise` | `text` | sub category, else category, else `UNKNOWN`, title-cased (`LEG_PRESS` becomes `Leg Press`) |
| `sets`, `reps` | `integer` null | negative or non-numeric is `null`, 0 stays 0 |
| `max_weight_kg`, `volume_kg` | `numeric` null | grams / 1000 exactly; missing, 0, negative or non-numeric is `null` |
| `projector_version`, `projected_at` | `integer`, `timestamptz` | as above |

`POST /api/reprocess` (scope `activities`) selects the raw rows with `start_time_local` from the first day at 00:00 up
to the day after the last at 00:00, reads each stored zip one at a time, and replaces inside one transaction under
`LOCK TABLE activities, strength_sets IN SHARE ROW EXCLUSIVE MODE` the rows dated in the range and the rows of every
re-projected activity (so a start that moved across the range's edge does not collide). A missing blob, a zip whose
stored hash differs from the raw row's `fit_sha256`, or a zip that cannot be decoded fails the run (500 naming the
activity id); it is never skipped. Sync must therefore store the blob before the raw row that carries `fit_sha256`.

## 5. Settings and state (`autonomics`)

### `app_settings` — exists
Single row (`id = 1`, a CHECK keeps it so; the migration seeds it with empty sections and no personal value).
| Column | Type | Notes |
| :-- | :-- | :-- |
| `id` | `integer` | PK, always 1 |
| `throttle` | `jsonb` | Readiness Throttle options: `minimumSignals`, `baselineExcludedTags` and the baseline, window, threshold keys of ANALYTICS.md §8 (a missing key takes its code default, no migration) |
| `run_classification` | `jsonb` | `{ "rules": [...] }`, the ordered rules of ANALYTICS.md §4 |
| `targets` | `jsonb` | `weightMinKg`, `weightMaxKg`, `leanMassFloorKg` in kg (null until set) and the weekly template `plannedQualityRunsPerWeek` (1), `plannedLongRunsPerWeek` (1), `plannedStrengthSessionsMin` (2), `plannedStrengthSessionsPerWeek` (3), each 0..7; the column is never null (seeded `{}`), a missing key takes its default |
| `strength` | `jsonb` | `{ "exercises": [ { exercise, minReps, maxReps, incrementKg? } ] }`, the double-progression advisor's rep ranges per exercise (ANALYTICS.md §6); the column is never null (seeded `{}`), an empty list configures nothing |
| `training_calendar` | `jsonb` | `{ "blocks": [ { name, startDate, endDate, retestDate?, waveWeeks? } ] }`, the training block calendar (M4.64): each block's dates, an optional re-test date inside them and an optional repeating wave of `build`/`deload`/`push`/`test` weeks (ANALYTICS.md §7, §8); the column is never null (seeded `{}`), no blocks configures no calendar |
| `updated_at` | `timestamptz` | null until the first `PUT /api/settings` |

Keys use the wire names (camelCase), so a stored value is the API body. A missing key takes the C# initializer default
on read (`{}` is all defaults), and `PUT` stores every section in full: a saved value outlives a later code default.

### `hr_zone_profiles` — exists
Versioned; no profile is seeded, the first one is entered with `POST /api/settings/hr-zones`, which takes any date
no profile has (earlier ones too). A mistyped profile is replaced in place with
`PUT /api/settings/hr-zones/{valid_from}`, or deleted with `DELETE /api/settings/hr-zones/{valid_from}` (a mistyped
`valid_from` is the reason to delete); the delete keeps the activities that pointed at the profile, with
`zone_profile_id` null, and reprocesses the dates the profile covered inside the request.
| Column | Type | Notes |
| :-- | :-- | :-- |
| `id` | `bigserial` | PK |
| `valid_from` | `date` | unique; the first local day the profile is in force |
| `max_hr_bpm`, `resting_hr_bpm` | `integer` | |
| `z1_floor` … `z5_floor` | `integer` | lower bound of each zone, bpm |
| `method` | `text` | `percent_max`, `hrr` or `garmin`: how the floors were made; consumers use only the floors |
| `note` | `text` null | |

A CHECK constraint keeps `resting_hr_bpm < max_hr_bpm` and `0 < z1_floor < … < z5_floor <= max_hr_bpm`. An activity uses
the profile with the greatest `valid_from` on or before its date; before the first one there is no zone. Zone n is
`[zn_floor, zn+1_floor)`, zone 5 is open-ended and a heart rate below `z1_floor` is in no zone.
`activities.zone_profile_id` references `id` with no `ON DELETE`, so a replace is an `UPDATE` that keeps the id (ids
follow the order of entry, not the dates) and a delete nulls the referencing rows in the same locked transaction —
the database constraint stays `ON DELETE NO ACTION`, and the app never deletes a row that is still referenced. A date
before the next profile then has no zone at all (or takes an older profile's floors): that is the correct state after
a delete, not a bug. A correction is an insert, a replace or a delete; each reprocesses `activities` over
`valid_from` to the day before the next profile's `valid_from`, or open-ended for the newest, inside the request, and
`POST /api/reprocess` stays the manual way to rebuild.

Both tables are restored by `make db-seed` from `data/settings/` and written there by `make db-sync` (section 6): the
database is an emptyDir locally, so a re-initialised cluster gets its zones back without a `POST`.

### `day_tags` — exists
User input with no raw source: no projection or reprocess touches the table, so tags survive `POST /api/reprocess`.
One row per tag per day; `PUT /api/day-tags/{date}` replaces the day's set in full and `[]` clears it. The Readiness
Throttle reads the tags when its `baselineExcludedTags` setting (the `throttle` jsonb above) lists one, and leaves the
tagged days out of its baseline windows (ANALYTICS.md §8).
| Column | Type | Notes |
| :-- | :-- | :-- |
| `date` | `date` | part of the PK; the local day |
| `tag` | `text` | part of the PK; the tag's wire text |

A CHECK on `tag` keeps the six values of the `DayTag` enum (`illness`, `travel`, `alcohol`, `injury`, `race`, `fast`);
adding a tag later needs a migration. Round-tripped by `db-sync`/`db-seed` since M4.73: one file per tagged day under
`settings/day_tags/<YYYY-MM-DD>.json` ([../infra/DATA.md](../infra/DATA.md)) holding `{"tags": [...]}` sorted
ordinally, with `hr_zone_profiles`-style refuse-on-mismatch and stale-file removal on sync (Later item 4 closed).

### `activity_workout_overrides` — exists
Manual workout-type overrides entered by the user (M4.46, F-401): user input with no raw source, applied inside the
activity projection, so a reprocess and a rule edit never remove an override — the projection reads this table and
`POST /api/reprocess` never deletes it. One row per activity; `PUT /api/activities/{activityId}/workout-type` sets it
and an explicit `{"workoutType": null}` clears it.
| Column | Type | Notes |
| :-- | :-- | :-- |
| `activity_id` | `bigint` | PK; no FK to `activities`, whose rows a reprocess deletes and recreates |
| `workout_type` | `text` | the override's wire name; an inline CHECK keeps the nine values of the `WorkoutType` enum |
| `updated_at` | `timestamptz` | when the override was last saved |

A run near a day edge is reprojected by the override's own one-day reprocess: it selects the raw row by
`start_time_local`, the activity's local date, so the run always comes back with its override (`workout_rule`
`Manual override`, ANALYTICS.md §4). Round-tripped by `db-sync`/`db-seed` since M4.72: one file per row under
`settings/activity_workout_overrides/` ([../infra/DATA.md](../infra/DATA.md)), the `app_settings` precedence, and
`db-sync` removes the file of an override the database no longer holds.

### `garmin_auth_state` — exists
One row (`id = 1`) holds the Garmin session of the one user; the DI-OAuth2 flow is the only one.

| Column | Type | Notes |
| :-- | :-- | :-- |
| `id` | `integer` | PK, `CHECK (id = 1)` |
| `status` | `text` | `Connected` \| `Expired` \| `MfaPending` \| `Failed` (`NotConfigured` is computed, never stored) |
| `access_token`, `refresh_token` | `text` null | ASP.NET Core Data Protection ciphertext |
| `client_id` | `text` null | The client id the tokens were issued to |
| `access_expires_at` | `timestamptz` null | The access token's expiry; the refresh lifetime is opaque and not stored |
| `last_error` | `text` null | The failure name that ended the last session (`InvalidCredentials`, `MfaRejected`, ...) |
| `updated_at` | `timestamptz` null | Null until the first transition |

A CHECK (`garmin_auth_state_tokens_check`) allows token material only while the status is `Connected`: the four token
columns are all set then and all null otherwise. The migration seeds the row as `Expired` ("no usable session, log
in"), so a fresh install and a rejected refresh look the same.

### `data_protection_keys` — exists
`id` (`serial`, PK), `friendly_name` (`text`, nullable), `xml` (`text`, NOT NULL): the ASP.NET Core Data Protection key
ring that encrypts the `garmin_auth_state` tokens. Written only by Data Protection; never touched by reprocess,
`db-sync` or the archive. The XML is stored unencrypted.

### `sync_runs` — exists (written by the sync service; the bootstrap stub endpoint still writes `stub` rows)
| Column | Type | Notes |
| :-- | :-- | :-- |
| `id` | `bigserial` | PK |
| `trigger` | `text` | `schedule`, `manual`, `catch_up`, `backfill` |
| `status` | `text` | `running`, `succeeded`, `partial` (reached the end with failures), `failed`, `skipped`, `stub` (bootstrap stub endpoint) |
| `started_at`, `finished_at` | `timestamptz` | |
| `auth_status` | `text` null | Garmin auth status when the run started |
| `window_from`, `window_to` | `date` null | daily re-fetch window; for a `backfill` run the older days it walked |
| `resume_from` | `date` null | set on a `succeeded` or `partial` run: the oldest day of its window the next run must fetch again (no successful daily call, or a 5xx or transport failure of a projected endpoint on a day older than the 7-day minimum that was not already retried once), NULL when there is none; `failed` and `skipped` runs leave it NULL. The next full window starts there (GARMIN.md section 4). A `backfill` run records only a day whose projected endpoint failed with `ServerError` or `Transport` (no 7-day minimum, no retry guard): the job re-fetches [the resume day, `window_to`] once — a retry row records no `resume_from` — then gives the day up (GARMIN.md section 4). |
| `daily_upserts`, `activities_added` | `integer` | counts |
| `failures` | `integer` | failed calls and stores of the run, default 0 |
| `failed_steps` | `jsonb` | the run's failed steps in run order, at most the first 200 (`failures` counts every one), default `[]`: `[{"endpoint":"hrv","day":"2026-12-03","kind":"ServerError","status":503}]`; `endpoint` is the daily key of a daily step, else the whole step (`activities page 0`, `download <id>`, `activity <id>`, `profile <kind>`, `open`, `refresh`); `day` is null outside the daily phase; `status` is the HTTP status, null when no answer came; never a body, title or exception |
| `counts` | `jsonb` | numbers only, never a body, default `{}`: `{"requests":n,"daily":{"<key>":{"stored":n,"empty":n,"noData":n,"failed":n}},"profile":{"<kind>":{…}},"activities":{"listed":n,"added":n,"updated":n,"noFile":n,"failed":n}}` |
| `source` | `text` | `sync` (default) or `mock`: which Garmin the run read. The cursor (last success) and the cool-down read only runs of the configured source, so mock runs never move a real cursor, and the other way round |
| `error` | `text` null | why the run did not succeed (`<n> failures; first: <Failure> at <step>`, `<Failure> at <step>` for a stop, an exception type name, `Cancelled`, `Abandoned`, `CoolingDown`), never containing a payload, tokens or the password |

## 6. Archive round-trip (fixed point)
`make db-seed` reads the archive layout ([../infra/DATA.md](../infra/DATA.md)); `make db-sync` writes it back.
`jsonb` normalises key order and whitespace, so the original bytes of a POC file are not reproducible. The contract is
a **fixed point**: files written by `db-sync` are canonical (the jsonb key order, 4-space indent, LF, one trailing
newline); seeding them and syncing again yields byte-identical files. FIT zips and FitIndex CSVs are stored as bytes
and round-trip exactly. `db-sync` and `blob-sync` round-trip only the raw landing layer, the blob database and the
settings (`app_settings`, `hr_zone_profiles`, `activity_workout_overrides`, `day_tags`: user input with no raw source,
so `data/` is their only copy outside the database), never derived projections (rebuilt by reprocess) or state
(`sync_runs`, `garmin_auth_state`).

Precedence: `db-seed` never overwrites a raw row with `source = 'sync'` (it is newer than any archive file). A
differing archive file is counted as Kept in the
`Before / Inserted / Updated / Kept / Unchanged / After` table, an equal one as Unchanged, and `source` and
`fetched_at` stay as they were. A row `db-sync` exported and `db-seed` reads back is equal, so the fixed point holds.
`activity_fit_blobs` has a `source` of its own and follows the same rule: `blob-seed` keeps a `sync` blob (Kept when its
bytes differ, Unchanged when equal, its source never flipped). `db-seed` and `blob-seed` always replace a `mock` row
(counted Updated, retagged `archive` even when the payload is equal), and `db-sync` and `blob-sync` never
write a `mock` row to `data/`.

Canonical JSON in detail: properties in the order `payload::text` prints them (jsonb sorts keys by length, then
bytewise); containers indented 4 spaces per level, `{}` and `[]` for empty ones; numbers written as the text jsonb
prints them, never re-formatted through a double; strings escape only what JSON requires (`\"`, `\\`, control characters
as `\n`, `\t`, `\uXXXX`) and printable non-ASCII characters in the basic plane stay as UTF-8 (`é`, `<`, `&` are not
escaped); invisible or unassigned ones (no-break space, U+2028, U+FEFF, private use, DEL and C1 controls) and characters
outside the basic plane are written as `\uXXXX` escapes (`\uD83D\uDE00` for a surrogate pair). A FitIndex CSV is written
once per sha256: if the archive already holds those bytes under any name, `db-sync` does not add a second file.


## 7. Migration path
`20261208000000_init.sql` creates `sync_runs`; `blobs/20261208000000_init.sql` creates `activity_fit_blobs`.
`20261208000100_raw_landing.sql` adds the four raw tables (M0.3); `20261209000200_body_measurements.sql` adds
`body_measurements` (M1.4); `20261209000300_activities.sql` adds `activities` and `strength_sets` (M1.6);
`20261209000400_activity_workout_type.sql` adds `activities.workout_type` and `workout_rule` (M1.7);
`20261217000000_activity_cadence_lock.sql` adds `activities.cadence_lock_excluded_s` (M4.63);
`20261209000500_data_protection_keys.sql` adds `data_protection_keys` (M2.4);
`20261209000600_garmin_auth_state.sql` adds `garmin_auth_state` (M2.5);
`20261210000000_sync_runs_detail.sql` adds the `partial` status and `sync_runs.failures` and `counts` (M2.7);
`20261210000200_sync_runs_resume_from.sql` adds `sync_runs.resume_from` (M2.20);
`20261210000300_fitindex_upload_span.sql` adds `fitindex_uploads.first_reading_local` and `last_reading_local` (M1.33);
`20261210000400_daily_wellness_targets.sql` adds the 15 target range columns of `daily_wellness` (M1.43);
`20261214000000_day_tags.sql` adds `day_tags` (M4.1);
`20261214000100_sync_runs_failed_steps.sql` adds `sync_runs.failed_steps` (M2.26);
`20261217000100_activity_workout_overrides.sql` adds `activity_workout_overrides` (M4.46);
`20261217000200_daily_wellness_step_goal.sql` adds `daily_wellness.step_goal` (M4.66).
Every migration has a working `down`, and `db/schema.sql` is not maintained by hand (it went stale in LetUsCook).
