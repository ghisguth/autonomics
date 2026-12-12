# M3.27 — falsifier

## Round 1 — 5b8b635 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M3.27` I made four one-hunk mutations of `tools/check.py`, each restored before
the next, running `test_check.ReportTest` after each: (1) equality replaced by the old substring rule
(`quoted not in normalise_space(falsifier_text)`): truncated and older-round tests went red, 2 failures; (2) the
outer `*"…"*` strip removed: wrapped-full and consistent-report tests went red; (3) the paragraph taken from the
whole file (round 1) instead of the newest round: older-round, wrapped and consistent tests went red; (4) the
`tier != "T0"` guard dropped: `test_t0_needs_no_falsifier` went red. Restored, 16 tests OK. On the real case,
M4.30's report against its falsifier.md: `quote_findings` returns `[]`, `experiment_findings` returns one FAIL
naming round 1 (paragraph 1066 characters, quote 51); the same paragraph re-wrapped over `>` lines passes.
### Findings
none
### Done-when
- Red first, four new tests — met: claim reports 3 red at Base; mutations (1)-(3) show each new test guards its rule;
  `test_wrapped_full_experiment_passes` waived with `# passes-at-base:`.
- T0 report needs no Experiment — met: `test_t0_needs_no_falsifier` unchanged in the diff, green; mutation (4) shows it
  guards the guard.
- Template and arg-implement SKILL.md wording — met: both say the newest round's whole paragraph, verbatim, wrapped
  over `>` lines at 120 columns (`git diff 3645eb5 -- docs .claude`).
- `make check` then `make check-task` — make check GREEN per claim; `make check-task` is the implementer's next step.
  `python -m unittest test_check test_arg` in my worktree: 340 run, 336 OK, 4 errors only because the scratch worktree
  has no `.venv/bin/python` or `.venv/bin/ruff` (FailAtBaseTest, RuffTest), unrelated to the change.
### Observations
The brief names `VisualTest`; the tests sit in `ReportTest`, where the `check_report` cases are. Scanning every
committed `runs/*/falsifier.md`, each newest-round paragraph extracts to text ending in punctuation (no early cut).
### Not reviewed
`make check` and `make check-task` not re-run (implementer's gates).
