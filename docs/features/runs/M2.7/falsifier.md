# M2.7 — falsifier

## Round 1 — 5b4dc20 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In the worktree `/tmp/autonomics/Autonomics/worktrees/falsify` at 5b4dc20 I applied one mutation at a
time and ran the 29 `*Sync*` component tests after each. I expected every mutation of a rule the brief spells out to
turn a test red. Three survived: (a) ProjectionFailed is never set, (b) the run error records `ex.Message` instead of
the type name, (c) the existing-blob reuse is ignored (it downloads again). A fourth survivor, (d) a failed activities
page `break`s instead of `return`ing, also passed 29/29. The late-Denied `auth_status` mutation went red
(`OpenDeniedShouldSkipAsync`), as it should.

### Findings
1. A projection exception does not fail the run, and no test shows it (brief §7: "A projection exception fails the run
   (`ProjectionFailed`)"; amendment: "on cancel, `Cancelled` stays and the Warning names the projection failure").
   Mutating `outcome.Fail("ProjectionFailed")` in `SyncService.RunAsync` to a no-op left 29/29 green.
   Smallest fix: a component test that swaps in a projection or `ReprocessService` dependency that throws, then
   asserts `failed`/`ProjectionFailed` with the raw rows kept. Optionally a second test for the cancel path, asserting
   that `Cancelled` stays the error.
2. The rule "`error` = the type name only, never `ex.Message`" (brief §6) has no proof. Changing
   `outcome.Fail(ex.GetType().Name)` to `outcome.Fail(ex.Message)` left 29/29 green, because no test reaches the
   exception path. Smallest fix: make a store or the session throw an exception whose message holds a sentinel, then
   assert `error` == the type name and that the sentinel is not in `error` or the logs. It fits next to
   `NoBodyOrSecretShouldReachLogsOrSyncRuns`.
3. The rule "If a blob row already exists (a crash between the two writes), reuse it without downloading" (brief §5)
   has no proof. Changing `if (sha is null)` to `if (sha is null || id > 0)` in `SyncRunner.StoreNewAsync` left 29/29
   green. Smallest fix: seed an `activity_fit_blobs` row for an unknown listed id, then assert there was no
   `download <id>` request and the raw `fit_sha256` equals the seeded sha.
4. The ordering trap on a failed activities page (`SyncRunner.RunActivitiesAsync`) has no proof. The `return` after a
   failed page keeps page 0's new activities from being stored when page 1 fails. Otherwise the next run stops after
   page 0, because it now holds known ids, and page 1's activities are lost for good. That is the brief's "storing
   newest first loses activities after a mid-run stop". Changing that `return` to `break` left 29/29 green.
   Smallest fix: a test where page 0 is a full page of 100 unknown ids and page 1 returns `Failed`. Assert that no raw
   row was added, and that the next run stores all of them.

The code is right on all four points as written; only the proof is missing.

### Done-when
- Failing-example grep: met. `git grep -n -E "ISyncService|SyncWindow|'partial'" -- src db | wc -l` gives 37 (it was
  exit 1 at base).
- SyncWindowTests cover the 7 cases: met. The 7 cases plus `DayOf` are present. In the worktree,
  `Autonomics.Tests --filter-namespace Autonomics.Tests.Sync` gives 11/11 passed.
- SyncComponentTests: met. All 18 named tests are present (with the `Async` suffix), plus paging, partial-daily and
  open-failed tests. `--filter-class '*Sync*'` gives 29/29 passed at 5b4dc20.
- WireValues/SchemaMapping/WireContract/vitest StatusBar partial and `SyncServiceShouldBeOneInstance`: present.
  `SyncServiceShouldBeOneInstance` passed. I did not re-run the vitest or SchemaMapping suites; the
  implementer's make check covers the SPA type check.
- `git diff --name-only BASE..` has nothing under `deploy/` or `tools/` and no controller: met. The grep printed
  nothing (exit 1).
- `make check` then `make check-task`: still open. check-task runs after this verdict, as the workflow says.
- No new suppressions: none found. There is no diff to `.editorconfig` or `tools/check.toml`, and no `#pragma`,
  `SuppressMessage` or `NoWarn` in the changed files.

### Observations
- Deviation (1), `SyncShutdownService`, is justified: the factory keeps only that hosted service, and only with a
  database. I accept deviations (2) to (5).
- The old start day in an edit's projection range cannot be told apart in behaviour today. With the edit range
  mutated to drop `previous`, the tests stayed green. `ActivityProjection` also deletes by the ids it rebuilds,
  so the old day's row goes anyway. The code follows the brief; no test is needed.
- Building in the worktree needs the `/private/tmp/...` path. Through the `/tmp` symlink the `.editorconfig` sections do
  not match, which is the SA1633 the implementer saw.

### Not reviewed
The docs prose (GARMIN.md, DATA-MODEL.md, ARCHITECTURE.md), `SyncHarness` and the fakes, beyond what the tests use.
I did not run the vitest suite.

## Round 2 — df2a0fc (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the worktree at df2a0fc I re-applied each round-1 surviving mutation, one at a time, and ran the 33
`*Sync*` component tests. Each now turns exactly one new test red:
(a) `outcome.Fail("ProjectionFailed")` made a no-op makes
`ProjectionFailureShouldFailTheRunAndKeepTheRawRowsAsync` fail.
(b) `ex.GetType().Name` changed to `ex.Message` makes `ExceptionShouldRecordOnlyItsTypeNameAsync` fail.
(c) `if (sha is null || id > 0)` (download again) makes `ExistingBlobShouldBeReusedWithoutADownloadAsync` fail.
(d) `return` changed to `break` after a failed page makes `FailedActivitiesPageShouldStoreNothingAsync` fail.
Without mutations the suite is 33/33 green.
### Findings
none
### Done-when
- Unchanged since round 1. The fix commit touches only `src/Autonomics.ComponentTests/` (four tests and a `Page` hook
  in the fake), and no production code. `make check-task` is still to be run by the implementer.
### Observations
- `FailedActivitiesPageShouldStoreNothingAsync` does not run a second time to show that the next run stores all 100.
  The halt is proven by the zero-row assertion; the resume is covered by `FailedDownloadShouldHaltNewerActivitiesAsync`.
- The projection-failure test covers the normal path only, not the amendment's cancel path (where `Cancelled` stays
  the error). That is informational: `Outcome.Fail` keeps the first reason by construction.
### Not reviewed
The same as round 1: the docs prose and the vitest suite.
