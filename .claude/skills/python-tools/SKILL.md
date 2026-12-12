---
name: python-tools
description: Use when writing, editing or running Python under tools/ (check.py, arg.py, data import/export and validation scripts) and tools/tests/ — the agent-replay-benchmark rules: standard library plus PyYAML, ruff and the strict pass on added lines, unittest with a red proof per check, waivers with reasons, error and exit-code conventions.
---

# Python tools (`tools/*.py`)

Python in Autonomics is for the workflow (`tools/check.py`, `tools/arg.py`) and simple validation or file tools
(`data-import`, `data-export`, the POC parity check). Anything that talks to the database or needs real structure is
C# (`dotnet-cli-tools`). The rules are agent-replay-benchmark's, where they were proven.

## Environment
- Always `.venv/bin/python` (made by `make bootstrap` from `requirements-dev.txt`); never bare `python3`. Python 3.11+
  (`tomllib`), standard library plus **PyYAML** only. A new dependency is a decision for the user, pinned in
  `requirements-dev.txt`.
- Scripts are run from the repo root and resolve paths from it (`ROOT = Path(__file__).resolve().parents[1]`); never
  depend on the current directory.

## Style (`make check` enforces it)
- `ruff check .` with `ruff.toml` (E, F, W, I, B) on everything, and `tools/ruff-strict.toml` on every line added since
  BASE: 120 columns, no unused names, no bare `except`, complexity ≤ 15, no function-local imports, no private access
  across modules, no `getattr(x, "literal", default)`.
- Match the existing style of the file; small functions with a one-line docstring that says what they return.
- A waiver is a comment on the line: `# noqa: CODE <reason>` (the reason is mandatory) or
  `# arg-allow: <C901|dup-func|getattr-default> <reason>` (on the `def` line for C901 and dup-func). A waiver
  without a reason fails, and waives nothing.
- No aliases (`X = module.attr`), no top-level names used only by tests, no duplicated functions or constants: reuse.

## Behaviour
- Errors are one `error: <what> (<how to fix>)` line on stderr and exit 2; a failed check is exit 1; success is 0.
  `AUTONOMICS_DEBUG=1` may show tracebacks. Never print a traceback for a user error.
- Output is plain text that reads well in a pipe; colors only on a TTY with `NO_COLOR` unset.
- Tools that write tracked files (`arg.py`) write only the files their command owns and commit them with
  `git commit --only <paths>`; they never stage anything else.
- No personal data in output, fixtures or tests; no network access.

## Tests (`tools/tests/test_<module>.py`, unittest)
- `make test-py` runs `python -m unittest discover -s tools/tests`. Tests never touch the real repository: use a
  temporary git repo (`tempfile.TemporaryDirectory` + `git init`), and leave `git status` clean.
- **Every check has a red proof**: a test that seeds the violation and asserts the check fails, next to the test that
  shows the clean case passes. A check that cannot fail is assumed vacuous.
- New tests must fail at BASE: `make check` runs them against a worktree of BASE (a test-only change: of the batch
  base). A pure refactor's or a lock's test that passes there carries `# passes-at-base: <reason>` on its `def` line.
- Strings the scanners look for (`# no` + `qa`, home paths, e-mail addresses) are built in pieces inside tests so the
  test file does not trip the check it tests.
