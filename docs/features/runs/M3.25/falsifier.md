# M3.25 — falsifier

## Round 1 — 6d86d4f4 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I made three one-hunk edits to `tools/arg.py` in `worktrees/falsify-M3.25` and restored the file after
each. (1) `elif False and brief_uncommitted(...)`: I expected both new tests to go red, and both failed ("0 != 1 :
committed ...: task(M0.2): started"). (2) I replaced the `finding_lines(lint_workflow_files(...))` append with
`pass`: I expected `test_refuses_an_uncommitted_or_unlinted_brief` to go red, and it failed. (3) I put the brief
paths back into `commit_paths`: I expected the started-commit assertion to go red, but `StartTest` (6 tests) stayed
OK. The cause: the new guard makes sure the brief is clean before `commit_paths` runs, and `--force` cannot get past
`start_problems`, so adding the path changes nothing. The outcome "started commits only the registry" holds
because of the guard, and mutation (1) proves the guard.
### Findings
none
### Done-when
- uncommitted or modified brief listed beside other reasons — met: a branch inside the per-task loop adds to
  `problems` without raising. Mutation (1) turns the untracked and modified cases red.
- lint findings for a committed brief in `path:line: message` form — met: `finding_lines` is shared with
  `refuse_findings`. The test asserts `docs/features/briefs/M0.2.md:2:`, and mutation (2) turns it red.
- `cmd_start` commits only the registry — met: the diff at `tools/arg.py:1755`, and the test compares the started
  commit's `--name-only` with `[check.REGISTRY]`. Mutation (3) shows that only the guard enforces this.
- StartTest red first, plus the started-commit assertion — met: the test checks HEAD, a clean status and the row
  still `ready`, and mutations (1) and (2) turn it red.
- LaneStartTest: untracked brief at lanes 2 refused, no lane — met: the test asserts no worktree and no lane dir,
  and mutation (1) turns it red.
- make check / check-task green — the implementer's claim for `make check`. I did not re-run it (the skill says not
  to). I ran the full `tools/tests/test_arg.py` with `unittest discover -s tools/tests -p test_arg.py`: 153 tests OK.
- Scope: `git diff f46ecf8 --stat` touches only `tools/arg.py` and `tools/tests/test_arg.py`. One helper
  (`brief_uncommitted`) is shared by `cmd_save_brief` and `start_problems`. No second lint.
### Observations
- The usage text at `tools/arg.py:25` and the Makefile help for `start-task` (`Makefile:173`) still say
  "commit brief + registry". The Makefile is outside the Scope.
- `test_a_start_end_cycle_at_one_lane_changes_the_registry_as_before`: `HEAD~2` is now the `task(M0.2): brief`
  commit, not "batch(B001): opened" as the comment says. The test still passes because that commit leaves the
  registry alone, but the comment is wrong.
### Not reviewed
I did not run an experiment for a group start where one unit has an uncommitted brief and another has an unmet
dependency. I only read the code for that case.
