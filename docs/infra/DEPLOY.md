# Deploying Autonomics

Two clusters: the local one (Rancher Desktop, `https://localhost/autonomics/`) and production (the site's own hosts).
Their kube contexts, the image registry and the production hosts are the site settings below. Everything is
declarative under `deploy/` (see the `k8s-declarative` skill) and runs through make targets, which take the queue lock
(`local-cluster` or `prod`).

## Site settings
`deploy/site.env` is the one committed site file: six `KEY=VALUE` lines (no quotes, no
`$`, no spaces around `=`; never `source` it, the host rule has backticks) with neutral RFC 2606 defaults. This
deployment's own values — the registry, the production kube context and hosts, the TLS source — live in
`deploy/site.local.env`, which is gitignored and never committed:

```bash
cp deploy/site.env deploy/site.local.env    # then set the six values for your site
```

Fail closed: production never runs with the example values. Every target that reaches the production kube context
(the `*-prod` targets, `make db-backup`, `make db-restore`, `make backup-pull`, `make prod-pf-check` and
`deploy/scripts/deploy.sh` for the production context) refuses while `deploy/site.local.env` is missing, naming the
file. The override must set all six keys.

| Key | Meaning |
| :-- | :-- |
| `AUTONOMICS_REGISTRY` | the image registry; the scripts export it as `SKAFFOLD_DEFAULT_REPO`, and the artifact names are bare |
| `AUTONOMICS_PROD_CONTEXT` | the kube context of production; `deploy.sh`, `e2e.sh` and `migrate.sh` take `prod` from it |
| `AUTONOMICS_LOCAL_CONTEXT` | the kube context of the local cluster (Rancher Desktop by default) |
| `AUTONOMICS_PROD_HOST_RULE` | the Traefik host expression of the production IngressRoute, parentheses included |
| `AUTONOMICS_PROD_TLS_NAMESPACE` | the namespace holding the production TLS secret for the hosts |
| `AUTONOMICS_PROD_TLS_SECRET` | its name; `make prod-tls-copy` copies it into `autonomics` as `tls` |

Readers: the Makefile (`include deploy/site.env` then `-include deploy/site.local.env`, the override winning),
`deploy/scripts/site.sh` (`site_value KEY`: reads `site.env` then `site.local.env`, and fails on a missing or empty key
before any call) and kustomize: `kustomize/prod` builds from `site.env` alone (a fresh clone and CI never have the
override), while `kustomize/prod-local` merges both files and the `prod-local` profile of `skaffold-autonomics.yaml`
selects it — `deploy.sh` passes `-p prod,prod-local,autonomics` for the app in production (the verify config takes
`-p prod,verify`). A ConfigMap generator feeds the two replacements that fill the IngressRoute `match` and the app's
`CLUSTER` variable; the two base manifests carry the visible placeholders `site.invalid` and
`set-from-deploy-site-env`. kustomize rejects the same key from two env files, so `prod-local` merges the override key
by key with replacements: a key the override lacks fails the build.

To use a value in a command you run by hand, read it from the repo root with `site_value`, never with `source`:

```bash
AUTONOMICS_PROD_CONTEXT=$(bash -c '. deploy/scripts/site.sh && site_value AUTONOMICS_PROD_CONTEXT')
```

The relative path `deploy/scripts/site.sh` only resolves from the repo root.

Profiles are never chosen by kube context: the scripts and the Makefile pass `-p prod,<name>`
for production and `-p verify,local` for the local end-to-end gate.

**Render proof.** A change to any of this must render the same manifests as before. Render every config in both modes
(`skaffold build --dry-run`, then `skaffold render --offline=true --digest-source=tag`, with `SKAFFOLD_DEFAULT_REPO`
set from the site file and an empty `KUBECONFIG`) on the old and on the new tree, and `diff -r` the outputs: it prints
nothing. The same run with the registry left empty must differ in the image lines, and a different host rule must
differ in the IngressRoute `match`.

## 1. What gets deployed

| Namespace | Resource | Notes |
| :-- | :-- | :-- |
| `autonomics` | Deployment + Service `autonomics` | 1 replica, `Recreate`; port 8080; probes `/autonomics/livez`, `/autonomics/readyz` |
| `autonomics` | IngressRoute | local `Host(localhost) && PathPrefix(/autonomics)`, prod `<AUTONOMICS_PROD_HOST_RULE> && PathPrefix(/autonomics)`; TLS secret `tls` |
| `autonomics` | ConfigMap `autonomics-config` | the in-cluster `appsettings.json`, mounted at `/etc/autonomics/` |
| `autonomics` | CronJobs `garmin-sync-morning`, `garmin-sync-day` | Pacific schedule, `curl` POST to `/api/internal/sync/garmin` with the token; fire and forget (`--max-time 60`, `activeDeadlineSeconds: 300`): the route answers `202` at once, so a Job fails only when the trigger itself failed (`401`, `5xx`, unreachable, timeout) |
| `autonomics` | Deployment + Service `mock-garmin` | local only (`mock-garmin-*-local.yaml`, image `autonomics-mock-garmin`): the Garmin stand-in behind `Garmin__BaseUrls__*`; never built, applied or referenced in production |
| `autonomics` | LimitRange `default-resources` | default request 50m / 128Mi and memory limit 1Gi (no CPU limit) for a container that sets none (the e2e verify Job); pods with their own `resources` keep them |
| `autonomics` | Jobs `schema-migration`, `blobs-migration` | dbmate `up` for both databases, run before each deploy |
| `autonomics-storage` | Deployment + Service `postgres` (ClusterIP 5432) | `postgres:17`; local: emptyDir and Service `postgres-host` (LoadBalancer on **5440**); prod: PV/PVC at `/data/k3s-pv/autonomics-postgres` |
| `autonomics-storage` | CronJob `postgres-backup` | prod only, 03:00 Pacific, see [BACKUP-RESTORE.md](BACKUP-RESTORE.md) |

Images, under `AUTONOMICS_REGISTRY`: `autonomics` (API + SPA), `autonomics-migration` (dbmate + SQL), `autonomics-e2e`
(end-to-end tests) and the local `autonomics-mock-garmin`. Locally they load into Rancher Desktop's docker; for prod
they are built for `linux/amd64` and pushed to the shared registry.

**Prerequisites** — `make infra-check` (local) and `make infra-check-prod` (production) check them. Locally: Traefik
with its CRDs in `kube-system`, as Rancher Desktop ships it (LOCAL-DEV.md), and optionally the `observability`
namespace. In production: Traefik with its CRDs and a `websecure` entry point, the image registry, the observability
collector, and a TLS secret for the hosts in the namespace `AUTONOMICS_PROD_TLS_NAMESPACE` names.

## 2. Skaffold layout
`skaffold.yaml` (root) defaults to the local cluster: it requires both `deploy/skaffold-autonomics.yaml` and
`deploy/skaffold-mock-garmin.yaml`, and the app config's `deploy.kubectl.hooks.before` host hooks run
`deploy/scripts/context-guard.sh` (refuses the wrong kube context with exit 2) and then `deploy/scripts/migrate.sh`
before every deploy. Passing `-p prod` activates both `prod` and `prod-local` on the app config (and empties
`mock-garmin`); the root `prod` profile is declared so skaffold v2.26.0 forwards activation and orders `prod` before
`prod-local`.

The named router profiles stay for the scripts and Makefile: `autonomics`, `config`, `storage`, `storage-volume`
(prod PV/PVC, kept separate so teardowns never delete data), `migration`, `verify` (end-to-end Job) and `mock-garmin`
(local only: its `prod` profile builds and applies nothing, and `deploy.sh` runs it only without the `prod` prefix).
Nothing activates by kube context.

Direct skaffold commands (from the repo root):
```bash
skaffold run                                         # local: app, MockGarmin and migrations (Rancher Desktop)
make skaffold-config-prod                            # once: save AUTONOMICS_REGISTRY in ~/.skaffold/config
skaffold run -p prod --kube-context=<prod>           # prod: app (prod-local overlay) and migrations
```
Known skaffold v2.26.0 limitation: `deploy.kubectl.hooks.before` guards apply and migrate, not `build` (skaffold
does not pass `SKAFFOLD_KUBE_CONTEXT` to `build.hooks.before`). A wrong context passed to `skaffold run -p prod` still
runs the `prod` build stage before the guard fires; `skaffold deploy -p prod` hits the guard before any apply or push,
and `make deploy` / `make deploy-prod` check the context before building.

Host directories on the production host are never made by hand: the PV (`/data/k3s-pv/autonomics-postgres`) and the
backup volume (`/data/k3s-pv/autonomics-backups`) are `hostPath` with `type: DirectoryOrCreate`, so the kubelet (root)
creates them on the first mount; your user cannot `mkdir` under the root-owned `/data/k3s-pv`. Postgres then chowns
its data directory to uid 999 with mode 700, which the host lists as `dnsmasq` (as for `default-postgres`). The PV
and PVC come from `make initialize-storage-prod` (profile `storage-volume`, part of `make initialize-prod`).

`deploy/scripts/deploy.sh <context> [prod]` is the full pipeline behind `make deploy` / `make deploy-prod`:
1. `skaffold build` (app, e2e, and locally MockGarmin images);
2. unit + component tests (`dotnet test`), blocking;
3. `skaffold deploy` with the built tags — its before-deploy hooks run the context guard and migration Jobs (deleted,
   re-created, waited for) before applying, then rollout waited for;
4. `skaffold verify`: the end-to-end Job runs in-cluster against `http://autonomics.autonomics.svc.cluster.local`;
5. locally only: `deploy/scripts/sync-e2e.sh` proves the CronJob sync against MockGarmin.

## 3. First time on a cluster
```bash
make initialize-rancher      # local: infra check, dev cert, Postgres Secret, storage, API token, migrations, app
```
`make initialize-rancher` first runs `make postgres-secret-upload`, which generates the Postgres password into the
Secret `postgres-credentials` (both namespaces; [SECRETS.md](SECRETS.md)). A local cluster that ran before M5.5 is
switched by `make postgres-secret-upload` then `make initialize-storage` (a fresh Postgres, local data is lost).
```bash
make garmin-secret-upload-prod   # prompts for the Garmin account e-mail (never stored in git)
make postgres-secret-upload-prod # prompts for the Postgres password (silent, twice); the running server must accept it
make initialize-prod             # infra check, Postgres Secret, storage volume + storage, TLS copy, API token, migrations
make deploy-prod                 # needs make check-batch at HEAD; WHY='…' to override (printed)
```
An existing production database keeps the password it was created with (`POSTGRES_PASSWORD` acts only at initdb), so
`make postgres-secret-upload-prod` takes that current value; `make deploy-prod` and `make migrate-prod` run
`deploy/scripts/db-secret.sh check` first and stop when the Secret is missing or wrong.

`make prod-tls-copy` copies the TLS secret named by `AUTONOMICS_PROD_TLS_NAMESPACE` and `AUTONOMICS_PROD_TLS_SECRET`
(deploy/site.env) into `autonomics` as `tls` (TLS secrets are namespaced). Locally `make deploy-dev-cert` exports the
.NET dev certificate into the `autonomics` namespace.

## 4. Routine
- `skaffold run` — build, migrate (via the before-deploy hook), and deploy the app and MockGarmin to the local
  cluster (`AUTONOMICS_LOCAL_CONTEXT`). Refuses any other context with exit 2 before migrate/apply.
- `skaffold run -p prod --kube-context=<prod>` — build, migrate (via the before-deploy hook), and deploy production
  with the `prod-local` overlay (`make skaffold-config-prod` once sets the registry in `~/.skaffold/config`).
- `make deploy` — build, test, migrate (via the before-deploy hook), deploy, verify on Rancher Desktop. Locally it also
  deploys MockGarmin and ends
  with `deploy/scripts/sync-e2e.sh`: restart the mock, log in (`mock-password`), create a Job from `garmin-sync-day`,
  and pass only when its run ends `succeeded` (`ok    sync run <id> succeeded (...)`). It refuses every context but
  the local context; the C# e2e suite never runs a sync, because it also runs against production. That suite reads
  every read model and mutates one thing: `PUT /api/settings`, captured first and restored in `finally`. Its one
  rewriting test (reprocess of a fixed past week, twice) runs only where the local verify profile sets
  `AUTONOMICS_E2E_LOCAL=1` (`-p verify,local`, passed only for the local context); `make check-batch` reports the
  suite's test count and fails on none. If the login answers `notConfigured`, run `make garmin-secret-upload`. The
  script expires the Garmin session again on every exit after its login (pass or fail), so local CronJob ticks are
  `skipped` until someone logs in; mock rows come only from the check's own runs, and `make mock-clean` deletes them.
- `make check-batch` — the gate before production: `check-task` from the batch base, `make deploy`, then smoke requests
  through Traefik (`/autonomics/`, `/autonomics/api/status`, `/autonomics/swagger`); writes the marker
  `make deploy-prod` requires.
- `make deploy-prod` — the same pipeline in production, only with the user's go-ahead.
- `make migrate` / `make migrate-prod` — migrations alone.
- `make sync-run` / `make sync-run-prod` — trigger the day CronJob once (`kubectl create job --from=cronjob/...`).
- `make e2e` / `make e2e-prod` — the end-to-end suite alone.

## 5. Checking a deployment
```bash
curl -sk https://localhost/autonomics/api/status
curl -sk https://localhost/autonomics/readyz
kubectl --context=rancher-desktop -n autonomics get pods,cronjobs,jobs
kubectl --context=rancher-desktop -n autonomics logs deploy/autonomics --tail=50
```

The status response names the commit the image was built from (`deploy.sh` passes `git rev-parse HEAD` as the
`SOURCE_REVISION` build arg). These two lines print the same sha after a deploy of the current checkout:
```bash
curl -sk https://localhost/autonomics/api/status | jq -r .commit
git rev-parse HEAD
```
`version` is then `0.1.0+<sha>`; Settings, System status shows the first 12 characters. A build without a
revision reports `"commit": null`.

## 6. Expiry drill
To verify the expired-session banner and skipped CronJob ticks without waiting for a natural refresh-token expiry, run
this UPDATE between scheduled ticks (for example 21:00–23:00 Pacific) after confirming no sync is `running` — an active
run holds tokens in memory and could write `Connected` back over the update:

```bash
kubectl --context="$AUTONOMICS_PROD_CONTEXT" -n autonomics-storage exec deploy/postgres -- \
  psql -U postgres -d autonomics -c "UPDATE garmin_auth_state SET status='Expired',
  access_token=NULL, refresh_token=NULL, client_id=NULL, access_expires_at=NULL,
  last_error='Rejected', updated_at=now() WHERE id=1"
```

This writes the exact row state a rejected token refresh writes (`GarminSessionService.cs`). Confirm the SPA shows
the **Garmin session expired** banner and that scheduled ticks record `skipped` runs with `auth_status = 'Expired'`
and `counts = {}` (zero Garmin requests). Then log in with MFA again: the app restores `Connected` and starts one
`catch_up` run covering the missed window automatically (no manual reprocess is needed after normal re-auth).
