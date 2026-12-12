# M5.4 — falsifier

## Round 1 — 12c2ff0b (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In the falsify worktree I (1) deleted `export SKAFFOLD_DEFAULT_REPO` from `deploy/scripts/migrate.sh`
and ran `tools/tests/test_manifests.py`; I expected a red test like the one deploy.sh and e2e.sh have; all 86 passed.
(2) Restored, then changed migrate.sh's prod branch to `PROFILE="migration"` (no `prod,`); all 86 passed again.
(3) Removed `exit 2` from `site.sh`: `test_an_empty_registry_stops_every_script_before_any_call` went red (2 FAIL).
(4) Re-ran the brief's render proof myself (same skaffold v2.25.0, kubectl v1.34.1 / kustomize v5.7.1, no
standalone kustomize) on a BASE worktree at 3518019c and on HEAD: `diff -r -x '*.json'` printed nothing, line
counts 226/196/36/58/234/80/60. (5) Negative control: in the falsify worktree's `deploy/site.env` I changed the
prod context and the host rule, rendered `prod,autonomics`: the diff was exactly the `CLUSTER` value and the
IngressRoute `match`, no `site` ConfigMap leaked. (6) `skaffold diagnose --yaml-only` with throwaway kubeconfigs
(contexts named for each site, server 127.0.0.1:1): BASE `-p verify` (local context, auto-activated) against HEAD
`-p verify,local`, and BASE against HEAD `-p prod,verify`, differ only in the bare `autonomics-e2e` image name;
the `AUTONOMICS_E2E_LOCAL` gate appears in the local config and not in the prod one.

### Findings
1. migrate.sh's two jobs are now load-bearing and nothing tests them. Before this task the `prod` profile
   auto-activated on the prod context, so migrate.sh's explicit `prod,migration` was redundant. Now it is the only
   thing that gives the prod migration build `linux/amd64` and `push: true`. Its own `SKAFFOLD_DEFAULT_REPO`
   export is the only registry `make migrate-prod` gets; without it the prod push goes to Docker Hub's default
   repo. Mutations (1) and (2) above both leave the suite green. The only migrate.sh assertion is the Makefile
   string `deploy/scripts/migrate.sh test-prod`. This is exactly the brief's own falsifier ("a skaffold call against
   the prod context that no longer selects `prod`"), on the one script that has no test for it. —
   `python -m unittest discover -s tools/tests -p test_manifests.py` after either mutation: `Ran 86 tests ... OK` —
   smallest fix: copy `migrate.sh` into the `ProdModeFromContextTests` temp tree. Assert that its skaffold call
   logs `--profile prod,migration` and `repo registry.test` for `test-prod`, and `--profile migration` with the
   same repo for `test-local` (an inherited `SKAFFOLD_DEFAULT_REPO` must not win).

### Done-when
- Render proof — met: my own BASE and HEAD runs, empty diff, counts 226/196/36/58/234/80/60. Negative control
  (host rule and context) shows the `match` and `CLUSTER` lines. I did not re-run the forced-empty-registry control.
- Failing example — met: the first `git grep -l -E ...` prints only `deploy/site.env`. The `rancher-desktop` grep
  prints `deployment-local.yaml`, `site.env` and `site.example.env`.
- `make -n deploy deploy-prod migrate-prod initialize-storage-prod db-backup` — met: it prints `rancher-desktop`,
  `production` and `--profile prod,storage-volume`. No `$(MAKE)` or `+` recipes run under `-n`.
- Guard refusals — met: deploy.sh and e2e.sh with `rancher-desktop prod` and `production local` print the
  refusal and exit 2.
- New tests — met: all seven named tests exist. The `site.sh` exit mutation turns the empty-registry test red. I did
  not re-run the claim that they fail at BASE.
- Existing tests read the site file — met (read in the diff).
- `make check` / `make check-task` — not mine to run. The local deploy is pending at check-batch, as the claim says.
- Scope: every changed file is listed in the brief's Touch list. The tests left the falsify tree clean
  (`git status --short` was empty).

### Observations
- `docs/infra/DEPLOY.md:64` still says "Host directories on prodserver". Design item 7 asks for the setting names in that
  file. A one-word docs fix; it could also go to M5.11.
- No test feeds a context with glob characters to the guard. The quoting is correct by reading.
- The `sync-e2e.sh` refusal test uses the real site's prod context, so it would also pass against a literal
  `rancher-desktop` comparison.

### Not reviewed
I did not run the forced-empty-registry negative control or the new tests against BASE. I took the implementer's
word on both.

## Round 2 — 8fbdbc07 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the falsify worktree, checked out at 8fbdbc07, I re-applied both round 1 mutations to
`deploy/scripts/migrate.sh` one at a time and ran the new
`test_migrate_selects_prod_by_context_and_exports_the_site_registry` after each, restoring the file in between.
(1) With `export SKAFFOLD_DEFAULT_REPO` deleted, I expected red: 2 FAIL, the `inherited=None` subtests for
`test-prod` and `test-local`, where the stub logged `repo unset`. (2) With the prod branch changed to
`PROFILE="migration"`, I expected red: 2 FAIL, the `test-prod` subtests. On the restored tree the whole
`test_manifests.py` passed (87 tests, OK), and `git status --short` was empty afterwards. Since 12c2ff0b only
`tools/tests/test_manifests.py` and `docs/infra/DEPLOY.md` changed. No deploy file changed, so the round 1 render
proof (empty diff against BASE) still holds for this HEAD.

### Findings
none. Round 1 finding 1 is fixed: both mutations now fail the new test in the right way.

### Done-when
- All items as in round 1. Production and deploy files are unchanged since 12c2ff0b, so the round 1 render proof,
  greps, `make -n` and guard results still apply.
- The new migrate.sh test is red under both mutations and green at HEAD.

### Observations
- `DEPLOY.md:64` now says "the production host". The round 1 observation is resolved.
- The two notes on the glob-character guard and the `sync-e2e.sh` test still stand (informational).

### Not reviewed
As in round 1: I did not run the forced-empty-registry control or the new tests against BASE.
