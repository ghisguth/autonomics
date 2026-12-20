# M5.44 — falsifier

## Round 1 — eb040583 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I reverted `actions/checkout@v7` to `actions/checkout@v4` in `build-and-test` (and the other three
actions in `lint`, plus `gitleaks` checkout); I expected `test_ci.py` to fail on each reverted pin;
`test_actions_use_node24_major_versions` failed on every reverted ref and
`test_gitleaks_job_scans_full_history_without_artifact_upload` raised `StopIteration` on `gitleaks`.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Reverted `actions/checkout@v7` to `actions/checkout@v4` in `build-and-test` (`.github/workflows/ci.yml:18`), ran `discover -s tools/tests -p test_ci.py` | Done-when 4 | caught: `test_actions_use_node24_major_versions` failed (`'actions/checkout@v7' != 'actions/checkout@v4'`) |
| E2 | Reverted `setup-dotnet`, `setup-node`, `setup-python` to `@v4`, `@v4`, `@v5` in `lint` (`.github/workflows/ci.yml:39-45`), ran `discover -s tools/tests -p test_ci.py` | Done-when 2 | caught: `test_actions_use_node24_major_versions` failed with 3 subTest failures (`v6!=v4`, `v7!=v4`, `v7!=v5`) |
| E3 | Reverted `actions/checkout@v7` to `actions/checkout@v4` in `gitleaks` (`.github/workflows/ci.yml:72`), ran `discover -s tools/tests -p test_ci.py` | fix: .github/workflows/ci.yml:72 | caught: `test_actions_use_node24_major_versions` failed and `test_gitleaks_job_scans_full_history_without_artifact_upload` raised `StopIteration` |
| E4 | Ran `git ls-remote --tags` and fetched `action.yml` for all 5 actions from GitHub | Done-when 2 | caught: all 4 upgraded tags (`v7`, `v6`, `v7`, `v7`) are latest majors and `runs.using` is `node24`; `gitleaks-action@v3` is latest major and `node24` |
| E5 | Checked `package.json` absence at root, `packageManager`/`devEngines` in `ClientApp/package.json`, and upstream `action.yml` inputs | Done-when 2 | caught: `NO_ROOT_PACKAGE_JSON`, `NO_CACHE_FIELDS`, and `fetch-depth`, `dotnet-version`, `node-version`, `python-version` all present |
### Findings
none
### Outside the change
none
### Done-when
- Report records item 1 evidence faithfully — met: `docs/features/reports/M5.44.md` matches registry row `M5.44`
  (`96f12756`, run `50583252809`, all 4 jobs incl. `lint` 1m54s, direct public repo push, Node 20 deprecation warning,
  M5.42 non-baseline images noted as not separately supplied).
- [item 2] All occurrences upgraded to verified latest Node 24 majors and `test_ci.py` updated without weakening checks
  — met: `git grep -n 'uses:' .github/workflows/ci.yml` shows 4x `checkout@v7`, 2x `setup-dotnet@v6`,
  3x `setup-node@v7`, 2x `setup-python@v7`, 1x `gitleaks-action@v3`; `git ls-remote --tags` and `action.yml` confirmed
  SHAs and `node24`; only `.github/workflows/ci.yml` and `tools/tests/test_ci.py` changed (`git diff --stat`).
- `tools/tests/test_ci.py` passes — met: `.venv/bin/python -m unittest discover -s tools/tests -p test_ci.py` ran 10
  tests, `OK` (brief's shorthand `-m unittest tools/tests/test_ci.py` fails pre-existing
  `ModuleNotFoundError: No module named 'helpers'`).
- Falsifier experiment confirms `test_ci.py` fails on reverted Node 20 tag — met: E1, E2, and E3 all failed in
  `test_ci.py`.
- `make check` and `make check-task` green — pending: `make check-task` runs on main after `make land`; `make check`
  reported green by implementer.
### Observations
- Brief cites `.venv/bin/python -m unittest tools/tests/test_ci.py`, which raises
  `ModuleNotFoundError: No module named 'helpers'` because `helpers` is only on `sys.path` via `-s tools/tests`
  (pre-existing in `test_ci.py:10`, already noted in the draft report).
- Only historical workflow artifacts (`M5.38`, `M5.44`, `registry.yaml`) still mention `@v4`/`@v5`; no live config
  files do.
- `.github/` contains only `.github/workflows/ci.yml`.
### Not reviewed
- Actual GitHub Actions execution of the upgraded Node 24 tags (agents never push; will be observed on the next owner
  push).
- `make check-task` (runs on main after `make land`).
