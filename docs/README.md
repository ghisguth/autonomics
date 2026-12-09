# Autonomics — Documentation map

## Read first
1. [PROJECT.md](PROJECT.md) — what we build (source of truth for scope).
2. [ROADMAP.md](ROADMAP.md) — milestones and their exits; then `make status-short` for where things stand.
3. [architecture/ARCHITECTURE.md](architecture/ARCHITECTURE.md) — how it fits together.
4. [features/README.md](features/README.md) — how work gets done (the agent workflow).

## Tree
| Path | Contents |
| :-- | :-- |
| `architecture/` | `ARCHITECTURE.md`, `DATA-MODEL.md`, `API.md`, `GARMIN.md`, `ANALYTICS.md`, `POC-PORTING.md` |
| `infra/` | `DEPLOY.md`, `LOCAL-DEV.md`, `DATABASE-MIGRATIONS.md`, `BACKUP-RESTORE.md`, `SECRETS.md`, `RESOURCE-LOCKS.md`, `DATA.md` |
| `features/` | the workflow: `README.md`, `DECISIONS.md`, `registry.yaml`, `templates/`, `briefs/`, `reports/`, `runs/`, `batches/`, feature specs |
| `ideas/` | the original blueprint, verbatim (never edited) |

## Conventions
- Markdown lines stay within 120 columns (tables and code blocks excepted); `make check` enforces it on added lines.
- No personal data: no e-mail addresses, home paths, real names, tokens or GPS points.
- A task that changes behaviour updates the doc that describes it in the same task (DATA-MODEL for schema, API for
  routes, ANALYTICS for calculators); `arg-review` flags docs that drifted.
- The registry, not a document, says what is done.
