# Secrets

No secret or personal value is ever committed. Secrets live in k8s Secrets, created by make targets that prompt for
or generate the value; the app reads them key-per-file from `/etc/secrets` (a projected volume), so a key named
`ApiToken__Token` becomes the configuration key `ApiToken:Token`.

| Secret (namespace `autonomics`) | Key | Created by | Used by |
| :-- | :-- | :-- | :-- |
| `api-token-secret` | `ApiToken__Token` | `make api-token-secret-upload[-prod]` (generates 32 random bytes, hex) | the app (`ApiTokenMiddleware`) and the sync CronJobs (header `X-Autonomics-Token`) |
| `garmin-identity` | `Garmin__Email` | `make garmin-secret-upload[-prod]` (prompts) | the app, to log in to Garmin (M2) |
| `tls` | `tls.crt`, `tls.key` | `make deploy-dev-cert` (local), `make prod-tls-copy` (prod, from `default`) | Traefik |

- `*-upload` targets skip an existing Secret; `*-update` targets replace it (`api-token-secret-update` also needs the
  CronJobs to pick up the new value — they read it at each run).
- **The Garmin password is never stored**: not in a Secret, not in the database, not in logs. It is typed into the
  re-auth modal when tokens expire and used once to obtain new tokens.
- **Garmin tokens** are stored in `garmin_auth_state`, encrypted with ASP.NET Core Data Protection. The key ring is the
  table `data_protection_keys` in `autonomics` (unencrypted XML, so a dump opens the tokens), covered by the nightly
  dump.
- **Postgres** still uses `postgres/postgres` inside the cluster (as LetUsCook does).
