# M3.17 — falsifier

## Round 1 — 199349e0 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktree falsify-M3.17 I (a) put BASE's `tools/check.py` under HEAD's tests, (b) deleted only the
new `"visual"` MEANINGS entry, (c) added a new QUICK_CHECKS row `zz-new` with no meaning; I expected the new tests to
go red each time. (a) KeyError 'visual-baselines' plus "Lists differ: ['visual', 'visual-baselines'] != []";
(b) KeyError 'visual' plus "['visual'] != []"; (c) "['zz-new'] != []". Restored, both tests pass at HEAD.
### Findings
none
### Done-when
- `MEANINGS` has `visual-baselines` and `visual` — met: diff adds both; at BASE both were missing (experiment a).
- Test red at Base: every registered check has a meaning, plus `finish` with a failing visual-baselines finding prints
  its meaning and returns 1 — met: `test_every_registered_check_has_a_meaning` (QUICK_CHECKS names, including
  secondary group names, and every `report.run([...])` literal) and `test_failing_visual_checks_print_their_meaning`
  (asserts return 1, "visual-baselines: means:", ends "check: RED (2 failures)"); both red at BASE.
- Passing runs unchanged — met: only dict entries added; `finish` untouched. Full `test_check.py` in the lane: OK
  (155 tests); strict ruff on both files: clean. `make check` / `make check-task`: implementer's gates, not re-run.
### Observations
- The registry test covers names passed to `report.run`; a finding emitted via `fail("<name>")` under a name not in
  any run group would still bypass it. Today every literal `fail("...")` name in check.py has a MEANINGS entry
  (checked by script), so this is informational.
### Not reviewed
`make check-task` (the implementer runs it after the stamp).
