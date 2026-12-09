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
- `make data-import FROM=../FitnessHealth/data` — copy the source files into `data/` (once), printing counts per kind
  (`tools/data_archive.py`). A non-empty `data/` (ignoring `.DS_Store`) is refused (exit 2) without `FORCE=1`; `FORCE=1`
  overlays, deletes nothing and prints how many files in `data/` no longer exist in the source. Import writes
  `data/.import-manifest.json`, the sha256 of every file it copied.
- `make db-seed` / `make blob-seed` — `tools/Autonomics.Seeder` loads daily payloads, activity meta, profile payloads
  and FitIndex CSVs / FIT zips, with counted progress and a before/after table per table. Idempotent (upserts).
- `make db-sync` / `make blob-sync` — the reverse: write the database back into `data/` in the canonical file format
  (a fixed point: seeding the written files and syncing again changes nothing).
- `make data-export TO=../FitnessHealth/data` — copy `data/` back into the POC folder, where the user may commit it.
  The same source-file filter applies; nothing is deleted. A JSON file whose parsed content equals the destination's is
  skipped, other files compare by bytes (mtimes play no part). Export refuses (writes nothing, exit 1) when a
  destination file differs from `data/` and its sha256 is not the manifest's (changed in the POC since import, or
  unknown to the manifest; the list hides FitIndex file names); `FORCE=1` overrides that. It also refuses when
  `git status` of the destination repository shows changes under that directory, so every export is reviewable and
  revertible with git; `FORCE=1` does not override this. A new export updates the manifest.
- Every data target accepts `DRY_RUN=1`. Against production: open the forward
  (`kubectl --context=production -n autonomics-storage port-forward svc/postgres 5441:5432`, checked by
  `make prod-pf-check`) and pass `TARGET=prod`; the target then takes the `prod` lock.

`make db-seed` (M0.5) is real: one transaction, counted progress per table, then one Before / Inserted / Updated /
Unchanged / After table; a run that finds nothing new prints Inserted 0 and Updated 0 and leaves `fetched_at` alone.
A row is updated only when its payload differs as jsonb, so reformatted files change nothing. FitIndex CSVs are stored
once per sha256 under the neutral name `<kind>-<12 hex>.csv`; the file name is never read into the database or printed.
An unknown endpoint directory, file name, activity id or CSV header refuses the whole archive (exit 1, nothing
written, the paths listed). `DRY_RUN=1` prints the same table and merges nothing.

`make blob-seed` (M0.6) loads every `garmin/activities/<id>.zip` verbatim into `activity_fit_blobs` of the blob database
with its lower-case sha256, the same hash `db-seed` writes as `fit_sha256`. One table row (`activity_fit_blobs`), the
same counted progress and `DRY_RUN=1` as `db-seed`; a second run prints Inserted 0, Updated 0 and leaves `created_at`
alone. A zip whose bytes changed is updated and its `created_at` moves to that run. A name other than `<id>.zip`, an
empty zip or two zips with identical bytes refuse the run (exit 1, nothing written, the paths listed). A zip without
its `<id>_meta.json` is loaded and reported in one INFO line.

`make db-sync` and `make blob-sync` (M0.7) are the reverse, from one read-only snapshot: each raw row becomes one file
(`garmin/metrics/<endpoint>/<date>.json`, `<kind>.json`, `garmin/activities/<id>_meta.json`, `<id>.zip`,
`fitindex/<kind>-<12 hex>.csv`), JSON in the canonical format (jsonb key order, 4-space indent, LF, one trailing
newline; [DATA-MODEL.md](../architecture/DATA-MODEL.md) section 6), zips and CSVs byte for byte. A file is rewritten
only when its bytes differ (through a temporary file, so a cancel leaves no torn file); missing directories, the root
included, are created, so syncing into an empty `--data` restores an archive. Nothing is ever deleted. A CSV whose bytes
the archive already holds under another name (the originals keep their real names) is not written again. One table
prints `Rows | Written | Unchanged`, then `Wrote N file(s) from M tables.`; `DRY_RUN=1` prints the same counts, creates
nothing and ends with `Nothing was written.`. A row whose file would not seed back (a negative activity id) refuses the
run (exit 1, nothing written, the rows listed by id). The first sync after `make data-import` rewrites the POC-formatted
JSON into canonical form; `make data-export` then skips those files as parsed-equal.
