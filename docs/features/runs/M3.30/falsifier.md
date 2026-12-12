# M3.30 — falsifier

## Round 1 — 7a7e3b57 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M3.30` I made three edits, one at a time and restoring each before the next.
(1) I changed the last return of `clash_place` to `", inside the Scope"`. I expected
`test_a_shared_file_after_the_stamp_fails` to go red. It did: `'an implicitly shared file' not found in`
`'... (43e840ea), inside the Scope: a new round is needed'`.
(2) I made the no-Scope branch return `", an implicitly shared file"`. I expected some test to notice, but all 20
`ReportTest` tests passed, so the old no-Scope text is not pinned (see Observations). (3) I put the call site back to
its BASE expression `", inside the Scope" if scope else ""`. The edited test failed with the same AssertionError the
claim quotes, and the other 19 `ReportTest` tests passed. So the test proves the change, and the Scope and
carry-over tests are unaffected.

### Findings
none

### Done-when
- unittest passes at HEAD — met: in the lane, `.venv/bin/python -m unittest discover -s tools/tests -p test_check.py`
  gives `Ran 199 tests ... OK`.
- The edited test fails at BASE on the wording assertion — met: I rebuilt the BASE call site in my worktree (the only
  production line the diff changes) and got `AssertionError: 'an implicitly shared file' not found in`
  `'changed since the falsifier stamp (fe09c181), inside the Scope: a new round is needed'`.
  The test file has no `# passes-at-base` waiver.
- `make check` GREEN — taken from the claim. I did not rerun it. `make check-task` and the `check-batch` rerun belong
  to the implementer and the orchestrator later.
- `make land` alignment — met: `tools/arg.py` has no "falsifier stamp" or "inside the Scope" string (grep found no
  match), so there was nothing to align.
- Scope — `git diff --stat db9add3a` lists only `tools/check.py` and `tools/tests/test_check.py`, matching the brief.

### Observations
No test asserts that the no-Scope message has no suffix (experiment 2 survived). The behaviour matches BASE when read,
and the brief does not ask for such a test. A shared file that a Scope token also covers reads "inside the Scope",
which is consistent with the brief.

### Not reviewed
I did not rerun `make check`.
