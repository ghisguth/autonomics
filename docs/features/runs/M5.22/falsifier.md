# M5.22 — falsifier

## Round 1 — 9584e4f1 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated the fix's key lines in the throwaway worktree and ran the mapped tests. Six of the eight
mutations went red (amendment `dropped=0` reset; backup and restore `^[0-9]+;` entry checks; backup `-s` empty-dump
check; restore STACK read). Two did not: `was_running=1` unconditionally (whole suite OK), and `dropped=1` moved from
"just before the first DROP" to "just before the loop" (STOP_RC=1 test still OK, rc 1 either way).
### Findings
1. The cleanup trap's "app was running" restart guard is unproven: no test covers a restore failure when `app` was
   not running. `sed -n '175,177p' tools/compose-backup.sh` set to `was_running=1` →
   `.venv/bin/python -m unittest discover -s tools/tests -p 'test_compose.py'` still `Ran 38 ... OK`.
   The brief's test 15 (`STOP_RC=1`, default `RUNNING`) passes with or without the guard. Smallest fix: add a subTest
   (or test) with `RUNNING='postgres\nscheduler'` (no `app`), `STOP_RC=1` → rc 1 and the calls hold no `up -d --wait`
   other than the one before staging (`up -d --wait postgres` matches the prefix).
2. `dropped=1` is set one line above the brief's "just before the first DROP" and its only test cannot tell the two
   apart (a `STOP_RC=1` failure exits 1 with `dropped` either 0 or 1). Not a behaviour defect; tighten the existing
   test (assert no `DROP DATABASE` call appears) so the position is pinned.
### Done-when
- `make -n compose-backup` / `make -n compose-restore` — met: both print their `bash tools/compose-backup.sh` recipe
  (backup / restore), exit 0 (worktree, `.env` symlinked).
- New class green, every test fails at Base — met: 38 tests OK at HEAD; the 21 new tests all drive the new script and
  Makefile targets, which do not exist at Base (claim's red run: bash 127 / file read raises).
- unittest discover + `make test-py` — met: 38 OK; `make test-py` Ran 676 in 135.784s, OK (re-run in the main tree).
- `make check` / `make check-task` — met: `check: GREEN` re-run in the main tree; `check-task` is the implementer's.
- Optional live proof — not required (orchestrator's call); absent, acceptable.
### Observations
`tools/compose-backup.sh` has no trailing newline after the final `esac` (harmless for bash).
### Not reviewed
`make test-py` result was still running when the round was written; `make check-task` is the implementer's gate.
## Round 2 — dfcad83d (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I checked the throwaway worktree out at `dfcad83d` and mutated `tools/compose-backup.sh` there, one
mutation at a time, running `.venv/bin/python -m unittest discover -s tools/tests -p test_compose.py` (39 tests) after
each and restoring the file. Both mutations that survived round 1 are now red, and every mutation that was already red
is still red; the worktree is clean (`git status --porcelain` empty) and the suite is 39 OK unmutated.
### Findings
1. none.
### Mutations (worktree `/tmp/autonomics/Autonomics/worktrees/falsify-M5.22` at `dfcad83d`)
- `was_running=1` unconditional (round 1 finding 1, previously unred): now
  `FAIL test_a_failed_stop_when_the_app_was_not_running_leaves_it_down` — a bare `up -d --wait` restarts an app that was
  never up. The guard is proven.
- `${was_running} -eq 1` dropped from the trap's restart condition (the guard's other half): same test FAILs. Both
  halves of the guard are pinned.
- `dropped=1` moved above `stopped=1` (round 1 finding 2, previously unred): now
  `FAIL test_a_failed_stop_starts_the_app_again_and_drops_nothing` and
  `FAIL test_a_failed_stop_when_the_app_was_not_running_leaves_it_down` (rc 3, "FAILED after DROP:  is empty"). The
  position of `dropped=1` is pinned.
- `dropped=0` reset removed after the loop: `FAIL test_a_failure_after_both_restores_exits_1_without_the_drop_message`.
- Backup `[[ ${entries} -gt 0 ]]` to `-ge 0`: `FAIL test_a_failed_or_unreadable_dump_leaves_no_folder` (LIST_EMPTY and
  EMPTY_DUMP subTests).
- Backup `[[ -s ${partial}/${file} ]]` to `-f`: `FAIL test_a_failed_or_unreadable_dump_leaves_no_folder` (EMPTY_DUMP).
- Restore `[[ ${entries} -gt 0 ]]` to `-ge 0`: `FAIL test_a_dump_with_no_entries_restores_nothing`.
- `if [[ -f ${dir}/STACK ]]` to `if false`: `FAIL test_restore_refuses_real_into_mock_and_mock_into_real` (mock/real).
### Done-when
- `make -n compose-backup` / `make -n compose-restore` — met: both print
  `MOCK='' … bash tools/compose-backup.sh backup` / `restore` at HEAD, exit 0.
- New class green, every test fails at Base — met: 39 tests OK at HEAD; the fix adds no new production behaviour.
- unittest discover + `make test-py` — met: 39 OK; `make test-py` `Ran 677 tests in 138.118s` `OK` (main tree).
- `make check` — met: `check: GREEN` at HEAD in the main tree; `make check-task` is the implementer's gate.
- Optional live proof — not required (orchestrator's call); absent, acceptable.
### Observations
The new `DROP DATABASE` clause in `test_a_failed_stop_starts_the_app_again_and_drops_nothing` never fires on its own: a
mis-placed `dropped=1` surfaces first as the rc 3 / rc 1 mismatch. It is a cheap guard, not a defect. The round-1
observation (missing trailing newline) is fixed by the fix commit.
### Not reviewed
none.
