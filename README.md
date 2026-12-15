# Autonomics

![The Readiness Throttle on the dashboard, rendered from synthetic data][dashboard]

Autonomics is a private health and fitness system for one person. It pulls Garmin Connect data (daily wellness,
activities, FIT files) and FitIndex smart-scale exports into Postgres, keeps the raw payloads untouched, and projects
them into daily, activity and body-composition tables. On top sits an interactive report: a Readiness Throttle (train
hard today or not), weekly rollups, like-for-like run comparisons and strength progression. Because the raw data is
kept, every derived number can be recomputed. It began as a Python proof of concept and is now a .NET API with a React
single-page app.

## Screenshots
The data in every image is synthetic: invented fixtures, not anyone's real activity.

![Summary page: cards, weekly charts and the rollup table][summary]

![Dashboard on a phone, dark theme][phone]

The like-for-like run groups are a tall image: [runs page][runs].

[dashboard]: src/Autonomics/ClientApp/visual/baselines/pages.spec.ts/dashboard-desktop-light.png
[summary]: src/Autonomics/ClientApp/visual/baselines/pages.spec.ts/summary-desktop-light.png
[phone]: src/Autonomics/ClientApp/visual/baselines/pages.spec.ts/dashboard-mobile-dark.png
[runs]: src/Autonomics/ClientApp/visual/baselines/pages.spec.ts/runs-desktop-light.png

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

## Quick start
You need Docker with Compose v2 and `make`.

```bash
cp .env.example .env     # fill in the empty values; .env is gitignored
make compose-up          # builds, migrates, starts, and waits until the app is healthy
```

The app answers on `http://localhost:8080/autonomics/`. To try it without a Garmin account, run
`make compose-up MOCK=1`, which starts a local mock of the Garmin APIs. Stop it with `make compose-down MOCK=1`.
Details, required values and backups: [docs/infra/DOCKER.md](docs/infra/DOCKER.md).

To run on k3s instead, see [docs/infra/LOCAL-DEV.md](docs/infra/LOCAL-DEV.md) and
[docs/infra/DEPLOY.md](docs/infra/DEPLOY.md). The site-specific values (registry, kube contexts, hosts, production
TLS source) live in `deploy/site.env`, copied from `deploy/site.example.env`.

## Development
`make bootstrap` sets up the toolchain and `make check` is the quick gate (lint, format, build; about a minute).
`make help` lists every target. The agent workflow and its rules are in [AGENTS.md](AGENTS.md) and
[docs/features/README.md](docs/features/README.md).

| Question | Read |
| :-- | :-- |
| What are we building? | [docs/PROJECT.md](docs/PROJECT.md) |
| In what order? | [docs/ROADMAP.md](docs/ROADMAP.md), then `make status` |
| How is it built? | [docs/architecture/ARCHITECTURE.md](docs/architecture/ARCHITECTURE.md) |
| How do agents and I work on it? | [AGENTS.md](AGENTS.md), [docs/features/README.md](docs/features/README.md) |
| How do I deploy and operate it? | [docs/infra/](docs/infra/) |

## Licence
MIT, see [LICENSE](LICENSE). The Garmin FIT SDK is a separate component under Garmin's own terms and is not covered by
it. Distribute source only: never publish a built container image, a publish folder or a release binary (a registry,
Docker Hub, GitHub Releases), because the FIT SDK licence forbids redistribution; whoever builds restores the package
under Garmin's terms.

## Third-party notices
See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
