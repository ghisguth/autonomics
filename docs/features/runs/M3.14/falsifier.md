# M3.14 — falsifier

## Round 1 — 5e954d57 (first pass)
**CODE:** n/a (T1)
**Class:** tests
**TASK (M3.14):** NO-GO
**TASK (M3.15):** GO
**TASK (M3.16):** NO-GO
**Experiment:** In `worktrees/falsify-M3.14` I made these changes. (1) `listed_baselines` back to `findall` per line,
the `landing` branch deleted, the `/` boundary dropped, the section scope widened to the whole report: each change
turned exactly its new test red. A probe with a wrapped reason (a continuation line that starts with a PNG name)
still counted that PNG as listed. (2) `isRed` changed to "two or more fired" and to "any fired": the fixtures test
went red (1 failed, 17 passed). Changed to "HRV only": it stayed green, so the `-FF` row of the table never runs.
(3) In `db-restore.sh` I removed the resume (4 tests red), moved the guard before the suspend (red), removed the
already-suspended check (red) and set the traps after the suspend (red). Then I ran the interrupt test 6 times on
its own: 5 errors (`PermissionError` from `os.killpg`). The stub's `sleep 30` never runs.

### Findings
1. M3.14: a reason that wraps onto a continuation line still lists the PNG it names. Markdown width is 120, so long
   reasons wrap. This is Observation 5 of M3.8 (a PNG in the reason text of a section line counts), which the brief
   folds into Done-when item 3. This call:
   ```python
   listed_baselines("## Visual baselines\n- \`other-desktop-light.png\`: nav wraps under the tabs at 375 px, the same fix as in\n  runs-mobile-light.png two tasks ago\n")
   ```
   returns `['other-desktop-light.png', 'runs-mobile-light.png']`. Smallest fix: take the first PNG only from lines
   that start an entry (a `-`/`*` list item or an unindented line), skip indented continuation lines, and add a red
   test for the wrapped case.
2. M3.16: `test_an_interrupt_resumes_the_cronjob` interrupts nothing and is flaky. The hang is appended as a second
   `case` after the stub's main `case`, but that main `case` already ends the `exec -i` branch with
   `cat > /dev/null; exit ...`. So the stub returns at once and the script runs to a normal finish. The test only
   passes when its 0.1 s poll happens to see the finished run. Otherwise `os.killpg` hits an exited group and raises
   `PermissionError`. This put `make check-task` at risk and made the claimed "red at BASE" proof for the interrupt
   meaningless. This loop:
   ```bash
   cd tools/tests && for i in 1 2 3 4 5 6; do ../../.venv/bin/python -m unittest test_manifests.DbRestoreScriptTests.test_an_interrupt_resumes_the_cronjob; done
   ```
   gave 5/6 ERROR. Smallest fix: put the hang before the main `case` (or behind an env switch inside the `exec -i`
   branch, ahead of its `exit`). In my worktree, adding `case "$*" in *" exec -i "*) sleep 30;; esac` in front of the
   main `case` made the test pass 3 out of 3 runs in about 0.6 s. With that stub the interrupt really happens and the
   script resumes the CronJob, so the production code is right.

### Done-when
M3.14
- New tests for section scope, the `/` boundary, a reason-text PNG and the landing unit: met in part. All four
  exist, and each goes red when its line is mutated. The reason-text and landing tests were red at BASE. The scope
  and boundary tests pass at BASE because BASE already had both, as claimed. The wrapped-reason case is NOT met
  (Finding 1).
- Exit codes and output unchanged for cases that passed before: met within the template's one-PNG-per-line format.
  See Observations for a line that lists two PNGs.
- `make check`: met, `check: GREEN` (rc 0) in the lane. `make check-task`: not run (implementer).

M3.15
- A literal table in place of `isRed`: met. The 8 rows of `RULE` match ANALYTICS.md (Red when HRV fires, or when
  sleep and readiness both fire; short sleep never votes). `npx vitest run visual/fixtures` gave 18 passed.
- Mutating `isRed` turns the test red: met, for both "two or more fired" and "any fired". Reverted, it is green.
- No baseline PNG changes: met, `git diff b61b87da --stat` shows none.

M3.16
- Red-at-BASE tests for: suspend before any restore call; resume on success, on a failing restore and on a refusal
  after the suspend; an already-suspended CronJob stays suspended. Met, every one confirmed by mutation (Experiment
  (3)). The extra interrupt test is broken (Finding 2).
- Declarative: met. It is a runtime `kubectl patch` that the script undoes, and no manifest changed.
- `make check` green: met. `make check-task`: at risk from the flaky test (Finding 2).

### Observations
1. M3.14: a line that lists two baselines (`- \`a-light.png\`, \`a-dark.png\`: tokens changed`) now counts only
   the first. Before, it counted both. This fails closed (a FAIL, not a false pass) and the template asks for one
   line per PNG, so it is informational only. It may still be worth a sentence in the template.
2. M3.15: the HRV-only mutant survives because no served fixture day has sleep and readiness fired without HRV. The
   served data is the same under both rules, so nothing visible is wrong.
3. M3.16: `suspended=1` is set before the patch. If the CronJob is missing or the patch fails, the script exits non-zero
   and also prints a misleading "FAILED to resume". A failed `get cronjob` is treated as "not suspended", so a
   transient read error followed by a successful patch would resume a CronJob that the operator had suspended.
   Both are unlikely.
4. M3.16: removing `trap 'exit 143' TERM` survives the fixed interrupt test, because bash still runs the EXIT trap.
   Only the exit code differs.

### Not reviewed
none

## Round 2 — a2c266f9 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK (M3.14):** GO
**TASK (M3.15):** GO
**TASK (M3.16):** GO
**Experiment:** In a new `worktrees/falsify-M3.14` at a2c266f9 I made four changes. (1) I put back `tools/check.py`
from 5e954d57: the new wrapped-reason test went red, the only failure. (2) I made `cleanup` skip the resume on
status 143 (`[ "${status}" -ne 143 ] &&`): only `test_an_interrupt_resumes_the_cronjob` went red. That shows the
test now really reaches the SIGTERM path. (3) I put back the BASE `db-restore.sh`: the interrupt test went red.
(4) I ran the interrupt test on its own 5 times with the sandbox off and once with it on: 6 of 6 OK. Reverted, both
classes are OK (32 tests).

### Findings
none (round 1 Findings 1 and 2 are fixed: each goes red when its fix is reverted, see Experiment)

### Done-when
- M3.14: all four tests from the brief plus the wrapped-reason test are present. Each goes red when its line is
  mutated (round 1 and above). `make check` in the lane: `check: GREEN` (rc 0).
- M3.15: no change since round 1, still met.
- M3.16: every Done-when test is met. The interrupt test is now stable and red at BASE. `make check` is green.
  `make check-task` is left to the implementer.

### Observations
Round 1 Observations 1 and 3 are still open and accepted (fail-closed, or unlikely). A nested list item indented
under an entry (`  - \`x.png\`: ...`) is now skipped as well. That also fails closed and fits the template's
one-line-per-PNG format.

### Not reviewed
none
