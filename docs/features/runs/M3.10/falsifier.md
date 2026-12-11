# M3.10 — falsifier

## Round 1 — 258bdc7c (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I neutered the listing-failure check in `pg-restore.sh` (`toc="$(pg_restore --list … || true)"`), so a
failed `--list` is ignored; I expected test 1 to go red; all 14 new tests stayed green. With a stub `--list` that prints
one entry and then exits 1 (a TOC read before the error), the neutered script ran DROP, CREATE and `pg_restore` (rc 0);
HEAD refuses it. Other mutations went red as they should: `;` instead of `^[0-9]+;` (2 red), dropping `-e` (3 red),
removing `rollout status` (3 red), removing `trap cleanup EXIT` (4 red). By hand with a stub kubectl: missing
`RESTORE_OVERRIDES` or context exits 1, not 2; failed scale-down still scales up and deletes the pod (rc 1); failed
scale-up prints the manual command and exits 1; TERM during the exec exits 143 after scale-up, rollout, delete pod.
### Findings
1. Usage exit code is 1, not the brief's 2 (Done-when: "unset `RESTORE_OVERRIDES` or context: usage, exit 2").
   `${VAR?msg}` / `${1:?msg}` make bash exit 1 —
   `env -u RESTORE_OVERRIDES bash deploy/scripts/db-restore.sh ctx; echo $?` → 1;
   `RESTORE_OVERRIDES={} bash deploy/scripts/db-restore.sh; echo $?` → 1. Smallest fix: an explicit
   `if [ -z "${RESTORE_OVERRIDES+x}" ] || [ -z "${1:-}" ]; then echo "usage: …" >&2; exit 2; fi`, plus a test.
2. (tests) The "listing fails" refusal is not proven: test 1's stub prints nothing when `LIST_RC=1`, so the 0-entries
   check refuses it too and the capture's `|| { …; exit 1; }` can be removed without a red test (experiment above).
   Smallest fix: in the stub's `LIST_RC` branch print `$FIXTURE_TOC` before failing, run test 1 with `GOOD_TOC`, and
   assert `cannot read` on stderr.
### Done-when
- pg-restore.sh list once, capture, `^[0-9]+;`, exit 1 before banner/psql — met in code (read + stubs); the
  listing-failure half lacks a discriminating test (finding 2).
- db-restore.sh shebang/`set -euo pipefail`, one-line recipe — met (`make -n db-restore …` prints one script call);
  usage exit 2 NOT met (finding 1).
- Listing unlocked, unguarded, fail-fast — met (test_listing_…, 46 OK at HEAD in my worktree).
- Mutating: self-lock, guard before pod, fail-fast, trap deletes pod — met (tests + mutations red).
- Live restore scale 0 / wait / pods-left / trap scale-up + rollout / manual command / signals / scratch never scales
  — met (tests + my stub runs above).
- Docs BACKUP-RESTORE.md and RESOURCE-LOCKS.md — met (diff read).
- Red tests at base — claimed via eaa56b3; not re-run at base by me.
- `make check` / `make check-task` — not mine to run; no drill run, as claimed.
### Observations
- `scaled=1` placement and the failed-scale-up status promotion have no test (moving `scaled=1` after the scale-down,
  or replacing `[ "${status}" -eq 0 ] && status=1` with `:`, stays green); the code is right (verified by hand), and
  the brief's test list did not name them.
- The pods-left message says "nothing was restored", accurate.
### Not reviewed
A real kubectl's `wait --for=delete` exit behaviour; no cluster used.

## Round 2 — afae9f95 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied round 1's mutation `toc="$(pg_restore --list … || true)"` at afae9f95; I expected
test 1 to go red now; it did (`test_unreadable_dump_is_refused_before_any_psql` FAIL, stub prints GOOD_TOC
then exits 1).
I mutated the new usage block twice: `exit 2` → `exit 1` (both subtests of
`test_missing_context_or_overrides_is_a_usage_error` red) and dropped the `RESTORE_OVERRIDES+x` check (the
overrides subtest red). Unmutated HEAD: 47 tests OK in my worktree.
### Findings
none.
### Done-when
- Round 1 finding 1 (usage exit 2) — met: explicit check, `exit 2`, test red under both mutations.
- Round 1 finding 2 (listing-failure refusal proven) — met: test 1 now tells it apart from the 0-entries refusal.
- Every other item as in round 1 (unchanged code).
### Observations
- `test_missing_context_or_overrides_is_a_usage_error` runs with the real PATH and without the temp `KUBECONFIG` /
  `LOCK_ROOT` the other `DbRestoreScriptTests` use; under a regression it would reach a real `kubectl` with context
  `ctx` (non-existent, so it fails harmlessly). Using `self._run`-style env would keep it hermetic.
### Not reviewed
A real kubectl's `wait --for=delete` exit behaviour; no cluster used.

## Round 3 — 02ce3bba (NEW ROUND after make land)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** At 02ce3bba I re-applied the `pg_restore --list … || true` mutation and the usage `exit 2` → `exit 1`
mutation; I expected the same red tests as round 2; `test_unreadable_dump_is_refused_before_any_psql` and both
subtests of `test_missing_context_or_overrides_is_a_usage_error` went red. Unmutated HEAD: 47 tests OK.
### Findings
none.
### Done-when
- Same change as round 2 — met: the +/- lines of `git diff 3c7879ed..HEAD` on deploy/, Makefile, docs/infra/,
  tools/tests/ equal those of `git diff d9146936..afae9f95` (line-for-line identical).
- Main brought nothing into the Scope: `git diff d9146936..3c7879ed` on those paths touches only
  `tools/tests/test_arg.py` (plus M1.43's SPA `types.ts` / `wireContract.json`, outside M3.10).
- Every other item as in rounds 1 and 2.
### Observations
Round 2's observation (usage test not hermetic) stands; informational.
### Not reviewed
A real kubectl's `wait --for=delete` exit behaviour; no cluster used.
