# Changelog

All notable changes to Autonomics are documented in this file. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.0] - 2026-12-21

First public source release.

### Added
- **Sync and reprocess.** Scheduled, resumable Garmin Connect sync for daily wellness, activities, and FIT archives,
  with backfill up to five years and encrypted token storage (MFA supported; password is never stored). Raw payloads
  are immutable in Postgres, and `POST /api/reprocess` rebuilds every derived projection from raw data and blobs.
- **FitIndex CSV import.** Upload of smart-scale and tape-measurement CSV exports into raw storage and body-composition
  projections.
- **Report pages and Readiness Throttle.** Dashboard with the Readiness Throttle (Green or Red verdict against personal
  baselines for HRV, sleep score, training readiness, and short sleep), day-by-day signal strip, training snapshot,
  and Summary weekly cards, charts, rollup table, and digest.
- **Run comparisons.** Like-for-like run grouping by user-defined rules, trend verdicts per group, and an activity
  detail drawer populated from the FIT file.
- **Strength.** Per-exercise volume and tonnage projections and charts derived from FIT strength sets.
- **Wellness.** Views for HRV and recovery, sleep, vitals, load balance, acclimation, activity and energy, VO2 max,
  and ACWR, with user-authored day tags (illness, travel, race, fast) plotted on charts.
- **Body.** Scale and tape trends plus a goal card showing weekly rate, projected arrival at target band, and margin
  above lean-mass floor.
- **Hypotheses.** 14 statistical tests on weekly history with Benjamini-Hochberg correction.
- **Settings and export.** Heart-rate zone profiles, throttle baseline, run classification rules, system status
  (version and build commit), and one-file Markdown report export for the selected date range.
- **Seeder.** CLI tool (`tools/Autonomics.Seeder`) for idempotent archive-to-Postgres import/export covering raw
  tables, FIT blobs, settings, HR zone profiles, workout-type overrides, and day tags.
- **Deploy and local development.** Docker Compose stack (including a `MOCK=1` mode backed by
  `tools/Autonomics.MockGarmin`), k3s manifests and skaffold profiles with dbmate migrations, nightly backup and restore
  scripts, and neutral RFC 2606 defaults in `deploy/site.env` with gitignored `deploy/site.local.env` overrides.
- **Use on iPhone.** Installable web app (manifest, icons, iOS meta tags) with a service worker for the app shell and
  a persisted query cache: away from the home network the cached pages open with an offline banner, server actions
  are disabled, and the app refreshes once the home network is back.
- **Observability.** OpenTelemetry metrics including the Npgsql meter and sync instruments (runs, run duration, last
  success time); an Autonomics Grafana dashboard (traffic, logs, routes, a Sync row) and two Grafana-managed alerts
  (sync failing, sync stale), shipped as ConfigMaps for a shared Grafana in the `observability` namespace.
- **One-command deploys.** `skaffold run` deploys locally with MockGarmin by default, `skaffold run -p prod` deploys
  to production behind a kube-context guard and before-deploy hooks.
- **CI.** GitHub Actions for build and tests, a lint job (format, ruff, eslint, prettier, type check), visual
  baselines and a secret scan.

### Known limits
- Single user, no accounts, and no multi-tenancy.
- No login: anyone who can reach the app can read data and trigger actions, syncs, and reprocessing. Only
  `/api/internal` routes require `X-Autonomics-Token`.
- LAN only: run on a trusted home network and never expose directly to the internet.
- Source-only distribution: the Garmin FIT SDK (`Garmin.FIT.Sdk`) is restored under Garmin's own terms and may not be
  redistributed as built container images, publish folders, or release binaries (see
  [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)).
- Uses unofficial Garmin Connect endpoints that may change without notice; scheduled syncs pause when tokens expire
  until the owner signs in again.
- Metric (SI) units only, with pace in min/km.
- Supported data sources are Garmin Connect and FitIndex CSV exports only.
