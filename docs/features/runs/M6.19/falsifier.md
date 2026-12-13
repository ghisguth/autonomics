# M6.19 — falsifier

## Round 1 — c3a1b079 (first pass)
**CODE:** n/a (T1)
**Class:** ->
**TASK (M6.19):** GO
**TASK (M6.20):** GO
**TASK (M6.25):** GO
**Experiment:** In scratch worktree `falsify-M6.19` I reverted each production file to Base and ran its suite:
`ExportMenu.tsx` → exactly the 5 new tests fail, each showing the Base `TypeError` text; `GarminLoginOverlay.tsx`
(guard + `setError(null)` reverted) → only the new test fails, at the `Verifying…` assertion; `sync-e2e.sh` → 5 of 17
fail (the 4 new + the changed reset test; the `passes-at-base` waiver test passes). At HEAD: 14 passed, 36 passed,
17 OK, `make test-client` 970 passed, `make visual` 72 passed with the worktree clean afterwards. I expected red on
the reverted files and green at HEAD; both held. Live, read-only: the status query prints `Expired|t` and
`make sync-run`'s first log line is `"status":"skipped"` (run id 31, 21:31 local), consistent with the 21:24
deploy.log `restored` line.
### Findings
1. none
### Done-when
- M6.19 `npx vitest run src/shell/ExportMenu.test.tsx` passes — met: `Tests  14 passed (14)` in the worktree (the
  brief's 13 predates the amendment's fourth fallback test; 9 existing + 5 new).
- M6.19 red proof, exactly the new tests fail at Base — met: Base `ExportMenu.tsx` in the scratch worktree →
  `5 failed | 9 passed (14)`, the 5 new ones, each with the Base `writeText` TypeError.
- M6.19 `make visual`, no baseline change — met (not required by the brief): re-ran anyway, `72 passed (22.9s)`,
  worktree clean after; no PNGs in `BASE..HEAD`.
- M6.19 `make check` then `make check-task` green — check reported GREEN by the claim; `check-task` runs after this
  round by design (the falsifier must not run it).
- M6.20 `npx vitest run src/shell/GarminLoginOverlay.test.tsx` passes, new test fails on Base — met: `13 passed`;
  reverted guard in the worktree → `1 failed | 12 passed`, at `Unable to find ... name "Verifying…"`.
- M6.20 `make test-client` green — met: re-ran in the worktree, `Tests  970 passed (970)`.
- M6.20 `make visual` green, no baseline change — met: `72 passed`, worktree clean after.
- M6.20 `make check` then `make check-task` green — check reported GREEN by the claim; `check-task` runs after this
  round by design.
- M6.25 tests pass, the four new ones fail at Base — met: `Ran 17 tests ... OK`; Base script in the worktree →
  `FAILED (failures=5)`: the 4 new plus `test_resets_already_connected_state_and_retries_login` (2 != 1 resets);
  `test_does_not_touch_the_session_when_the_mock_restart_fails` passes at Base as its waiver says.
- M6.25 live proof from one run — met: `docs/features/runs/M6.19/deploy.log` (lock 21:22:27, exit 0 at 21:24:39)
  ends `ok    sync run 29 succeeded (40 daily, 0 activities)` then:
  `restored  Garmin session expired (found 'connected'); local CronJobs skip until a login`.
  The psql and sync-run quotes are in the claim message, not in $R; I reproduced both live ~7 minutes later on the
  same cluster: `SELECT status, access_token IS NULL` → `Expired|t`, and `make sync-run` first line shows the run
  with `"status":"skipped"` (id 31, 21:31:37 local).
- M6.25 `make check` then `make check-task` green — check reported GREEN by the claim; `check-task` runs after this
  round by design.
### Observations
- The M6.19 brief body says "13 tests" and "exactly the 4 new tests fail"; the amendment supersedes both (5 new
  tests, 14 total). The claim states this; not a defect.
- `docs/infra/DEPLOY.md` lines 14, 15 and 46 exceed 120 columns — pre-existing, outside this diff; the changed
  lines are 114 and 117 columns.
- M6.20's `setError(null)` in `accept()` is defensive per the brief (a tick queued before the commit); no test
  targets it alone, as designed.
### Not reviewed
`make check` / `make check-task` not re-run (the gate runs after this round; the claim reports them GREEN). The
`make deploy` itself not re-run (never deploys); its log and the live read-only state were verified instead.
