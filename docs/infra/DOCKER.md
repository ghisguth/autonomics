# Autonomics on docker compose
An alternative to k3s for running Autonomics on one machine: Postgres 17 with both databases, both dbmate migrations,
the app and a scheduled sync, started with plain docker. **Production stays k3s** (`DEPLOY.md`); nothing under
`deploy/` changes for compose. The stack is one project, `autonomics`, with the files `docker-compose.yml` (the real
stack), `docker-compose.mock.yml` (the MockGarmin overlay), `tools/compose/scheduler/` and `tools/compose-backup.sh`.

## Prerequisites
Docker with Compose v2 (Rancher Desktop, Docker Desktop or Docker Engine). `make compose-proof` also needs `jq` and
`curl`. Nothing else: the images build from the repository (`src/Autonomics/Dockerfile`, `db/Dockerfile`).

## First run
```bash
cp .env.example .env          # then fill in the empty values; .env is gitignored
make compose-up               # builds, migrates, starts and waits until the app is healthy
# or plain docker:
docker compose up -d --build  # same stack (still needs .env)
```
Three values are required in `.env`: `POSTGRES_PASSWORD` and `AUTONOMICS_API_TOKEN` (both plain letters and digits, for
example `openssl rand -hex 24`: the password goes into a connection string and a URL) and `AUTONOMICS_TIME_ZONE` (an
IANA zone such as `America/Los_Angeles`). `GARMIN_EMAIL` is optional and the Garmin password is never stored: log in
from the app. The app answers on `http://localhost:8080/autonomics/` (`AUTONOMICS_HTTP_PORT`). `make compose-down`
stops the stack and keeps the `postgres-data` volume. To wipe the data too, run `docker compose down --volumes`
yourself: it is not a make target on purpose.

The Postgres password is fixed at the first start, in the `postgres-data` volume. A changed `POSTGRES_PASSWORD` in
`.env` (or a fresh `.env` next to an old volume) makes the app fail with `28P01` (password authentication failed). To
change the password and keep the data, run
`docker compose exec postgres psql -U postgres -c "ALTER USER postgres PASSWORD 'new-value'"`, then put the same value
in `.env` and restart. A second copy of the repository needs its own project name, or it reuses the first copy's
volume: set `COMPOSE_PROJECT_NAME` in its `.env`, and give it its own `AUTONOMICS_HTTP_PORT` and
`POSTGRES_HOST_PORT`. The variable also replaces the mock stack's own name (`autonomics-mock`), which would merge the
mock data into the real volume: in that copy start the mock with
`COMPOSE_PROJECT_NAME=autonomics-two-mock make compose-up MOCK=1` and stop it the same way with `make compose-down`.

## Mock mode
`make compose-up MOCK=1` adds the overlay: a `mock-garmin` service, the app in `Development` and all three
`Garmin__BaseUrls__*` pointing at it. Log in from the app with the password `mock-password` (the e-mail is
`dev@example.com`). The overlay is its own project, `autonomics-mock`, so mock rows (`source = 'mock'`) live in their
own volume and never mix with real data. The real and the mock stack publish the same ports and cannot run at the same
time: stop one (`make compose-down`, or `make compose-down MOCK=1`) before starting the other.

## The zone and the schedule
The `scheduler` service runs busybox `crond` with `tools/compose/scheduler/crontab`: the two schedules of the
`garmin-sync-*` CronJobs (`docs/architecture/GARMIN.md` section 4), each calling `trigger-sync`, which posts to the
internal sync route with `X-Autonomics-Token`. Its `TZ` and the app's `Calendar__TimeZone` come from the one variable
`AUTONOMICS_TIME_ZONE`, and the image installs `tzdata` (the `curlimages/curl` image of the CronJobs has none, so a cron
container built on it would silently run in UTC). `tools/tests/test_compose.py` locks the crontab to the manifests.
With no Garmin login, a scheduled run is recorded `skipped`.

## Seeding
`make compose-seed` loads `data/` into the compose Postgres (`localhost:POSTGRES_HOST_PORT`, default 5442, loopback
only), then reprocesses the projections: `DATA.md` describes the archive. `DRY_RUN=1` writes nothing. It refuses
`MOCK=1`, because the mock stack never holds real data.

## Backups
`make compose-backup` dumps both databases (`pg_dump --format=custom --compress=6 --no-owner --no-acl`, each read back
with `pg_restore --list`) into a new `<COMPOSE_BACKUP_DIR>/<project>/<STAMP>/` folder, with `COMPOSE_BACKUP_DIR`
defaulting to `$HOME/Backups/autonomics-compose`; it holds `autonomics-<STAMP>.dump`, `autonomics-blobs-<STAMP>.dump`,
`SHA256SUMS` and `STACK` (`real` or `mock`). A backup never overwrites (an existing stamp folder is refused) and never
stops the stack; the folders are owner-only (umask 077, mode 700), so keep `COMPOSE_BACKUP_DIR` out of synced folders.
`MOCK=1` backs up the mock stack and marks the folder `STACK=mock`.
`make compose-restore DIR=<folder> CONFIRM=<project>` replaces both databases from such a folder: it checks
`SHA256SUMS`, refuses a `real` folder with `MOCK=1` (and a `mock` folder without it), prints the plan without
`CONFIRM`, stops `app` and `scheduler`, recreates both databases, restores, runs both migrations and starts the stack
again. A restore that fails before the first `DROP DATABASE` exits 1 with the app back; past it, exit 3 and the app
stays down until `make compose-up` once fixed. A `make backup-pull` folder restores into compose too (no `STACK` file
means real).

## Upgrades
`make compose-up` rebuilds the images and re-runs both migrations before the app starts; pull the new code, run it
again. The volume is kept.

## What it lacks
TLS (the app answers plain http on loopback; put a reverse proxy in front for anything else), the OpenTelemetry
collector (`OTEL_EXPORTER_OTLP_ENDPOINT` is unset, so telemetry stays off) and a scheduled backup
(`make compose-backup` is manual).

## The proof
`make compose-proof` (minutes, once, in the background) runs the mock stack in a throwaway project,
`autonomics-proof`, on ports 18080 and 15442, and always removes it with its volume. It checks that both compose
files resolve, the app answers `readyz` and reports the zone, the scheduler's clock is in that zone, the mock login
connects, the internal route refuses a call without the token, `trigger-sync` starts a `schedule` run that
`succeeds`, and an every-minute crontab makes `crond` start a new run. It never calls the real Garmin API and is not
part of `make check-batch`. It shares the docker daemon with the k3s deploys, so it queues on the `local-cluster`
lock (`RESOURCE-LOCKS.md`).
