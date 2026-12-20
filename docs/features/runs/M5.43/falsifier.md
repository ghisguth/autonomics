# M5.43 — falsifier

## Round 1 — bb47558e (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I removed `dotnet format`, piped `npm run ispretty` through `tail`, and moved ruff before
`make bootstrap`; I expected `test_ci.py` to fail on all three; all three failed with the exact assertion.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Removed `dotnet format Autonomics.slnx --verify-no-changes` from `lint` in scratch `ci.yml` | Done-when 5 | caught: `test_ci.py` failed (`AssertionError: 1 != 0`) |
| E2 | Piped `npm run ispretty` through `tail` in scratch `ci.yml` | Done-when 2 | caught: `test_ci.py` failed (`AssertionError`, pipe found) |
| E3 | Moved `.venv/bin/ruff check .` before `make bootstrap` in scratch `ci.yml` | Done-when 1 | caught: `test_ci.py` failed (`4 not greater than 5`) |
| E4 | Ran `test_ci.py`, `ruff`, `npm run lint`, `npm run ispretty`, `npm run typecheck` | Done-when 4 | caught: all exited 0 (`Ran 9 tests`, `All checks passed!`) |
### Findings
none
### Outside the change
none
### Done-when
- `.github/workflows/ci.yml` defines one `lint` job on `ubuntu-latest` with pinned toolchains and `make bootstrap` —
  met: `test_ci.py` passed (`Ran 9 tests in 0.017s`, `OK`) and `Makefile:95` installs ruff, npm ci, and restore
- `lint` job runs all five checks unpiped with required working directories — met: E2 caught piping; `ruff`,
  `npm run lint`, `npm run ispretty`, `npm run typecheck` exited 0 (`dotnet format` pending: `make check-task`)
- No step contains any word in `FORBIDDEN_STEP_WORDS` — met: `test_ci.py` passed (`Ran 9 tests in 0.017s`, `OK`)
- New test in `tools/tests/test_ci.py` locks `lint` job (red on base) — met: `test_ci.py` passed; E1–E3 failed as
  expected; diff matches Scope (`.github/workflows/ci.yml`, `tools/tests/test_ci.py` only)
- Falsifier experiment removes a command or pipes through `tail` -> test goes red — met: E1 and E2 both failed
  `test_ci.py` (exit 1)
- `make check` then `make check-task` green — pending: `make check` reported GREEN by implementer; `make check-task`
  runs on main after `make land`
### Observations
`test_lint_job_runs_the_five_checks_unpiped_with_pinned_toolchains` repeats the `FORBIDDEN_STEP_WORDS` loop that
`test_no_step_uses_secrets_or_publishes_anything` already runs across every job in `ci.yml`.
### Not reviewed
- `dotnet format Autonomics.slnx --verify-no-changes` and full `make check-task` (run on main after `make land`).
- Actual GitHub Actions runner execution (cannot be run locally).
