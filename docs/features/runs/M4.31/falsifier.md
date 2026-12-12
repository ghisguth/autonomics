# M4.31 — falsifier

## Round 1 — c7b0355f (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I did two Edits of `MarkdownReport.cs` in worktrees/falsify-M4.31, one at a time, restored between.
(1) Replaced the rounded per-set average with integer division `(reps / cell.Sets.Value)`; I expected the new unit test
or the golden to go red; both stayed green (MarkdownReportTests 13/13, ExportComponentTests 11/11), so rounding is
unproven. (2) Moved the outlier `*` before ` ×N`; I expected red; the new test failed at line 121 (`60 ×8*`).
### Findings
none blocking (see Observations for the rounding proof gap)
### Done-when
- New unit tests fail at BASE and pass after; golden diff only the new strength lines — met: the new test passes at
  c7b0355f and fails under mutation (2); `git diff 3985a41` of `ExportMarkdown.md` changes only the Sessions line and
  the three matrix rows.
- `ExportComponentTests` pass — met: 11/11 in the falsifier worktree. `make check` GREEN taken from the claim (not
  re-run by the falsifier). Scope: the diff touches exactly the three files the brief names.
### Observations
- Rounding of reps per set is not pinned: every sample (25/3, 10/2 and the golden values) gives the same N truncated
  or rounded. The code matches the SPA (`Math.round`, positive values, so AwayFromZero is equivalent). A cell such as
  Reps = 26, Sets = 3 (expect `×9`) would lock it; informational for T1.
- The export has no legend saying the `×N` is reps per set averaged over the sets, as the page does; informational.
### Not reviewed
`make check` (claimed GREEN, not re-run).
