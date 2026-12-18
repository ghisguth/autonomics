# M5.36 — falsifier

## Round 1 — 27b5221c (first pass)
**CODE:** n/a (T1)
**Class:** tests
**TASK:** NO-GO
**Experiment:** I reverted the VERIFY_PROFILE line in my worktree; I expected the named test to fail naming
`prod-local` — it did, and its sibling on the exact verify strings reddened too; I broke and then loosened the
test's profile resolution; I expected red and a green control — each behaved as the brief's trap predicts; I
reproduced main's known red with a fake stand-in `site.local.env` and the new form stayed green in the same tree;
then the full suite with that stand-in — I expected green, and 15 `SyncE2EScriptTests` reds showed they run the
real `sync-e2e.sh`, which reads the checkout's `site.local.env`.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Reverted 051e5f6's line in my worktree (`VERIFY_PROFILE="prod,prod-local,verify"`, deploy.sh:36); ran the named test | Done-when 1 | caught: FAILED naming 'prod-local' — deploy.sh on test-prod passes 'prod,prod-local,verify' and the configs it activates define no 'prod-local'; sibling test_only_the_configured_local_context_sets_the_local_e2e_gate red too (2 failures); restored, 21/21 OK |
| E2 | Broke router collection: `/requires` → `/requires-off` (test_manifests.py:1693) | fix: tools/tests/test_manifests.py:1693 | caught: named test red — 'prod' and 'local' unresolvable for deploy.sh and e2e.sh in both contexts; router resolution is load-bearing |
| E3 | Planted control: loosened resolution to the union of all eight configs (:1713-1716), under E1's revert | fix: tools/tests/test_manifests.py:1713-1716 | caught: the loosened variant stays OK on the reverted line (a union cannot see that skaffold-verify.yaml lacks prod-local) while E2's broken routers redden it — the shipped per-string scope is what catches |
| E4 | Fake stand-in `deploy/site.local.env` (standin-prod/standin-local) + the old real-checkout form of the named test restored | Done-when 2 | caught: FAILED (failures=7) — plan 'password standin-local)' vs expected 'password rancher-desktop)'; prod subtest 'standin-prod' vs 'production' — main's known red reproduced |
| E5 | New form, same tree, stand-in still present; then the full suite with the stand-in | Done-when 2 | caught: DatabaseSecretTests 7/7 OK where the old form failed 7 — the named test is hermetic; full suite: 743 ran, 15 failures, all SyncE2EScriptTests (Finding 1) |
| E6 | Neutered `_plan`'s override write (test_manifests.py:1766-1768 → `pass`) | Done-when 2 | caught: override subtests red — 'password override-local)' not found, plan falls back to the neutral site; override-wins is pinned; restored |
| E7 | Clean full suite at HEAD, no override file (`python -m unittest discover -s tools/tests`, the `make test-py` command) | Done-when 3 | caught: Ran 743 tests, OK; the 7 test_check.py errors met first are environmental — check.py wants `<repo>/.venv/bin/ruff`, a cold worktree has none; a symlink to the main venv made them pass |
| E8 | Swept the defect class "tests reading the real checkout's site files" through every path the changed code offers: the named test's three `_plan` override paths (None, dict, sentinel default) and a whole-suite run under the stand-in | bug class: tools/tests/test_manifests.py:1856 | caught: the stand-in sweep is red exactly where the class still reaches — SyncE2EScriptTests 15 (Finding 1); the named test's own three paths hold green under it (E5, E6) |

### Findings
1. `SyncE2EScriptTests` (tools/tests/test_manifests.py:311) reads the owner's real `deploy/site.local.env`, so
   Done-when 2's "no test reads the owner's real deploy/site.local.env" fails and Done-when 3's "fully green on
   main ... clears the known red" is not met. The class runs the real script (`SCRIPT` = the ROOT path, :314,
   invoked by `bash` at :365); `sync-e2e.sh:10-11` sources `site.sh` relative to its own directory, which reads
   the checkout's `site.local.env` when it exists; the tests hardcode the neutral context
   (`self._run("rancher-desktop", ...)` at :393 and after). With any override present the script exits 2 (refuses)
   instead of the expected 1/0. Shown by: stand-in `site.local.env` (two fake context keys) +
   `python -m unittest test_manifests.SyncE2EScriptTests` → FAILED (failures=15); stand-in removed → OK (same
   worktree, 27b5221c, venv symlink constant across both runs). The claim's 743-OK run was in the lane, where the
   gitignored file cannot exist, so it does not evidence green on main; on main the 15 stay red unless the owner's
   `AUTONOMICS_LOCAL_CONTEXT` happens to equal `rancher-desktop`, which the change must not read to find out.
   — smallest fix: give `SyncE2EScriptTests` the `ProdModeFromContextTests` pattern — copy `sync-e2e.sh`,
   `site.sh` and a fake site file into its tmp tree and point `SCRIPT` there (same file, inside Scope).

### Outside the change
none

### Done-when
- Item 1 (every `-p` profile string resolves offline) — met: E1 (revert → FAILED naming 'prod-local'; restored →
  21/21 OK), E2/E3 (the resolution scope is load-bearing in both directions); the test covers deploy.sh, e2e.sh and
  migrate.sh on the prod and local fake contexts through the existing fake-skaffold capture, parsing all eight
  configs with PyYAML, no skaffold binary or cluster involved.
- [item 2] (db-seed secret-plan test in a throwaway tree) — NOT met: the named test itself is done and hermetic
  (E4: old form + stand-in FAILED failures=7; E5: new form 7/7 with the stand-in present; E6: override-wins
  pinned), but the item's "no test reads the owner's real deploy/site.local.env" fails suite-wide — Finding 1.
- Item 3 (`make test-py` fully green on main at HEAD; `make check` GREEN; falsifier TASK pass with the two
  mutations caught) — NOT met: E7 is 743 OK at HEAD with no override file, but with main's file condition
  simulated the suite is 15 red (E5, Finding 1); `make check` was not re-run here (cold scratch worktree without
  node_modules; the diff is one Python test file; the implementer reported GREEN before each commit; the
  verdict-relevant rules re-ran through `tools/check.py verdict`). The two mutations are each caught by a named
  test (E1; E4/E5) — that part is met.

### Observations
- The `passes-at-base:` comment on the item-2 test (:1855) describes hermeticity; the new body uses `_plan`'s new
  `local=` parameter, so it cannot run at BASE as-is. The table's stand-in runs verify the property directly.
- The claim's "no `cwd=ROOT` make run remains in test_manifests.py" is true (grep) but misses Finding 1's path:
  the script sources the site files from its own directory, whatever cwd the test uses.
- Baseline counts verified: `ProdModeFromContextTests` + `DatabaseSecretTests` = 21 tests at HEAD, OK — the
  claim's "Ran 21 tests OK" matches.

### Not reviewed
- `make check` (C# build, SPA lint, Markdown and personal-data sweeps): not re-run in the cold scratch worktree;
  the verdict-relevant rules re-ran through `tools/check.py verdict --task M5.36 --base 68bb6676`.
- Nothing else: both brief mutations, every Done-when command runnable here, and the full suite were run at
  27b5221c in /private/tmp/autonomics/Autonomics/worktrees/falsify-M5.36.

## Round 2 — ad9047a6 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** —
**TASK:** GO
**Experiment:** With the fake stand-in `site.local.env` present in the worktree I reverted the fix's own script path
(`_run` back to the real checkout's `sync-e2e.sh`); I expected round 1's 15 reds to come back — they did
(failures=15), proving the throwaway tree is what keeps the class green and the stand-in live; the fixed class is
17/17 under the stand-in, the full file 139/139, the whole suite 743 OK (round 1: 15 failures), both demanded
mutations still go red by name, and a stand-in-like value in the fixture's own site.env reddens 15 — the fixture is
consumed, not decorative.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Stand-in `deploy/site.local.env` (standin-prod/standin-local) in the worktree; ran `SyncE2EScriptTests` at ad9047a | Done-when 2 (re-check of round 1 finding 1) | caught: 17/17 OK where 27b5221 had 15 failures — the class runs the tmp-tree copy, never the checkout's site files |
| E2 | Same stand-in; the full `test_manifests` file | Done-when 2 | caught: Ran 139 tests OK — matches the implementer's claim; no other test reaches site.local.env |
| E3 | Reverted `VERIFY_PROFILE="prod,verify"` to `"prod,prod-local,verify"` (deploy.sh:36); ran the named test | Done-when 1 | caught: FAILED naming 'prod-local' — "deploy.sh on test-prod passes 'prod,prod-local,verify': the config(s) it activates define no profile 'prod-local'"; restored |
| E4 | Restored the old real-checkout db-seed form (`make -n`, `cwd=ROOT`) under the stand-in | Done-when 2 / bug class: tools/tests/test_manifests.py:1865 | caught: FAILED (failures=7) — expected 'password production)', plan carries 'password standin-prod)'; the stand-in is live and the old defect class still reddens; restored |
| E5 | `python -m unittest discover -s tools/tests` (the `make test-py` command) with the stand-in present | Done-when 3 | caught: Ran 743 tests, OK — round 1's 15 SyncE2EScriptTests failures gone; main's site.local.env condition simulated, suite green at ad9047a |
| E6 | Reverted the fix's line: `_run` runs `ROOT/deploy/scripts/sync-e2e.sh` again (test_manifests.py:375) | fix: tools/tests/test_manifests.py:375 | caught: SyncE2EScriptTests FAILED (failures=15) under the stand-in — the throwaway tree is load-bearing; restored |
| E7 | Replaced the fixture's `AUTONOMICS_LOCAL_CONTEXT=rancher-desktop` with `standin-local` (tmp-tree site.env, test_manifests.py:329-331) | bug class: tools/tests/test_manifests.py:329-331 | caught: SyncE2EScriptTests FAILED (failures=15) — the fixture's value is what the script's gate consumes; a stand-in-like fixture reddens exactly like the leak did; restored |

### Findings
none

### Outside the change
none

### Done-when
- Item 1 (every `-p` profile string resolves offline) — met: E3 (revert → FAILED naming 'prod-local'); the test is
  unchanged since round 1's E1-E3, which caught it in both directions.
- [item 2] (db-seed test in a throwaway tree; no test reads the owner's real `deploy/site.local.env`) — met: E1
  (17/17 with the stand-in, round 1 finding 1 gone), E2 (139/139), E4 (the old form still reds under the stand-in),
  E6 (the fix's path is load-bearing).
- Item 3 (`make test-py` fully green on main at HEAD; `make check` GREEN; falsifier TASK pass with the two mutations
  caught) — met: E5 (743 OK at ad9047a with main's file condition simulated — the known red is cleared) and both
  demanded mutations caught by a named test (E3; E4+E6); `make check` GREEN — pending: the implementer's post-GO
  gate (not re-run in the cold scratch worktree, round 1's Not-reviewed rationale; the diff since round 1 is
  +12/-2 in one Python test file and the implementer reports GREEN at ad9047a); the verdict-relevant rules re-ran
  through `tools/check.py verdict --task M5.36 --base 68bb6676` with no FAIL.

### Observations
- The tmp tree's fake `site.env` hardcodes the neutral values (`production`, `rancher-desktop`, `registry.example`,
  `x.test`) instead of copying the tracked `deploy/site.env`; the `_run` calls hardcode `rancher-desktop` in the
  same file, so the pair is self-consistent and more hermetic than a copy would be.
- The remaining `SCRIPT = ROOT/...` attributes (test_manifests.py:522, :611, :917 — pg-restore, db-restore,
  backup-pull) are older classes outside this row's scope; the stand-in suite run in the Experiments table covers
  every test in the file.
- The fix adds no `if`/`else`/`case`/`catch`/`when`/ternary/`&&`/`||` branches (straight-line setUp plus a path
  swap), so round 1's table already names every added branch since BASE.

### Not reviewed
- `make check` (C# build, SPA lint, Markdown and personal-data sweeps): not re-run in the cold scratch worktree;
  the verdict-relevant rules re-ran through `tools/check.py verdict --task M5.36 --base 68bb6676`.
- Nothing else: both demanded mutations, the class, the file and the full suite were run at ad9047a6 in
  /private/tmp/autonomics/Autonomics/worktrees/falsify-M5.36, which is removed after this round per the assignment.

## Round 3 — 990811b6 (re-check of round 2)
**CODE:** n/a (T1)
**Class:** —
**TASK:** GO
**Experiment:** I re-ran both demanded mutations on the rebased HEAD: reverting 051e5f6's VERIFY_PROFILE line turned
the named test red naming `prod-local`; the old real-checkout db-seed form and the old real-checkout sync-e2e path,
each under a fake stand-in `site.local.env`, turned their tests red with 7 and 15 failures — rounds 1-2's exact
counts; the fix restored, each control went green and the full suite was 743 OK with the stand-in present and
clean. The rebase moved nothing in scope: the test file is byte-identical to round 2's ad9047a6 and main's M4.58
touched nothing under tools/, deploy/ or skaffold.yaml.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Reverted 051e5f6's line in the worktree (deploy.sh:36 `prod,verify` → `prod,prod-local,verify`); ran the named test (`-k`: named test only) | Done-when 1 | caught: FAILED naming 'prod-local' — "deploy.sh on test-prod passes 'prod,prod-local,verify': the config(s) it activates define no profile 'prod-local'"; restored, control OK (round 1's class-wide run saw a second red: the sibling at :1575 pins the same line with an exact `["prod,verify"]` assertion) |
| E2 | Fake stand-in `deploy/site.local.env` (standin-prod/standin-local) + BASE's real-checkout db-seed form restored (`make -n`, `cwd=ROOT`) | Done-when 2 | caught: FAILED (failures=7) — plan carries 'password standin-local)' where the test expects 'rancher-desktop)'; main's known red reproduced at 990811b6; restored |
| E3 | Same stand-in; SyncE2EScriptTests script path reverted to `ROOT/deploy/scripts/sync-e2e.sh` (test_manifests.py:332) | fix: tools/tests/test_manifests.py:332 | caught: FAILED (failures=15) — the throwaway tree is load-bearing after the rebase; restored, 17/17 OK under the stand-in |
| E4 | Full suite (`make test-py`: `unittest discover -s tools/tests`) with the stand-in present | Done-when 3 | caught: Ran 743 tests in 136.421s, OK — main's site.local.env condition simulated; matches the claim's 743 OK |
| E5 | Stand-in removed; full suite again | Done-when 3 | caught: Ran 743 tests in 136.349s, OK — the clean tree is green at 990811b6 too |
| E6 | Rebase-delta audit: `git diff ad9047a6 HEAD -- tools/tests/test_manifests.py`; `git diff --stat ad9047a6 HEAD -- tools/ deploy/ skaffold.yaml` | gate: rebase-scope | equivalent: the test-file delta is 0 bytes and M4.58's 65 files (src/, ClientApp, baselines) touch nothing the task or its tests read, so rounds 1-2's catches carry over; E4/E5 confirm by re-running |
| E7 | Replaced the tmp-tree fixture's `AUTONOMICS_LOCAL_CONTEXT=rancher-desktop` with `standin-local` (test_manifests.py:330-331); ran SyncE2EScriptTests, no stand-in | bug class: tools/tests/test_manifests.py:330-331 | caught: FAILED (failures=15) — the fixture's value is what the script's gate consumes; round 2's E7 re-applied at 990811b6; restored, 17/17 OK |

### Findings
none

### Outside the change
none

### Done-when
- Item 1 (every `-p` profile string resolves offline) — met: E1 (revert → FAILED naming 'prod-local'; restored →
  OK); test and its inputs unchanged since round 2 (E6), which plus round 1's E1-E3 caught the same revert in both
  directions.
- [item 2] (db-seed test in a throwaway tree; no test reads the owner's real `deploy/site.local.env`) — met: E2
  (old real-checkout form under the stand-in → failures=7), E3 (old script path under the stand-in → failures=15;
  fix restored → 17/17 OK), E4 (full suite green with main's file condition simulated).
- Item 3 (`make test-py` fully green on main at HEAD; `make check` GREEN; falsifier TASK pass with the two
  mutations caught) — met: E4/E5 (743 OK at 990811b6 under the stand-in and clean — the claim's run reproduced
  within timing noise); the two demanded mutations are each caught by a named test (E1; E2+E3); `make check`
  GREEN — pending: the implementer's post-GO gate (not re-run in the cold scratch worktree, rounds 1-2's rationale;
  the diff since round 2's GO is empty — E6); the verdict-relevant rules re-ran through
  `tools/check.py verdict --task M5.36 --base 2677061872b859803d978e471fcf9be981fca92d`.

### Observations
- The rebase reordered nothing in the fix: the lane is three commits (279aaae item 1, cc3da9d db-seed throwaway
  tree, 990811b sync-e2e throwaway tree — the third is round 1's Finding 1 fix, inside item 2's scope), and
  tools/tests/test_manifests.py at 990811b6 is byte-identical to round 2's GO'd ad9047a6.
- Main (M4.58: throttle/wire-contract) brought 65 files — src/, ClientApp and its baselines — disjoint from the
  task's single touched file and from every path the tests read (`deploy/` and `skaffold.yaml` deltas empty).

### Not reviewed
- `make check` (C# build, SPA lint, Markdown and personal-data sweeps): not re-run in the cold scratch worktree;
  the verdict-relevant rules re-ran through
  `tools/check.py verdict --task M5.36 --base 2677061872b859803d978e471fcf9be981fca92d`.
- Nothing else: both demanded mutations, the class controls and the full suite (under the stand-in and clean) ran
  at 990811b6 in /private/tmp/autonomics/Autonomics/worktrees/falsify-M5.36, kept this round with the stand-in
  removed and the tree clean.
