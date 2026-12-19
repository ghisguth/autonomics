# M5.38 — falsifier

## Round 1 — 1d02cdcd (first pass)
**CODE:** n/a (T1)
**Class:** work
**TASK:** NO-GO
**Experiment:** I injected a fake key on a new line and on an allowlisted line in the scratch worktree; I expected exit
1 in both cases; new lines exited 1, but same-line additions at `fields.ts:124` and `M5.38.md:30` exited 0.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Appended a fake high-entropy key on a new line of `src/Autonomics/ClientApp/src/settings/fields.ts` in scratch worktree, ran `gitleaks detect --no-git --source . --config .gitleaks.toml --no-banner --redact` | Done-when 7 | caught: exited 1, 1 leak at `settings/fields.ts:135` |
| E2 | Appended a fake high-entropy key on a new line of `docs/features/briefs/M5.38.md` in scratch worktree, ran `gitleaks detect --no-git --source . --config .gitleaks.toml --no-banner --redact` | fix: .gitleaks.toml:39 | caught: exited 1, 1 leak at `briefs/M5.38.md:136` |
| E3 | Inserted a fake high-entropy key property on the same line as `z2MaxAvgHrBpm` at `settings/fields.ts:124`, ran `gitleaks detect --no-git --source . --config .gitleaks.toml --no-banner --redact` | fix: .gitleaks.toml:11 | escaped: exited 0 (`no leaks found`); default-only rules report 2 hits on line 124 (cols 5-24 and 73-122) |
| E4 | Removed `GITLEAKS_ENABLE_UPLOAD_ARTIFACT` env line from `.github/workflows/ci.yml` in scratch worktree, ran `test_ci.py` | Done-when 7 | caught: exited 1 (`KeyError: 'GITLEAKS_ENABLE_UPLOAD_ARTIFACT'`) |
| E5 | Re-added `global-file: global.json` in `setup-dotnet` of `.github/workflows/ci.yml`, ran `test_ci.py` | Done-when 7 | caught: exited 1 (`AssertionError: 'global-file' unexpectedly found`) |
| E6 | Changed `regexTarget` from `line` to `secret` on the 5th allowlist in `.gitleaks.toml`, ran `test_ci.py` | Done-when 6 | caught: exited 1 (`AssertionError: 'line' != 'secret'`) |
| E7 | Appended a fake high-entropy key on the same line as `z2MaxAvgHrBpm` at `docs/features/briefs/M5.38.md:30`, ran `gitleaks detect --no-git --source . --config .gitleaks.toml --no-banner --redact` | fix: .gitleaks.toml:43 | escaped: exited 0 (`no leaks found`) |
### Findings
1. `regexTarget = "line"` in `.gitleaks.toml` suppresses any `generic-api-key` finding on the same line as an
   allowlisted identifier (`settings/fields.ts:124` and `docs/features/briefs/M5.38.md:30`), weakening the brief's Goal
   ("allows only the seven verified false positives"). —
   `gitleaks detect --no-git --source . --config .gitleaks.toml --no-banner --redact` exited 0 in E3 and E7; verified
   that `regexTarget = "secret"` with anchored exact-value regexes (`^z2MaxAvgHrBpm$`, `^spo2(?:Sleep)?AvgPercent$`,
   `^secret-internal-detail-4711$`, `^fenix7xProSapphireSolar$`) scans both `main` (3,407 commits) and `rehearsal`
   (3,342 commits) with exit 0 while exiting 1 on E3 and E7. — smallest fix: switch all 5 allowlists to
   `regexTarget = "secret"` with anchored exact-value regexes, update `test_ci.py`, and note a brief Amendment to
   Done-when 4 (or get a brief Amendment explicitly accepting line-level suppression per Diagnosis).
### Outside the change
none
### Done-when
- Triggers `push`, `pull_request`, `workflow_dispatch`; `permissions: contents: read`; `dotnet-version: "11.0.x"`
  (no `global-file`, `global.json` untouched); Node 22; Python 3.12 — met: inspected `.github/workflows/ci.yml` and
  `global.json` diff; `git grep -n 'global-file' -- .github/workflows/ci.yml` exited 1
- `visual` job on `ubuntu-latest` (`checkout`, `setup-node` 22, `npm ci` in `src/Autonomics/ClientApp`,
  `make visual`), no uploads — met: inspected `.github/workflows/ci.yml:35-44`
- `gitleaks` job on `ubuntu-latest` (`checkout` `fetch-depth: 0`, `gitleaks/gitleaks-action@v3`, `github.token`,
  upload/comments `"false"`), no `secrets.` or forbidden words — met: inspected `.github/workflows/ci.yml:46-56`,
  `test_ci.py` passed
- `.gitleaks.toml` extends defaults with tight allowlists — NOT met: 5th allowlist entry for
  `docs/features/briefs/M5.38.md` is justified by `dee717f0c9de` (5 extra hits on `main`), but `regexTarget = "line"`
  mutes any second generic key placed on the same line (E3, E7)
- `gitleaks detect` clean on `main` and `rehearsal` — met: `main` (3,407 commits, `INF no leaks found`, exit 0) and
  `rehearsal` (3,342 commits, `INF no leaks found`, exit 0)
- `tools/tests/test_ci.py` updated for all jobs, triggers, `dotnet-version`, `visual`, `gitleaks`, `.gitleaks.toml` —
  met: `.venv/bin/python -m unittest discover -s tools/tests -p test_ci.py -v` ran 8 tests, `OK`
- Falsifier experiments (a) and (b) — NOT met: new-line injection caught (E1, E2) and `test_ci.py` mutations caught
  (E4, E5), but same-line injection escaped (E3, E7)
- `make check` then `make check-task` green — pending: `make check-task` runs after GO
- Report notes live GitHub Actions verification waits on owner push — pending: report written after GO
### Observations
- `docs/features/briefs/M5.38.md` committed in `dee717f0c9de` added 5 of the 12 default-rule hits on `main`
  (`rehearsal` still has only the 7 original hits), so the 5th allowlist entry is needed for `main` to scan clean.
- Running `gitleaks detect --no-git` requires a relative `--source .` path so the `^`-anchored `paths` regexes match
  repo-relative paths (an absolute `--source` path does not match `^`-anchored patterns).
### Not reviewed
- Live GitHub Actions run (`build-and-test`, `visual`, `gitleaks`) waits on the owner pushing a fresh export
  (agents never push).

## Round 2 — d085079e (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I re-ran same-line fake key injection on `fields.ts:124` (E3) and `M5.38.md:30` (E7) and dropped the `$`
anchor in `.gitleaks.toml:13` (E8); I expected all three to exit 1; gitleaks caught E3 and E7 (2 leaks, exit 1) and
`test_ci.py` caught E8 (exit 1).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E3 | Inserted a fake high-entropy key property on the same line as `z2MaxAvgHrBpm` at `settings/fields.ts:124`, ran `gitleaks detect --no-git --source . --config .gitleaks.toml --no-banner --redact` | fix: .gitleaks.toml:11 | caught: exited 1, leak reported at `settings/fields.ts:124` |
| E7 | Appended a fake high-entropy key on the same line as `z2MaxAvgHrBpm` at `docs/features/briefs/M5.38.md:30`, ran `gitleaks detect --no-git --source . --config .gitleaks.toml --no-banner --redact` | fix: .gitleaks.toml:43 | caught: exited 1, leak reported at `docs/features/briefs/M5.38.md:30` |
| E8 | Dropped the trailing `$` anchor from `^z2MaxAvgHrBpm$` in `.gitleaks.toml:13`, ran `test_ci.py` | Done-when 6 | caught: exited 1 (`AssertionError: False is not true : ^z2MaxAvgHrBpm`) |
### Findings
none
### Outside the change
none
### Done-when
- Triggers `push`, `pull_request`, `workflow_dispatch`; `permissions: contents: read`; `dotnet-version: "11.0.x"`
  (no `global-file`, `global.json` untouched); Node 22; Python 3.12 — met: unchanged from Round 1
- `visual` job on `ubuntu-latest` (`checkout`, `setup-node` 22, `npm ci` in `src/Autonomics/ClientApp`,
  `make visual`), no uploads — met: unchanged from Round 1
- `gitleaks` job on `ubuntu-latest` (`checkout` `fetch-depth: 0`, `gitleaks/gitleaks-action@v3`, `github.token`,
  upload/comments `"false"`), no `secrets.` or forbidden words — met: unchanged from Round 1
- `.gitleaks.toml` extends defaults with tight allowlists — met: all 5 entries use `condition = "AND"`,
  `targetRules = ["generic-api-key"]`, `regexTarget = "secret"`, exact `paths` and anchored `^value$` regexes
  (note in report: intentional tightening from brief's `regexTarget = "line"` plus 5th entry for `dee717f0c9de`)
- `gitleaks detect` clean on `main` and `rehearsal` — met: `main` (3,409 commits, `INF no leaks found`, exit 0) and
  `rehearsal` (3,342 commits, `INF no leaks found`, exit 0)
- `tools/tests/test_ci.py` updated for all jobs, triggers, `dotnet-version`, `visual`, `gitleaks`, `.gitleaks.toml` —
  met: `.venv/bin/python -m unittest discover -s tools/tests -p test_ci.py -v` ran 8 tests, `OK`
- Falsifier experiments (a) and (b) — met: E1, E2, E4, E5 caught in Round 1; E3, E7, E8 caught in Round 2
- `make check` then `make check-task` green — pending: `make check-task` runs after GO
- Report notes live GitHub Actions verification waits on owner push — pending: report written after GO
### Observations
- The final report should note the deviation from Done-when 4 (`regexTarget = "secret"` with anchored exact-value
  regexes instead of `regexTarget = "line"`, and the 5th allowlist entry for `docs/features/briefs/M5.38.md`).
### Not reviewed
- Live GitHub Actions run (`build-and-test`, `visual`, `gitleaks`) waits on the owner pushing a fresh export
  (agents never push).
