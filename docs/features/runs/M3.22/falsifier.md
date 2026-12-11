# M3.22 — falsifier

## Round 1 — ee6f1843 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In worktree falsify-M3.22 I removed `Commit = AppVersion.Commit,` from StatusController and loosened
the `CommitOf` regex to `^[0-9a-fA-F]{40}` (no end anchor, uppercase allowed); I expected StatusControllerTests and
the uppercase and 41-char AppVersionTests cases to go red; they did (3 failed of 9). Then I dropped the `title` from
the Commit `dd` and gave `unknown` the `text-secondary` tone; both ServiceInfo.test cases went red (2 of 2).
I also ran the Dockerfile's hex gate under `sh` with "", `<no value>`, a valid sha, an uppercase sha, a 39-char sha
and `$(touch /tmp/x)`: only the valid sha produced `-p:SourceRevisionId=...`.

### Findings
none

### Done-when
- curl `.commit` equals `git rev-parse HEAD` after `make deploy` — met per the implementer's deploy evidence
  (not re-run: falsifiers never deploy); deploy.sh exports the variable after the lock re-exec, under the
  `autonomics` profile that both local and prod builds use; the prod profile does not override `artifacts`.
- `version` is `1.0.0+<sha>`, card shows 12 chars — met: same deploy evidence; ServiceInfo.test asserts the
  12-char text, the full-sha `title` and the classes (mutation above).
- AppVersionTests for `CommitOf` with all listed cases — met: 1 fact + 7 theory rows, includes `<no value>`,
  39-char, uppercase (plus 41-char and empty); fails at Base by compile (no `CommitOf`).
- StatusControllerTests asserts `body.Commit.ShouldBe(AppVersion.Commit)` — met, mutation turns it red.
- WireContractTests and wireContract.test.ts green — met: 12/12 C# (AppVersion, Status, WireContract classes),
  vitest 5 files / 140 tests green (ServiceInfo, wireContract, App, SettingsPage, visual/fixtures).
- vitest short sha and `unknown` — met: new `shell/ServiceInfo.test.tsx`, red under mutation.
- `make visual` green, only the four settings baselines — met by diff: exactly the four PNGs in one
  baseline-only commit (caa11c6). Opened desktop-light and mobile-dark old and new: the only change is the
  Commit row (`8f3c2a1b9d4e`) in System status, desktop wraps one more line (+24 px). The report's
  `## Visual baselines` section does not exist yet; main must list the four there.
- API.md and DEPLOY.md §5 — met (commit column text; `jq -r .commit` block).
- `make check` / `make check-task` — check claimed green; check-task left to main.

### Observations
- The StatusControllerTests assertion only bites where the test build carries a sha (Source Link with a `.git`);
  in a build without one both sides are null. The `CommitOf` unit tests cover the logic either way, as the brief
  intended.
- `grep -Eq` checks line by line, so a multi-line SOURCE_REVISION with one valid line would pass; deploy.sh is
  the only source and passes a single `git rev-parse HEAD` line.
- Scope respected: no `.dockerignore`, MarkdownReport, export golden, smoke.sh or check.py change.

### Not reviewed
The deploy itself (not run by the falsifier); `make check-task`; the settings-desktop-dark and mobile-light
baselines were not opened (same change as their siblings by size delta).

## Round 2 — 8ea7c169 (re-check of round 1 after landing)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** At 8ea7c169 in a fresh falsify-M3.22 worktree I again removed `Commit = AppVersion.Commit,` from
StatusController; I expected StatusControllerTests to go red; it did (1 of 1 failed). Reverted, worktree clean.
### Findings
none
### Done-when
- Nothing on top touches M3.22's files — met: `git diff ee6f1843..8ea7c169 --stat` lists only `AGENTS.md`,
  `docs/features/README.md`, `docs/features/registry.yaml`, `tools/arg.py`, `tools/tests/test_arg.py`
  (5 files); no Dockerfile, deploy/, AppVersion, StatusResponse, StatusController, ServiceInfo, wire contract,
  settings baselines, API.md or DEPLOY.md.
- M3.22 tests at HEAD — met: C# AppVersionTests, StatusControllerTests and WireContractTests 12/12 green;
  vitest ServiceInfo.test.tsx and wireContract.test.ts 2 files / 56 tests green.
- Other round 1 items unchanged (code identical in the M3.22 paths).
### Observations
The round 1 scratch worktree had been removed; I re-created it at 8ea7c169 (`npm ci` there for vitest).
### Not reviewed
The tools/ commits themselves (outside M3.22); `make check-task`.
