# M3.18 — falsifier

## Round 1 — 5a9fe54 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I did two mutations in worktree `falsify-M3.18` at 5a9fe54. (A) I put the old regex back in
`normalise_registry_diff`; I expected `NormaliseRegistryDiffTest` to go red; it failed on
`falsifierGoSha: 'SHA'`. (B) I made `tools/arg.py` write `falsifierGoSha = "12345678"` (an all-digit sha, the
real flake) and ran the lane-cycle test. With the old regex it failed with the same `'SHA'` diff as the B003 red.
With the fixed helper it passed. The test is fixed deterministically, not by chance.
### Findings
none
### Done-when
- Red proof — met: `NormaliseRegistryDiffTest` covers `'12345678'`, `['1234e567']` and a timestamp. It fails
  under mutation A and passes at HEAD.
- 30 runs in a row — met: the brief's loop passed 30/30 in the falsifier worktree.
- `make test-py` GREEN — met: the full `tools/tests` discover ran 484 tests, OK.
- `make check` GREEN — met: `check: GREEN` in the lane, and the tree stayed clean.
- Scope — met: `git diff 8d44d41d --stat` touches only `tools/tests/test_arg.py`; `tools/arg.py` is unchanged.
### Observations
- PyYAML 6.0.3 does not quote `1234e567`; the float resolver needs a dot. `safe_dump` returns it bare. The brief's
  example of an exponent form is wrong, but harmless: the unit test still covers the quoted form. Only all-digit
  shas (about 2.3% per 8-char sha) cause the flake.
- The folding also accepts a needlessly quoted non-digit sha. So a future `arg.py` change that quotes every sha
  would not be caught by this test. That is acceptable for this test's purpose.
### Not reviewed
none

## Round 2 — 2b74b65 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktree `falsify-M3.18` at 2b74b65 I ran three experiments:
(1) I restored `tools/tests/helpers.py` from BASE 8d44d41d and kept the HEAD test file. `test_arg` failed to import
with `cannot import name 'normalise_registry_diff'`, `FAILED (errors=1)`. So the new test now fails at BASE.
(2) I put the old regex back into the helper in `helpers.py`. `NormaliseRegistryDiffTest` failed.
(3) I re-applied round 1's forced all-digit `falsifierGoSha` in `tools/arg.py`. The lane-cycle test and the unit test
passed with the fixed helper.
### Findings
none
### Done-when
- Red proof — met: at BASE the test errors with an ImportError (experiment 1). At HEAD the assertion goes red under
  the old regex (experiment 2), and the test passes unmutated.
- 30 runs in a row — met: the brief's loop passed 30/30 at 2b74b65.
- `make test-py` GREEN — met: the full `tools/tests` discover was OK.
- `make check` GREEN — met: `check: GREEN` on main at 2b74b65.
### Observations
- The diff now also touches `tools/tests/helpers.py`, beyond the brief's Scope line (`test_arg.py` only).
  I accept it: the move is mechanical and test-only, and the "fails at BASE" gate forces it. Behaviour is unchanged.
- Round 1's observations still stand: PyYAML does not quote `1234e567`, and a needlessly quoted sha is also
  turned into `SHA`.
### Not reviewed
none

## Round 3 — 5a660544 (re-check of round 2)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktree `falsify-M3.18` at 5a660544 I built a `check.Ctx` with BASE 8d44d41d and the venv
Python. Then I ran `check_tests_fail_at_base` itself. At HEAD it reports INFO (no failure). With the
`# passes-at-base:` comment removed it FAILs at line 839 with `NormaliseRegistryDiffTest... passes at BASE`. So the
waiver is what clears the gate, and the gate really does see the test passing at BASE. With an empty reason
(`# passes-at-base:`), `passes_at_base_waived` returns False. The old-regex mutation from round 2 still turns the
test red.
### Findings
none
### Done-when
- Diff since 2b74b65 — met: `git diff 2b74b65 5a66054` changes one line, the waiver comment on the def line.
- Waiver recognised — met: `passes_at_base_waived(lines, 839)` is True, and the gate check passes only with it.
- Red proof — met by mutation: with the old regex the test fails (round 1 and round 2). It cannot fail at BASE through
  the gate, because the gate copies every changed `tools/tests/` file, `helpers.py` included.
- Tests — met: `NormaliseRegistryDiffTest` and the lane-cycle test pass at 5a660544.
- `make check` GREEN — met: `check: GREEN` on main at 5a660544.
### Observations
- Round 2's correction: my experiment 1 there swapped in BASE `helpers.py` by hand, but the gate copies `helpers.py`
  too. So the move into `helpers.py` never made the test fail at BASE under the gate. It is now harmless dead
  motivation: keeping the helper in `helpers.py` is fine.
- When every new test is waived, `check_tests_fail_at_base` still says "1 new Python tests fail at BASE". That
  message is misleading for a waived test (a `tools/check.py` wording issue, not this task's).
### Not reviewed
none
