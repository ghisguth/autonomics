# M5.45 — falsifier

## Round 1 — a796d15f (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** Mutated `GITLEAKS_VERSION` to `"latest"` in `.github/workflows/ci.yml:78` in `W`; `test_ci.py` failed on
`assertRegex` (`AssertionError`, rc=1).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Changed `GITLEAKS_VERSION` to `"latest"` in `.github/workflows/ci.yml:78` and ran `test_ci.py` in `W` | Done-when 4 | caught: `test_gitleaks_job_scans_full_history_without_artifact_upload` failed (`AssertionError`, rc=1) |
| E2 | Removed `^` and `$` anchors from `z2MaxAvgHrBpm` in `.gitleaks.toml:13` and ran `test_ci.py` in `W` | Done-when 3 | caught: `test_gitleaks_config_extends_defaults_with_and_allowlists` failed (`AssertionError`, rc=1) |
| E3 | Ran `make -n public-export` and `make -n public-export-plan` in the lane | Done-when 2 | caught: both exited 2 with `No rule to make target` |
| E4 | Ran `git grep` for `PUBLIC-EXPORT`, `public_export`, `public-export` outside `docs/features/`, with `DECISIONS.md` as control | Done-when 5 | caught: outside `docs/features/` exited 1 (zero matches); control matched `docs/features/DECISIONS.md:422` (exit 0) |
### Findings
none
### Outside the change
none
### Done-when
- Four files deleted — met: `test ! -e` printed `deleted:` for all four files.
- `Makefile` drops both targets — met: line 54 and lines 503-511 removed; `make -n` exits 2 for both.
- `.gitleaks.toml:2` wording updated — met: only line 2 changed; `[extend]` and all 5 `[[allowlists]]` intact.
- `test_ci.py` drops `PUBLIC_EXPORT_DOC` — met: `unittest` ran 10 tests, OK (0.022s).
- `git grep` outside `docs/features/` empty — met: exit 1 (zero matches); control hit `DECISIONS.md:422`.
- Personal-data checks and `ci.yml` gitleaks job intact — met: `make check` green; `ci.yml` diff empty.
- `docs/features/` history unchanged — met: `git diff --name-only BASE..HEAD -- docs/features/` is empty.
- Falsifier experiment on `GITLEAKS_VERSION`/allowlist/grep — met: E1, E2, E4 above.
- `make check` and `make check-task` green — pending: `make check` green; stamp and `make check-task` follow GO.
### Observations
- Brief names `Makefile` lines 499-506; after `main` moved from `c96fe2e8` to `154faeee`, the block is lines 503-511.
- Strongest other reading: removing `git-filter-repo==2.47.0` from `requirements-dev.txt:5` (brief: Do not touch).
### Not reviewed
none
