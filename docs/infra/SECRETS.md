# Secrets

No secret or personal value is ever committed. Secrets live in k8s Secrets, created by make targets that prompt for
or generate the value; the app reads them key-per-file from `/etc/secrets` (a projected volume), so a key named
`ApiToken__Token` becomes the configuration key `ApiToken:Token`.

| Secret (namespace `autonomics`) | Key | Created by | Used by |
| :-- | :-- | :-- | :-- |
| `api-token-secret` | `ApiToken__Token` | `make api-token-secret-upload[-prod]` (generates 32 random bytes, hex) | the app (`ApiTokenMiddleware`) and the sync CronJobs (header `X-Autonomics-Token`) |
| `garmin-identity` | `Garmin__Email` | `make garmin-secret-upload[-prod]` (prompts) | the app, to log in to Garmin (M2) |
| `tls` | `tls.crt`, `tls.key` | `make deploy-dev-cert` (local), `make prod-tls-copy` (prod, from the site's `AUTONOMICS_PROD_TLS_NAMESPACE`) | Traefik |
| `postgres-credentials` (in **both** `autonomics` and `autonomics-storage`) | `password` | `make postgres-secret-upload` (local: generates 24 random bytes, hex), `make postgres-secret-upload-prod` (prompts for the current password) | Postgres (`POSTGRES_PASSWORD`), the app and both dbmate Jobs (`PGPASSWORD`), the backup CronJob and the restore pod (`PGPASSWORD`); on the host the data targets and `make dev-server` (`PGPASSWORD`, through `deploy/scripts/db-secret.sh password`) |

- `*-upload` targets skip an existing Secret; `*-update` targets replace it (`api-token-secret-update` also needs the
  CronJobs to pick up the new value — they read it at each run).
- The production Secrets are named and created from the site settings: the neutral `deploy/site.env` and the
  gitignored `deploy/site.local.env` every production target requires ([DEPLOY.md](DEPLOY.md), "Site settings").
- **The Garmin password is never stored**: not in a Secret, not in the database, not in logs. It is typed into the
  re-auth modal when tokens expire and used once to obtain new tokens.
- **Garmin tokens** are stored in `garmin_auth_state`, encrypted with ASP.NET Core Data Protection. The key ring is the
  table `data_protection_keys` in `autonomics` (unencrypted XML, so a dump opens the tokens), covered by the nightly
  dump.
- **Postgres** has one password, in the Secret `postgres-credentials` (key `password`). A Secret lives in one
  namespace, so there is a copy in `autonomics` and one in `autonomics-storage`, and both are always written together.
  No manifest, script, Makefile line or appsettings file holds it: the connection strings carry no `Password`, and
  Npgsql, libpq (`psql`, `pg_dump`) and dbmate read the `PGPASSWORD` variable. The value uses only `A-Z a-z 0-9 . _ ~ -`
  (at least 8 characters), so it is safe in a URL.
- `deploy/scripts/db-secret.sh check <context>` (run first by `make deploy`, `make migrate`, `make initialize-storage`
  and their `-prod` forms) refuses when the Secret is missing, differs between the namespaces, or is rejected by the
  running server (tested over the pod IP: loopback is `trust` in the image). `make deploy-prod` therefore stops before
  anything is built or applied, and never falls back to a literal.
- **`POSTGRES_PASSWORD` only acts at initdb.** On an existing data directory the server keeps the password it has, so
  changing the Secret alone breaks the app. The first time on production, `make postgres-secret-upload-prod` takes the
  password the server has now (the target refuses a value the running server rejects); to change it, use the runbook.
- Local Postgres is an `emptyDir`: a new pod takes the Secret's value at initdb, so `make postgres-secret-upload` then
  `make initialize-storage` switches the local cluster to the generated password (local data is lost once).

### Rotating the Postgres password
The order matters: the server first, then the Secret. Nothing here puts the value into the shell history or argv.
Between steps 2 and 3 the app and every CronJob still hold the old value, so do those two steps back to back at a quiet
minute, away from the sync CronJob minutes (`deploy/manifests/autonomics/garmin-sync-*-cronjob.yaml`) and the backup
CronJob; a sync that fails in that window is retried by the next scheduled run.
1. `make db-backup` (production; locally there is nothing to keep).
2. In `psql -U postgres` through
   `kubectl --context=<ctx> -n autonomics-storage exec -it deploy/postgres -- psql -U postgres`, run
   `\password postgres`. The prompt is interactive.
3. `make postgres-secret-update` (local) or `make postgres-secret-update-prod`. It takes the cluster lock, prompts for
   the new value, checks that the server already accepts it (otherwise it refuses and writes nothing), replaces both
   Secrets, restarts `deploy/autonomics` and waits for the rollout. CronJobs and the migration Jobs read the Secret at
   each run.
4. `make db-backup` again: it proves the backup CronJob reads the new value.
