# M5.41 — falsifier

## Round 1 — 05c7bdbe (first pass)
**CODE:** n/a (T1)
**Class:** tests
**TASK:** NO-GO
**Experiment:** I put back `if len(parts) < 3 or parts[1] == "missing": continue` in the scratch worktree. I expected
the new test to go red, and it did ("ExportError not raised", 1 of 17 failed). I then deleted the short-read check and,
separately, the exit-code check. Both times all 17 tests stayed green, so two of the three fail-closed paths in
Done-when 1 have no test.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | public_export.py:259-261 back to `if len(parts) < 3 or parts[1] == "missing": continue` | fix: public_export.py:259 | caught: new test FAIL "ExportError not raised" |
| E2 | public_export.py:264 `if len(data) != size:` changed to `if False:` | fix: public_export.py:264 | escaped: 17 tests OK, no test feeds a short read |
| E3 | public_export.py:271 `if code != 0:` changed to `if False:` | fix: public_export.py:271 | escaped: 17 tests OK, no test makes cat-file exit non-zero |
| E4 | probe: fake `git` on PATH prints `aaaa blob 10` and then 3 bytes (unmutated code) | Done-when 1 | caught: ExportError "short read of object aaaa: 3 of 10 bytes" |
| E5 | probe: fake `git` on PATH exits 128 (unmutated code) | Done-when 1 | caught: ExportError "git cat-file --batch exited 128" |
| E6 | probe: a 2-character prefix that matches many objects, header `61 missing` (2 fields) | bug class: public_export.py:259 | caught: ExportError names the header |
| E7 | probe: `next()` once over 5000 shas, then `close()`, then `ps` on the git child | bug class: public_export.py:268-270 | caught: child gone after close, so it was reaped |
| E8 | ran the full export suite unmutated (includes the real export and verify tests) | Done-when 2 | caught: 17 tests OK, so verify still passes on a real export |
| E9 | public_export.py:256 `if not header:` changed to `if False:` | fix: public_export.py:256 | caught: new test ERROR plus 8 export tests FAIL (EOF read as an unreadable object) |
### Findings
1. The short-read and exit-code branches work (E4, E5), but no test covers them. If either check is deleted, the suite
   stays green (E2, E3), and the brief's `Done when` item 1 lists both. Command to reproduce: in the scratch worktree,
   change public_export.py:264 or :271 to `if False:`, then run
   `.venv/bin/python -m unittest discover -s tools/tests -p test_public_export.py`. It ends OK. Smallest fix: add two
   tests in tools/tests/test_public_export.py. Each puts a fake `git` script on PATH (or patches
   `subprocess.Popen`): one prints a header longer than its body, the other exits 128. Each test asserts
   `ExportError`.
### Outside the change
none
### Done-when
- read_objects_batch raises ExportError on missing, short read, non-zero exit — NOT met as proven: the behaviour is
  right (E1, E4, E5), but the short-read and exit-code branches have no test (E2, E3 escaped)
- Test red first: a missing sha raises and an existing sha yields its bytes; the large-stdin test stays green — met:
  E1 turns it red; the unmutated suite gives 17 tests OK
- Falsifier experiment: put `continue` back on missing and the new test goes red — met: E1, FAIL "ExportError not
  raised"
- make check then make check-task green — pending: check-task runs after a GO
### Observations
- The test has one blank line before `if __name__` (PEP 8 wants two). Ruff passed, so this is informational only.
### Not reviewed
none

## Round 2 — 83595127 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I re-applied the two mutations that escaped in round 1, now at 83595127, where the only change is in
the test file. Changing public_export.py:264 to `if False:` turned test_read_objects_batch_fails_closed_on_a_short_read
red ("ExportError not raised"). Changing public_export.py:271 to `if False:` turned
test_read_objects_batch_fails_closed_when_git_fails red. The unmutated suite gives 19 tests OK.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | round 1: public_export.py:259-261 back to `continue` on missing; the code is unchanged since 05c7bdbe | fix: public_export.py:259 | caught: missing-object test FAIL "ExportError not raised" |
| E2 | public_export.py:264 `if len(data) != size:` changed to `if False:` | fix: public_export.py:264 | caught: short-read test FAIL "ExportError not raised" (1 of 19) |
| E3 | public_export.py:271 `if code != 0:` changed to `if False:` | fix: public_export.py:271 | caught: git-fails test FAIL "ExportError not raised" (1 of 19) |
| E9 | round 1: public_export.py:256 `if not header:` changed to `if False:`; the code is unchanged since | fix: public_export.py:256 | caught: new test ERROR plus 8 export tests FAIL |
| E6 | probe at 83595127: a 2-character prefix that matches many objects, header `61 missing` | bug class: public_export.py:259 | caught: ExportError names the header |
| E7 | probe at 83595127: `next()` once over 5000 shas, then `close()`, then `ps` on the git child | bug class: public_export.py:268-270 | caught: child gone after close, so it was reaped |
| E10 | read the new git-fails test: its fake output is complete (`aaaa blob 3\nabc\n`), so only the exit code can raise | Done-when 1 | caught: E3 shows the exit-code check alone makes it pass |
| E11 | ran the full export suite unmutated at 83595127 | Done-when 2 | caught: 19 tests OK |
### Findings
none
### Outside the change
none
### Done-when
- read_objects_batch raises ExportError on missing, short read, non-zero exit — met: E1, E2 and E3 each turn their own
  test red; probes E4 and E5 in round 1 showed the right messages
- Test red first: a missing sha raises and an existing sha yields its bytes; the large-stdin test stays green — met:
  `.venv/bin/python -m unittest discover -s tools/tests -p test_public_export.py` gives 19 tests OK
- Falsifier experiment: put `continue` back on missing and the new test goes red — met: E1 (round 1), FAIL
  "ExportError not raised"
- make check then make check-task green — pending: check-task runs after the stamp
### Observations
- There is still one blank line before `if __name__` in the test file. Ruff passed, so this is informational only.
### Not reviewed
none
