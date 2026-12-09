# Autonomics — Garmin Integration

How `Autonomics.Garmin` authenticates, what it fetches, how the sync behaves, and how it fails safely. Built in M2;
the mock (`tools/Autonomics.MockGarmin`) is what development and tests talk to.

## 1. What the POC proves works today
The POC (`../FitnessHealth/export_garmin.py`) uses the Python package **`garminconnect` 0.3.3**. That version no longer
depends on `garth`: its own `client.py` logs in through a **cascade of five strategies** (iOS mobile SSO API with and
without a browser-TLS fingerprint via `curl_cffi`, the SSO embed widget, the Connect portal) and turns the resulting
service ticket into tokens from Garmin's **DI OAuth2 service**
(`https://diauth.garmin.com/di-oauth2-service/oauth/token`), refreshing them before expiry. Only credential errors and
MFA stop the cascade; `429` and transport errors fall through to the next strategy.

**Consequence for the blueprint's "port garth's OAuth1 + OAuth2"**: the reference to port is `garminconnect` 0.3.3's
`client.py` (pinned, read from the POC's venv), not `garth`. Two strategies rely on `curl_cffi` impersonating a browser
TLS fingerprint, which .NET `HttpClient` cannot do. **The first M2 task is a spike**: implement the plain-HTTP mobile
strategy in C# and try it once against the real service (run by the user, never by an agent); its result decides
between pure C# (blueprint) and a minimal auth sidecar. It is recorded as a decision for the user.

## 2. Authentication and token lifecycle
- **Credentials**: the e-mail comes from the k8s Secret `garmin-identity` (`Garmin__Email`, uploaded with
  `make garmin-secret-upload[-prod]`); the password is typed into the re-auth modal, used for one login, and never
  stored, logged or echoed in an error. Request bodies of `/api/auth/garmin/**` are never logged (no HTTP body
  logging, no password or MFA code in traces or spans), and those routes are served on `websecure` only, with no
  plain-HTTP route.
- **MFA**: when Garmin asks for a code, the in-flight SSO state (cookies, CSRF, ticket context) is parked in an
  in-memory cache for 5 minutes under a random `challengeId`; `POST /api/auth/garmin/mfa` resumes it. One replica with
  the `Recreate` strategy keeps that cache valid.
- **Tokens**: the token set (DI OAuth2 access + refresh, expiries, client id; plus any legacy OAuth1 pair if the
  chosen flow needs it) is stored in the single-row `garmin_auth_state`, encrypted with ASP.NET Core Data Protection.
  Where the Data Protection key ring lives (k8s Secret/PV vs. the database) and whether backups include it is an M2
  decision: tokens without keys are useless after a restore, which is acceptable (re-auth) but must be documented.
- **Refresh**: before each sync, refresh when the access token expires within 5 minutes.

### Status machine
```
            login ok / mfa ok                      refresh fails, 401/403
   Failed ──────────────────▶ Connected ──────────────────────────────▶ Expired
     ▲  ▲                        ▲  │                                      │
     │  └── wrong password ──────┼──┘ login needs MFA                      │ login (user)
     │                           │      ▼                                  ▼
     └──── MFA wrong/expired ── MfaPending ◀──────────────────────────────┘
```
Only `Connected` lets a sync contact Garmin. Every other status makes the scheduled sync record a `skipped` run and
return, so an expired session never turns into repeated logins (which is how an IP gets a Cloudflare block).

## 3. What is fetched
Daily endpoints (one call per day each; stored per `(date, endpoint)` in `garmin_daily_raw`), with the Connect API
paths `garminconnect` 0.3.3 uses where they resolve statically; the rest are read from its source in the M2 brief:

| Endpoint key | `garminconnect` method | Connect path |
| :-- | :-- | :-- |
| `summary` | `get_user_summary` | `/usersummary-service/usersummary/daily` |
| `sleep` | `get_sleep_data` | `/wellness-service/wellness/dailySleepData` |
| `heart_rate` | `get_heart_rates` | `/wellness-service/wellness/dailyHeartRate` |
| `steps` | `get_steps_data` | (resolve in brief) |
| `training_status` | `get_training_status` | `/metrics-service/metrics/trainingstatus/aggregated` |
| `stress` | `get_all_day_stress` | `/wellness-service/wellness/dailyStress` |
| `body_battery` | `get_body_battery` | `/wellness-service/wellness/bodyBattery/reports/daily` |
| `blood_pressure` | `get_blood_pressure` | (resolve in brief) |
| `hydration` | `get_hydration_data` | `/usersummary-service/usersummary/hydration/daily` |
| `respiration` | `get_respiration_data` | `/wellness-service/wellness/daily/respiration` |
| `spo2` | `get_spo2_data` | `/wellness-service/wellness/daily/spo2` |
| `hrv` | `get_hrv_data` | `/hrv-service/hrv` |
| `training_readiness` | `get_training_readiness` | `/metrics-service/metrics/trainingreadiness` |
| `max_metrics` | `get_max_metrics` | `/metrics-service/metrics/maxmet/daily` |
| `floors` | `get_floors` | `/wellness-service/wellness/floorsChartData/daily` |
| `weigh_ins` | `get_daily_weigh_ins` | `/weight-service` (+ daily path, resolve in brief) |
| `intensity_minutes` | `get_intensity_minutes_data` | (resolve in brief) |
| `stats_and_body` | `get_stats_and_body` | composite of `get_stats` + `get_body_composition` |
| `rhr_day` | `get_rhr_day` | `/userstats-service/wellness/daily` |
| `fitnessage` | `get_fitnessage_data` | (resolve in brief) |

Activities: the activity list (paged by 100, newest first) → `garmin_activity_raw.meta`; the ORIGINAL download (a zip
holding the `.fit`) → `activity_fit_blobs`. Profile payloads → `garmin_profile_raw`: `user_profile`
(`/userprofile-service/userprofile/user-settings`), `devices` (`/device-service/deviceregistration/devices`),
`personal_records` (`/personalrecord-service/personalrecord/prs`), `gear`.

## 4. Sync behaviour
- **Schedule** (CronJobs, `timeZone: America/Los_Angeles`): `30 5,6,7 * * *` (morning cluster: last night's sleep,
  HRV and readiness land after waking) and `0 9,12,15,17,19,21,23 * * *`; nothing between 23:00 and 05:00. "Sync now"
  in the SPA runs the same code with `trigger = manual`.
- **Window**: the first successful run of the local day re-fetches the last **7 days** of every daily endpoint (Garmin
  keeps revising recent days; the POC froze partial days forever, e.g. a day stuck at 66 steps); later runs fetch
  today and yesterday. Upserts replace the payload and bump `fetched_at`.
- **Activities**: incremental — list until an already-known `activity_id`; download the FIT for each new one.
- **One at a time**: a process-wide lock; a second trigger while running returns `409` (manual) or records `skipped`.
- **Pacing**: requests are sequential with a small delay; a `429` stops the run (`failed`, retry next tick), never a
  tight retry loop.
- **Afterwards**: re-project the touched days and activities, then record counts in `sync_runs`.

## 5. FIT extraction
`Autonomics.Garmin.Fit.FitScalarExtractor.Extract(zipBytes, zoneProfile)` decodes the original zip's `.fit` in memory
with the official Garmin FIT SDK (NuGet `Garmin.FIT.Sdk`, namespace `Dynastream.Fit`) and returns a
`FitActivityScalars` (`Version = 1`, raised on any rule change): `HrSource`, the zone profile id and zone seconds
`Z1S`..`Z5S`, `DecouplingPercent`, `Fastest1kS`, `Fastest5kS`, `AvgHrBpm`, `AvgPowerW`, `WPerBpm`. It is pure: no I/O,
no clock, no time series stored. A zip without a `.fit` returns null (the GPX-only activities); several `.fit` members,
a bad zip or a failed integrity check throw `FitDecodeException`. The rules are in
[ANALYTICS.md](ANALYTICS.md) section 3. A `device_info` with `device_type` 120 is a heart-rate strap
(`hr_source = strap`); a BLE strap is not detected by that rule.

## 6. Mock server (`tools/Autonomics.MockGarmin`)
A small ASP.NET app that plays Garmin for development, component tests and the in-cluster end-to-end run: SSO login
(success, wrong password, MFA required, MFA wrong), the DI token endpoint (issue, refresh, refresh failure), every
daily endpoint and the activity list/download, served from scrubbed samples under `resources/samples/`. Failure modes
are switchable per request (`X-Mock-Scenario` header or an admin route) so tests can force `401`, `429` or an expired
refresh. The local deployment points `Garmin:BaseUrls` at the mock; production points at Garmin.
