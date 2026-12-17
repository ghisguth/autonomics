# Autonomics — Garmin Integration

How `Autonomics.Garmin` authenticates, what it fetches, how the sync behaves, and how it fails safely. Built in M2;
the mock (`tools/Autonomics.MockGarmin`) is what development and tests talk to.

## 1. What the POC proves works today
The POC (`$POC_DIR/export_garmin.py`) uses the Python package **`garminconnect` 0.3.3**. That version no longer
depends on `garth`: its own `client.py` logs in through a **cascade of five strategies** (iOS mobile SSO API with and
without a browser-TLS fingerprint via `curl_cffi`, the SSO embed widget, the Connect portal) and turns the resulting
service ticket into tokens from Garmin's **DI OAuth2 service**
(`https://diauth.garmin.com/di-oauth2-service/oauth/token`), refreshing them before expiry. Only credential errors and
MFA stop the cascade; `429` and transport errors fall through to the next strategy.

**Consequence for the blueprint's "port garth's OAuth1 + OAuth2"**: the reference to port is `garminconnect` 0.3.3's
`client.py` (pinned, read from the POC's venv), not `garth`. `curl_cffi` impersonates a browser TLS fingerprint,
which .NET `HttpClient` cannot do, and it drives three of the five login strategies and, whenever it is installed (the
POC venv has it), every DI exchange and refresh. So the POC proves plain-HTTP Connect API calls, but a plain-HTTP login,
DI exchange or refresh is unproven, and the app refreshes before every sync. The first M2 task (1.1) is a spike whose
result decides between pure C# (blueprint), a login sidecar and a manual token import.

### 1.1 Login spike (M2.1)
`tools/Autonomics.GarminProbe` is a kept diagnostic: re-run it whenever Garmin's login changes. It is run by the user
in their own terminal, never by an agent or a test (tests use an in-process stub; MockGarmin speaks the same protocol,
proven by a parity test that runs the library's protocol classes against it in-process). The probe calls the
production classes in `Autonomics.Garmin.Auth` (it owns no protocol code of its own), so the diagnostic and the app
cannot drift apart. It runs
in `mcr.microsoft.com/dotnet/aspnet:11.0`, the app's base image, because .NET's TLS ClientHello depends on the OS and
only a Linux run is evidence for production. A run directly on a Mac is not evidence.

Steps, one request each (the DI exchange tries up to four client ids) and no retries (it stops at the first step that
fails; in `refresh` mode a rejected first `api-get` is recorded and the refresh still runs, as the stored access token
is usually expired): `sso-login` (the iOS mobile login,
`POST sso.garmin.com/mobile/api/login`), `mfa-verify` (only when asked), `di-exchange` (the service ticket over the DI
client ids), `api-get` (GET `socialProfile`), `di-refresh`, `api-get`.

```bash
make MODE=refresh TOKENS=<POC checkout>/data/garmin/tokens/garmin_tokens.json garmin-probe
make MODE=login garmin-probe
```

1. `refresh` first: it needs no SSO and no password. It reads the POC's token JSON (the file stays where it is; it is
   mounted read-only and Autonomics never imports it). A refresh may rotate the token, and then the POC's next run logs
   in afresh. `TOKENS` must lie under your home directory.
2. `login`: type `yes`, then the e-mail, the password and the MFA code if asked. All three are typed at the probe's own
   hidden prompts, never passed as an argument or an environment variable.
3. Copy only the two evidence blocks (`--- garmin-probe evidence ---` to `--- end ---`) into the follow-up row. Say
   whether the Mac and the production machine share a public IP (yes or no), and pick an option from the table.

Each request prints one line: `step= status= body=json|html|other result= server= cf-mitigated= ms=`, and the DI
steps add `client= tried= keys= access-lifetime-s= refresh-lifetime-s= new-refresh=`. The last line is
`verdict=GO|BLOCKED|RATE_LIMITED|CREDENTIALS|REJECTED|ERROR at=<step>`; the exit code is 0 only on GO.

**Never printed, logged or stored**: the e-mail, password, MFA code, service ticket, tokens, cookies, any response body,
and any JWT claim other than `client_id`, `exp` and `iat` (which give the lifetimes). Tokens stay in memory.

| Evidence (verdicts) | Options for the user |
| :-- | :-- |
| login GO (refresh, API GO) | pure C# (the blueprint); no token import needed |
| login BLOCKED, refresh GO | login sidecar (garminconnect + `curl_cffi`, login only) or manual token-JSON import |
| refresh BLOCKED | a sidecar owns login and refresh; C# calls the API with its access token |
| API BLOCKED | stop: M2 needs re-scoping |
| RATE_LIMITED | run once more the next day; a second 429 counts as BLOCKED |
| CREDENTIALS / `refresh` REJECTED at `di-refresh` | re-run `login` once (no transport evidence) / the POC refresh token is stale |

**Result:** run by the user on 2026-12-10 in the app's base image (linux-arm64, OpenSSL 3.5). Both verdicts GO
(`verdict=GO at=api-get` for each): `refresh` (api-get, di-refresh, api-get) and `login` (sso-login with MFA,
mfa-verify, di-exchange, api-get, di-refresh, api-get). Cloudflare answered every request (`server=cloudflare`) and
mitigated none (`cf-mitigated=-`); no 429. The Mac and the production machine share a public IP: yes.
- The DI client `GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2` worked first try (`tried=1`) for exchange and refresh.
- The refresh token rotates on every refresh (`new-refresh=yes`): the new set must be saved in the same transaction, and
  a lost rotated token forces a re-login. Its lifetime is opaque, so a rejected refresh means Expired.
- The access lifetime is about 21 to 28 hours (`access-lifetime-s` 77120 to 102307); the refresh before each sync stays.
- The exchange response after MFA adds `mfa_token` and `mfa_expiration_timestamp(_millis)`; M2.13 mocks it; M2.3 does
  not keep them (see Tokens in section 2).
- **Decision (user, 2026-12-10):** pure C# (the blueprint), the DI-OAuth2 flow, no sidecar and no token import. The
  POC's stored refresh token may now be stale: accepted, the POC is retiring. Follow-up row: M2.14 (T0 docs).

## 2. Authentication and token lifecycle
- **Credentials**: the e-mail comes from the k8s Secret `garmin-identity` (`Garmin__Email`, uploaded with
  `make garmin-secret-upload[-prod]`); the password is typed into the re-auth modal, used for one login, and never
  stored, logged or echoed in an error. Request bodies of `/api/auth/garmin/**` are never logged (no HTTP body
  logging, no password or MFA code in traces or spans), and those routes are served on `websecure` only, with no
  plain-HTTP route.
- **MFA**: when Garmin asks for a code, the login's whole session (its cookie jar and the MFA method) is parked in an
  in-memory store (`MfaChallengeStore` in `Autonomics.Garmin.Auth`) for 5 minutes under a random `challengeId` (32
  random bytes, base64url); `POST /api/auth/garmin/mfa` resumes it. A challenge is expired when
  `now >= createdAt + 5 min`. It allows **one attempt**: the verify takes the challenge out of the store, so a wrong
  code ends it (status Failed) and the user logs in again. The store never holds the e-mail or the password. One replica
  with the `Recreate` strategy keeps that cache valid; after a pod restart the challenge is gone and the verify answers
  `MfaExpired`.
- **Tokens**: the token set (`GarminTokenSet`: DI-OAuth2 access token, refresh token, client id, and the access
  token's expiry) is stored in the single-row `garmin_auth_state`, encrypted with ASP.NET Core Data Protection. The
  expiry is the JWT `exp`, else the time of the exchange plus `expires_in`, else that time (so the next sync
  refreshes). `mfa_token` and `mfa_expiration_timestamp(_millis)` are not kept: nothing reads them, and a re-login gets
  new ones. The flow is DI-OAuth2 only; there is no OAuth1 pair.
  The key ring is the table `data_protection_keys` in `autonomics`, beside `garmin_auth_state`, so one dump restores
  both; a new key every 90 days (the framework default) is a new row. The key XML is stored unencrypted (no XML
  encryptor), so a dump or database access opens the tokens.
- **Refresh**: before each sync, refresh when the access token expires within 5 minutes
  (`GarminTokenSet.NeedsRefresh`). The refresh token **rotates** on every refresh and a used one is rejected: the set a
  refresh returns is the only valid one, so it is stored before any Connect call, and a lost set means the next refresh
  is rejected and the user logs in again. Refreshes of one set must be serialized (the second would be rejected and
  wrongly mark the session Expired). `Autonomics.Garmin.Auth` returns `Refreshed` (store), `Rejected` (400
  `invalid_grant`, 401 `invalid_client`, a 403 JSON: status Expired) or `Transient` (429, a block page, 5xx, transport
  error, a garbled reply: status unchanged, the next tick retries).

### Re-auth banner, login dialog and the catch-up sync
- The header shows the connection state (`GET /api/auth/garmin/status`, re-read every minute). **Connected** or an
  unreadable state shows nothing. **NotConfigured** shows "Garmin is not configured: no e-mail is set." with no button.
  **Expired**, **MfaPending** and **Failed** show a banner with a Log in button (Failed names the reason from
  `lastError`; an unknown code is shown as is).
- The login dialog takes the password, then the MFA code with a countdown from the server's `challengeExpiresAt`, then
  says connected. At zero it returns to the password step without a request; a rejected or expired code also returns
  to the password step, because a challenge allows one attempt. The password and the code are read from uncontrolled
  inputs once, sent, and dropped: no query or mutation cache, no storage. The `challengeId` lives only in the dialog's
  component state.
- A successful login (or MFA step) starts one `catchUp` sync (`SyncTrigger.CatchUp`) in the background, and the page
  refreshes when the newest run finishes. "Sync now" is a `manual` run and is enabled only while Connected.
- **Development guard**: outside Production the app refuses to start when a Garmin base URL names `garmin.com`, so a
  local login can only reach MockGarmin (`appsettings.Development.json`, `deployment-local.yaml`).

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

`IGarminSession` (in `Autonomics.Garmin.Auth`, implemented in the app) owns the machine: one in-process semaphore
serializes every login, MFA verify, refresh and write, which is enough because every caller is in this one process (the
CronJobs call the app's HTTP route and the deployment is one replica with `Recreate`); a second replica would need a
row lock. The migration seeds the row as `Expired`, so a fresh install reads as "log in"; with no `Garmin:Email` the
status reads as `NotConfigured` (computed, never stored). Tokens that the Data Protection ring cannot open (a lost ring,
a foreign dump) turn the row `Expired` with `last_error = TokensUnreadable`. A refreshed set whose save fails is kept in
memory and saved first on the next call, and the call that refreshed answers `Unavailable(TokenSaveFailed)`.

Safety rules of the machine (M2.21), all under the gate:
- **A login or MFA verify is refused while `Connected`**: `Failed/AlreadyConnected`, answered `409 already-connected`;
  Garmin is not contacted and nothing is written, so a stale tab or a LAN request can never erase the valid token set
  (only a successful login result writes over a Connected row). A broken Connected session still reaches a login: a
  rejected refresh writes `Expired`.
- **Login lockout**: after a login or MFA result `RateLimited`, `Blocked` or `Outage`, further logins and MFA steps
  answer `429 rate-limited` for 15 minutes (`GarminSessionService.LoginCoolDown`) without calling Garmin or writing.
  It is in memory only, so a restart clears it. `InvalidCredentials` never locks: a typo costs nothing.
- **`KeyRingUnavailable` vs `TokensUnreadable`**: when the ring fails to load because of infrastructure (the
  `CryptographicException` has a `DbException`, `TimeoutException`, `IOException` or `SocketException` anywhere in its
  inner chain), the access call answers `Unavailable(KeyRingUnavailable)` and the row is untouched; the next call
  retries the load, so the next sync tick is the retry. Only a ring that truly lacks the key (no such inner exception)
  writes `Expired/TokensUnreadable`.
- **Recovery from a truly unreadable ring while Connected**: `GetStateAsync` never decrypts, so the row stays
  `Connected` (and a login answers `409`) until a sync or Sync now calls `GetAccessAsync`, which writes
  `Expired/TokensUnreadable`; then a login works.

## 3. What is fetched
Daily endpoints (one call per day each; stored per `(date, endpoint)` in `garmin_daily_raw`), with the Connect API
paths `garminconnect` 0.3.3 requests. `{u}` is the display name (from `socialProfile`), `{d}` a `yyyy-MM-dd` date:

| Endpoint key | `garminconnect` method | Connect request |
| :-- | :-- | :-- |
| `summary` | `get_user_summary` | `/usersummary-service/usersummary/daily/{u}?calendarDate={d}` |
| `sleep` | `get_sleep_data` | `/wellness-service/wellness/dailySleepData/{u}?date={d}&nonSleepBufferMinutes=60` |
| `heart_rate` | `get_heart_rates` | `/wellness-service/wellness/dailyHeartRate/{u}?date={d}` |
| `steps` | `get_steps_data` | `/wellness-service/wellness/dailySummaryChart/{u}?date={d}` |
| `training_status` | `get_training_status` | `/metrics-service/metrics/trainingstatus/aggregated/{d}` |
| `stress` | `get_all_day_stress` | `/wellness-service/wellness/dailyStress/{d}` |
| `body_battery` | `get_body_battery` | `/wellness-service/wellness/bodyBattery/reports/daily?startDate={d}&endDate={d}` |
| `blood_pressure` | `get_blood_pressure` | `/bloodpressure-service/bloodpressure/range/{d}/{d}?includeAll=True` |
| `hydration` | `get_hydration_data` | `/usersummary-service/usersummary/hydration/daily/{d}` |
| `respiration` | `get_respiration_data` | `/wellness-service/wellness/daily/respiration/{d}` |
| `spo2` | `get_spo2_data` | `/wellness-service/wellness/daily/spo2/{d}` |
| `hrv` | `get_hrv_data` | `/hrv-service/hrv/{d}` |
| `training_readiness` | `get_training_readiness` | `/metrics-service/metrics/trainingreadiness/{d}` |
| `max_metrics` | `get_max_metrics` | `/metrics-service/metrics/maxmet/daily/{d}/{d}` |
| `floors` | `get_floors` | `/wellness-service/wellness/floorsChartData/daily/{d}` |
| `weigh_ins` | `get_daily_weigh_ins` | `/weight-service/weight/dayview/{d}?includeAll=True` |
| `intensity_minutes` | `get_intensity_minutes_data` | `/wellness-service/wellness/daily/im/{d}` |
| `stats_and_body` | `get_stats_and_body` | the `summary` request plus `/weight-service/weight/dateRange?startDate={d}&endDate={d}` |
| `rhr_day` | `get_rhr_day` | `/userstats-service/wellness/daily/{u}?fromDate={d}&untilDate={d}&metricId=60` |
| `fitnessage` | `get_fitnessage_data` | `/fitnessage-service/fitnessage/{d}` |

The query value is `True`, as `garminconnect` sends it (a Python bool through `requests`).

`stats_and_body` is not a Connect path of its own: the client builds the `summary` result first, then merges
`totalAverage` of the weight `dateRange` answer into the summary object (the answer wins on a collision), exactly as
`{**summary, **dateRange.totalAverage or {}}`. It is the one payload the client re-serializes. When the summary is not
a JSON object (`NoData`, `PrivacyProtected`, a failure, `[]`) that result is returned as it is and no `dateRange`
request is sent.

What the client returns for a call: `Fetched` (the body bytes decoded as UTF-8, a leading BOM dropped, never
re-serialized; `{}` and `[]` included), `NoData` (a 204, a blank body or `null`; a 404 on the FIT download) or `Failed`
with a kind (`RateLimited`, `Blocked`, `Outage`, `Unauthorized`, `Rejected`, `ServerError`, `Transport`, `Unexpected`,
`PrivacyProtected`). A `summary` or `stats_and_body` answer with `"privacyProtected": true` is `PrivacyProtected`, so a
masked day never overwrites a good one. The activity list must be an array of objects with an integer `activityId`, and
a download must start with the zip signature, otherwise `Unexpected`; `gear` without a `profileId` is `Unexpected`
without a request.

Activities: the activity list (`/activitylist-service/activities/search/activities?start={n}&limit={n}`, paged by 100,
newest first, at most 1000 per call) → `garmin_activity_raw.meta`; the ORIGINAL download
(`/download-service/files/activity/{id}`, a zip holding the `.fit`) → `activity_fit_blobs`. Profile payloads →
`garmin_profile_raw`: `user_profile` (`/userprofile-service/userprofile/user-settings`), `devices`
(`/device-service/deviceregistration/devices`), `personal_records`
(`/personalrecord-service/personalrecord/prs/{u}`) and `gear`
(`/gear-service/gear/filterGear?userProfilePk={n}`; the mock serves an empty list, there is no sample).
The display name `{u}` and the profile id `{n}` come from `/userprofile-service/socialProfile` (`displayName`,
`profileId`).

## 4. Sync behaviour
- **Schedule** (CronJobs, `timeZone` set to the same zone as `Calendar:TimeZone`, `America/Los_Angeles` here):
  `30 5,6,7 * * *` (morning cluster: last night's sleep, HRV and readiness land after waking) and
  `0 9,12,15,17,19,21,23 * * *`; nothing between 23:00 and 05:00. "Sync now" in the SPA runs the same code with
  `trigger = manual`. The app's copy of these times is `SyncSchedule` (`src/Autonomics/ReadModels/SyncSchedule.cs`),
  which `SyncScheduleTests` locks to both manifests and to `Calendar:TimeZone`; a change edits all of them together.
  The docker compose stack's `tools/compose/scheduler/crontab` repeats the same two lines; `test_compose.py` locks it
  to the manifests, and a change edits it too.
- **Window** (`SyncWindow.Plan`, local calendar, the zone of `Calendar:TimeZone`): `lastSuccess` is the newest run that
  ended `succeeded` or `partial`. The window ends on the current day `To` — `today`, or the next day when
  `garmin_daily_raw` already holds a row dated it (the watch's day after an eastward trip), i.e.
  `LocalCalendar.CurrentDay(today, newestRawDay)`. When it started on the local `today` and its `resume_from` is null,
  the window is **short**, `[To-1, To]`. Otherwise it is **full**, counting back from `To`:
  `From = max(To-59, min(To-6, cursor))`, with `cursor` = the last success's `resume_from` when set, else its
  `window_to`, else the newest `garmin_daily_raw.date` (the archive's last day, which was partial), else `To-59`. The
  window carries a `Probe`: the day after `today` when `To` is `today`, else null (a backfill never probes). So a full
  run covers at least 7 days (Garmin keeps revising recent days; the POC froze a partial day, e.g. one stuck at 66
  steps, forever), an outage of up to 60 days is filled, and failed or skipped runs never move the cursor.
  `resume_from` is recorded by every `succeeded` or `partial` run (`failed` and `skipped` leave it null): the oldest
  day of its window that must be fetched again, null when there is none. A day must be fetched again when it had no
  successful daily call (a fetched answer, stored or empty, or a no-data answer is a success; `Unparseable` or a failed
  call is not), or when the next day's 7-day minimum leaves it out (`window_to - 6` or older) and one of the 14
  endpoints `DailyWellnessProjector.Endpoints` reads failed on it with `ServerError` or `Transport`, unless the last
  success already resumed for it (its `resume_from` ≤ the day ≤ its `window_to - 6`): such a day gets one retry and is
  then given up, so an endpoint that keeps failing costs one extra full run and never holds the cursor. Any other
  failure (`Rejected`, `Unexpected`, `PrivacyProtected`, `Unparseable`), and a failure of an endpoint the projections
  do not read, never holds a day that had a successful call; a newer day is fetched again by the next day's first full
  run anyway. So a partial run never moves the cursor past a day it did not fetch, also when it started today. Days are
  fetched newest first, then the 20 endpoints in `GarminDailyEndpoints.All` order. Upserts replace the payload and bump
  `fetched_at`; the row's `source` becomes `sync`.
- **Probe** (`SleepProbe.WokeOn`, one paced call before the daily loop): every run whose window ends on `today` asks
  Garmin for tomorrow's sleep. The answer is never stored and never counted. When the watch already woke on that day —
  `dailySleepDTO.sleepEndTimestampLocal` (Garmin's wall clock as epoch ms as if UTC) falls on the probe day and
  `sleepEndTimestampGMT` is not after `TimeProvider` now — the run fetches that day's 20 endpoints first, so it is
  stored and projected without waiting for a home-zone day to pass. A failed probe is logged (one `Warning` naming the
  step, the failure kind and the HTTP status) and counted under `daily.sleep.failed`; it never resets the outage count
  and lands in `failed_steps` only when it stops the run — a `429`, a block or an `Outage` on it stops the session like
  any call, and a probe `401` whose forced refresh Garmin rate-limited, blocked or answered with an outage ends the run
  at that refresh failure, with the probe's own failure stored before it. The cost: +1 request per run at home (about
  156 a full run, about 51 a short one), 21 on the run that switches, 0 while ahead.
- **Empty payloads**: a daily answer that parses to a top-level `{}` or `[]` is counted `empty` and not stored; an
  existing row stays (an empty answer is not evidence the data vanished, and the POC never stored one). A profile is a
  snapshot, so `{}` and `[]` (no gear) are stored. No data (an empty body, a 404 for a file) stores nothing.
- **Activities** run first. `GetActivitiesAsync(start, 100)` pages from 0 and stops after the first page that holds any
  known `activity_id`, or after a page shorter than 100; with no activity row at all it also stops at the first
  activity that starts before the window's `From` (older history comes from the archive or a backfill). New = every id
  on the fetched pages that is not stored, so a late upload that sorts below a known activity is found. New activities
  are stored **oldest first**: the FIT zip goes to the blob database first, then the raw row carrying its hash (a
  reprocess in between would throw on a missing blob); a blob that already exists is reused without a download; no file
  stores a null hash. The
  **first failure** (download, unparseable `startTimeLocal`, store) halts the activity phase, so a newer activity never
  sits above a gap; a permanent failure keeps every run `partial` and names the id. A known id whose summary differs
  (compared as `jsonb`) gets its `meta` and `start_time_local` replaced and counts as `updated`; its FIT is never
  downloaded again.
- **Then the daily payloads, then the 4 profiles** (every run). Each write is its own statement, so a stop keeps what is
  stored.
- **Overlap**: one run at a time per process. A second trigger returns the running run (`SyncAlreadyRunning`, no new
  row; the manual route maps it to `409`), so a `skipped` row never hides "running". A `running` row found at the start
  belongs to a dead process and is marked `failed` / `Abandoned`.
- **Pacing**: requests are sequential, `Sync:RequestDelay` (default 1 s) apart, the opening profile call included: a
  full run is about 156 requests (about 3 minutes), a short one about 51. There are no quiet hours in code: the
  CronJob schedule leaves 23:00-05:00 empty, and a manual trigger is the user's call.
- **Stop and status**: a `429`, a Cloudflare block, an `Outage` or an unrecoverable `401` (the session reports it
  stopped) ends the run at once with no further request: `failed`, `error = "<Failure> at <step>"`. An `Outage` is
  an HTML error page on a `5xx` without a `cf-mitigated` header (Garmin is down, not blocking: a `4xx` page or any
  `cf-mitigated` answer stays `Blocked`, a JSON `5xx` stays `ServerError`); it is not the outage stop below, which
  counts repeated calls and has no cool-down. A Connect `401` gets one forced
  refresh per run (`IGarminSession.RefreshRejectedAsync`, the social profile call included); a second `401` stops the
  run with the status unchanged. An **outage stop**: after `Sync:MaxConsecutiveOutages` (default 5, at least 1; a lower
  value stops the app at start) calls in a row that fail with `ServerError` or `Transport`, the run ends at once with no
  further request: `failed`, `error = "<ServerError|Transport> at <step of the last failure>"`. The count runs across
  the activity, daily and profile phases, a logical call counts once (`stats_and_body` is one), any other answer to a
  daily, profile or sleep-probe call (fetched, no data, empty) and any other failed call (`Rejected`, `Unexpected`,
  `Unparseable`, `PrivacyProtected`) resets it — a failed sleep-probe call excepted, which counts toward the stop only
  and never resets it; a fetched activity page or FIT download leaves it as it is.
  It is not cooled
  down: the next tick tries again and spends at most that many calls. Any other failed call is counted and the run goes
  on: it ends `partial`
  (`error = "<n> failures; first: <Failure> at <step>"`), and `succeeded` only with none. `failed` also covers a session
  that cannot open (`Unavailable`, `Failed`), an exception (the type name only, never its message, which can quote a
  payload) and the application stopping (`Cancelled`); `skipped` is a session that is not connected, with its status in
  `auth_status`. `Retry-After` is not honoured: the next tick is the retry, re-planned from the database (a failed run
  never counts as a success, so it gets the same window and the activities resume at the oldest unstored one). The
  step text is `<key> <yyyy-MM-dd>`, `activities page <start>`, `download <id>`, `activity <id>`, `profile <kind>`,
  `open` or `refresh`. Each failure is also stored as one element of `sync_runs.failed_steps` (endpoint, day, kind,
  HTTP status; the first 200 of a run), which the sync details sheet lists grouped by endpoint, kind and status with
  the days as ranges. The sync never trusts the `Outcome` field of a Connect `StepResult`; the failure decides.
- **Cool-down**: a trigger within 30 minutes after a run that stopped on a rate limit, a block or an `Outage` records
  `skipped` (`error = "CoolingDown"`) and sends nothing, so a manual hammer cannot get the IP blocked (section 2). A
  token refresh that Garmin answers with a `429`, a block or an outage counts the same: a session that cannot open with
  the reason `RateLimited`, `Blocked` or `Outage` ends `failed`, `error = "<RateLimited|Blocked|Outage> at refresh"`,
  so does a run whose forced refresh after a `401` on the opening social-profile call or during the run (a daily,
  profile, activity or download call) gets that answer (instead of `Unauthorized at <step>`). The reasons are matched
  by their exact names; any other reason stays `Unavailable` (or `Unauthorized at <step>`) and starts no cool-down. An
  HTML `5xx` without `cf-mitigated` on the refresh reads `Outage at refresh` (Garmin is down); a `cf-mitigated` header
  or an HTML `4xx` page stays `Blocked`.
- **Backfill** (`POST /api/sync/garmin/backfill` with `{"from":"yyyy-MM-dd"}`, or `make garmin-backfill FROM=…`):
  a job of chunk runs, each one a run with `trigger = backfill`, that fetches history older than any window. A chunk's
  window is at most 30 days (`BackfillWindow.ChunkDays`), newest day first, the first chunk ending the day before the
  **frontier** and no chunk reaching before `from`.
  The frontier is the oldest `garmin_daily_raw.date` or the oldest `window_from` of a backfill run of the configured
  source that ended `succeeded` or `partial`, whichever is older (with neither, today-59); when the newest finished
  backfill run ended `failed`, its window is planned again, since a stop can leave its last day half fetched. `from`
  may be at most 5 years before today; an older `from` ("A backfill reaches back at most 5 years, to <day>.") or a
  frontier at or before `from` ("Nothing older to fetch: the history already reaches <day>.") answers `400` and
  records nothing. One request is the job: after a chunk ends `succeeded`/`partial` with something stored, the
  service plans the next chunk with the same `from` — a refused plan ends the job — and waits `Sync:BackfillPause`
  (default 10 minutes, zero or less waits not) before preparing and running it, until `from` is reached, a run ends
  `failed`/`skipped`, a run stored nothing, or the app stops; the job is in memory — a restart ends it and the same
  command resumes from the stored frontier. The pause runs nothing: no backfill row exists during it, and the
  cool-down and auth checks and the next run's row all follow the pause, so a stop or an expired session recorded
  during the pause skips the next chunk (`skipped`, `CoolingDown` or the auth status) with no request sent.
  A backfill request during the job, the pause included, answers `409` with the job's newest run, never a
  scheduled sync's. A job field guards the job while the gate guards the runs: the gate is released across the
  pause, so a scheduled tick or a manual sync runs normally during it, and a scheduled tick during a backfill run
  answers `already-running`. The job shares the sync's cool-down (a backfill stopped by a rate limit, a block or an
  `Outage` pauses every trigger, and the other way round), session
  check, `Sync:RequestDelay` and outage stop. Activities: pages from 0 until the first activity that starts before
  the window or a short page; only unknown activities inside the window are stored, oldest first (newer and known ones
  are the sync's); a failed download is recorded and the next activity follows, a failed page stops the run
  (`failed`). Then the daily payloads of the window as in a sync; no profiles. A backfill run never moves the sync's
  cursor (the last success skips it); a partial backfill run records `resume_from` — the oldest day of its window
  whose projected-endpoint call failed with a 5xx or a transport error — and the job fetches the window
  [resume day, the chunk's `window_to`] once more before walking on, a day that fails again being given up (each
  chunk is retried at most once). The retry is durable: the partial chunk's row is the retry — the next backfill
  command fetches the stored resume range first, across a skip, a stop and a restart — and a retry row records no
  `resume_from`, its absence the once-only marker. Cost: 21 requests a day (20 daily keys and the weight
  `dateRange` of `stats_and_body`), one per new activity, one opening call and one per page: about 665 for a 30-day
  chunk with one activity a day, about 11 minutes — the retry of a chunk adds up to a whole chunk more.
  Every chunk lists activity pages from 0 until it reaches its window (about N/100 pages at a depth of N days, ~600
  extra over a 5-year backfill).
- **Afterwards**: the touched days and activities are re-projected through `ReprocessService` (daily over the days
  written, activities over the old and new start dates of the activities added or updated) after every run that stored
  anything, a failed or cancelled one included; the counts go to `sync_runs`. A projection error fails the run
  (`ProjectionFailed`; the raw rows stay and `POST /api/reprocess` repairs). The run belongs to the application's
  lifetime, not the request's: on shutdown it re-projects what it stored and records `failed` / `Cancelled`, and a
  hosted guard keeps the host open until it has. Known gap: a hard kill (SIGKILL, OOM) between a store and its
  projection leaves rows unprojected until `POST /api/reprocess`; the next run marks the row `Abandoned`.

The source of every write is `Sync:Source`: `sync` for the real Garmin, `mock` in Development (the app refuses any
other pairing). A mock sync updates only rows that are already `mock`, and its runs never move the real cursor or
cool-down ([DATA-MODEL.md](DATA-MODEL.md) section 1).

## 5. FIT extraction
`Autonomics.Garmin.Fit.FitScalarExtractor.Extract(zipBytes, zoneProfile)` decodes the original zip's `.fit` in memory
with the official Garmin FIT SDK (NuGet `Garmin.FIT.Sdk`, namespace `Dynastream.Fit`) and returns a
`FitActivityScalars` (`Version = 3`, raised on any rule change): `HrSource`, the zone profile id and zone seconds
`Z1S`..`Z5S`, `DecouplingPercent`, `Fastest1kS`, `Fastest5kS`, `AvgHrBpm`, `AvgPowerW`, `WPerBpm`. It is pure: no I/O,
no clock, no time series stored. A zip without a `.fit` returns null (the GPX-only activities); several `.fit` members,
a bad zip or a failed integrity check throw `FitDecodeException`. The rules are in
[ANALYTICS.md](ANALYTICS.md) section 3. A `device_info` with `device_type` 120 is a heart-rate strap
(`hr_source = strap`); a BLE strap is not detected by that rule.

## 6. Mock server (`tools/Autonomics.MockGarmin`)
A small ASP.NET app that plays Garmin for development, component tests and the in-cluster end-to-end run: the mobile SSO
login with MFA and the DI-OAuth2 token exchange and refresh (below), and every Connect path of §3, served from the
scrubbed samples under `resources/samples/garmin/` (linked into its build output; `MockGarmin:SamplesPath` overrides). A
daily route answers the sample for any valid date (a top-level `calendarDate` is set to the requested date, a range
route uses its start date); a missing or malformed date, or a range that ends before it starts, is `400`. The activity
list is built from the `*_meta.json` samples, newest `startTimeGMT` first. With `MockGarmin:VarySamples` (default
off; the compose mock stack and the local k3s manifest turn it on) the `hrv`, `sleep` and `training_readiness` samples
vary deterministically by date instead of serving the one committed sample, and synthetic runs and strength sessions
join the activity list across the last 60 days.

Every Connect route needs `Authorization: Bearer <token>`; anything else is `401`. `/health` and `/mock/**` need no
token and are never intercepted by a scenario. Failure modes are switched through admin routes (the deployed
app cannot add a header to its own Garmin calls):

| Route | Effect |
| :-- | :-- |
| `MockGarmin:AccessToken` (config) | a token accepted from startup |
| `MockGarmin:VarySamples` (config) | `true` varies the `hrv`, `sleep` and `training_readiness` samples deterministically by date (the red readiness score spread over 10-25) and lets synthetic runs and strength sessions join the list (default off) |
| `POST /mock/tokens` `{"accessToken", "expiresAt"?}` | accept a token, optionally until `expiresAt` (`TimeProvider`) |
| `DELETE /mock/tokens/{token}` | revoke a token |
| `POST /mock/scenarios` `{"pathPrefix", "status"?, "retryAfterSeconds"?, "times"?, "body"?}` | the next `times` (default 1) requests under `pathPrefix` answer `status` (with `Retry-After`), before the token check; `status` is required unless `body` is given; `body` `cloudflare` is an HTML challenge (default `403`, `text/html`, `server: cloudflare`, `cf-mitigated: challenge`, `<title>Just a moment...</title>`), `error-429` is `{"error":{"status-code":"429"}}` (default `200`); another `body` is `400` |
| `DELETE /mock/scenarios` | clear every scenario |
| `PUT /mock/auth` | partial update of the account and token policy below (same names, `400` on a non-positive lifetime or an empty `diClientIds`) |
| `DELETE /mock/auth/sessions` | revoke every refresh token and every access token the DI exchange issued (seeded tokens stay) |

### Login and DI-OAuth2 contract
One origin serves the three Garmin hosts (SSO, DI auth, Connect API; the paths do not collide), so the client's three
base URLs (`Garmin:BaseUrls`) are all the mock's origin locally. Login, MFA verify and token requests need no Bearer
token. Scenarios apply to them too: a `429` on login is a scenario on `/mobile/api/login`. The requests are the ones
the M2.1 probe sends (`tools/Autonomics.GarminProbe`, section 1.1); the `/portal/api/mfa/verifyCode` fallback of
garminconnect is not served. Defaults (config `MockGarmin:Auth:*`, changed at runtime by `PUT /mock/auth`; seconds on
the wire and in config, every time from `TimeProvider`):

| Setting | Default |
| :-- | :-- |
| `username`, `password` | `dev@example.com`, `mock-password` |
| `mfaRequired`, `mfaCode`, `mfaMethod` | `false`, `123456`, `email` |
| `diClientIds` | `["GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2"]` |
| `accessTokenLifetimeSeconds`, `refreshTokenLifetimeSeconds` | `86400` (24 h), `2592000` (30 days); an MFA challenge lasts 300 s |

| Request | Answer |
| :-- | :-- |
| `POST /mobile/api/login?clientId=GCM_IOS_DARK&locale=en-US&service=<url>`, `clientId` other or no `service` | `400 {"error":"invalid_request"}` |
| login, wrong username or password | `401 {"responseStatus":{"type":"INVALID_USERNAME_PASSWORD"}}` |
| login ok, `mfaRequired` | `200 {"responseStatus":{"type":"MFA_REQUIRED"},"customerMfaInfo":{"mfaLastMethodUsed":"<mfaMethod>"}}` and `Set-Cookie: MOCK_SSO_SESSION=<random>; Path=/; HttpOnly` (no `Secure`: the mock is plain HTTP) |
| login ok without MFA, or `POST /mobile/api/mfa/verifyCode` (same query) with the cookie and the right code | `200 {"responseStatus":{"type":"SUCCESSFUL"},"serviceTicketId":"ST-mock-<hex>"}`; the verify consumes the challenge |
| verify: wrong code, no or unknown cookie, challenge expired or used | `401 {"responseStatus":{"type":"INVALID_MFA_CODE"}}` (an invented type; a wrong code keeps the challenge for a retry) |
| `POST /di-oauth2-service/oauth/token` (form), `grant_type` neither of the two | `400 {"error":"unsupported_grant_type"}` |
| token: `Authorization: Basic base64("<client_id>:")` missing, its id differs from the form `client_id`, or the id is not in `diClientIds` | `401 {"error":"invalid_client"}` |
| exchange (`grant_type=https://connectapi.garmin.com/di-oauth2-service/oauth/grant/service_ticket`, `client_id`, `service_ticket`, `service_url`): ticket unknown or used, or `service_url` differs from the login's `service` | `400 {"error":"invalid_grant"}` (a failed try does not consume the ticket) |
| exchange ok | `200 {"access_token","token_type":"bearer","refresh_token","expires_in"}`; a ticket from an MFA verify adds `mfa_token` (opaque), `mfa_expiration_timestamp` (ISO 8601 UTC string, an invented format) and `mfa_expiration_timestamp_millis` (a number), 30 days ahead, inert |
| refresh (`grant_type=refresh_token`, `client_id`, `refresh_token`): token unknown, used (rotated), revoked, expired, or issued to another client id | `400 {"error":"invalid_grant"}` |
| refresh ok | `200` with the same four keys, a new access and a new refresh token; the old refresh token is dead, the old access token lives to its own `exp` |

The access token is an unsigned JWT, `base64url(header).base64url(payload).base64url(16 random bytes)`, header
`{"alg":"none","typ":"JWT"}`, payload exactly `client_id`, `iat`, `exp` (`iat` plus the lifetime, which is
`expires_in`) and `jti`; it is registered as a Bearer token that expires at `exp`. The refresh token is opaque,
`mock-refresh-<32 hex>`. The C# auth client (M2.3) should read only `access_token` and `refresh_token`, take the expiry
from the JWT `exp` and classify SSO replies by `responseStatus.type` whatever the HTTP status.

No code names a Garmin host: `Garmin:BaseUrls:{Sso,DiAuth,ConnectApi}` has no default. Development
(`appsettings.Development.json`) and the local deployment (`deployment-local.yaml`) point all three at the mock; the
real hosts live only in `appsettings.Production.json`. The mock runs in the local cluster as Service
`mock-garmin` (port 80, local manifests only); `deployment-local.yaml` also sets `Sync__RequestDelay` to 20 ms so a
60-day window stays under a minute. Mock writes are tagged `source = 'mock'` and removed by `make mock-clean`
(DATA.md). The app refuses to start when an origin is missing, or when a
`garmin.com` host is configured outside Production or on `CLUSTER=rancher-desktop`.
