# M2.31 — falsifier

## Round 1 — 19790a0b (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M2.31` (detached at 19790a0b) I deleted with one Edit the waiver line above
`ProdKustomizationShouldListEachCronJobOnceAndNoOther` and ran main's `check.check_tests_fail_at_base(python=False)`
against that worktree with BASE = the B007 batch base 0d991a31, as `make check-batch` judges it. I expected a FAIL. I
got a tests-fail-at-base FAIL at `SyncScheduleTests.cs:97`: ProdKustomizationShouldListEachCronJobOnceAndNoOther
passes at BASE. After `git restore` (status clean) the same call at HEAD gave INFO: 0 new C# tests fail at BASE, 2
waived (passes-at-base).
### Findings
none
### Done-when
- Diff adds only the two comment lines — met: `git diff 729844bd --stat` shows 1 file, 2 insertions, both
  `// passes-at-base:` lines directly above each `[Fact]`, the form `cs_waived` reads.
- Batch-level evidence — met for this pass: the control run above shows both tests waived at the batch base and no
  other new test of the file failing. The report quote of `make check-task` and the B007 `make check-batch` rerun are
  the implementer's and orchestrator's steps after this round.
- `make check` GREEN — met: `tools/check.py quick --base 729844bd` in the lane prints `check: GREEN`,
  `tests-fail-at-base INFO`.
- Falsifier removes one waiver line and the check fails again — met: see Experiment.
### Observations
Each reason names the locked configuration and points to the M2.28 falsifier rounds as the red proof, as the brief
asks. The lane's own `tools/check.py` predates 945937b, so in the lane a test-only change still reads as the INFO
"no batch base" case. Judging at the batch base starts after `make land` rebases onto main.
### Not reviewed
none
