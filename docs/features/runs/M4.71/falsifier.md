# M4.71 — falsifier

## Round 1 — b9053f10 (first pass)
**CODE:** n/a (T0+T1 group)
**TASK (M4.71):** GO
**TASK (M4.81):** GO
**Experiment:** I removed the `real_casing` wrap from `lane_dir` in the scratch worktree `falsify-M4.71`; I
expected the new `LanePathTest` to go red; it did — `lane_dir` returned the lowercase alias `.../checkout/lanes/`
`M0.2` instead of the on-disk `.../Checkout/lanes/M0.2`, byte-identical to the claim's `red-test.log`. I then
mutated each branch the fix adds one at a time (base case, missing-ancestor branch, stat-OSError branch,
broken-symlink skip, inode match) and probed each; every one went red, so the fix and the test cover all of them.
All mutations restored; `git status --porcelain` empty after.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | scratch: `lane_dir` returns the plain `os.path.join(...)` again, ran `-k LanePathTest` | Done-when M4.81 falsifier experiment | caught: FAIL, alias casing returned, matches `red-test.log` |
| E2 | scratch: stat-OSError branch returns `os.path.join(parent, name)` (no ancestor recursion) | fix: tools/arg.py:1674-1675 | caught: FAIL, alias casing on the `checkout` ancestor survives |
| E3 | base-case guard `if not parent or parent == path:` set to `if False:`, reran the test | fix: tools/arg.py:1668 | caught: test errors, RecursionError from the unguarded split recursion |
| E4 | scratch: missing-ancestor branch returns `os.path.join(parent, name)`; probe: tmp tree with only `Checkout` (no `lanes`), alias `checkout` handed to `lane_dir` | fix: tools/arg.py:1670 | caught: probe at HEAD gave `.../Checkout/lanes/M0.2`, with the mutation `.../checkout/lanes/M0.2` |
| E5 | scratch: loop's `except OSError:` set to `except ZeroDivisionError:`; probe: broken symlink `dead` beside `lanes` | fix: tools/arg.py:1680 | caught: probe at HEAD returned the right path, with the mutation `FileNotFoundError` on `dead` |
| E6 | scratch: inode match `==` set to `!=`, reran the test | fix: tools/arg.py:1682 | caught: FAIL, `chosen` never set so the alias casing is returned |
| E7 | ran `arg.lane_dir(<repo>, "M4.71")` at HEAD vs the plain join and `os.path.realpath` | fix: tools/arg.py:1691 | caught: identical string when on-disk casing matches, so caller stdout and exit codes are untouched per Contracts |

### Findings
none

### Outside the change
none

### Done-when
- M4.81 a test red at Base, green after — met: reran `unittest discover -p test_arg.py -k LanePathTest -v` in
  the tree at HEAD → `Ran 1 test ... OK`; red at BASE corroborated by `red-test.log` and `check.log`
  `tests-fail-at-base INFO 1` (0 waived), and reproduced by E1.
- M4.81 lane path construction case-canonical, callers otherwise unchanged — met: E7 (identical string when
  casing already matches) and E1/E4 (real casing when it differs); the diff only wraps `lane_dir`'s return.
- M4.81 `make test-py` green, then `make check-task` green — met: reran `make test-py` in the tree at HEAD →
  `Ran 818 tests ... OK`, exit 0; check-task pending, main runs it after this round's GO.
- M4.81 falsifier experiment in the scratch worktree — met: this round, E1 plus one row per added branch.
- M4.71 report exists and records incident, cause, repair and no-repo-file — met: read
  `docs/features/reports/M4.71.md` — M4.59 check-task RED at 811d4c9c / GREEN on rerun, empty
  `ClientApp/node_modules/.bin` workstation-local cause, `npm ci` repair with the owner removing the folder,
  "No repo file participated in the failure".
- M4.71 diff lists no code, harness or config for this id — met: `git diff --name-only 3d8506c7..HEAD` in the
  tree lists only `tools/arg.py` and `tools/tests/test_arg.py`, the M4.81 item of the same group; M4.71 itself
  adds only its uncommitted report, per the commit plan.
- M4.71 `make show ID=M4.71` says done — pending: today in-progress; done is `make end-task`'s after `make land`.
- M4.71 `make check-task` green — pending: main runs it after `make land`; the report records it as pending too.

### Observations
none

### Not reviewed
none
