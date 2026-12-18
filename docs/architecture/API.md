# Autonomics — REST API Contract

All routes live under the path base **`/autonomics`** (the app strips it itself; Traefik forwards the full path). JSON
uses camelCase, enums as strings, dates as `YYYY-MM-DD` (local calendar days), instants as ISO 8601 UTC. The live
OpenAPI document is at `/autonomics/openapi/v1.json`, browsable with Scalar at `/autonomics/swagger`.

Status of each route: **exists** (bootstrap stub or real) or **planned** (milestone).

## 1. Access rules
- **SPA routes** (everything under `/api/` except `/api/internal/`) are open on the LAN: the SPA cannot hold a secret,
  and the deployment is LAN-only. They include the mutating user actions (Sync now, login/MFA, uploads, settings, day
  tags).
- **Origin rule** (`SameOriginMiddleware`): an unsafe request (not GET, HEAD, OPTIONS or TRACE) to a SPA route whose
  `Origin` header names a different host answers `403` (problem type `urn:autonomics:problem:cross-origin`, the Origin
  never echoed), so a page on another origin cannot write. No `Origin` passes (curl, the Makefile, tests). `Origin`
  must equal the request host (default port omitted, case-insensitive) or be listed in `SameOrigin:AllowedOrigins`
  (empty by default; Development lists the Vite dev server `https://localhost:5273`); `Origin: null` is refused.
- **JSON rule**: `POST /api/sync/garmin` (and `/api/sync/garmin/backfill`) and `POST /api/reprocess` also need
  `Content-Type: application/json` (parameters such as `charset` allowed), else `415`, so no preflight-free simple
  request reaches them. A tab still running an older SPA gets `415` on "Sync now" until it reloads.
- **Internal routes** (`/api/internal/**`) require the header `X-Autonomics-Token` equal to `ApiToken:Token`
  (`ApiTokenMiddleware`, ordinal comparison, `401` on mismatch). When the token is unset the middleware lets requests
  through in Development and **rejects them in Production**. Only the CronJobs call these routes. The Origin and JSON
  rules skip them.
- Errors are RFC 7807 `application/problem+json` with a stable `type` per error kind.

## 2. Operations — exists
| Method | Route | Purpose |
| :-- | :-- | :-- |
| GET | `/healthz` | every registered check, no predicate (plain `Healthy` / `Unhealthy`; no manifest probes it) |
| GET | `/livez` | process alive (no dependencies) |
| GET | `/readyz` | both databases reachable |
| GET | `/health` | JSON detail of every check |
| GET | `/openapi/v1.json`, `/swagger` | API description, Scalar UI |

## 3. Status and sync
| Method | Route | Status | Purpose |
| :-- | :-- | :-- | :-- |
| GET | `/api/status` | exists | app name, version, build commit (`commit`, 40-hex sha or `null`), environment, UTC time, database reachability, the calendar zone (`timeZone`, an IANA id), the current day (`today`, today in `timeZone`, or the next day once `garmin_daily_raw` holds a row dated exactly that next day), the deployed CronJobs' next tick after the server time (`nextScheduledSyncAt`, UTC) (`StatusResponse`) |
| POST | `/api/internal/sync/garmin` | exists | CronJob entry (`trigger = schedule`): starts the real sync in the background and answers at once. `202` with the `SyncRunDto` for every outcome: the new `running` run, the already `running` run (no new row), or the `skipped` run when auth is not `Connected` or the cool-down holds (the auth state stays in `sync_runs.auth_status`, not on the wire), so an expired login never fails a CronJob Job; `401` (empty body) for a missing or wrong internal token, or an unset one in Production; `503` without a database |
| GET | `/api/sync/runs?limit=20` | exists | recent `sync_runs` rows, newest first (`SyncRunDto[]`: also `windowFrom`, `windowTo`, `resumeFrom`, `failures`, `failedEndpoints` (endpoint and failed count, from the run's counts), `failedSteps` (each failed step in run order, at most the first 200: `endpoint`, `day`, `kind`, `status`; empty for runs recorded before M2.26), and `coolDownUntil`, set when the run started a Garmin cool-down) |
| POST | `/api/sync/garmin` | exists | "Sync now" from the SPA (`trigger = manual`): `202` with the `running` run; `409` with the already running `SyncRunDto` as its body (not a problem document); `202` with the `skipped` run when auth is not `Connected` or the 30-minute cool-down after a rate limit holds (there is no `423`); `503` without a database |
| POST | `/api/sync/garmin/backfill` | exists | History backfill (`trigger = backfill`, GARMIN.md section 4): body `SyncBackfillRequest` `{"from":"yyyy-MM-dd"}`; starts the job that walks every 30-day chunk below the oldest fetched day down to `from`, `Sync:BackfillPause` apart, in the background. `202` with the `running` run; `202` with the `skipped` run when auth is not `Connected` or the cool-down holds; `409` with the running `SyncRunDto` when a run is in progress, a backfill job's pause included (then the newest finished run); `400` problem document when `from` is missing or malformed, more than 5 years back, or already reached (the title says which and names the day); `503` without a database |

The Garmin connection is `GET /api/auth/garmin/status` (§4), the last sync is
`GET /api/sync/runs`, and the next scheduled run is `nextScheduledSyncAt` in `GET /api/status`.

## 4. Garmin authentication (exists)
| Method | Route | Purpose |
| :-- | :-- | :-- |
| GET | `/api/auth/garmin/status` | `GarminAuthStatusResponse { status, updatedAt?, lastError? }`, read from the stored state without contacting Garmin; `status` is `notConfigured`, `connected`, `expired`, `mfaPending` or `failed`; `lastError` is a failure name or `TokensUnreadable`, never text from Garmin; `503` without a database |
| POST | `/api/auth/garmin/login` | body `GarminLoginRequest { password }` (the e-mail comes from `Garmin:Email`, the `garmin-identity` Secret); the password is used once for the DI-OAuth2 login and never stored or logged |
| POST | `/api/auth/garmin/mfa` | body `GarminMfaRequest { challengeId, code }`; completes a login that answered `mfaPending`; a challenge allows one attempt |

Login and MFA answer `GarminLoginResponse { status, challengeId?, challengeExpiresAt? }` on success. A successful
login stores the encrypted tokens and starts one `catchUp` sync in the background (its result is ignored and a start
that throws is only logged, so a stored login never answers `500`). Every failure is `application/problem+json` with a
fixed title per kind and no `detail`:

| Outcome | HTTP | Problem type (`urn:autonomics:problem:garmin-…`) |
| :-- | :-- | :-- |
| Connected | `200` `status: connected` | none |
| MfaPending | `200` `status: mfaPending`, `challengeId`, `challengeExpiresAt` | none |
| NotConfigured (no e-mail; Garmin is not contacted) | `409` | `not-configured` |
| AlreadyConnected (the session is Connected; Garmin is not contacted and nothing is written) | `409` | `already-connected` |
| InvalidCredentials, MfaRejected | `422` | `invalid-credentials`, `mfa-rejected` |
| MfaExpired (unknown, used or expired challenge) | `410` | `mfa-expired` |
| RateLimited | `429` | `rate-limited` |
| Blocked, Outage, Rejected, Unexpected | `502` | `blocked`, `outage`, `rejected`, `unexpected` |

An empty or blank field, a password over 256 characters, or a code or challenge id over 64 characters is
`400 ValidationProblem` with a fixed message per field (the value is never echoed) and the session is not called.
Without a database the routes answer `503`; a transient database error at runtime (Npgsql `IsTransient` or SQLSTATE
classes 08, 53 or 57P) answers the same `503` problem (a fixed title, no detail) and logs a warning; any other
database error is a `500` that is logged. In Development the developer exception page (`UseDeveloperExceptionPage`)
shows the failure instead.

## 5. Data input — planned
| Method | Route | Milestone | Purpose |
| :-- | :-- | :-- | :-- |
| POST | `/api/fitindex/uploads` | exists | multipart CSV (scale or tape, detected by header); stores verbatim, re-projects `body_measurements` |
| POST | `/api/reprocess` | daily, body and activities exist | rebuild projections; body `{ from?, to?, scope? }`; returns counts |
| PUT | `/api/activities/{activityId}/workout-type` | exists | sets or clears one run's manual workout type; reprocesses that activity's own day and answers with the refreshed detail |

### Reprocess contract (daily, body and activities exist)
- `POST /api/reprocess` takes the JSON body `ReprocessRequest` `{ from?, to?, scope? }`; an empty body or `{}` means
  every projection over every day. `scope` is `daily`, `body` or `activities`; absent runs every registered
  projection in scope order. `from` and `to` are local days, inclusive, either may be absent.
- `200` with `ReprocessResponse` `{ from, to, dailyWellnessRows, bodyMeasurementRows, activityRows }`: the request's
  range echoed (`null` when absent) and the rows written per projection (`null` when it did not run). A run replaces
  the projected rows of its range with ones rebuilt from the raw rows, so a day whose raw rows are gone loses its row
  and a repeat run gives identical rows (`projected_at` aside). Scope `body` rebuilds `body_measurements` from every
  stored FitIndex upload and replaces only the rows dated in the range (the merge across uploads always sees every
  file). `400` (`application/problem+json`) for an unknown or numeric-out-of-range `scope`, for `from` after `to` and
  for a `from` or `to` year outside 1900-2200 (both inclusive, as the throttle routes; nothing is rewritten);
  `503` without a database. Two runs at the same time are serialised by a table lock.
- **Atomic across scopes.** One request is one main-database transaction: it locks the requested tables in scope
  order (`daily_wellness`, `body_measurements`, `activities` with `strength_sets`), runs every requested projection on
  that transaction and commits once, so every row it writes carries the same `projected_at` and a failure in any scope
  leaves all four derived tables as they were.
- `500` `application/problem+json` with `type` `urn:autonomics:problem:reprocess-integrity` and `title`
  "Reprocess failed." when a stored FitIndex upload cannot be parsed, or an activity's FIT file is missing, does not
  match its `fit_sha256` or cannot be decoded. The `detail` names the upload or activity id only, never file content or
  a driver message; nothing is written. Any other failure is unhandled: a transient database error answers the `503`
  problem, another database error a logged `500`, anything else an unhandled `500`.
- A SPA route: no token (`/api/internal/**` stays token-guarded).

### FitIndex upload contract (exists)
- `POST /api/fitindex/uploads` takes `multipart/form-data` with one file in the field `file`, at most 5 MiB. The bytes
  are checked first (strict UTF-8, a scale or tape header, every row valid) and then stored verbatim in
  `fitindex_uploads`, unique on sha256, under the neutral name `<kind>-<first 12 hex of sha256>.csv`; the uploaded file
  name is never read, stored, logged or returned. The body projection then re-runs over every stored file.
- `201` for a new file, `200` for bytes stored before (`alreadyStored: true`, nothing added, the projection still runs),
  both with `FitIndexUploadResponse`
  `{ uploadId, kind, filename, sha256, alreadyStored, readings, bodyMeasurementRows }` (`readings` = the file's rows
  after identical rows collapse; `bodyMeasurementRows` = rows the re-projection wrote).
- `400` `application/problem+json` with `type` `urn:autonomics:problem:fitindex-csv-invalid` for a missing or empty
  `file`, invalid UTF-8, or a file that is not a FitIndex CSV (the `detail` names a line and column, never cell text);
  nothing is stored. `413` over 5 MiB; `503` without a database. A SPA route: no token.

## 6. Read models
| Method | Route | Purpose |
| :-- | :-- | :-- |
| GET | `/api/throttle?date=` | exists: a date's (default today) Condition, directive, per-signal breakdown (`ThrottleDayDto`) |
| GET | `/api/throttle/history?from=&to=` | exists: the daily strip with the signals behind each day (`ThrottleDayDto[]`) |
| GET | `/api/summary?from=&to=` | exists: executive key numbers for a range (`SummaryResponse`) |
| GET | `/api/weekly?from=&to=` | exists: weekly rollups, Monday weeks, the weekly digest (`WeeklyResponse`) |
| GET | `/api/runs/comparisons?from=&to=` | exists: like-for-like tables per workout type, long Z2 per route (`RunComparisonsResponse`) |
| GET | `/api/strength?from=&to=` | exists: per-routine sessions and exercise max-weight matrix with deltas and, for the configured exercises, the double-progression advice read from the latest session's FIT sets (`StrengthResponse`) |
| GET | `/api/activities?from=&to=` | exists: every activity of the range with its detail (`ActivitiesResponse`) |
| GET | `/api/activities/{activityId}` | exists: one activity with its zones, matched rule and strength sets (`ActivityDetailDto`) |
| PUT | `/api/activities/{activityId}/workout-type` | exists: sets or clears the run's manual workout type (`WorkoutTypeOverrideRequest` in, `ActivityDetailDto` out) |
| GET | `/api/wellness?from=&to=&metrics=` | exists: daily series and the VO2 max trend (`WellnessResponse`) |
| GET | `/api/body?from=&to=` | exists: scale and tape readings (`BodyMeasurementDto[]`) |
| GET | `/api/body/last?kind=` | exists: the most recent reading date of one kind (`BodyLastDto`), `null` when the kind has none |
| GET | `/api/body/goal?date=` | exists: the cut tracker verdict as of a date (`BodyGoalDto`) |
| GET | `/api/export/markdown?from=&to=` | exists: the range as one Markdown report for an agent chat (`text/markdown`) |
| GET, PUT | `/api/settings` | exists: throttle options, run classification rules, long-run route rules, targets, the strength rep ranges and the training block calendar (`SettingsDto`) |
| GET, POST | `/api/settings/hr-zones` | exists: profile history, newest first (`HrZoneProfileDto[]`); POST (`NewHrZoneProfile`) inserts one at any free date |
| PUT | `/api/settings/hr-zones/{validFrom}` | exists: replaces that profile in place, keeping its `id` (`NewHrZoneProfile` in, `HrZoneProfileDto` out) |
| DELETE | `/api/settings/hr-zones/{validFrom}` | exists: deletes that profile (`204`); the activities that pointed at it are kept with no profile |
| GET | `/api/day-tags?from=&to=` | exists: the days of the range that have a tag, tags in enum order (`DayTagsDto[]`) |
| PUT | `/api/day-tags/{date}` | exists: replaces that day's tag set in full (`DayTagsRequest` in, `DayTagsDto` out); `[]` clears the day |
| GET | `/api/hypotheses` | exists: the 14 POC tests with their verdicts (`HypothesesResponse`) |

### Throttle contract (exists)
- `GET /api/throttle?date=` takes an optional ISO `date`; absent, it is the current day: today in the configured
  zone (`Calendar:TimeZone`), or the next day once `garmin_daily_raw` holds a row dated exactly that next day.
  `GET /api/throttle/history?from=&to=` takes the required inclusive range of the other read routes (a missing, bad,
  reversed or over-3660-day range is `400`). A year before 1900 or after 2200 is `400` too. Both answer `503` without
  a database, are SPA routes (no token), and read `daily_wellness` once and the settings once; the rules and their
  defaults are ANALYTICS.md §8.
- `ThrottleDayDto`: `date`, `condition` (`unknown`, `green`, `red`), `directive` (`null` when `unknown`), the three
  voting signals `hrv`, `sleep`, `readiness` and the non-voting `shortSleep` (`ThrottleShortSleepDto`: `verdict`,
  `shortestSleepS`, `nightsInWindow`) and `hrvFalling` (`ThrottleHrvFallingDto`: `verdict`, `previousValue`,
  `dropThreshold`, `lastNightMs`, each number `null` when not available). A `ThrottleSignalDto` has `verdict`
  (`fired`, `clear`, `noData`), `value`, `baseline`, `threshold` (`null` when not available), `baselineCount` (the
  values the baseline window held),
  `previousValue` (readiness only) and `lowStatusDays` (HRV only). Numbers are unrounded. Each day also carries
  `latestOvernightDate`: the latest date on or before `date` whose `daily_wellness` row has an overnight value, `null`
  when the fetched range has none. Each day also carries `trainingCalendar` (M4.64): the block week `date` sits in —
  `blockName`, `weekNumber`, `weekType` (`build`, `deload`, `push`, `test`), `retestDate` and `daysUntilRetest` — or
  `null` when no block covers it; a `deload` week softens the directive's strength guidance, ANALYTICS.md §8. The
  history has one entry per calendar day, ascending; a day with nothing to judge is `unknown`, never absent.

### Export contract (exists)
- `GET /api/export/markdown?from=&to=` takes the required inclusive range of the other read routes and answers `200`
  `text/markdown; charset=utf-8` as an attachment named `autonomics-<from>-<to>.md`: UTF-8 without BOM, LF line endings,
  one trailing newline. A missing, bad, reversed or over-3660-day range, or a year outside 1900 to 2200, is `400` with
  field errors on `from` or `to`; `503` without a database. A SPA route: no token. Nothing is stored.
- The report only formats what the read routes return (the same store calls and calculators, in `ExportService`), so
  every number is the one the pages show. It opens with the range, the generation time (in the configured zone, with its
  id), the version and a legend, then fourteen sections in a fixed order, each heading always present
  (`_No data in range._` when empty) except Weekly Digest, the one section whose heading appears only when the
  digest is non-empty: Readiness Throttle, Executive Summary, Weekly Summary, Weekly Digest, VO2 Max and Training
  Status, Training Load, HRV and Recovery, Sleep, Cardiovascular, Energy and Hydration, Body Composition, Run
  Workout Comparison, Strength, Activities. Weekly Digest prints the `GET /api/weekly` digest observations
  verbatim, one `- ` bullet each after the weekly table, under `**Week of <the digest Monday>:**` when
  `digestWeekStart` is set.
- Activities has one table per kind that has an activity (`### Runs`, `### Strength`, `### Swims`, `### Other`, each
  with its count), one row per activity, oldest first, and under the strength table one `**Exercises**` line per
  session with exercises, labelled with the session's date and start time and listing each as
  `name sets×reps-per-set @ kg` (`BW` for body weight). The activity id and name are not printed; the start time tells
  two sessions of one day apart. A note under the heading
  names the Garmin fields that are not projected.
- Cells print numbers as the wire does, a missing value as `—`, paces as `m:ss`, durations as `h:mm`, and enums by their
  wire names. The columns with no projected field (calories, cadence, running dynamics, session VO2 max, swim lengths
  and strokes) are not part of it. The run comparison's `Δ median` row prints each change signed as the Runs page does
  (`+` above zero, one decimal, two for W/bpm, a zero as `0.0`), the pace and split changes in seconds with their unit
  (`+4.4 s/km`, `-5.0 s`).

### Settings contract (exists)
- `GET /api/settings` returns the effective values: every key missing from storage takes its code default
  (the throttle keys of ANALYTICS.md §8, the 8 default run-classification rules of ANALYTICS.md §4, no long-run routes,
  targets `null`), and
  `updatedAt` is `null` until the first `PUT`.
- `PUT /api/settings` replaces every section in full and ignores `updatedAt`; `200` with the stored settings. `400`
  (`application/problem+json`, field errors) for: `minimumSignals` outside 1 to 3; `baselineDays` outside 7 to 365;
  `baselineGapDays` outside 0 to 365; `minimumBaselineDays` outside 2 to `baselineDays`; `hrvAverageDays`,
  `hrvStatusDays`, `sleepAverageDays` or `readinessAverageDays` outside 1 to `baselineDays`; `hrvStatusMinimumDays`
  outside 1 to `hrvStatusDays`; `hrvSdMultiplier` outside 0 to 5; a floor percentile not strictly between 0 and 100;
  `shortSleepHours` outside 2 to 10; `shortSleepNights` outside 1 to 7; `hrvFallingDays` outside 1 to 30;
  `hrvFallingSdMultiplier` outside 0 to 5; `hrvIntervalsFloorMs` outside null or 1 to 300; `baselineExcludedTags`
  null, listing a tag twice, or a value that is not one of the six day tags; a target (`weightMinKg`, `weightMaxKg`,
  `leanMassFloorKg`) not
  above 0 or above 1000; `weightMinKg` above `weightMaxKg`; `leanMassFloorKg` not below `weightMinKg` (or below
  `weightMaxKg` when only that is set); a weekly template count (`plannedQualityRunsPerWeek`, `plannedLongRunsPerWeek`,
  `plannedStrengthSessionsMin`, `plannedStrengthSessionsPerWeek`) outside 0 to 7, or `plannedStrengthSessionsPerWeek`
  below `plannedStrengthSessionsMin`; a rule with an empty or repeated `name`, a `namePattern` that does not compile,
  a minimum above its maximum (distance, duration, elevation gain), a `zone` outside 1 to 5, or `zone` and `minZoneS`
  not given together, an unknown `workoutType` or a null rule. A route rule (`runClassification.routes[i]`) with an
  empty or repeated `name`, a `namePattern` that does not compile, or `minElevationGainM` above `maxElevationGainM` is
  a `400` too. An exercise (`strength.exercises[i]`) with an empty or repeated (case-insensitive) `exercise`, a
  `minReps` or `maxReps` outside 1 to 100, `minReps` above `maxReps` or an `incrementKg` outside null or 0 to 100 is a
  `400` too; saving the strength section never reprocesses the activities. A block (`trainingCalendar.blocks[i]`) with
  an empty or over-80-character (trimmed) `name`, a year outside 1900-2200, an `endDate` before its `startDate`, an
  overlapping `startDate`, a `waveWeeks` that is an empty list, longer than 52 or holds an unknown week type, or a
  `retestDate` outside the block or outside 1900-2200 is a `400` too; saving the calendar never reprocesses the
  activities.
- `POST /api/settings/hr-zones` takes `validFrom`, `method`, `maxHrBpm`, `restingHrBpm`, an optional `note` and either
  all five floors or none. Without floors `percentMax` gives round(max x 0.5, 0.6, 0.7, 0.8, 0.9) and `hrr` the same
  fractions of the reserve above `restingHrBpm` (midpoints round away from zero); `garmin` needs all five. `201` with
  the stored profile; `400` when `method` is unknown, `restingHrBpm` is not below `maxHrBpm`, the floors are partial,
  not strictly ascending, not positive or above `maxHrBpm`; `409` when a profile already has that `validFrom` (also
  when a concurrent insert for the same date wins). Any other date is accepted: before the oldest, between two, or
  after the newest.
- `PUT /api/settings/hr-zones/{validFrom}` (`yyyy-MM-dd`) takes the same body and validation and replaces the profile
  with that `validFrom` in place (an `UPDATE`, so its `id` and the activities pointing at it are kept). `200` with the
  stored profile; `404` when no profile has that date; `400` when the route date is not an ISO date, or the body's
  `validFrom` differs from the route's (a profile is replaced under its own date, never moved); `503` without a
  database. A profile is deleted with `DELETE /api/settings/hr-zones/{validFrom}` below.
- `DELETE /api/settings/hr-zones/{validFrom}` (`yyyy-MM-dd`) deletes the profile with that date; the activities that
  pointed at it survive with `zone_profile_id` null (the delete and the nulling are one locked transaction). `204`
  with no body; `400` when the route date is not an ISO date (the same `validFrom` field error as the `PUT` route);
  `404` with a problem naming the date when no profile has it; `503` without a database. The delete reprocesses the
  dates the profile covered inside the same request — `from = validFrom` of the deleted profile to `to` = the
  `validFrom` of the next newer profile minus one day, or open when there is none — and `POST /api/reprocess` with
  `scope` `activities` and that range stays the manual way to rebuild them. A date before the next profile then has
  no zone, or takes an older profile's floors, which is the correct state.
- Saving reprocesses the activities inside the same request: `PUT /api/settings` reprocesses every activity when the
  run rules or the cadence-lock thresholds (`runClassification.cadenceLockHrBpm` 100..250, default 162;
  `runClassification.cadenceLockPaceSPerKm` 180..900, default 390) differ from the stored ones (a throttle-only,
  targets-only — the weekly template included — or planned-Z2-only save does not: `runClassification.z2MaxAvgHrBpm`
  80..220, default 130, and `runClassification.z2MaxZ4Min` 0..120, default 5, are graded on read by
  `GET /api/runs/comparisons` and the export, and the template by `GET /api/strength`, `GET /api/weekly` and the
  export),
  and `POST`,
  `PUT /api/settings/hr-zones` and `DELETE /api/settings/hr-zones/{validFrom}` reprocess the dates the written or
  deleted profile covers — `from = validFrom` of that profile to `to` = the `validFrom` of the next newer profile
  minus one day (after the write), or open when there is none. When the reprocess cannot use a stored upload or FIT
  file, the answer is `500` (`application/problem+json`, type `urn:autonomics:problem:reprocess-integrity`, title
  "Settings saved; the reprocess failed.", "Profile saved; the reprocess failed." or "Profile deleted; the reprocess
  failed.", detail naming the upload or activity id); the stored write is kept, and `POST /api/reprocess` with
  `scope` `activities` stays the manual way to rebuild. Every route answers `503` without a database.

### Summary and weekly contract (exists)
- Both routes take `from` and `to`, required ISO dates (`yyyy-MM-dd`), inclusive local days. A missing or unparseable
  value, or `to` before `from`, is `400` (`application/problem+json`, field errors on `from` / `to`); `503` without a
  database. There is no default range: the SPA owns the 60 to 90 day presets. A range of more than 3660 days is `400`.
- `GET /api/summary` returns `from`, `to`, `days` (calendar days), `daysWithData` (`daily_wellness` rows),
  `vo2Max { first, firstDate, latest, latestDate, change }`, the averages `hrvLastNightMsAvg`, `restingHrBpmAvg`,
  `sleepScoreAvg`, `readinessScoreAvg`, `stressAvg` (1 decimal, null days skipped, null when none), and the activity
  numbers `runSessions`, `runDistanceKm` (2 decimals), `runTimeS` (whole, moving time when positive else elapsed),
  `strengthSessions`, `swimSessions`, `totalLoad` (1 decimal, over every activity of the range, hikes included).
- `GET /api/weekly` returns `weeks`, one entry per Monday from the Monday of `from` to the Monday of `to`, oldest first,
  each **clipped to the range**: `weekStart` (the Monday), `from`, `to` (the covered days), `days`, `daysWithData`, then
  `wellness` (means, sums and the last `vo2Max`), `training` (run, strength and swim numbers, `totalLoad`),
  `adherence` (the week's score against the weekly template — `qualityRuns`/`plannedQualityRuns`,
  `longRuns`/`compliantLongRuns`/`plannedLongRuns`, `strengthSessions`/`plannedStrengthMin`/`plannedStrengthSessions`,
  `slotsMet`/`slotsTotal`; `null` while the week is clipped or in progress, ANALYTICS.md §7) and `body`
  (the last non-null value of each scale and tape column by reading time, then `seq`); plus `digestWeekStart` (the
  Monday of the digest week, the last full week of the range, null without one), `digest` (the week's
  deterministic observations in topic order, empty when no signal clears its threshold) and `review` (the weekly
  review — W's six metrics against the prior full week and the baseline mean, null when the range holds fewer than
  two full non-empty weeks). The route also reads the range's runs, the same store as `GET /api/runs/comparisons`,
  and answers `503` when either store is missing. The rules are in ANALYTICS.md §7.
- Numbers are `decimal` and rounded on output only (midpoints away from zero); a "last" value keeps its column's scale.
- Zero versus null (rule 5): an absent activity is a fact, so counts and activity sums are 0 in a week without
  activities; a daily mean, sum or last value that no day of the week has is `null`, never 0.

### Run comparisons contract (exists)
- `GET /api/runs/comparisons` takes the same required `from` / `to` range as the summary route (`400` for a missing,
  bad, reversed or over-3660-day range, `503` without a database) and groups the runs of the range, the activities with
  a stored `workout_type`, by that type. It returns `from`, `to`, `totalRuns` and `groups`: one entry per workout type
  that has at least one run, in the order `threshold`, `intervals`, `vo2max`, `sprint`, `longZ2`, `baseRecovery`,
  `trail`, `treadmill`, `other`. A range without runs is `200` with `groups: []`.
- A group has `workoutType`, `basis` (`peak` for the hard types, `steadyState` for the rest, `heartRate` for the
  treadmill group, which is never judged and nulls its pace deltas), `sessions` (oldest first,
  by start time then activity id), `deltas`, `verdict` (`insufficientData`, `improving`, `regressing`,
  `easierAtSlowerPace`, `mixed`) and `verdictSummary`. Below 6 eligible sessions (a flagged `longZ2` session is not
  eligible) `deltas` is `null` and the verdict is `insufficientData` with no `verdictSummary`; from 6 on the windows
  hold `max(3, N / 3)` sessions.
- A session has `activityId`, `date`, `typeKey`, `workoutRule`, `hrSource` (`strap`, `optical`, `unknown`),
  `hrSourceFlagged` (true when an `intervals`, `threshold` or `vo2max` session has no strap heart rate),
  `cadenceLockExcludedMin` (1 decimal, minutes held out of the zones and the decoupling as cadence lock),
  `z2ComplianceFlag` (the planned-Z2 violation of a `longZ2` session, `null` when compliant or not `longZ2`),
  `distanceKm` (2 decimals), `durationS` (moving time when positive, else elapsed, whole seconds), `avgPaceSPerKm`
  (1 decimal: `1000 / avg_speed_mps` when positive, else elapsed duration times 1000 over distance, null when
  either is not positive), `fastest1kS`, `fastest5kS`, `avgRespiration`, `trainingLoad` (1 decimal), `avgHrBpm`,
  `maxHrBpm`, `avgPowerW`, `z4Min` (1 decimal, `z4_s / 60`), `wPerBpm`, `decouplingPercent` (2 decimals). The
  activity name is never returned. Missing data is `null`, never 0: a run without zone seconds has `z4Min: null`.
- `deltas` holds `windowSize`, the window day bounds (`firstFrom`, `firstTo`, `lastFrom`, `lastTo`) and, per metric
  (`avgPaceSPerKm`, `fastest1kS`, `fastest5kS`, `avgHrBpm`, `maxHrBpm`, `z4Min`, `avgRespiration`, `avgPowerW`,
  `wPerBpm`, `trainingLoad`), the median of the last window minus the median of the first window; a metric with no
  value in a window is `null`. The verdict rules and the window sizes are in ANALYTICS.md §5.
- `verdictSummary` is built from the deltas only, in basis order (peak: fastest 1 km `s`, max HR `bpm`; steady state:
  pace `s/km`, avg HR `bpm`, respiration `brpm`), a null delta skipped, for example
  `fastest 1 km -5.0 s, max HR -2.0 bpm (first 1 vs last 1 of 2)`; `null` when the verdict is `insufficientData`.

### Strength contract (exists)
- `GET /api/strength` takes the same required `from` / `to` range as the summary route (`400` for a missing, bad,
  reversed or over-3660-day range, `503` without a database; a SPA route, no token). It returns `from`, `to`,
  `sessions`, `spanDays` (first to last session day, both counted; 0 without a session), `sessionsPerWeek`
  (`sessions / (days from..to / 7)`, the requested range's days both counted, not clipped to the data and not
  `spanDays`, so one session in 90 days is 0.1; 1 decimal, `null` without a session), `plannedSessionsPerWeek`
  (the stored weekly template's `plannedStrengthSessionsPerWeek`, default 3), `plannedSessions` (the same weeks as
  `sessionsPerWeek` times it, 1 decimal) and `compliancePercent` (done over planned times 100, 1 decimal, `0` for a
  range without a session, `null` only when nothing is planned), `totalTonnageKg`
  (summed unrounded, 1 decimal, `null` without a positive volume), `setsPerWeek` (the sessions' summed `sets` over
  the same weeks as `sessionsPerWeek`; 1 decimal; `null` when no session has a set count), `workMinutesPerWeek`
  (the sessions' summed `movingS` / 60 over the same weeks; 1 decimal; a session with moving time 0 adds nothing;
  `null` when no session has positive moving time) and `routines`, sorted ordinally by name. A range
  without sessions is `200` with `routines: []`. A strength session is `ActivityKinds.Of(...) == Strength`.
- A routine is the trimmed activity name (`Strength` when it has none): `routine`, `sessions` (by start time, then
  activity id) and `exercises` (sorted ordinally). A session has `activityId`, `date`, `durationS`, `movingS` (whole
  seconds), `sets`, `reps` and `tonnageKg` (summed over **every** stored exercise entry, `UNKNOWN`, `CARDIO` and `REST`
  included; 1 decimal; `null` without values), `avgHrBpm`, `maxHrBpm`, `anaerobicTe` and `trainingLoad` (1 decimal).
- An exercise has `exercise`, `cells`, `firstThirdKg`, `lastThirdKg` and `deltaKg` (1 decimal, rounded from the
  unrounded difference). `cells` has one entry per session of the routine, keyed by `activityId` (two sessions of one
  day stay apart): `performed`, `sets` and `reps` (summed over the session's entries of the exercise; `null` when no
  entry has a count; the SPA shows `round(reps / sets)` as the reps per set),
  `maxWeightKg` (`null` with `performed: true` is body weight, `null` when not performed), `volumeKg` and `outlier`.
  Entries with category `UNKNOWN`, `CARDIO` or `REST` (any case) and the exercise `Unknown` are not in the matrix. A
  duplicate exercise in one session takes the largest weight and the summed volume. The outlier and third rules are
  in ANALYTICS.md §6.

### Activities contract (exists)
- `GET /api/activities` takes the same required `from` / `to` range as the summary route (`400` with field errors for a
  missing, bad, reversed or over-3660-day range, `503` without a database; a SPA route, no token; read-only). It
  returns `from`, `to` and `activities`: every `activities` row whose local `date` is in the range, oldest first by
  `startTimeLocal`, then `activityId`. A range without activities is `200` with `activities: []`.
- An activity has `activityId`, `date`, `startTimeLocal` (no offset), `kind` (`run`, `strength`, `swim`, `other`,
  decided by `ActivityKinds.Of` from the type key and the workout type, never from the name), `typeKey`,
  `workoutType` (`null` unless a run), `distanceM`, `durationS` (timer) and `movingS` (whole numbers),
  `avgPaceSPerKm` (`1000 / avg_speed_mps` when positive, 1 decimal, for every kind), `elevationGainM`,
  `avgRespiration`, `aerobicTe`, `anaerobicTe`, `trainingLoad`, `fastest1kS`, `fastest5kS` (1 decimal), `wPerBpm`,
  `decouplingPercent` (2 decimals), `avgHrBpm`, `maxHrBpm`, `avgPowerW`, `hrSource` and `z1Min` to `z5Min` (1 decimal,
  `z_s / 60`, `null` without zone seconds). Missing data is `null`, never 0.
- Strength sessions also have `sets`, `reps` and `tonnageKg` (the sums of the strength contract: every stored entry,
  1 decimal) and `exercises`: one `{ exercise, sets, reps, maxWeightKg }` per exercise name in entry order, the
  `UNKNOWN`, `CARDIO` and `REST` entries and the exercise `Unknown` left out, a repeated name summed and its heaviest
  weight kept. For any other kind `sets`, `reps` and `tonnageKg` are `null` and `exercises` is `[]`.
- The activity name and the location are never returned (the name can hold a place), and fields that `activities` does
  not hold (calories, cadence, running dynamics, session VO2 max, swim lengths and strokes) are not part of it.

### Activity detail contract (exists)
- `GET /api/activities/{activityId}` returns one activity as `ActivityDetailDto`: the list entry (`activity`),
  `workoutRule` (the matched rule's name, `null` when none matched), `zoneProfile` (the profile the session was
  projected with, `null` without one), `zones` and `strengthExercises`. `404` without such an activity, `500` when a
  strength row's stored FIT file is missing, does not match its hash or cannot be decoded, `503` without a database;
  read-only, no token, and the activity name is never returned. The blob database is required for a strength
  session with a stored FIT file: without it the stored FIT file counts as missing and the same `500` is returned.
- `zones` holds the five zones against `zoneProfile`: `zone` (1..5), `floorBpm`, `ceilingBpm` (the next floor minus
  one, `null` for zone 5), `minutes` (`z_s / 60`, 1 decimal) and `percent` (of the sum of the five zone seconds,
  1 decimal, `null` when the sum is 0). It is empty when the profile is missing or there are no zone seconds.
- `strengthExercises` is `null` unless the activity is a strength session and its stored zip holds a FIT file: one
  `{ exercise, sets }` per exercise in first-appearance order, the `Cardio`, `UNKNOWN` and `null` category sets and
  the exercise `Unknown` left out; each set has `setNumber` (from 1), `reps`, `weightKg` (1 decimal, `null` for a
  missing weight or a bodyweight set), `durationS` (1 decimal) and `topSet` — the greatest weight, then the most
  repetitions, then the earliest, exactly one per exercise.

### Wellness and body contract (exists)
- Both routes take the required inclusive `from` / `to` range of the other read routes (`400` with field errors for a
  missing, bad, reversed or over-3660-day range, `503` without a database; SPA routes, no token; read-only).
- `GET /api/wellness` returns `WellnessResponse`: `from`, `to`, `metrics`, `days` and `vo2Trend`. `days` has one
  `DailyWellnessDto` per stored `daily_wellness` row of the range, ascending by `date`. A day without a row is absent
  (never zero-filled) and a column without data is `null`, never `0`. This is contract rule 5 by structure: there is
  no per-cell reason field, a missing day has no row, and `notSynced` is M2 sync state. A `DailyWellnessDto` has
  `date` plus the value columns of `daily_wellness` in camelCase, without `trainingDeviceId`, `sourceEndpoints`,
  `projectorVersion` and `projectedAt`. ACWR is Garmin's own ratio; the load balance targets, the acute load with its
  optimal band and the HRV baseline band are Garmin's stored ranges (`null` before February 2024 and while an HRV
  baseline is being established).
- `metrics` takes exactly the camelCase field names (ordinal, case-sensitive), comma separated and/or repeated; absent
  or empty means all. An unknown key (`date` is one: it is always returned) is `400` with `errors.metrics` naming the
  keys. An unselected field is `null`, and the response `metrics` echoes the effective keys (sorted, all of them when
  defaulted), so a selected `null` stays unambiguous. The chart families map to keys as follows.

  | Family | Keys |
  | :-- | :-- |
  | VO2 and ACWR | `vo2Max`, `fitnessAge`, `acwr`, `trainingStatus`, `fitnessTrend` |
  | Load balance | `loadAerobicLow`, `loadAerobicHigh`, `loadAnaerobic`, `loadBalanceFeedback` |
  | Load balance targets | `loadAerobicLowTargetMin`, `loadAerobicLowTargetMax` |
  | Load balance targets (continued) | `loadAerobicHighTargetMin`, `loadAerobicHighTargetMax` |
  | Load balance targets (anaerobic) | `loadAnaerobicTargetMin`, `loadAnaerobicTargetMax` |
  | Acute load | `acuteLoad`, `chronicLoad`, `acuteLoadOptimalMin`, `acuteLoadOptimalMax`, `acwrStatus` |
  | HRV and recovery | `hrvLastNightMs`, `hrv7dAvgMs`, `hrvStatus`, `readinessScore`, `recoveryTimeH`, `restingHrBpm` |
  | HRV baseline | `hrvBaselineLowUpperMs`, `hrvBaselineBalancedLowMs`, `hrvBaselineBalancedUpperMs` |
  | Body battery | `bodyBatteryCharged`, `bodyBatteryDrained` |
  | Sleep | `sleepScore`, `sleepS`, `sleepDeepPercent`, `sleepRemPercent`, `sleepStressAvg` |
  | Vitals | `bpSystolic`, `bpDiastolic`, `maxHrBpm`, `spo2AvgPercent`, `spo2LowestPercent` |
  | Vitals (continued) | `spo2SleepAvgPercent`, `respirationWakingAvg`, `respirationSleepAvg`, `stressAvg` |
  | Acclimation | `heatAcclimationPercent`, `altitudeAcclimationPercent` |
  | Daily table | `steps`, `vigorousMinutes`, `activeKcal`, `bmrKcal`, `hydrationMl`, `sweatLossMl` |

- `vo2Trend` is `null` unless `vo2Max` is selected and some stored day has a VO2 max. Otherwise it is a
  `Vo2TrendDto` with `days` (`date`, measured `vo2Max`, `null` when interpolated, `rollingMean`, `slope`) and `phases`
  (`kind` of `improvement`, `decline`, `plateau`, `start`, `end`, `days`, `startMean`, `endMean`, `change` and the
  annotations `loadAerobicHighAvg`, `loadAerobicLowAvg`, `stressAvg`, `hrvLastNightMsAvg`, each `null` when no day of
  the phase has a value). The trend is computed over the whole history so a zoom never moves a phase; `days` are those
  of the range and `phases` the ones overlapping it, unclipped. Segmentation uses full precision; the output rounds
  away from zero (means, change and annotations to 2 decimals, `slope` to 4). The rules are ANALYTICS.md §9.
- `GET /api/body` returns `BodyMeasurementDto[]`: every reading dated in the range, ordered by `measuredLocal`, `kind`,
  `seq`. A reading has `kind` (`scale`, `tape`), `measuredLocal` (as written in the CSV, no offset), `seq`, `date` and
  every value column of `body_measurements` (`null` where the file marks it missing), without the upload id and the
  projector columns, and `weightTrendKg`: the smoothed weight at each scale reading that has a weight (`null` on
  tape readings and weightless ones), computed over the whole history up to the range end and rounded to 2 decimals
  away from zero (ANALYTICS.md §10). Picking the last reading of a day stays in the UI (ANALYTICS.md §2).

### Body goal contract (exists)
- `GET /api/body/goal?date=yyyy-MM-dd` returns the `BodyGoalDto` verdict as of the required `date`: `400` with
  `errors.date` for a missing or bad date, `503` without a database. SPA route, no token; read-only.
- `weightTrendKg` is the ANALYTICS.md §10 trend at the last scale reading up to `date`; `weightRateKgPerWeek` is the
  least-squares slope of the raw readings over the 28-day window before it (`null` under four readings spanning
  fourteen days). `bandPosition`, `bandDistanceKg` and `bandEta` place the trend against the stored `targets` band;
  `bandEta` is `null` when the trend moves away from the band or the projection exceeds ten years.
- `fatFreeTrendKg`, `fatFreeRateKgPerWeek`, `floorMarginKg`, `leanShare` and `leanStatus` do the same for the
  fat-free mass against `targets.leanMassFloorKg`; the rules and the BIA caveat are ANALYTICS.md §11.
- `targets` echoes the effective settings, `windowDays` is always 28 and `lastReadingDate` is `null` without
  readings; without readings `bandPosition` and `leanStatus` are `unknown` and every other value is `null` too.

### Day tags contract (exists)
- The tags are user input in their own table (`day_tags`, DATA-MODEL.md §5): no raw source, so no projection and no
  `POST /api/reprocess` ever touches them, and they survive a reprocess. SPA routes, no token; the Origin rule applies
  to the write.
- One tag set per day. `PUT /api/day-tags/{date}` with `{"tags": [...]}` replaces that day's set in full (contract
  rule 4 by full replacement, like the settings); `{"tags": []}` clears the day. A chip toggle sends the full set.
- `DayTag` is one of `illness`, `travel`, `alcohol`, `injury`, `race`, `fast`; the database CHECK keeps the same six
  texts, so an unknown tag is a `400` at the API and cannot be stored at all.
- `GET /api/day-tags?from=&to=` returns `DayTagsDto[]` for the days of the range that have a tag, ascending by
  `date`; a day without a tag is absent. Each `tags` array is in enum order (`illness`, `travel`, `alcohol`,
  `injury`, `race`, `fast`), never text order; a `PUT` answer is the stored set, duplicates collapsed.
- `400` with field errors for a missing, bad or reversed range, a day outside 1900–2200, a missing or `null`
  `tags`, or an unknown tag; `503` without a database.

### Workout-type overrides contract (exists)
- The manual workout type is user input in its own table (`activity_workout_overrides`, DATA-MODEL.md §5): the
  activity projection applies it and no projection and `POST /api/reprocess` ever deletes it, so an override
  survives a reprocess and a rule edit. SPA route, no token; the Origin rule applies to the write.
- `PUT /api/activities/{activityId}/workout-type` takes `WorkoutTypeOverrideRequest` `{ "workoutType": ... }`: the
  property is required, so `{}` is `400`, while an explicit `{"workoutType": null}` clears the override. The value is
  one of the nine `WorkoutType` wire names; anything else is `400`. On success the server saves or clears the
  override, reprocesses the activity's own local day (`From = To` the stored date, no request token) and answers
  `200` with the refreshed `ActivityDetailDto`: the overridden type, `workoutRule` `Manual override` and
  `workoutTypeOverridden` `true`.
- Only a run may be overridden; any other kind is `400` with a `workoutType` field error and nothing is written. An
  unknown id is `404`; without a database, `503`. When the reprocess after the stored write cannot use a stored
  upload or FIT file the answer is `500` (`type` `urn:autonomics:problem:reprocess-integrity`, title "Override
  saved; the reprocess failed."), and the stored write is kept, exactly as a settings write's is.
- The projection (ANALYTICS.md §4) applies the override to a run above the rules and the treadmill check; a non-run
  ignores it. Overriding a treadmill run to an outdoor type restores its decoupling, an override to `treadmill`
  keeps it hidden. Runs comparisons and the Z2 compliance grading read the overridden type unchanged.

### Hypotheses contract (exists)
- `GET /api/hypotheses` takes no parameters and runs the M4.3 hypothesis engine (ANALYTICS.md §12) over the whole
  history of `daily_wellness` and `body_measurements` on every call; nothing is stored. `503` without a database;
  with no parameters there is no `400`.
- The answer is `HypothesesResponse`: `weeks`, `firstWeek` and `lastWeek` of the dense Monday-Sunday span,
  `familySize` (the tests that entered the Benjamini-Hochberg family) and the 14 `tests` in definition order.
  Each test carries every field of its fit; the statistics are rounded away from zero (r 3 decimals, coefficient
  and standard error 5, t 3, R² 4) and `pRaw`/`pAdjusted` are unrounded two-sided Student's t p values (df n − 2,
  M4.60). A test without a fit has every statistic `null`, its `failure`
  (`none`, `insufficientData`, `constantPredictor`) and the `insufficientData` verdict; the golden dataset spans
  11 weeks, below the minimum of 15 kept pairs, so its snapshot pins the shape, not fitted numbers.

## 7. Contract rules
1. **DTOs live in `Autonomics.Models`** and are the contract. A breaking change (removed or renamed field, changed
   type or meaning) is a contract change named in the task's brief.
2. **`wireContract.json`** (in the SPA source) lists every wire enum and **every DTO shape**; a C# unit test reflects
   `Autonomics.Models` and a vitest test plus `tsc` check the TypeScript side against the same file. To regenerate
   after a model change, run the `cp` command the failing C# test prints, then `make format`.
3. **Golden payload snapshots** pin the `200` body of every read model byte for byte
   (`src/Autonomics.ComponentTests/ApiGoldenSnapshotTests.cs`, files in
   `src/Autonomics.ComponentTests/Baselines/Api/api-<route>.json`), from one made-up dataset built from raw input and
   `POST /api/reprocess`. A drift in shape, key order, rounding or null handling fails `make test` with the first
   differing line and a printed `cp` command. To accept a deliberate change, run that `cp`, read the `git diff` of the
   baseline and commit it with the code change; there is no update flag and no baseline is ever created by a test run.
4. Read endpoints never call Garmin; mutating SPA routes are idempotent where they can be (uploads by sha256, settings
   by full replacement).
5. Missing data is `null` with the reason available (`"noData"`, `"notSynced"`), never `0`.
