# Autonomics

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/dashboard-dark.png">
  <img alt="The dashboard: today's Readiness Throttle, the strip of recent days and the training snapshot"
    src="docs/images/dashboard-light.png" width="830">
</picture>

Autonomics is a self-hosted health and fitness dashboard for one person. It pulls your Garmin Connect data (daily
wellness, activities, FIT files) and FitIndex smart-scale exports into Postgres, keeps every raw payload untouched,
and answers one question each morning: **train hard today, or not?** Because the raw data is kept, every derived
number can be recomputed after a fix or a new rule (`POST /api/reprocess`). It is a .NET 11 API with a React 19
single-page app, run with Docker Compose or on k3s.

## What it does
- **Dashboard.** The Readiness Throttle compares HRV, sleep score, training readiness and short sleep with your own
  baseline and gives one verdict: Green or Red. A strip shows every day of the range signal by signal. The training
  snapshot shows VO2 max, load focus, the acute:chronic workload ratio (ACWR) and the last 7 days.
- **Summary.** Weekly cards, charts, a rollup table and a written weekly digest.
- **Runs.** Runs grouped like for like by your own rules, a trend per group, and a detail drawer per run read from its
  FIT file.
- **Strength.** Per-exercise volume and tonnage from the FIT sets.
- **Wellness.** HRV and recovery, sleep, vitals, load balance, acclimation, activity and energy, VO2 max and ACWR.
  Day tags such as illness, travel, race and fast are marked on the charts.
- **Body.** Scale and tape measurements, the weight trend and a goal card: the rate per week, when the trend reaches
  your target band and the margin above your lean-mass floor.
- **Hypotheses.** 14 statistical tests on your own weekly history, with Benjamini-Hochberg correction.
- **Settings.** Heart-rate zones, the throttle baseline and the run classification rules.
- **Export.** The selected range as one Markdown report, ready for an assistant chat.
- **Data in.** A scheduled, resumable Garmin sync with a backfill up to five years, and FitIndex CSV upload.

## Screenshots
The screenshots show the author's own data.

<table>
  <tr>
    <td><img alt="Hypotheses page: 14 tests with r, p, corrected p and a verdict each"
      src="docs/images/hypotheses.png" width="400"></td>
    <td><img alt="Runs page: like-for-like groups with a trend verdict per group"
      src="docs/images/runs.png" width="400"></td>
  </tr>
  <tr>
    <td><img alt="Wellness, HRV and recovery tab: HRV range, resting heart rate, readiness, body battery"
      src="docs/images/wellness-recovery.png" width="400"></td>
    <td><img alt="Wellness, VO2 and ACWR tab: VO2 max phases and the acute:chronic workload ratio"
      src="docs/images/wellness-vo2.png" width="400"></td>
  </tr>
  <tr>
    <td align="center"><img alt="The dashboard on a phone, light theme"
      src="docs/images/dashboard-phone-light.png" width="250"></td>
    <td align="center"><img alt="The dashboard on a phone, dark theme"
      src="docs/images/dashboard-phone-dark.png" width="250"></td>
  </tr>
</table>

## Scope and limits
- **One user.** There are no accounts and no multi-tenancy.
- **No login.** Anyone who can reach the app can read the data and trigger actions, syncs and reprocessing included.
  Only the internal routes need a token (`X-Autonomics-Token`). See
  [docs/architecture/API.md](docs/architecture/API.md).
- **LAN only.** Run it on a trusted home network and never expose it to the internet.
- **Sources:** Garmin Connect and FitIndex CSV exports (scale and tape), nothing else.
- **Units:** metric (SI), with pace in min/km.
- **History:** the first sync loads the last 60 days. `make garmin-backfill FROM=2025-01-01` walks every 30-day chunk
  below the oldest stored day down to `FROM` at the sync's pace (about 11 minutes per chunk; add
  `BASE_URL=http://localhost:8080/autonomics` for the compose stack), pausing `Sync:BackfillPause` (default 10
  minutes) between chunks. A restart ends the job and the same command resumes from the stored frontier. It reaches
  at most five years back.

## Garmin
**Unofficial: not affiliated with or endorsed by Garmin Ltd.**

- It signs in with your own Garmin account. The password is used once to sign in and is never stored. MFA works.
- Tokens are encrypted at rest, but the key ring sits in the same database, so treat database backups as secrets
  ([docs/infra/SECRETS.md](docs/infra/SECRETS.md)).
- It uses unofficial Garmin endpoints. A change at Garmin can break the sync until the client is fixed, and
  scheduled syncs stop when the sign-in expires, until you log in again.
- Garmin's terms of use may restrict automated access. Use it with your own account and at your own risk.

## Use on iPhone
Autonomics works away from the home network on iPhone Safari (including on cellular when the home server cannot be
reached): a service worker caches the app shell and IndexedDB caches the latest fetched data.

1. While connected to your home network, open `https://<host>/autonomics/` in Safari.
2. Tap **Share → Add to Home Screen** and open Autonomics from the Home Screen icon. Home-screen web apps keep their
   own persistent storage; regular Safari tabs may clear site data after 7 days without a visit.
3. Wait a few seconds after the dashboard loads so each page's default 90-day range is cached in the background.
4. To check offline mode: switch to cellular (Wi-Fi off) or Airplane Mode and open Autonomics from the Home Screen.
   The cached pages load with an **Offline · data from …** banner and server actions (Sync now, Garmin login,
   uploads, exports, settings saves, workout-type overrides, day tags, and reprocess) disabled with
   **"needs the home network"**.
5. Back on the home network, the app automatically re-checks reachability (when opened, focused, or at most once per
   minute while visible), hides the banner, and refreshes your data.

## Quick start
You need Docker with Compose v2 and `make`.

```bash
cp .env.example .env          # fill in the empty values; .env is gitignored
make compose-up               # builds, migrates, starts, and waits until the app is healthy
# or plain docker:
docker compose up -d --build  # same stack (still needs .env)
```

The app answers on `http://localhost:8080/autonomics/`. To try it without a Garmin account, run
`make compose-up MOCK=1`, which starts a local mock of the Garmin APIs. Stop it with `make compose-down MOCK=1`.
Details, required values and backups: [docs/infra/DOCKER.md](docs/infra/DOCKER.md).

To run on k3s instead, see [docs/infra/LOCAL-DEV.md](docs/infra/LOCAL-DEV.md) and
[docs/infra/DEPLOY.md](docs/infra/DEPLOY.md). The site settings (registry, kube contexts, hosts, production TLS
source) are neutral RFC 2606 defaults in `deploy/site.env`; a deployment's own values live in the gitignored
`deploy/site.local.env` ([DEPLOY.md](docs/infra/DEPLOY.md), "Site settings").

## How it is built
Postgres holds the data and dbmate owns the schema; EF Core maps the existing tables and never migrates. Raw
payloads are immutable and every projection can be recomputed from them. The C# DTOs in `Autonomics.Models` are the
wire contract, locked to the SPA's TypeScript types by tests on both sides. The app is served under the `/autonomics`
path base. Read more in [ARCHITECTURE.md](docs/architecture/ARCHITECTURE.md),
[DATA-MODEL.md](docs/architecture/DATA-MODEL.md), [API.md](docs/architecture/API.md),
[GARMIN.md](docs/architecture/GARMIN.md) and [ANALYTICS.md](docs/architecture/ANALYTICS.md).

The code was written by AI coding agents: Claude Code, and Oh My Pi running local models. They work one registry
task at a time: an architect writes a one-page brief, an implementer works from it, and an independent falsifier
tries to break the implementer's claim before the expensive gate. The gates (`make check`, `make check-task`,
`make check-batch`) decide. The workflow is in [AGENTS.md](AGENTS.md) and
[docs/features/README.md](docs/features/README.md); [DECISIONS.md](docs/features/DECISIONS.md) records why each rule
exists.

## Development
`make bootstrap` sets up the toolchain and `make check` is the quick gate (lint, format, build; about a minute).
`make help` lists every target.

| Question | Read |
| :-- | :-- |
| What are we building? | [docs/PROJECT.md](docs/PROJECT.md) |
| How is it built? | [docs/architecture/ARCHITECTURE.md](docs/architecture/ARCHITECTURE.md) |
| How do I deploy and operate it? | [docs/infra/](docs/infra/) |
| How do agents work on it? | [AGENTS.md](AGENTS.md) |
| How do I contribute? | [CONTRIBUTING.md](CONTRIBUTING.md) |
| How do I report a security issue? | [SECURITY.md](SECURITY.md) |
| What changed in each version? | [CHANGELOG.md](CHANGELOG.md) |

## Licence
MIT, see [LICENSE](LICENSE). The Garmin FIT SDK is a separate component under Garmin's own terms and is not covered by
it. Distribute source only: never publish a built container image, a publish folder or a release binary (a registry,
Docker Hub, GitHub Releases), because the FIT SDK licence forbids redistribution; whoever builds restores the package
under Garmin's terms.

## Third-party notices
See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
