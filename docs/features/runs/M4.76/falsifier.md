# M4.76 — falsifier

## Round 1 — c67b8b54 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** I ran `make skaffold-config-prod` in a temp tree with empty `AUTONOMICS_REGISTRY` and a stub
`skaffold` in `PATH` (and tested real `skaffold config set` with an empty arg in a throwaway `HOME`); I expected
`site_value` failing (exit 2) to abort before calling `skaffold`; instead bash still ran
`skaffold config set --kube-context=test-prod default-repo ""` and exited 0, wiping `default-repo`.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Temp tree with `AUTONOMICS_REGISTRY=` and stub `skaffold`: `make skaffold-config-prod` | fix: Makefile:349 | escaped: `site_value` exited 2, yet `skaffold config set --kube-context=test-prod default-repo ` still ran (exit 0); real `skaffold` wiped `default-repo` from throwaway `~/.skaffold/config` |
| E2 | Swap `!=` to `==` in local check | fix: deploy/scripts/context-guard.sh:13 | caught: `test_context_guard_accepts_matching_context_and_refuses_others` failed (6 failures) |
| E3 | Swap `!=` to `==` in prod check | fix: deploy/scripts/context-guard.sh:19 | caught: `test_context_guard_accepts_matching_context_and_refuses_others` failed (6 failures) |
| E4 | Remove `!` from `site.local.env` check | fix: deploy/scripts/context-guard.sh:23 | caught: `test_context_guard_accepts_matching_context_and_refuses_others` failed (2 failures) |
| E5 | Replace `*)` branch with `exit 0` | fix: deploy/scripts/context-guard.sh:11 | caught: `test_context_guard_accepts_matching_context_and_refuses_others` failed (1 failure, bogus mode returned 0) |
| E6 | Drop `prod-local` from `activeProfiles` in `skaffold.yaml` | Done-when 4 | caught: `test_root_config_requires_app_and_mock_and_activates_prod_and_prod_local_by_prod` failed (1 failure) |
| E7 | Change prod hook patch value `"prod"` to `"local"` | Done-when 4 | caught: `test_app_config_before_deploy_hooks_run_guard_before_migrate_and_prod_patches_guard` failed (1 failure) |
| E8 | Restore `bash deploy/scripts/migrate.sh "${KUBE_CONTEXT}"` in `deploy.sh` | Done-when 4 | caught: `test_deploy_script_drops_explicit_migrate_call_and_keeps_full_pipeline` failed (1 failure) |
| E9 | `skaffold deploy --kube-context=does-not-exist` and prod `skaffold deploy -p prod --kube-context=rancher-desktop` (throwaway copy with fake `site.local.env`) | Done-when 3 | caught: both refused in `context-guard.sh` with exit 2 and no build/push/apply |
| E10 | `KUBECONFIG=/dev/null skaffold render -p prod --offline=true --digest-source=tag` in throwaway copy with fake `site.local.env` | Done-when 1 | caught: exited 0 with 0 `mock-garmin` matches and rendered `autonomics-ingressroute-prod` |

### Findings
1. `Makefile:349` invokes `skaffold config set --kube-context=$(CTX_PROD) default-repo "$$(bash -c ...)"` directly,
   so when `site_value AUTONOMICS_REGISTRY` fails (missing or empty registry, exit 2), bash still runs
   `skaffold config set --kube-context=<prod> default-repo ""` and exits 0, silently wiping any existing
   `default-repo` from `~/.skaffold/config` (the exact pitfall `Makefile:31-34` warns against for `pg_env`) —
   `TMP=$(mktemp -d); ... AUTONOMICS_REGISTRY=; PATH="$TMP/bin:$PATH" make -C "$TMP" skaffold-config-prod` printed
   `FAKE_SKAFFOLD_CALLED args=[config set --kube-context=test-prod default-repo ]` and `EXIT=0` — smallest fix:
   capture `repo=$$(bash -c '. deploy/scripts/site.sh && site_value AUTONOMICS_REGISTRY') || exit $$?;` before
   calling `skaffold config set --kube-context=$(CTX_PROD) default-repo "$$repo"`, and add a test with a stub
   `skaffold` in `PATH` and empty `AUTONOMICS_REGISTRY` asserting non-zero exit and that `skaffold` is not called.

### Outside the change
none

### Done-when
- `skaffold diagnose --yaml-only` lists `autonomics-app` and `autonomics-mock-garmin` — met: ran at HEAD; both
  configs appear, `deploy.kubectl.hooks.before` runs `context-guard.sh` then `migrate.sh`, `-p prod` resolves
  `kustomize/prod-local` with guard mode `prod`, `-p prod,migration` keeps `push: true`, and offline render exits 0.
- Live `skaffold run --kube-context=rancher-desktop` through lock — met (per claim; not re-run by falsifier per
  rule): claim reports exit 0, both migration Jobs Complete, both rollouts succeeded, HTTP 200.
- Guard refusals for wrong local context and `prod` on `rancher-desktop` (Amendment) — met: re-ran via
  `skaffold deploy` (no build/push/apply); both exited 2 inside `context-guard.sh` with both contexts and command.
- New tests in `tools/tests/test_manifests.py` — met: 15/15 targeted tests pass (`SimpleDeployTests`,
  `SiteMakefileTests`, `test_no_skaffold_profile_activates_by_context`); all E2-E8 mutations caught (see Finding 1
  for the missing empty-registry execution test on `Makefile:349`).
- `test_no_skaffold_profile_activates_by_context` passes — met: passed in targeted unittest run.
- Falsifier experiment swaps guard comparison or drops `activatedBy` — met: E2, E3 and E6 failed named tests.
- Amendment live `make deploy`, standalone `make test` and standalone `make e2e` — met: verified in
  `R/live-make-deploy.log` (2439/2439 unit+component, migrations applied via hook, rollouts, e2e 33/34 + 1 skipped,
  sync run 133 succeeded), `R/live-make-test.log` (2439/2439), and `R/live-make-e2e.log` (sync run 135 succeeded).
- `make visual`: none; `make check-task` — pending: runs after GO.

### Observations
- `src/Autonomics.Tests/ReadModels/SyncScheduleTests.cs` was edited (correctly required by Design 4's prod hook
  patch) though omitted from `Touch:` in `Scope:`; Design 2 still mentions keeping `prod` patches unchanged.
- `R/` saves logs for `make deploy`, `make test` and `make e2e`, but not Live Proof 1 (`skaffold run`) or Live
  Proof 2a/2b (both refusal paths were independently reproduced via `skaffold deploy`).

### Not reviewed
- Live `skaffold run --kube-context=rancher-desktop` was not re-run by the falsifier (no cluster deploys).
- Production context was never touched.

## Round 2 — 22a0e08e (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I reverted `Makefile:349` in scratch worktree `W` back to inline `$(...)` and ran
`SimpleDeployTests.test_skaffold_config_prod_refuses_empty_registry_without_calling_skaffold`, and also re-ran
the Round 1 temp-tree stub-`skaffold` probe against `22a0e08e`; I expected empty `AUTONOMICS_REGISTRY` to fail
with exit 2 without calling `skaffold` and the reverted code to turn the new test red; the fix exited 2 without
calling `skaffold` (and valid `registry.test` passed through), and the reverted code failed with
`AssertionError: 0 == 0`.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E11 | Temp tree with `AUTONOMICS_REGISTRY=` and stub `skaffold`: `make skaffold-config-prod` at `22a0e08e` | fix: Makefile:349 | caught: `site_value` failed and `make` exited 2 without calling `skaffold` |
| E12 | Temp tree with `AUTONOMICS_REGISTRY=registry.test` and stub `skaffold`: `make skaffold-config-prod` at `22a0e08e` | fix: Makefile:349 | caught: stub received `config set --kube-context=test-prod default-repo registry.test` and exited 0 |
| E13 | Revert `Makefile:349-350` to inline `$(...)` in `W` and run `test_skaffold_config_prod_refuses_empty_registry_without_calling_skaffold` | fix: Makefile:349 | caught: new test failed with `AssertionError: 0 == 0` |

### Findings
none

### Outside the change
none

### Done-when
- `skaffold diagnose --yaml-only` lists `autonomics-app` and `autonomics-mock-garmin` — met: unchanged since Round 1.
- Live `skaffold run --kube-context=rancher-desktop` through lock — met: per Round 1 (unchanged since Round 1).
- Guard refusals for wrong local context and `prod` on `rancher-desktop` (Amendment) — met: reproduced via
  `skaffold deploy` in Round 1 (unchanged since Round 1).
- New tests in `tools/tests/test_manifests.py` — met: 7/7 targeted tests pass (`SimpleDeployTests` 6/6 and
  `test_no_skaffold_profile_activates_by_context`); Round 1 Finding 1 test added and red on revert.
- `test_no_skaffold_profile_activates_by_context` passes — met: passed in targeted unittest run.
- Falsifier experiment swaps guard comparison or drops `activatedBy` — met: Round 1 E2, E3, E6 (unchanged).
- Amendment live `make deploy`, standalone `make test` and standalone `make e2e` — met: verified in `R/` logs in
  Round 1 (unchanged since Round 1).
- `make visual`: none; `make check-task` — pending: runs after GO.

### Observations
none

### Not reviewed
- Live `skaffold run --kube-context=rancher-desktop` was not re-run by the falsifier (no cluster deploys).
- Production context was never touched.
