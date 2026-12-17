# Local development

## Prerequisites
.NET SDK 11 (`global.json`), Node 22+, Python 3.11+, Rancher Desktop (k3s + docker), skaffold, kubectl. No dbmate on
the host: migrations run as Jobs in the cluster. The local cluster needs Traefik with its CRDs in `kube-system`, as
Rancher Desktop ships it; `make infra-check` (part of `make initialize-rancher`) checks it. An `observability`
namespace is optional: without it the app's OTLP export to `aspire-dashboard.observability:18889` fails quietly.
No cluster? `docs/infra/DOCKER.md` runs the app on plain docker compose (`make compose-up`).
The site settings — the neutral `deploy/site.env` and the gitignored `deploy/site.local.env` every production
target requires — are explained in [DEPLOY.md](DEPLOY.md), "Site settings".

```bash
make bootstrap     # .venv (ruff, PyYAML), npm ci in src/Autonomics/ClientApp, dotnet restore
make check         # the quick gate
make test          # C# unit + component tests
```

## Running the app
- `make dev-server` runs the API on `https://localhost:5201` with the SPA proxied from Vite on `https://localhost:5273`
  (ports chosen to leave 5001/5173 free). Open `https://localhost:5201/autonomics/`.
- The API reads `ConnectionStrings:Postgres` / `PostgresBlobs` from `appsettings.Development.json`, defaulting to the
  Rancher Desktop Postgres on `localhost:5440` (`make initialize-rancher` or `make postgres-secret-upload` and
  `make initialize-storage` once). The strings carry no password: `make dev-server` (and the data targets) set
  `PGPASSWORD` from the local Secret `postgres-credentials`, or keep a `PGPASSWORD` you already export. Without a
  reachable database the API still starts; `/readyz` reports the databases as unhealthy.
- Garmin is always `tools/Autonomics.MockGarmin` locally, never the real service. `make dev-server` starts it on
  `http://localhost:5299` itself when nothing listens there (and stops it with the API); `make mock-garmin` runs it on
  its own. So `make dev-server` alone gives the API, Vite and MockGarmin against the local Postgres on `5440`.
- `appsettings.Development.json` points `Garmin:BaseUrls:{Sso,DiAuth,ConnectApi}` at `http://localhost:5299`, sets
  `Garmin:Email` to `dev@example.com` (MockGarmin's default user; a `/etc/secrets` Secret still overrides it, and
  Production never reads this file) and `Sync:RequestDelay` to 20 ms, so a sync against the mock takes one or two
  seconds instead of minutes. Log in through the banner with the password `mock-password`, then use Sync now.
- In the Rancher Desktop deployment the same three URLs are `http://mock-garmin.autonomics.svc.cluster.local`
  (`deployment-local.yaml`); the Service that answers it is part of the local deploy (M2.9). Until it exists a login
  there answers `garmin-unexpected` and never reaches Garmin.

## The local cluster
`make initialize-rancher` the first time, then `make deploy` after changes. The app is at
`https://localhost/autonomics/`, Scalar at `https://localhost/autonomics/swagger`. Logs:
`kubectl --context=rancher-desktop -n autonomics logs deploy/autonomics`.

## Local data
`make data-import POC_DIR=<POC checkout>` copies the POC archive into the gitignored `data/` (once), then
`make db-seed` and `make blob-seed` load it into the local Postgres. See [DATA.md](DATA.md).

A sync run locally (`make dev-server`, or the Rancher Desktop deployment) reaches only MockGarmin and writes
`source = 'mock'` (`Sync:Source` in `appsettings.Development.json`). It never replaces a seeded `archive` row, so
seeded days keep their real payloads; days the archive lacks hold mock data. `make db-sync` and `make blob-sync` skip
mock rows, and `make mock-clean` removes them (and their `sync_runs`) and reprocesses.
