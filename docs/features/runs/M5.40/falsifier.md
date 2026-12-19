# M5.40 — falsifier

## Round 1 — 5e133989 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I mutated `ci.yml` (`8.30.1` -> `8.30.0`), `.gitleaks.toml` (`condition = "OR"`, `regexTarget`),
`test_manifests.py` (`_make` and line 829) and `test_pipe_guard.py:99` in the scratch worktree, and probed
gitleaks `8.30.1` scoping on copies of `M5.38.md`; I expected every guard to catch its defect and non-target
leaks to still fire; all mutations were caught and non-target gitleaks probes exited 1.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Dropped `--no-print-directory` and `MAKELEVEL`/`MAKEFLAGS` filtering in `_make`; ran with `MAKELEVEL=1 MAKEFLAGS=w` | Done-when 1, fix: `tools/tests/test_manifests.py:1337` | caught: `SiteMakefileTests` failed with `FAILED (failures=20)` on `Entering directory` stdout |
| E2 | Replaced `with open(self.calls, ...)` at line 829 with inline `open(...).read()`; ran `-W default::ResourceWarning` | Done-when 2, fix: `tools/tests/test_manifests.py:829` | caught: emitted `ResourceWarning: unclosed file` at `test_manifests.py:829` |
| E3 | Replaced `with open(settings_path, ...)` at line 99 with inline `json.load(open(...))`; ran `-W default::ResourceWarning` | Done-when 2, fix: `tools/tests/test_pipe_guard.py:99` | caught: emitted `ResourceWarning: unclosed file` at `test_pipe_guard.py:99` |
| E4 | Changed `GITLEAKS_VERSION` in `.github/workflows/ci.yml` from `"8.30.1"` to `"8.30.0"`; ran `test_ci.py` | Done-when 3, fix: `.github/workflows/ci.yml:55` | caught: `test_gitleaks_job_scans_full_history_without_artifact_upload` failed (regex mismatch against `PUBLIC-EXPORT.md`) |
| E5 | Changed `condition = "AND"` to `"OR"` on the `M5.38.md` allowlist in `.gitleaks.toml`; ran `test_ci.py` | Done-when 4, fix: `.gitleaks.toml:41` | caught: `test_gitleaks_config_extends_defaults_with_and_allowlists` failed (`'AND' != 'OR'`, `path_only_entries` `1 != 0`) |
| E6 | Added `regexTarget = "secret"` to the `M5.38.md` allowlist in `.gitleaks.toml`; ran `test_ci.py` | Done-when 4, fix: `tools/tests/test_ci.py:109` | caught: `test_gitleaks_config_extends_defaults_with_and_allowlists` failed (`'regexTarget' unexpectedly found`) |
| E7 | Ran gitleaks `8.30.1` on temp copies: `M5.38.md` (with and without config), `M5.38.md` + fake RSA private key, copied at `M5.39.md`, and `other.txt` with fake `api_key` | bug class: `.gitleaks.toml` allowlist scope | caught: `M5.38.md` went 5->0 hits, planted `private-key` still fired (1 hit, exit 1), `M5.39.md` fired (5 hits, exit 1), `other.txt` fired (1 hit, exit 1) |
| E8 | Checked added lines of `git diff 0527883c..8b18818` for the five removed false-positive strings | Done-when 4, gate: secret-string exclusion | caught: `ADDED_SECRET_TERM_HITS= []` (none added) |
| E9 | Ran `gitleaks detect --source . --log-opts=--all --config .gitleaks.toml --no-banner --redact` | Done-when 5 | caught: `8.30.1` scanned `3433 commits scanned.`, `no leaks found` (exit 0) |
### Findings
none
### Outside the change
none
### Done-when
- `SiteMakefileTests` invokes inner `make` with `--no-print-directory` and clean `MAKELEVEL`/`MAKEFLAGS`; red/green
  verified — met: E1 reproduced 20 failures; on `5e133989`, `MAKELEVEL=1 MAKEFLAGS=w` with
  `.venv/bin/python -W always -m unittest discover -s tools/tests -p test_manifests.py -v` passed
  (`Ran 139 tests in 22.209s`, `OK`)
- Unclosed file handles at `tools/tests/test_manifests.py:829` and `tools/tests/test_pipe_guard.py:99` use context
  managers; zero `ResourceWarning` — met: E2/E3 reproduced warnings; on `5e133989`, `test_manifests.py`
  (`NO_RESOURCE_WARNING_IN_LOG`) and `test_pipe_guard.py` (`Ran 12 tests in 0.033s`, `OK`) emitted 0 warnings
- One exact gitleaks version pinned in `.github/workflows/ci.yml` and documented identically in
  `docs/infra/PUBLIC-EXPORT.md` — met: both hold `8.30.1` (matching `gitleaks version` -> `8.30.1`); `test_ci.py`
  passed (`Ran 8 tests in 0.010s`, `OK`) and E4 caught version drift
- `.gitleaks.toml` allowlists `docs/features/briefs/M5.38.md` for `generic-api-key` by path (`condition = "AND"`, no
  secret strings added), locked by `tools/tests/test_ci.py` — met: E5/E6/E7/E8 all passed as expected
- Fresh local export rehearsal scanned full history with pinned gitleaks version and temp dir deleted — met: E9
  confirmed full-history scan of `.` exits 0 (`3433 commits scanned.`, `no leaks found`); claim records clean
  `make public-export` rehearsal (`3409 commits scanned.`, deleted afterward)
- STOP at READY until owner exports, pushes and confirms all three CI jobs — met: owner confirmed push `36c52819`
  passed `build-and-test`, `visual` and `gitleaks`
- Report `docs/features/reports/M5.40.md`, stamp, `make check-task`, `make end-task ID=M5.40` — pending: runs after
  this GO
### Observations
none
### Not reviewed
- Did not re-run `make public-export TO=<temp>` (clone + `git filter-repo` rehearsal); relied on E9 (`gitleaks detect`
  across full history of `.`) and the claim's rehearsal output.
- Did not directly inspect the private GitHub Actions run for push `36c52819` (no agent access to the private repo);
  relied on owner confirmation.
