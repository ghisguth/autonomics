# Autonomics — System Architecture

How the system is put together. Data shapes are in [DATA-MODEL.md](DATA-MODEL.md), routes in [API.md](API.md), the
Garmin integration in [GARMIN.md](GARMIN.md), the calculators in [ANALYTICS.md](ANALYTICS.md), the POC mapping in
[POC-PORTING.md](POC-PORTING.md), operations in [../infra/](../infra/).

## 1. Topology

```
                      ┌──────────────────────── k3s: namespace autonomics ────────────────────────┐
 browser (LAN) ──TLS──▶ Traefik (shared) ──/autonomics──▶ Deployment autonomics (1 replica, Recreate)│
                      │                                   ├─ ASP.NET Core API  /autonomics/api/**     │
                      │                                   ├─ SPA (wwwroot)     /autonomics/           │
                      │                                   ├─ Scalar + OpenAPI  /autonomics/swagger    │
                      │                                   └─ health            /autonomics/{livez,readyz,health}
                      │  CronJob garmin-sync-morning ┐                                                │
                      │  CronJob garmin-sync-day     ┴─ curl POST /api/internal/sync/garmin (token) ──┘
                      └─────────────────────────────────────────────────────────────────────────────┘
                      ┌─────────────── namespace autonomics-storage ───────────────┐
                      │  Postgres 17: databases autonomics, autonomics-blobs        │
                      │  CronJob postgres-backup (prod, 03:00 PT) ─▶ /data/k3s-pv/autonomics-backups
                      └─────────────────────────────────────────────────────────────┘
 Garmin Connect (internet) ◀── HTTPS ── Autonomics.Garmin (inside the API process; MockGarmin locally)
 Shared, installed by LetUsCook: Traefik, the image registry, observability (aspire-dashboard / otel-collector, Grafana)
```

- **One process** serves the API, the SPA and the sync. A single replica with the `Recreate` strategy keeps the
  in-memory MFA challenge cache valid and makes "one sync at a time" trivial.
- **Two databases** in one Postgres: `autonomics` (raw + derived) and `autonomics-blobs` (FIT archives), so the bulky,
  rarely read blobs can be dumped, restored or dropped separately.
- **CronJobs are thin**: a `curl` against an internal, token-guarded route. All logic, including "do nothing while auth
  is expired", lives in the API where it is tested.

## 2. Components (solution `Autonomics.slnx`)

| Project | Kind | Responsibility |
| :-- | :-- | :-- |
| `src/Autonomics` | ASP.NET Core app | Composition root: controllers, path base `/autonomics`, `ApiTokenMiddleware` (internal-route token) then `SameOriginMiddleware` (refuses cross-origin writes to SPA routes; `SameOrigin:AllowedOrigins`), OpenAPI + Scalar, SPA hosting (`ClientApp/` built into `wwwroot/`; `index.html` is `no-cache`, `assets/` is `immutable`), hosted services |
| `src/Autonomics.Models` | library | Wire DTOs and enums (the contract with the SPA, locked by `wireContract.json`) |
| `src/Autonomics.Storage` | library | EF Core contexts (`AutonomicsDbContext`, `BlobDbContext`) over a shared `NpgsqlDataSource`, entities, raw repositories, blob store |
| `src/Autonomics.Garmin` | library | Garmin SSO/MFA/OAuth client, Connect API client, token lifecycle, FIT scalar extraction (official Garmin FIT SDK) |
| `src/Autonomics.Analytics` | library | Pure calculators: projectors (raw → derived), rollups, run classification, strength progression, Readiness Throttle |
| `src/Autonomics.ServiceDefaults` | library | Configuration sources, logging, OpenTelemetry, health checks and endpoints |
| `src/Autonomics.Console` | library | Rich console output (titles, badges, spinners, counted progress) for tools |
| `src/Autonomics.Testing` | library | Shared test helpers (`BaselineFile.Verify`, fakes) |
| `tools/Autonomics.Seeder` | console | Archive ↔ database: `seed`, `blobs-seed`, `sync`, `blobs-sync` |
| `tools/Autonomics.MockGarmin` | ASP.NET app | Local stand-in for Garmin SSO, OAuth, MFA, Connect endpoints and FIT downloads |
| test projects | xUnit v3 / MTP | `*.Tests` (unit), `Autonomics.ComponentTests`, `Autonomics.EndToEndTests`, `tools/*.Tests`, `tools/*.ComponentTests` |

Dependency rule (no cycles, `DisableTransitiveProjectReferences` makes every reference explicit):
`Autonomics → {Models, Storage, Garmin, Analytics, ServiceDefaults}`; `Analytics → Models` (pure, no I/O);
`Garmin → Models`; `Storage → Models`; tools reference what they use. `Analytics` never touches the database or the
network: it receives rows and returns rows, which keeps it unit-testable and identical in reprocess and sync.

## 3. Request flows

### 3.1 Scheduled sync
1. CronJob (Pacific schedule) → `POST /autonomics/api/internal/sync/garmin` with `X-Autonomics-Token`.
2. `SyncService` takes the single in-process sync gate (a second start returns the running run); if
   `garmin_auth_state.status != Connected` it records a `skipped` row in `sync_runs` and returns
   `202` with the `SyncRunDto` (status `skipped`) without contacting Garmin (the CronJob Job never fails on
   expired tokens; `401` is only for a bad internal token).
3. Refresh the OAuth2 token if needed; a `401/403` or failed refresh flips status to `Expired`, records `last_error`,
   and stops (the next ticks short-circuit at step 2).
4. Store new activities oldest first (FIT zip in `activity_fit_blobs`, then the raw row), fetch the daily endpoints
   for the window (first run of the local day: at least 7 days back to the last success; other runs: today and
   yesterday) and upsert `garmin_daily_raw`, then the profiles; the run is a task owned by the service, 1 s between
   requests.
5. Re-project the affected days and activities (`Analytics` projectors), record counts in `sync_runs`.

### 3.2 Re-auth with MFA
`GET /api/auth/garmin/status` drives the banner. `POST /api/auth/garmin/login` (password used once, never stored)
either completes and stores encrypted tokens, or parks the in-flight SSO state in a 5-minute in-memory cache and
answers `GarminLoginResponse` with status `mfaPending` and a `challengeId`; `POST /api/auth/garmin/mfa` completes the
login, stores the DI-OAuth2 tokens, sets `Connected` and starts a catch-up sync. Details in [GARMIN.md](GARMIN.md).

### 3.3 Reprocess
`POST /api/reprocess` (or the seeder after an import) streams raw rows and FIT blobs through the projectors and
replaces the derived tables in one transaction per table group. No Garmin call. Projector versions are recorded, so a
projection can say which code produced it.

### 3.4 FitIndex upload
`POST /api/fitindex/uploads` stores the CSV verbatim in `fitindex_uploads`, detects scale vs. tape by header, and
re-projects `body_measurements`.

### 3.5 Reading
The SPA calls read endpoints (`/api/summary`, `/api/weekly`, `/api/runs/comparisons`, `/api/strength`,
`/api/throttle`, `/api/wellness`, ...) that query derived tables and run `Analytics` calculators; nothing is computed
in the browser.

## 4. Configuration and secrets
- `appsettings.json` in the image; in the cluster, the ConfigMap `autonomics-config` mounted at
  `/etc/autonomics/appsettings.json`, and Secrets mounted key-per-file at `/etc/secrets` through a projected volume
  (`api-token-secret` → `ApiToken__Token`, `garmin-identity` → `Garmin__Email`). Options classes bind sections
  (`ApiTokenOptions`, `SameOriginOptions`, `GarminOptions`, `SyncOptions`, ...).
- Connection strings `ConnectionStrings:Postgres` and `ConnectionStrings:PostgresBlobs`, falling back to the
  `AUTONOMICS_POSTGRES` / `AUTONOMICS_POSTGRES_BLOBS` environment variables (tools, local runs).
- Data Protection keys protect the stored Garmin tokens; the ring is the table `data_protection_keys` in `autonomics`,
  unencrypted, in the nightly dump.
- See [../infra/SECRETS.md](../infra/SECRETS.md).

## 5. Observability
OpenTelemetry for traces, metrics and logs (`Autonomics.ServiceDefaults`), exported to the shared aspire-dashboard
locally and the otel-collector in production when `OTEL_EXPORTER_OTLP_ENDPOINT` is set. Health: `/livez` (process),
`/readyz` (both databases), `/health` (JSON detail).

The metrics pipeline also listens to the `Npgsql` meter (database commands and connection pools). The dashboard
"Autonomics service" (uid `autonomics`) lives in `deploy/grafana/autonomics.json`: overview, routes, outbound Garmin
calls, database, runtime summary, logs and traces, with a link to the shared .NET dashboard. Both prod overlays turn
the file into the ConfigMap `grafana-dashboards-autonomics` in namespace `observability`, so `make deploy-prod` ships it
and Grafana's provider loads it into the folder "Autonomics" within a minute (a dashboard titled like its folder is
refused, hence the title). The local cluster has no Grafana.

The app also emits its own Garmin-sync instruments on the `Autonomics` meter (`src/Autonomics/Sync/SyncMetrics.cs`):
the counter `autonomics.sync.runs` (tags `sync_status`, `sync_trigger`), the histogram `autonomics.sync.run.duration`
(ms) and the gauge `autonomics.sync.last_success.timestamp` (s). The dashboard's Sync row shows them as last
successful sync, runs by status and p95 run duration. Two Grafana-managed alerts ship from
`deploy/grafana/alerting/autonomics.yaml` as the ConfigMap `grafana-alerting-autonomics` in namespace `observability`
(both prod overlays): `autonomics-sync-stale` (no success in 26 h — past the overnight gap; `noDataState: OK`, since
a dead app's series drops) and `autonomics-sync-failing` (more than 2 failed runs in 2 h). They are Grafana-managed,
without Alertmanager or contact point (channels deferred, 2026-12-09), so they surface in the Grafana UI only; the
shared Grafana must mount the ConfigMap at its provisioning alerting directory (a user-run step, as the dashboard
provider needed); until then the rules are inert.

## 6. Deployment view
Skaffold builds three images (`autonomics`, `-migration`, `-e2e`, in the `AUTONOMICS_REGISTRY` registry) and
deploys per kube context; a `prod` profile per config is chosen by the scripts for the `AUTONOMICS_PROD_CONTEXT`
context (`deploy/site.env`). `deploy/scripts/deploy.sh` runs: build → unit/component tests →
dbmate migration Jobs → deploy → `skaffold verify` (end-to-end tests in-cluster). Details in
[../infra/DEPLOY.md](../infra/DEPLOY.md).

## 7. Security
LAN-only; TLS terminated at Traefik with the shared certificates. SPA routes are open on the LAN, but a page on another
origin cannot write through them: `SameOriginMiddleware` answers `403` to an unsafe request (not GET, HEAD, OPTIONS or
TRACE) whose `Origin` names a different host, unless that origin is listed in `SameOrigin:AllowedOrigins` (empty by
default; Development lists the Vite dev server), and `POST /api/sync/garmin` and `POST /api/reprocess` also need
`Content-Type: application/json` (`415`). Internal routes (`/api/internal/**`) need `X-Autonomics-Token`
(`ApiTokenMiddleware`) and reject when the token is unset in Production; the Origin and JSON rules skip them. The
Garmin password is never persisted or logged; request bodies of `/api/auth/garmin/**` are never logged (no HTTP body
logging, no password or MFA code in traces or spans) and those routes are served on `websecure` only, with no
plain-HTTP route; tokens are encrypted at rest; no personal data in git. The access rules in full: [API.md](API.md) §1.
