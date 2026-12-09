# Data: archive, import, export, seed, sync

## Where data lives
- **The POC archive** — `../FitnessHealth/data/` (its own git repository). Source files only are used:
  `garmin/metrics/<endpoint>/<YYYY-MM-DD>.json`, `garmin/metrics/{user_profile,devices,personal_records,gear}.json`,
  `garmin/activities/<id>.zip` + `<id>_meta.json`, `fitindex/*.csv`. The per-activity `<id>.csv` files (450 MB) are
  derived and never imported; `garmin/tokens/` is never touched.
- **`data/`** in this repository — the same layout, **gitignored**, the local working copy of the archive.
- **Postgres** — the raw layer ([../architecture/DATA-MODEL.md](../architecture/DATA-MODEL.md)); the source of truth
  once sync runs (M2), backed up nightly on prodserver.
- **`resources/samples/`** — small, scrubbed samples committed for tests and the mock (task M0.8): no names, ids that
  identify the account, GPS points or e-mail addresses. `resources/redact.json` (gitignored) holds extra local
  redaction rules for the PII check.

## The flows
```
../FitnessHealth/data ──make data-import FROM=…──▶ data/ ──make db-seed / blob-seed──▶ Postgres (local or prod)
../FitnessHealth/data ◀─make data-export TO=…──── data/ ◀─make db-sync / blob-sync─── Postgres
```
- `make data-import FROM=../FitnessHealth/data` — copy the source files into `data/` (once; refuses to overwrite a
  non-empty `data/` without `FORCE=1`), printing counts per kind.
- `make db-seed` / `make blob-seed` — `tools/Autonomics.Seeder` loads daily payloads, activity meta, profile payloads
  and FitIndex CSVs / FIT zips, with counted progress and a before/after table per table. Idempotent (upserts).
- `make db-sync` / `make blob-sync` — the reverse: write the database back into `data/` in the canonical file format
  (a fixed point: seeding the written files and syncing again changes nothing).
- `make data-export TO=../FitnessHealth/data` — copy `data/` back into the POC folder, where the user may commit it.
- Every data target accepts `DRY_RUN=1`. Against production: open the forward
  (`kubectl --context=production -n autonomics-storage port-forward svc/postgres 5441:5432`, checked by
  `make prod-pf-check`) and pass `TARGET=prod`; the target then takes the `prod` lock.

Until M0.4–M0.7 land, the seeder is a stub that scans `data/` and prints what it would load.
