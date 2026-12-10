# M0.23,M1.25 — falsifier

## Round 1 — 34e8a13 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M0.23):** GO
**TASK (M1.25):** GO
**Experiment:** In a worktree at 34e8a13 I (1) deleted the `if is_inert(path): continue` in `tree_snapshot`;
(2) moved the skip below `lines.append(line)` so inert paths leave only the hashes and stay in the status text;
(3) replaced it with `if True:` so every path is skipped; (4) reverted the `waistCm` filter in `compare_body`;
(5) reversed the `"lr"` split in `daily_cells`; (6) made the `"lr"` split read the dash as `0`. I expected each one
to turn a new test red. All did: (1) and (2) failed `test_inert_workflow_files_are_ignored`, (3) failed
`test_source_changes_still_fail`, (4) failed `test_a_tape_reading_without_a_waist_is_no_presence_difference`,
(5) failed both new cell tests plus an existing one, and (6) failed both new cell tests. With HEAD restored, the
suites passed: test_check 100 tests OK, test_poc_parity 36 tests OK.

### Findings
none

### Done-when
M0.23
- Red test first: met. Without the skip (BASE behaviour), `test_inert_workflow_files_are_ignored` fails. It covers an
  untracked new brief, a modified tracked brief and a `registry.yaml` edit. `test_source_changes_still_fail` expects
  2 findings for a modified and a new source file, and it goes red when every path is skipped.
- Uses the existing `is_inert`: met. The diff adds no new list. `REGISTRY` and `INERT_DIRS` match the test paths.
- Inert-only commit between snapshots: met, as the claim describes. The test is marked passes-at-base with the reason
  (status does not change for a clean committed file).
- `tools/check.toml` untouched: met. `git diff b9a2058 --stat -- tools/check.toml` is empty.
- make check / check-task / report / end-task: the implementer does these after this round.

M1.25
- Red test first (tape with waist null, chest set): met. Reverting the filter turns it red.
- `compare_body` keeps tape days whose last reading has `waistCm`: met. This is a one-line dict filter on
  `last_by_date`, and it matches the brief's wording ("last reading").
- `— / —` against two nulls, `— / x` against null and x, one-sided mismatch on the right field: met. The tests use
  `— / —` (biceps), `— / 58.5` (thigh) and `38.0 / —` (calf) and expect `calfRightCm`. Mutations (5) and (6) turn
  them red, so they really pin the parsing.
- Golden only where needed: met. Nothing changed under `tools/tests/fixtures`. The tests patch a temporary copy of
  the report.
- No real report values, no prod/Garmin contact: met. The values are synthetic fixture values, and the tests use the
  local stub server.

### Observations
- `tools/tests/test_check.py`: there is a single blank line between `TreeSnapshotTest` and `class TestsChangedTest`.
  PEP 8 expects two. ruff does not flag it under the current profile.
- The brief's example is `— / 35.0`. The test uses `— / 58.5` on the thigh field instead. The shape is the same.

### Not reviewed
none
