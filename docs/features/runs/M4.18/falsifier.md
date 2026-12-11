# M4.18 — falsifier

## Round 1 — d63b3301 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I mutated `rejection_findings` five ways in `worktrees/falsify-M4.18` and ran `RejectionTest` +
`ReportTest`; I expected each to go red; all did: per-line `sum` instead of per-round `any` (2 fail),
counting a `NEW ROUND` section as a NO-GO (2 fail), dropping the per-id `TASK (<ID>)` filter (fix-group test fails),
unwiring it from `check_report` (wiring test fails), `>=` instead of `>` (7 fail); the unmutated tree is 21/21 OK.
I also ran the new check over every real `docs/features/runs/*/falsifier.md`: it flags exactly the seven B001 tasks
the brief names (M0.10, M0.14, M0.22, M1.27, M1.33, M1.42, M1.46) plus M1.14, M1.24 and M3.10. I read those three
files and each has more NO-GO rounds than recorded rejections, so they are real hits and not false positives.
### Findings
none
### Done-when
- Red tests first, failing at BASE — met: `RejectionTest` calls `check.rejection_findings`, which BASE lacks
  (AttributeError). Its cases are 2 NO-GO rounds vs 1 rejection refused with
  `tools/arg.py reject M1.1 --class work|tests`, passing with 2 rejections, a fix group counted per id, and no
  falsifier file passing. A `NEW ROUND` is not counted, and mutation B shows the first two tests pin that.
- One sentence in `docs/features/README.md` and arg-implement — met: the README lane bullet and arg-implement's
  end-task clause both name the rule ("a round with a CODE and a TASK NO-GO counts once" in README; the error says
  "one per round").
- Full Python suite — 429 run. In my worktree I got 3 errors in RuffTest and FailAtBaseTest because that worktree
  has no `.venv`. Rerun in the lane they pass: `RuffTest FailAtBaseTest` OK.
- `make check`, `make check-task`, report, `make end-task` — the implementer's to run; not re-run here.
- Scope — met: the diff touches only `tools/check.py`, `tools/tests/test_check.py`, `docs/features/README.md` and
  one sentence of `.claude/skills/arg-implement/SKILL.md`. The registry and B001 runs are untouched.
### Observations
- `test_new_round_is_not_a_no_go` is misnamed: its fixture has no `NEW ROUND` heading (it is round 1 with every
  NO-GO rewritten to GO). The property is actually pinned by the first two tests, whose fixture's round 3 is a
  `NEW ROUND`.
- An un-id'd `**TASK:**` or `**CODE:**` NO-GO in a fix-group file counts against every id of the group. This is a
  reasonable reading, but it is untested.
### Not reviewed
none
