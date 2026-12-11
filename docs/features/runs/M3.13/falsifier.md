# M3.13 — falsifier

## Round 1 — a362d746 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I mutated `deploy/scripts/db-restore.sh` in worktrees/falsify-M3.13 twelve ways, once per mutation,
and ran `test_from_refuses_before_any_call`. I expected each mutation to turn exactly its own subTests red. Every one
did: rewording the both-set message failed only [both from and dump]; rewording the not-readable message failed only
[not a file] and [directory]; rewording the SHA256SUMS message failed only [no SHA256SUMS] and [no entry];
`REFUSED:` -> `Refused:` failed its case on the prefix assertion; exit 2 -> 1 on each refusal failed only its cases;
dropping the both-set check failed [both from and dump] (exit 1 from the lock path); weakening `-f`/`-r` to `-e`
failed only [directory] (it fell through to the SHA256SUMS refusal, so the message assertion caught it); dropping the
sums check, or making the lookup always succeed, failed both sums cases; adding a `kubectl` call before the checks
failed all 5 on `[] != ['|--context ctx get pods']`. The unmutated script passes.
### Findings
none
### Done-when
- At HEAD the DbRestoreScriptTests class passes — met: from tools/tests in the worktree at a362d746,
  `python -m unittest test_manifests.DbRestoreScriptTests` -> `Ran 15 tests ... OK`.
- Fails at 09a0c0f3 with the new test file copied in — met: all 5 subTests fail with
  `AssertionError: 127 != 2 : <label>: bash: .../deploy/scripts/db-restore.sh: No such file or directory` (only
  `pg-restore.sh` exists at that commit). The cause in the brief (a generic refusal) is wrong: the script did not
  exist, so the old `assertNotEqual(rc, 0)` and no-calls assertions held because bash exited 127. At the base every
  case therefore fails for the same reason (there is no script to fail for a different reason). The mutations above
  show that each case's own assertion matters on its own, which is what "its own reason" is there to prove.
- `make check` green — not re-run (the claim says GREEN; no re-run is required,
  and only a test file changed).
- `make check-task` and its `tests-fail-at-base` from BASE 15fd0c56 — not run by me (the implementer's job).
  Note: the FROM checks already exist at 15fd0c56, so the strengthened test passes there.
  The brief foresees this: if the
  check flags it, stop and hand the finding back word for word.
- check-batch rerun after end-task — orchestrator's step, outside this pass.
### Observations
"not a file" and "directory" expect the same message template and differ only in the path; the -e mutation shows the
directory case is still told apart. The scope matches the brief: one file, a test-only change, production code
untouched.
### Not reviewed
make check-task and make check-batch (not mine to run).
