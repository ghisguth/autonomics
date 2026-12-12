# M3.33 — falsifier

## Round 1 — dca77c42 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I did two Edits in worktrees/falsify-M3.33, each run with
`.venv/bin/python -m unittest discover -s tools/tests -p test_check.py -k test_a_commit_id_not_on_head`
and restored with `git restore` before the next.
(1) Old-test reproduction: the loop searched for an all-digit prefix (`if lane[:7].isdigit(): break`, guard removed);
I expected the old assertions to fail; it found `2967666` at attempt 53 and failed with
`Lists differ: [] != [('docs/features/reports/M1.1.md', 4, 'cites commit 2967666')]`, the B008 flake.
(2) New-test forcing: fixed `GIT_AUTHOR_DATE`/`GIT_COMMITTER_DATE` so shas are deterministic, searched the message
index whose commit is all-digit and started the new loop there; I expected the loop to skip it and pass; the first
candidate was `1860009` at index 66, the loop moved on and the test printed OK. Restored, the test passes (OK).
### Findings
none
### Done-when
- Falsifier forces the all-digit case with Edit — met: old form fails on `2967666`; new form skips `1860009`, OK;
  restored, OK.
- 20 runs in a row — met by the claim (one unpiped `unittest discover ... -k` command, OK each); I re-ran it 3 times
  (baseline, two mutations aside), OK each time unmutated.
- `make check` GREEN — taken from the claim; not re-run (the diff is one test file, 7 lines).
### Observations
After 200 attempts the residual failure chance is (10/16)^(7*200), negligible; the final `assertFalse` turns that
case into a clear failure instead of a misleading one. `tools/check.py` unchanged; the diff is only
`tools/tests/test_check.py`.
### Not reviewed
none
