# M5.31 — falsifier

## Round 1 — 50207092 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In `falsify-M5.31` I mutated `if not allow_missing:` to `if False:` at `tools/arg.py:170` and
`if existed:` to `if False:` at `tools/arg.py:201` (mode branch); I expected tests to fail on missing-registry
refusal and existing-file mode preservation; both survived green across `MissingRegistryTest` and `SimpleWritesTest`.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Removed `os.makedirs(os.path.dirname(path), exist_ok=True)` in `save()`, ran `test_add_creates_registry_and_dirs_on_first_use` | Done-when 7, fix: tools/arg.py:195 | caught: exit 2 `FileNotFoundError` for `docs/features/.registry.*.tmp` |
| E2 | Changed `if not allow_missing:` to `if False:` in `load()`, ran `MissingRegistryTest`, `ReadCommandsTest`, `SimpleWritesTest` | fix: tools/arg.py:170 | escaped: all 6 `MissingRegistryTest` and 10 `ArgCase` tests stayed green; no test calls an unlisted command without `registry.yaml` |
| E3 | Changed `if existed:` (header) to `if False:` in `save()`, ran `SimpleWritesTest` | fix: tools/arg.py:186 | caught: `test_add_commits_a_new_row` failed `assertTrue(startswith(HEADER))` |
| E4 | Changed `if existed:` (mode) to `if False:` in `save()`, ran `MissingRegistryTest` and `SimpleWritesTest` | fix: tools/arg.py:201 | escaped: all 11 tests stayed green; no test asserts `save()` preserves mode on an existing file |
| E5 | Changed `header = [EMPTY_HEADER]` to `header = []` under `else:`, ran `test_add_creates_registry_and_dirs_on_first_use` | fix: tools/arg.py:192-193 | caught: line 2799 `assertTrue(text.startswith(arg.EMPTY_HEADER))` failed |
| E6 | Removed `else: os.chmod(temp, 0o644)` in `save()`, ran `test_add_creates_registry_and_dirs_on_first_use` | fix: tools/arg.py:203-204 | caught: line 2797 `AssertionError: 384 != 420` (`0o600 != 0o644`) |
| E7 | Changed empty guard to `if False:` in `cmd_check`, probed `arg.main(["check"])` in temp repo | fix: tools/arg.py:410 | caught: exit 1 `refused: docs/features/registry.yaml does not exist yet` |
| E8 | Changed empty guard to `if False:` in `cmd_status`, ran `test_read_commands_report_empty_without_registry` | fix: tools/arg.py:677 | caught: `status` failed exit 1 `does not exist yet` |
| E9 | Changed empty guard to `if False:` in `cmd_order`, probed `arg.main(["--no-color", "order"])` | fix: tools/arg.py:964 | caught: exit 1 `refused: docs/features/registry.yaml does not exist yet` |
| E10 | Changed empty guard to `if False:` in `cmd_next`, probed `arg.main(["--no-color", "next"])` | fix: tools/arg.py:1394 | caught: exit 1 `refused: docs/features/registry.yaml does not exist yet` |
| E11 | Changed `if not missing:` to `if False:` in `cmd_add`, ran `MissingRegistryTest` | fix: tools/arg.py:1442 | caught: `test_existing_empty_registry_behaviour_unchanged` got exit 0 instead of 1 |
| E12 | Changed `if not MILESTONE_ID.match(...)` to `if False:` in `cmd_add`, ran `MissingRegistryTest` | fix: tools/arg.py:1444 | caught: `test_add_refuses_invalid_input_without_creating_registry` created `BAD.1` |
| E13 | Changed `status = "planned" if ... else "open"` to `"open"` in `cmd_add`, ran `MissingRegistryTest` | fix: tools/arg.py:1446 | caught: `test_add_creates_registry_and_dirs_on_first_use` got `M4` `open` != `planned` |
| E14 | Probed all 22 `make -s` workflow targets in a temp repo without `docs/features/` | Done-when 2 | caught: zero tracebacks; reads exit 0, `start-task` (empty `ID`) exits 2 `error:`, others exit 2 `refused:` |
| E15 | Created `M4`-only registry with `arg.py add --milestone M4` and ran `check`, `status`, `next`, `order`, `todo`, `show M4.1` | Done-when 2 | caught: all 6 exited 0 (`registry: ok (1 milestones, 0 batches, 1 tasks)`, `backlog M4.1`) |
### Findings
1. `load(repo, allow_missing=False)` default refusal is untested (E2): changing `if not allow_missing:` to `if False:`
   at `tools/arg.py:170` leaves all tests green because every test class in `tools/tests/test_arg.py` except
   `MissingRegistryTest` and `NormaliseRegistryDiffTest` inherits `ArgCase` (which writes `registry.yaml`).
   — `PYTHONPATH=tools/tests .venv/bin/python -m unittest test_arg.MissingRegistryTest` — smallest fix: add a test
   in `MissingRegistryTest` asserting an unlisted command (e.g. `brief M0.1`, `end M0.1`, or `cap lanes 1`) exits 1
   with `does not exist yet`.
2. `save()` existing-file mode preservation branch is untested (E4): changing `if existed:` to `if False:` at
   `tools/arg.py:201` leaves `MissingRegistryTest` and `SimpleWritesTest` green because no test verifies `save()`
   preserves a non-`0o644` mode on an existing `registry.yaml`. —
   `git -C /private/tmp/autonomics/Autonomics/worktrees/falsify-M5.31 grep -n 'copymode\|0o6' tools/tests/test_arg.py`
   — smallest fix: add a test saving over an existing `0o600` (or `0o640`) `registry.yaml` and asserting the mode is
   unchanged.
### Outside the change
none
### Done-when
- `tools/arg.py` adds `DEFAULT_CAPS`, `EMPTY_HEADER`, `empty_registry()`, `load(repo, allow_missing=False)`, updates
  `save()`, and updates the 9 `cmd_*` functions — met: diff matches spec in `tools/arg.py`
- All commands run with no traceback without `docs/features/` (`status`/`status-short`/`next`/`order`/`check`/`todo`
  exit 0; `start`/`batch-start`/`show`/`order --tasks` refuse exit 1; `make start-task` empty `ID` exits 2; `add`
  creates and commits and `arg.py check` passes) — met: `test_arg.MissingRegistryTest` and E14 probe
- `make check` exits 0 on clean temp repo without `docs/features/` and `check.run_task` completes with mocked suites
  — met: `test_check.MissingRegistryCheckTest` passed in `falsify-M5.31`
- No change in behaviour when `docs/features/registry.yaml` exists — met: `ReadCommandsTest`, `SimpleWritesTest`,
  and `test_existing_empty_registry_behaviour_unchanged` passed (mode-preservation proof tracked as Finding 2)
- Tests pass (`MissingRegistryTest` and `MissingRegistryCheckTest`) — met:
  `PYTHONPATH=tools/tests .venv/bin/python -m unittest test_arg.MissingRegistryTest test_check.MissingRegistryCheckTest`
  -> exit 0, Ran 7 tests in 5.855s, OK (note Observation on brief's dotted spelling)
- Red first (implementer) — met: claim records 5 failures in `MissingRegistryTest` before editing `tools/arg.py`
- Falsifier experiment (revert `os.makedirs` in `save()`) — met: E1 failed `FileNotFoundError`
- `make check` then `make check-task` green — pending: `make check-task` runs on main after `make land`
### Observations
- The brief's Done-when command `.venv/bin/python -m unittest tools.tests.test_arg.MissingRegistryTest` fails with
  `ModuleNotFoundError: No module named 'helpers'` because `tools/tests/` has no `__init__.py`;
  `PYTHONPATH=tools/tests .venv/bin/python -m unittest test_arg.MissingRegistryTest` is the working form.
- `cmd_add` (`tools/arg.py:1444`) uses `MILESTONE_ID.match(args.milestone)`, matching the brief and line 296, whereas
  `cmd_milestone_add` (line 2388) uses `fullmatch`; `match` accepts a trailing newline (`"M0\n"`).
- `test_make_targets_run_without_traceback_on_missing_registry` checks `assertNotEqual(proc.returncode, 0, args)` for
  `make -s start-task` rather than `assertEqual(proc.returncode, 2, args)`; the probe confirmed exit 2.
- The brief's Failing example omits stubbing `.csproj` files from `Autonomics.slnx` when running `make check` in a
  minimal temp repo without `src/`; `MissingRegistryCheckTest` stubs `<Project />\n` so `check_solution` passes.
### Not reviewed
- Full `make test-py` (785 tests) and `make check` were not re-run in this round (covered by implementer claim and
  `make check-task` on main).

## Round 2 — f7095b43 (re-check of round 1)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In `falsify-M5.31` at `f7095b43`, I re-applied E2 and E4 (both now caught), then tested the three
remaining `branch_lines` hits from `stamp`: `tools/arg.py:167` (docstring), `188` (caught), and `190` (`else: break`
to `else: pass`); I expected `test_arg` to fail when `break` was removed, but all 211 tests in `test_arg` stayed green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E2 | Changed `if not allow_missing:` to `if False:` in `load()`, ran `test_unlisted_commands_still_refuse_missing_registry` | fix: tools/arg.py:170 | caught: `AssertionError: 'docs/features/registry.yaml does not exist yet' not found in 'refused: brief not found for M0.1\n' : ('brief', 'M0.1')` |
| E4 | Changed `if existed:` (mode) to `if False:` in `save()`, ran `test_save_preserves_existing_file_mode` | fix: tools/arg.py:201 | caught: `AssertionError: 420 != 416` (`0o644 != 0o640`) |
| E16 | Ran `test_arg.MissingRegistryTest` unmutated at `f7095b43` | Done-when 5 | caught: exit 0, `Ran 8 tests in 2.381s, OK` |
| E17 | Read `tools/arg.py:167` docstring (`unless allow_missing.`) flagged by `BRANCH_LINE` | fix: tools/arg.py:167 | equivalent: docstring text only, no executable branch |
| E18 | Changed `if line.startswith("#") or not line.strip():` to `if line.startswith("#"):`, ran `SimpleWritesTest` | fix: tools/arg.py:188 | caught: `test_add_commits_a_new_row` failed line 846 `AssertionError: False is not true` |
| E19 | Changed `else: break` to `else: pass` in `save()` header loop, ran full `test_arg` | fix: tools/arg.py:190 | escaped: all 211 tests in `test_arg` stayed green (116.800s); inline blank/`#` lines in body leak into `header` |
### Findings
1. `save()` header-loop early exit (`else: break` at `tools/arg.py:190-191`, re-indented from pre-existing code under
   `if existed:`) is untested (E19): replacing `break` with `pass` leaves all 211 tests in `test_arg` green, even
   though a blank or `#` line after the first YAML key gets copied into `header` (`['# header\n', '\n', '\n']` vs
   `['# header\n', '\n']` for `"# header\n\ncaps: {}\n\ntasks: []\n"`). —
   `PYTHONPATH=tools/tests .venv/bin/python -m unittest test_arg` — smallest fix: add a `# passes-at-base:` test
   saving over an existing `registry.yaml` with a blank line (or `# comment`) after `caps:` and asserting the body
   line is not hoisted/duplicated into the leading header.
### Outside the change
none
### Done-when
- `tools/arg.py` adds `DEFAULT_CAPS`, `EMPTY_HEADER`, `empty_registry()`, `load(repo, allow_missing=False)`, updates
  `save()`, and updates the 9 `cmd_*` functions — met: diff since `e5396e4a` matches spec in `tools/arg.py`
- All commands run with no traceback without `docs/features/` (`status`/`status-short`/`next`/`order`/`check`/`todo`
  exit 0; `start`/`batch-start`/`show`/`order --tasks` refuse exit 1; `make start-task` empty `ID` exits 2; `add`
  creates and commits and `arg.py check` passes) — met: `test_arg.MissingRegistryTest` (8 OK) and Round 1 E14 probe
- `make check` exits 0 on clean temp repo without `docs/features/` and `check.run_task` completes with mocked suites
  — met: Round 1 verified `test_check.MissingRegistryCheckTest` (unchanged in Round 2 diff)
- No change in behaviour when `docs/features/registry.yaml` exists — met: E2, E4, and E18 caught (header-loop
  `else: break` proof tracked as Finding 1)
- Tests pass (`MissingRegistryTest` and `MissingRegistryCheckTest`) — met:
  `PYTHONPATH=tools/tests .venv/bin/python -m unittest test_arg.MissingRegistryTest` -> exit 0,
  `Ran 8 tests in 2.381s, OK` (and `MissingRegistryCheckTest` unchanged since Round 1)
- Red first (implementer) — met: Round 1 claim records 5 failures before editing `tools/arg.py`
- Falsifier experiment (revert `os.makedirs` in `save()`) — met: Round 1 E1 failed `FileNotFoundError`
- `make check` then `make check-task` green — pending: `make check-task` runs on main after `make land`
### Observations
- `tools/check.py` `branch_lines` flagged `tools/arg.py:167` because its docstring contains the word `unless`, and
  `188`/`190` because they were re-indented under `if existed:`.
- Running `tools/check.py verdict --task M5.31 --base e5396e4a` from main missed those lines because main lacks the
  lane's diff; `stamp` runs `verdict` with the lane's base inside `$LANE`.
### Not reviewed
- Full `make test-py`, `make check`, and `test_check.MissingRegistryCheckTest` were not re-run in Round 2 (only
  `tools/tests/test_arg.py` changed in `50207092..f7095b43`; full `test_arg` ran for E19).

## Round 3 — 3e37dff5 (re-check of round 2)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In `falsify-M5.31` at `3e37dff5`, I re-applied E19 (`else: break` to `else: pass` at
`tools/arg.py:190-191`) and ran `test_save_stops_header_scan_at_first_body_line`; I expected the new guard test to
fail, and it failed with `# body comment` hoisted between `# header` and `caps:`.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E19 | Changed `else: break` to `else: pass` in `save()` header loop, ran new test | fix: tools/arg.py:190-191 | caught: `AssertionError: False is not true` (`# body comment` hoisted before `caps:`) |
| E20 | Ran `test_arg.MissingRegistryTest` unmutated at `3e37dff5` | Done-when 5 | caught: exit 0, `Ran 9 tests in 2.497s, OK` |
### Findings
none
### Outside the change
none
### Done-when
- `tools/arg.py` adds `DEFAULT_CAPS`, `EMPTY_HEADER`, `empty_registry()`, `load(repo, allow_missing=False)`, updates
  `save()`, and updates the 9 `cmd_*` functions — met: diff since `e5396e4a` matches spec in `tools/arg.py`
- All commands run with no traceback without `docs/features/` (`status`/`status-short`/`next`/`order`/`check`/`todo`
  exit 0; `start`/`batch-start`/`show`/`order --tasks` refuse exit 1; `make start-task` empty `ID` exits 2; `add`
  creates and commits and `arg.py check` passes) — met: `test_arg.MissingRegistryTest` (9 OK) and Round 1 E14 probe
- `make check` exits 0 on clean temp repo without `docs/features/` and `check.run_task` completes with mocked suites
  — met: Round 1 verified `test_check.MissingRegistryCheckTest` (unchanged since Round 1)
- No change in behaviour when `docs/features/registry.yaml` exists — met: E2, E4, E18, and E19 all caught
- Tests pass (`MissingRegistryTest` and `MissingRegistryCheckTest`) — met:
  `PYTHONPATH=tools/tests .venv/bin/python -m unittest test_arg.MissingRegistryTest` -> exit 0,
  `Ran 9 tests in 2.497s, OK` (and `MissingRegistryCheckTest` unchanged since Round 1)
- Red first (implementer) — met: Round 1 claim records 5 failures before editing `tools/arg.py`
- Falsifier experiment (revert `os.makedirs` in `save()`) — met: Round 1 E1 failed `FileNotFoundError`
- `make check` then `make check-task` green — pending: `make check-task` runs on main after `make land`
### Observations
- The new test carries `# passes-at-base:` appropriately, since `else: break` is pre-existing behaviour re-indented
  under `if existed:`.
### Not reviewed
- Full `make test-py`, `make check`, and `test_check.MissingRegistryCheckTest` were not re-run in Round 3 (only
  `tools/tests/test_arg.py` changed in `f7095b43..3e37dff5`).
