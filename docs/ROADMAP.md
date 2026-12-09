# Autonomics — Roadmap

The milestones, their goals and their exit conditions. **The registry is the sequence and the status**:
`docs/features/registry.yaml`, read with `make status-short`, `make status`, `make order` and `make next`. This file
explains the shape; it does not track progress (there is no STATUS.md).

## The deliberate build order
LetUsCook's order, which worked: **schema + seed → UX against real seeded data → live sync → tests and ops.**
1. Land the raw data first (M0): every later number is computed from it, and the full archive exists today.
2. Build the analytics and the UI against real, seeded data (M1), so every view is checked against numbers the POC
   already printed, before any live integration can muddy them.
3. Only then talk to Garmin (M2): the sync writes into a schema and projections that are already proven.
4. Turn the strictness all the way up (M3) once the code works end to end.

Two clusters from day one: every milestone deploys to Rancher Desktop first and to prodserver.Home after the user's
go-ahead (`make check-batch` must pass before `make deploy-prod`).

### Per-task gate
Every task runs the workflow in [features/README.md](features/README.md): a brief, `make start-task`, implementation
with red-first tests, the falsifier (TASK pass for T1, CODE + TASK for T2) **before** `make check-task`, a report,
`make end-task`. Every batch ends with `make check-batch` (local deploy + end-to-end) and an `arg-review`.

## Milestone overview

| Milestone | Goal | Exit (abridged) |
| :-- | :-- | :-- |
| **M0** Foundation & seeder | Raw archive in Postgres on both clusters | full import, fixed-point round-trip, restore drill |
| **M1** Analytics & report UX | The interactive replacement of `export_progress.py` | every view live, numbers agree with the POC |
| **M2** Garmin sync & reprocess | Data stays current on its own | scheduled live sync, re-auth with MFA, reprocess |
| **M3** Quality & ops | Full strictness and observability | profile `full`, all suites in check-batch, alerts |
| **M4** Backlog | Post-v1 ideas | promoted into a milestone by a batch review |

## M0 — Foundation & seeder
**Goal.** The repository, workflow and stub services exist (bootstrap, done), then the complete POC archive lands in
the raw layer of Postgres, locally and on prodserver, and can be written back to files unchanged.

**Scope.** Raw landing schema (daily payloads, activity metadata, profile payloads, FitIndex uploads, FIT blobs);
`make data-import` / `make data-export`; the C# seeder (`db-seed`, `blob-seed`, `db-sync`, `blob-sync`) with counted
progress and before/after tables; scrubbed samples under `resources/samples/` and a PII check; a restore drill on prodserver;
the first production deploy (after the batch's M1 and M2 work, followed by a full reprocess). The Postgres password in
a Secret (M0.9) was cancelled: the in-cluster `postgres/postgres` stays, as in LetUsCook.

**Exit.** Both schemas migrated on both clusters; `make db-seed` and `make blob-seed` import the full archive with
before/after tables; `make db-sync` + `make blob-sync` reproduce the archive as a fixed point (a second round-trip is
byte-identical); a backup restored into `autonomics-restore-check` on prodserver; the app serves on
`https://autonomics.example/autonomics/`.

## M1 — Analytics & report UX
**Goal.** Every section of the POC progress report exists as a live, interactive view computed by the API from the
projections, and agrees with the POC on a fixed period.

**Scope, in dependency order.** Wire contract lock (C# ↔ TS) → settings and HR zone profiles → daily wellness
projection and reprocess → body measurements and FitIndex upload → FIT scalar extractor → activities and strength sets
→ run classification → summary/weekly API → like-for-like runs API → strength progression API → Readiness Throttle →
SPA shell (status bar shows sync status from a stub until M2) → SPA views (throttle hero + settings, summary/weekly,
runs, strength, wellness/body charts) → POC parity check.

**Decisions for the user inside M1.** HR zones from Garmin's `hrTimeInZone` or recomputed from FIT against the zone
profile; the throttle's initial thresholds (calibrated on Aug–Nov 2026, see
[architecture/ANALYTICS.md](architecture/ANALYTICS.md)). Decided 2026-12-09: the chart library is Recharts v3, wrapped
in `src/components/charts/` (M1.14); 1 Hz FIT stream charts and their downsampling wait for M4.2.

**Exit.** The dashboard on both clusters shows every M1 view from seeded data; the parity check passes for the POC's
2026-08-14 → 2026-11-18 report on the listed metrics, with every difference explained (a POC bug or a deliberate
change).

## M2 — Garmin sync, reprocess & cron
**Goal.** Data stays current without the user: scheduled syncs on prodserver, a clear banner and an in-app re-auth (with MFA)
when tokens expire, and a full re-projection from stored blobs.

**Scope, in dependency order.** The login spike (M2.1: plain-HTTP C# login vs a login sidecar, or a manual token import)
→ MockGarmin, in two parts: Connect endpoints, FIT downloads and failure scenarios (independent of the spike), then SSO,
MFA and DI-OAuth2 token exchange (after it) → DI-OAuth2 token auth with a pluggable login provider (per the spike) →
Data Protection key storage (decided: a table in the `autonomics` database, so backups carry it) → encrypted
`garmin_auth_state` → Connect API client → sync service (rolling window, incremental activities, `sync_runs`,
short-circuit) → auth API + banner + modal + "Sync now" → CronJobs call the real internal sync (locally against
MockGarmin) → full reprocess from blobs → live verification on prodserver.

The blueprint placed the re-auth banner in M1; the M1 status bar ships the shell against a stub status and the real
re-auth lands here, where the auth client exists.

**Exit.** On prodserver the CronJobs sync on schedule (`30 5,6,7 * * *`, `0 9,12,15,17,19,21,23 * * *`, Pacific) for a week
without manual help; an expired token shows the banner and stops the CronJobs from calling Garmin; re-auth with MFA
restores `Connected` and catches up; `POST /api/reprocess` rebuilds every projection to identical rows.

## M3 — Quality & ops
**Goal.** The workflow at full strictness and the system observable.

**Scope.** Strictness profile `full` (tests-changed and C# new-tests-fail-at-base become failures), component coverage
of every endpoint, API golden snapshots, the end-to-end suite (read-only and mutating with cleanup), OTEL sync
metrics, a Grafana dashboard and alerts (auth expired, no successful sync in N hours, backup missing). Decide where
Autonomics' Grafana dashboards are provisioned (today LetUsCook provisions the shared Grafana).

**Exit.** `tools/check.toml` says `profile = "full"`; `make check-batch` runs every suite green; the alert fires in a
drill.

## M4 — Backlog (post-v1)
Context annotations, the FIT telemetry inspector, the hypothesis engine port, the goal/cut tracker, export. A task
leaves M4 only when a batch review proposes it with a reason and the user approves.
