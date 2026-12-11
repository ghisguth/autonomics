# M3.11 — falsifier

## Round 1 — 0f5788eb (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktrees/falsify-M3.11 I (a) restored both scripts to BASE 645fa64e, (b) reverted only the
profile selection to `[ "${2:-}" = "prod" ]` keeping the new guard, (c) moved the guard below both lock lines; I
expected (a) and (b) to turn ProdModeFromContextTests red and hoped (c) would too. (a) 6 subtest failures across 3
tests (only the Makefile grep test passed); (b) red on test_prod_context_alone_selects_the_prod_profiles for both
scripts; (c) stayed green (see Observations). I also ran 12 argument forms per script with a stubbed PATH (skaffold,
kubectl, jq, dotnet, mktemp logging only) and the lock variables preset: no args, `''`, `'' prod` give the usage
exit 1 with no calls; `production ''` and `production prod` build with `-p prod,…`;
`production PROD` / `'prod '` and `other-ctx prod` exit 2 with no calls; `rancher-desktop PROD` /
`local` / `''` stay local (`-p verify`, mock-garmin path). No form selected local profiles against
production.
### Findings
none
### Done-when
- Red tests first, failing at BASE — met: commit c12e5d2 (tests) precedes 0f5788e (scripts); with BASE scripts the
  four behaviour tests fail (6 subtests). The tests preset `AUT_LOCK_prod`/`AUT_LOCK_local_cluster` so
  resource-lock.sh is never reached, and stub skaffold (exit 7), kubectl, jq, dotnet, mktemp on PATH; the refused
  cases assert an empty call log.
- Make targets match the accepted forms — met: Makefile:278/283/286/289 call `deploy.sh $(CTX_LOCAL)`,
  `deploy.sh $(CTX_PROD) prod`, `e2e.sh $(CTX_LOCAL)`, `e2e.sh $(CTX_PROD) prod`, pinned by
  test_make_targets_pass_forms_the_scripts_accept, all accepted (probe above).
- Scope — met: `git diff --stat 645fa64e..HEAD` touches only deploy.sh, e2e.sh, tools/tests/test_manifests.py.
- `make check`, `make check-task`, report, end-task — not mine to run; `ruff check` on the test file is clean and
  `cd tools/tests && python -m unittest test_manifests.ProdModeFromContextTests` gives 5 OK.
### Observations
- The guard does sit before the lock lines in both scripts, but no test pins that order: because the tests preset
  the lock variables, mutation (c) moving the guard after `exec resource-lock.sh` stays green. A refused call would
  then queue on the real prod lock before exiting 2. Pinning it would need e.g. an order assertion on the source
  lines; informational for T1.
- `PROD` (any case other than lowercase) with a local context is accepted as local, consistent with the brief
  ("only `prod`"); harmless since mode now comes from the context.
- An explicitly empty second argument (`production ''`) counts as "nothing" and is accepted as prod.
### Not reviewed
none

## Round 2 — 314dacee (re-check of round 1, now on main)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktrees/falsify-M3.11 at 314dace I (a) put BASE 218f679 versions of deploy.sh and e2e.sh in
place, (b) moved the guard below both lock lines in both scripts, (c) moved it between the prod and the local lock
line in deploy.sh only; I expected all 5 ProdModeFromContextTests red in (a) and the new order test red in (b) and
(c). (a) all 5 tests failed (10 subtests, both scripts each); (b) test_the_guard_runs_before_the_lock_lines red for
both scripts; (c) red for deploy.sh. At HEAD unmodified: 5 OK. Round 1's mutation (profile read from `$2`) is
unaffected by this commit (same test, unchanged).
### Findings
none
### Done-when
- Red tests failing at BASE — met: every one of the 5 tests fails with the BASE scripts (a), so none passes at BASE.
- Make targets match the accepted forms — met: the Makefile grep now lives in
  test_local_context_stays_local_and_the_make_targets_pass_accepted_forms, which also needs the `rancher-desktop prod`
  refusal (exit 2), so it fails at BASE.
- Scope — met: `git diff --stat 218f679..314dace` touches only deploy.sh, e2e.sh, tools/tests/test_manifests.py; the
  scripts are byte-identical to round 1's 0f5788eb. ruff on the test file is clean.
### Observations
- Round 1's observation (guard order not pinned) is closed by test_the_guard_runs_before_the_lock_lines. It finds
  the first `exit 2` and the first `resource-lock.sh` in the source text, so a future earlier `exit 2` elsewhere
  could satisfy it. That is acceptable for a source-order pin.
- Folding the Makefile grep into a behaviour test to get past the fail-at-BASE gate mixes two concerns in one test
  name; informational.
### Not reviewed
none
