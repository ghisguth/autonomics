# Autonomics

A private, single-user health and fitness system. It pulls Garmin Connect data (daily wellness, activities, FIT files)
and FitIndex smart-scale exports into Postgres, projects them into clean daily, activity and body-composition tables,
and turns them into an interactive report: a Readiness Throttle (train hard today or not), weekly rollups,
like-for-like run comparisons and strength progression.

It replaces a Python proof of concept (`FitnessHealth`: a set of scripts that exported Garmin data to files and wrote a
Markdown progress report) with a .NET service that syncs on a schedule and keeps the raw data, so every derived number
can be recomputed.

## Stack

- **API + SPA**: .NET 11 Web API (`src/Autonomics`) serving a React 19 / TypeScript / Vite / Tailwind CSS 4 app.
- **Libraries**: `Autonomics.Models` (wire DTOs), `Autonomics.Garmin` (Garmin SSO/API client, FIT extraction),
  `Autonomics.Analytics` (calculators), `Autonomics.Storage` (EF Core + blob store), `Autonomics.ServiceDefaults`
  (OpenTelemetry, health endpoints), `Autonomics.Console` (rich console output for tools).
- **Tools**: `tools/Autonomics.Seeder` (load and sync the data archive), `tools/Autonomics.MockGarmin` (local mock of
  the Garmin APIs), Python workflow tools (`tools/check.py`, `tools/arg.py`).
- **Data**: Postgres 17, two databases (`autonomics`, `autonomics-blobs`), schema owned by dbmate migrations.
- **Runtime**: k3s. Rancher Desktop locally (`https://localhost/autonomics/`), prodserver.Home in production
  (`https://autonomics.example/autonomics/`), namespaces `autonomics` and `autonomics-storage`, deployed with skaffold.

## Quick start

```bash
make bootstrap          # Python venv, npm packages, dotnet restore
make check              # quick gate: lint, format, build (about a minute)
make check-task         # check + all unit and component tests
make visual             # visual regression in a pinned container (docs/features/visual-testing.md)
make dev-server         # API on https://localhost:5201, SPA through the Vite proxy
make initialize-rancher # first local deploy to Rancher Desktop
make help               # every target
```

## Where to read next

| Question | Read |
| :-- | :-- |
| What are we building? | [docs/PROJECT.md](docs/PROJECT.md) |
| In what order? | [docs/ROADMAP.md](docs/ROADMAP.md), then `make status` |
| How is it built? | [docs/architecture/ARCHITECTURE.md](docs/architecture/ARCHITECTURE.md) |
| How do agents and I work on it? | [AGENTS.md](AGENTS.md), [docs/features/README.md](docs/features/README.md) |
| How do I deploy and operate it? | [docs/infra/](docs/infra/) |
