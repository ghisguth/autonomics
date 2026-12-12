# M4.33 — falsifier

## Round 1 — 135a86b7 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I reverted the `cellText` line to `formatDecimal(value)` in the falsify worktree; I expected the new
case to go red; it did (`expected '55.0' to be '55'`), plus the status-cell test and 4 WellnessView tests (6 failed).
Then, restored, I reverted `rangeText` to the default decimals; the range-column test and 2 WellnessView tests went red
(`45.2–60.0` vs `45–60`, `250.5–400.0` vs `251–400`). Restored; HEAD runs 106/106 green.
### Findings
none
### Done-when
- New vitest case red at BASE, green after — met: with the `cellText` fix reverted (the BASE code path) the new case
  fails on `55.0`; at HEAD `npx vitest run` of both test files: 106 passed.
- Existing tests updated only for the new text — met: the diff of both test files changes only expected strings
  (`.0` dropped, `250.5–400.0` to `251–400` for the 0-decimal `load` unit); no assertion removed or weakened.
  `make visual` not re-run by me (claim: 72 passed, 20 skipped); `git diff 50d10414 --stat` shows no baseline PNG.
- `make check` GREEN — claimed; not re-run (the gate runs it in `make check-task`).
### Observations
`rangeText` is beyond the brief's literal "each value" but in the same sr-only table, matches `ChartTooltip`'s range
format (`decimalsOf(unit)` on both ends) and stays inside the Scope; consistent, not scope creep.
### Not reviewed
`make check` and `make visual` were not re-run (claimed by the implementer).
