# Local development

## Prerequisites
.NET SDK 11 (`global.json`), Node 22+, Python 3.11+, Rancher Desktop (k3s + docker), skaffold, kubectl. No dbmate on
the host: migrations run as Jobs in the cluster.

```bash
make bootstrap     # .venv (ruff, PyYAML), npm ci in src/Autonomics/ClientApp, dotnet restore
make check         # the quick gate
make test          # C# unit + component tests
```

## Running the app
- `make dev-server` runs the API on `https://localhost:5201` with the SPA proxied from Vite on `https://localhost:5273`
  (ports chosen so LetUsCook's 5001/5173 can run alongside). Open `https://localhost:5201/autonomics/`.
- The API reads `ConnectionStrings:Postgres` / `PostgresBlobs` from `appsettings.Development.json`, defaulting to the
  Rancher Desktop Postgres on `localhost:5440` (`make initialize-storage` once). Without a reachable database the API
  still starts; `/readyz` reports the databases as unhealthy.
- Garmin is always `tools/Autonomics.MockGarmin` locally (`dotnet run --project tools/Autonomics.MockGarmin`), never
  the real service.

## The local cluster
`make initialize-rancher` the first time, then `make deploy` after changes. The app is at
`https://localhost/autonomics/`, Scalar at `https://localhost/autonomics/swagger`. Logs:
`kubectl --context=rancher-desktop -n autonomics logs deploy/autonomics`.

## Local data
`make data-import FROM=../FitnessHealth/data` copies the POC archive into the gitignored `data/` (once), then
`make db-seed` and `make blob-seed` load it into the local Postgres. See [DATA.md](DATA.md).

A sync run locally (`make dev-server`, or the Rancher Desktop deployment) reaches only MockGarmin and writes
`source = 'mock'` (`Sync:Source` in `appsettings.Development.json`). It never replaces a seeded `archive` row, so
seeded days keep their real payloads; days the archive lacks hold mock data. `make db-sync` and `make blob-sync` skip
mock rows, and `make mock-clean` removes them (and their `sync_runs`) and reprocesses.
