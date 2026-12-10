# M1.32 — falsifier

## Round 1 — b12a68a6 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I ran the real parity against the local deployment with the z4Min rule's expected_count changed
from 11 to 10 and to 12, expecting exit 1 both ways: it printed
`explanation count changed: runs z4Min -: expected 10, found 11` and exited 1 (12: exit 1). Then in my worktree I
mutated `miscounted` (`!=` to `>`), the load-time check
(`if False:`) and the per-rule counter (`+= 0`), one at a time: the vanished-difference test, the missing-count schema
test, and the new-difference test (with 3 others) went red respectively; all 40 pass at HEAD.
### Findings
none
### Done-when
- Red test first: a new difference under a key-less rule fails — met:
  `test_a_new_difference_under_a_key_less_rule_fails`
  goes red when the counter is neutered; the claim reports 4 new tests red at BASE.
- Keyed or exact expected_count, both directions fail; key-less without count is a load error naming 1-based index and
  section/metric; a test per case — met: real run exits 1 for 10 and 12; dropping the group count gives
  `error: explanation 1 (runs/group) has no key, so it needs an expected_count: ...` exit 2; 0, true, 2.0, "3", -1 all
  rejected with exit 2; tests for new, vanished, missing-count and bad-count exist and each fails under its mutation.
- M1.34 keyed `strength`/`sessionsPerWeek` entry — met (vacuous): not on main or in the lane yet; keyed rules need no
  count, so M1.34 can add it as is.
- `make parity` on today's data exits 0 — met: `tools/poc_parity.py --report .../progress_report_2026-11-18.md` exit 0,
  `compared 5130  match 4994  rounding 19  explained 117  unexplained 0`.
- `make check`, check-task, report, end-task — implementer's later steps; diff touches only the three scoped files.
### Observations
- A key-less rule shadowed by an earlier covering rule counts 0 and is reported as `found 0` rather than unused;
  correct outcome (exit 1), message slightly less direct.
- The "count changed" lines are collected in the variable named `unused`; naming only.
### Not reviewed
none
