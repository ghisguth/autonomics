# Resource locks

Several agents and the user share one Mac, the Rancher Desktop cluster and production. `tools/resource-lock.sh` (from
LetUsCook) is a first-come queue per resource: the second caller waits and starts by itself. Waiting costs no tokens:
the script re-checks every 60 s. Run a queued command in the background and read the result when it finishes; never
poll or `sleep`.

Locks are for heavy, shared work — deploys, end-to-end runs, `make check-batch`, seeding a cluster database — not for
API access.

| Resource | Taken by |
| :-- | :-- |
| `local-cluster` | `make deploy`, `make migrate`, `make initialize-rancher`, `make e2e`, `make check-batch`, `db-seed`/`blob-seed`/`db-sync`/`blob-sync` against the local database |
| `prod` | `make deploy-prod`, `make migrate-prod`, `make initialize-prod`, `make e2e-prod`, `make db-backup`, `make db-restore DUMP=…`, data targets against the production forward |
| `dev-server` | `make dev-server` (held while it runs) |
| `tests` | `make check-task` (one task gate at a time, so no two lanes run the suites together) |
| `visual` | `make visual` and `make visual-accept` (one Playwright container and one `/tmp/autonomics/<checkout>/visual` at a time); the `visual` check of `make check-task` and `make check-batch` runs under it |

Usage: `bash tools/resource-lock.sh <res> run <label> <cmd...>` (queue, run, release); for a multi-step hold
`hold <slug> 2h`, `renew <slug>`, `release <slug>`; `make locks` shows holders, ages and queues. The lock root is
`/tmp/autonomics-locks` (`LOCK_ROOT` overrides). A crashed holder is cleared automatically (dead process group,
reboot); never delete a lock directory by hand, and never break a lock held by a live process. A nested `run` on a
resource the caller already holds just runs (the script exports `AUT_LOCK_<res>`).
