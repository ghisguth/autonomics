# Data: archive, import, export, seed, sync

## Where data lives
- **The POC archive** — `$POC_DIR/data/` (`POC_DIR` is the POC checkout; its own git repository). Source files only
  are used: `garmin/metrics/<endpoint>/<YYYY-MM-DD>.json`,
  `garmin/metrics/{user_profile,devices,personal_records,gear}.json`, `garmin/activities/<id>.zip` + `<id>_meta.json`,
  `fitindex/*.csv`. The per-activity `<id>.csv` files (450 MB) are derived and never imported; `garmin/tokens/` is
  never touched.
- **`data/`** in this repository — the same layout, **gitignored**, the local working copy of the archive. It also
  holds `settings/` (below), which the POC archive never had: it is written by `make db-sync` only.
- **Postgres** — the raw layer ([../architecture/DATA-MODEL.md](../architecture/DATA-MODEL.md)); the source of truth
  once sync runs (M2), backed up nightly on the production machine.
- **`resources/samples/`** — small, scrubbed samples committed for tests and the mock: no names, ids that
  identify the account, GPS points or e-mail addresses. `make samples` writes them (see below);
  `resources/redact.json` (gitignored) holds extra local redaction rules for the PII check and the generator: a JSON
  list of `[pattern, replacement]` pairs, and the place for the owner's identifiers (real name, Garmin display name,
  hostnames naming the owner), which no built-in rule can know. The checks also apply them to image file names and
  PNG text chunks.

## The flows
```
$POC_DIR/data ──make data-import FROM=…──▶ data/ ──make db-seed / blob-seed──▶ Postgres (local or prod)
$POC_DIR/data ◀─make data-export TO=…──── data/ ◀─make db-sync / blob-sync─── Postgres
```
- `make data-import POC_DIR=<POC checkout>` — copy the source files into `data/` (once), printing counts per kind
  (`tools/data_archive.py`). A non-empty `data/` (ignoring `.DS_Store`) is refused (exit 2) without `FORCE=1`; `FORCE=1`
  overlays, deletes nothing and prints how many files in `data/` no longer exist in the source. Import writes
  `data/.import-manifest.json`, the sha256 of every file it copied.
- `make samples [FROM=data DATE=YYYY-MM-DD]` — `tools/samples.py` turns one day of the archive (default `data/`; the
  newest day every endpoint folder holds, or `DATE`) into `resources/samples/garmin/`, laid out like `data/`: one
  payload per daily endpoint (20), the profile payloads (3), two activity metas (the newest `running` one with power
  and 5 km or more, the newest `strength_training` one with exercise sets, each only when its zip holds one `.fit`
  and no `.gpx`, which `tools/fit.py` reads and which has no developer field) and their two FIT zips
  `<synthetic id>.zip` (27 files). It prints the day, a count per kind (`activity zips` included) and the synthetic
  activity ids; a second run is byte-identical on one machine (the zips use fixed metadata and deflate level 9).
  **The committed samples are 2026-12-06 from `$POC_DIR/data`** (M0.17). Rebuild or verify them only with
  `make samples FROM=<POC checkout>/data DATE=2026-12-06`, which leaves `git status` clean; without both, the
  newest complete day of whichever archive is read is sampled (local `data/` holds an older import, the POC folder
  keeps growing) and the golden tests break. Moving to another day is a deliberate change of this line and the tests.
  The FIT is scrubbed by a keep-list, not a denylist (`tools/fit.py` `KEEP`): the bytes of the training fields
  (record timestamp, heart rate, speed and enhanced speed, distance, power, cadence and fractional cadence; the
  values of lap, session, set, split, event, activity, sport and time-in-zone) stay, and every other field is set
  to the invalid value of its base type (positions, serials, ANT ids, MAC-sized fields, strings, every developer
  field and every undocumented message), sizes unchanged and the CRC written again. Altitude, ascent, descent,
  vertical speed and split elevation are removed (M5.8); no position remains. The activity meta gets
  synthetic elevation (gain and loss 60.0, min, max and average elevation and max vertical speed null, split
  elevation 0.0). A new field a golden test needs is
  one line in `KEEP` and `make samples`. Scrub rules
  (`tools/check.py`, one list for the generator and the check): GPS numbers become null; name and place keys
  (`ownerDisplayName`, `ownerFullName`, `displayName`, `deviceName`, `activityName`, `locationName`, `description`,
  `postalCode`, ...) become `Sample <key>`; `ownerProfileImageUrl*` null; `birthDate` `1990-01-01`; every uuid
  `00000000-0000-4000-8000-<n>`; every id of 7+ digits (keys `id`, `pk`, `*Id`, `*PK`, `serialNumber`, and digit-only
  object keys) a synthetic id `9`, zeros and an index of the same length (above int32, one per real id, so devices,
  summaries and `training_status` maps still agree); ids are replaced in every other place too, except under time keys
  and 13-digit epoch values (a sleep record id equals a timestamp). `resources/redact.json` rules are applied to every
  key and string. Output that breaks a rule or still holds a replaced id exits 1 and writes nothing; stdout never
  shows a real value. `make check` (check `samples`) scans every file under `resources/samples/`: only archive JSON
  files (daily, profile, meta), only placeholders in those fields, no e-mail address, home path or redact match;
  findings name the file and JSON path, never the value. It also opens every zip: one member `<zip id>_ACTIVITY.fit`,
  no `.gpx`, synthetic ids only, a `<id>_meta.json` beside it, a FIT the walker reads with a valid CRC, no developer
  field and no value outside the keep-list (a finding is `$.m<message>.f<field>`). Output that still holds the real
  activity id or a serial exits 1 and writes nothing. FitIndex CSVs are not sampled.
- `make db-seed` / `make blob-seed` — `tools/Autonomics.Seeder` loads daily payloads, activity meta, profile payloads,
  FitIndex CSVs, the saved settings, the HR zone profiles, the workout-type overrides and the day tags / FIT zips, with
  counted progress and a before/after table per table. Idempotent (upserts; HR zone profiles and day tags are
  insert-only).
- `make db-sync` / `make blob-sync` — the reverse: write the database back into `data/` in the canonical file format
  (a fixed point: seeding the written files and syncing again changes nothing). Rows tagged `source = 'mock'` (written
  by a sync in the local Development app) are skipped and not counted; an override on a mock-only activity is skipped
  with them.
- `make mock-clean` — local only (no `TARGET=prod`): deletes the `mock` rows of the three raw tables, `sync_runs` and
  `activity_fit_blobs` (a before/after table per table; `DRY_RUN=1` counts only), then calls `POST /api/reprocess` on
  the local deployment to rebuild the projections. Archive and real `sync` rows are never touched.
  Every local `make deploy` (its sync proof) and every local CronJob tick writes mock rows; run it to clear them.
- `make data-export POC_DIR=<POC checkout>` — copy `data/` back into the POC folder, where the user may commit it.
  The same source-file filter applies, so `settings/` is never copied to the POC folder (it counts as skipped);
  nothing is deleted. A JSON file whose parsed content equals the destination's is
  skipped, other files compare by bytes (mtimes play no part). Export refuses (writes nothing, exit 1) when a
  destination file differs from `data/` and its sha256 is not the manifest's (changed in the POC since import, or
  unknown to the manifest; the list hides FitIndex file names); `FORCE=1` overrides that. It also refuses when
  `git status` of the destination repository shows changes under that directory, so every export is reviewable and
  revertible with git; `FORCE=1` does not override this. A new export updates the manifest.
- Every data target accepts `DRY_RUN=1`. Against production: set `AUTONOMICS_PROD_CONTEXT` from `deploy/site.env` as
  in `docs/infra/BACKUP-RESTORE.md` ("After a killed restore"), open the forward
  (`kubectl --context="$AUTONOMICS_PROD_CONTEXT" -n autonomics-storage port-forward svc/postgres 5441:5432`, checked
  by `make prod-pf-check`) and pass `TARGET=prod`; the target then takes the `prod` lock.

`make db-seed` (M0.5) is real: one transaction, counted progress per table, then one Before / Inserted / Updated /
Kept / Unchanged / After table (6 columns); a run that finds nothing new prints Inserted 0 and Updated 0 and leaves
`fetched_at` alone. A row is updated only when its payload differs as jsonb, so reformatted files change nothing. A
`source = 'sync'` row in a Garmin raw table is never overwritten: when the archive differs it is counted under Kept,
when it is equal it stays Unchanged; either way `source` and `fetched_at` are untouched. Every table has the one Kept
column; the reason for each table that kept rows is printed under the table (`garmin_daily_raw: 12 sync rows kept`,
`app_settings: database is newer`) and the final line says how many rows were kept. FitIndex CSVs are stored
once per sha256 under the neutral name `<kind>-<12 hex>.csv`; the file name is never read into the database or printed.
An unknown endpoint directory, file name, activity id or CSV header refuses the whole archive (exit 1, nothing
written, the paths listed). `DRY_RUN=1` prints the same table and merges nothing.

The settings (M1.19) live beside `garmin/` and `fitindex/`: `settings/app_settings.json` (the row as an object with
`throttle`, `run_classification`, `targets`, `strength`, `training_calendar` and `updated_at`, a UTC instant such as
`2026-03-01T08:30:00.123456Z`) and `settings/hr_zone_profiles/<valid_from YYYY-MM-DD>.json` (every column but `id` and
`valid_from`; `note` may be null).
`db-seed` lets the file win for `app_settings` only when a section or `updated_at` differs and the database row's
`updated_at` is null or older than the file's (no file: the row is untouched). A database row saved at the same instant
or later is kept and counted under Kept (the database is the primary copy of user input, so settings saved in the SPA
after the last `db-sync` are never reverted, `TARGET=prod` included); equal sections and equal `updated_at` stay
Unchanged, so `db-sync` then `db-seed` is a fixed point. `DRY_RUN=1` reports the same counts and reason. It inserts
profiles by `valid_from`, oldest first; a profile whose date exists in the database with other values, a
broken floors CHECK, an unknown or missing key, a null or non-object section, an `updated_at` without an offset and any
other name under `settings/` refuse the run (exit 1, nothing written, the file named; a dry run refuses too). `db-sync`
writes one file per saved row, never for an `app_settings` row nobody has saved (`updated_at` null), so defaults are
never seeded back as if they were settings.
The workout-type overrides (M4.72) live beside them, one file per row:
`settings/activity_workout_overrides/<activity_id>.json` (an object with exactly `updated_at` and `workout_type`, the
stored wire name). `db-seed` gives the file the `app_settings` precedence per activity: the file wins when the
database row has no `updated_at` or an older one, a row saved at the same instant or later is kept (counted Kept,
`database is newer`), rows without a file are untouched. `db-sync` removes the override files whose row the database
no longer holds (an override reset through the API does not come back), only files named `<activity_id>.json`, under
the same empty-table refusal and `--force-empty-removal`. `db-seed` stages every table in one transaction, so the
overrides are committed with the raw rows before any reprocess reads them.
The day tags (M4.73) live beside them, one file per tagged day: `settings/day_tags/<YYYY-MM-DD>.json` (an object with
exact key `tags`, a non-empty array of unique tag wire names sorted ordinally: `{"tags": [...]}`). `db-seed` follows
`hr_zone_profiles` (no `updated_at`): a day with no rows in the database inserts all tags, a day holding the exact same
set is Unchanged, and a day holding a different set (missing, extra or swapped tag) refuses the run (exit 1, nothing
written, naming the file and advising `make db-sync` first); days without a file are untouched, and duplicate or
unknown tags refuse the run (in `--dry-run` too). `db-sync` writes no file for a cleared day (zero rows) and removes
stale `<YYYY-MM-DD>.json` files under the same empty-table refusal and `--force-empty-removal`. `data/` is gitignored,
so nothing personal enters git.

`make blob-seed` (M0.6) loads every `garmin/activities/<id>.zip` verbatim into `activity_fit_blobs` of the blob
database with its lower-case sha256, the same hash `db-seed` writes as `fit_sha256`. One table row
(`activity_fit_blobs`), the same counted progress, `DRY_RUN=1` and 6-column table as `db-seed` (Kept is always 0:
a row whose bytes or `source` differ is rewritten and tagged `archive`, so an equal-bytes `mock` blob is retagged; run
`make db-sync` and `make blob-sync` before re-seeding an environment that synced new activities, so `data/` holds
them); a second run prints Inserted 0, Updated 0 and leaves `created_at` alone. A zip whose bytes changed is updated
and its `created_at` moves to that run. A name other than `<id>.zip` or an empty zip refuses the run (exit 1, nothing
written, the paths listed); two zips with identical bytes are both loaded. A zip without its `<id>_meta.json` is loaded
and reported in one INFO line.

`make db-sync` and `make blob-sync` are the reverse, from one read-only snapshot: each raw row becomes one file
(`garmin/metrics/<endpoint>/<date>.json`, `<kind>.json`, `garmin/activities/<id>_meta.json`, `<id>.zip`,
`fitindex/<kind>-<12 hex>.csv`, `settings/app_settings.json`, `settings/hr_zone_profiles/<valid_from>.json`,
`settings/activity_workout_overrides/<activity_id>.json`, `settings/day_tags/<YYYY-MM-DD>.json`), JSON in
the canonical format (jsonb key order, 4-space indent, LF, one trailing newline;
[DATA-MODEL.md](../architecture/DATA-MODEL.md) section 6), zips and CSVs byte for byte. A file is rewritten
only when its bytes differ (through a temporary file, so a cancel leaves no torn file); missing directories, the root
included, are created, so syncing into an empty `--data` restores an archive. No file is deleted, with one exception:
`db-sync` removes the stale files of three tables: the
`settings/hr_zone_profiles/<valid_from>.json` files whose profile the database no longer holds, the
`settings/activity_workout_overrides/<activity_id>.json` files whose override it no longer holds, and the
`settings/day_tags/<YYYY-MM-DD>.json` files whose day it no longer holds, so a profile, override or cleared day
deleted through the API does not come back on the next `db-seed`; each table removes only its own names
(`<valid_from>.json`, `<activity_id>.json`, `<YYYY-MM-DD>.json`), and `DRY_RUN=1` counts the removals and deletes
nothing. A removal is
refused when the table holds no rows while the directory does hold files — the wipe would delete the whole archive —
unless `--force-empty-removal` is passed (`make db-sync ARGS='--force-empty-removal'`); the refusal prints a warning
badge, keeps the files and exits 0. A CSV whose bytes the archive already holds under another name (the originals
keep their real names) is not written again. One table prints `Rows | Written | Unchanged | Removed`, then
`Wrote N file(s) from M tables.`,
or `Wrote N file(s), removed R file(s) from M tables.` when files were removed; `DRY_RUN=1` prints the same counts,
creates nothing and ends with `Nothing was written.`. A row whose file would not seed back (a negative
activity id) refuses the run (exit 1, nothing written, the rows listed by id). The first sync after `make data-import`
rewrites the POC-formatted JSON into canonical form; `make data-export` then skips those files as parsed-equal.
A profile replaced through `PUT /api/settings/hr-zones/{valid_from}` makes the archive file stale: `make db-seed`
refuses that file (exit 1, nothing written, the message says to run `make db-sync` first), and `make db-sync` rewrites
it from the database, after which `make db-seed` prints it as Unchanged. A profile deleted through
`DELETE /api/settings/hr-zones/{valid_from}` is the one deletion: its file stays in the archive until `make db-sync`
removes it, and an archive that was not re-synced still re-inserts the deleted profile — the seed side cannot tell
that file from a real one. `hr_zone_profiles` has no `updated_at`, so seeding never decides which side is newer.
