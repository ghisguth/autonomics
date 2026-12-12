# M2.30 — falsifier

## Round 1 — d76bf6b7 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I made three mutations in `worktrees/falsify-M2.30`, restoring the file after each one. (1) In
`pickShownRun` I made a found cause return `{ shown: newest, skippedAttempt: null }`. I expected the new cool-down
case to go red, and it did: `StatusBar.test.tsx` showed 1 failed, 38 passed. (2) I dropped the
`run.coolDownUntil !== null` filter from the cause search. I expected the fallback lock to go red, and it did: "keeps
the skip itself when no read run started a cool-down" failed (1 failed, 38 passed). (3) I put back the old
`Sync skipped: cool-down after a rate limit` string in `SyncNowButton.tsx`. I expected the CoolingDown case to go red,
and it did: "says why a 202 skipped run did not start (CoolingDown)" failed (1 failed, 10 passed). After restoring all
three files, both test files gave 50 passed and `git status --porcelain` printed nothing.
### Findings
none
### Done-when
- New vitest cases fail at BASE and pass after — met. Mutation (1) stands in for BASE behaviour and turns the cool-down
  case red. The test asserts the Blocked error (pill title and sheet), `stats_and_body: 1 failed`, the cool-down end
  `Garmin calls paused until 2026-12-09 06:30 PST`, and the `Latest attempt` line. The case "shows a plain newest run
  as it is, without a skipped-attempt line" locks the plain-run path. At HEAD, `npx vitest run` on both files gave 50
  passed.
- `git grep -n 'cool-down after a rate limit' -- src/Autonomics/ClientApp/src` — met: no output, exit 1.
- `make check` GREEN — met: I re-ran it in the lane, exit 0, `check: GREEN`.
- Scope — met: `git diff 0959bd12 HEAD --stat` lists only the four Touch files. No other shell file, C# file or
  `deploy/` file changed. No images were added.
- Backend semantics checked: `SyncService.PrepareAsync` skips every run while the last stop is under 30 minutes old.
  `SyncRunStore.StartsCoolDown` sets `CoolDownUntil` only on failed RateLimited, Blocked or Outage runs. So the first
  run that is not a cool-down skip and has `coolDownUntil` set is the cause, and no newer real run can sit between
  that cause and the skip.
### Observations
- The sheet row reads `Skipped at …: Skipped: Garmin calls are paused…`, which repeats "Skipped".
- The pill shows the cause's error only in its title; the failed steps and the cool-down end appear only in the
  sheet. This matches how a plain failed run already shows. I read the brief's "status line and the sheet" as the two
  together.
- `SyncNowButton` keeps its own `syncRunsQuery(1)`, so the page now fetches both `limit=1` and `limit=5`. This is
  harmless.
### Not reviewed
none

## Round 2 — 5faa0513 (re-check of round 1 after the rebase and the fixture commit)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I made three Edit-tool mutations at 5faa0513 in `worktrees/falsify-M2.30` and restored the file after
each. (1) I deleted the new `sync/runs` `{ limit: 5 }` route from `visual/fixtures/routes.ts`. I expected
`visual/fixtures/fixtures.test.ts` to go red, and it did: "sync-failed answers a blocked run…" failed with
`UnmappedRequestError: No fixture answers GET …/sync/runs?limit=5` (1 failed, 19 passed). (2) I made the limit=5 route
always answer `syncRuns`. I expected the sync-failed equality assertion to fail, and it did (1 failed, 19 passed).
(3) I re-applied the round 1 `pickShownRun` mutation on the rebased code. I expected the cool-down case to go red, and
it did (1 failed, 38 passed). After restoring, the fixtures, StatusBar and SyncNowButton tests gave 70 passed, and
`git status --porcelain` printed nothing.
### Findings
none
### Done-when
- Rebase — the code is unchanged. `git patch-id` gives the same id (`68d690e5…`) for d76bf6b7 and e1168fb.
  `git diff 8b07a72c HEAD --stat` lists the four original Touch files plus the three fixture files that amendment
  0f879e7f added.
- New vitest cases fail at BASE and pass after — met, and mutation (3) shows it again at the new HEAD.
- `git grep -n 'cool-down after a rate limit' -- src/Autonomics/ClientApp/src` — met: no output, exit 1.
- `make check` GREEN — met: I re-ran it in the lane at 5faa0513, exit 0.
- Visual baselines — the diff since 8b07a72c contains no PNG. I did not re-run `make visual`; the implementer reports
  72 passed and a clean tree. Images opened: none, because none were added.
- Amendment scope — met. `shell.ts` changes only doc comments. The limit=5 route returns the same bodies as limit=1,
  with no CoolingDown skip added.
### Observations
- `fixtures.test.ts` now uses `limit=2` as the unmapped example. This is fine.
### Not reviewed
- `make visual` itself (heavy; the implementer ran it)
