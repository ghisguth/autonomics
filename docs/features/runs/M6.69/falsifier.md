# M6.69 — falsifier

## Round 1 — 5e9a6b81 (first pass)

**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I neutered each key line of the fix in my scratch worktree: restored `backfill ? null :` at
`SyncService.cs` Finish and dropped `BackfillResumeFrom` (IDE0051 fails the build while it is unused), dropped the
`!retried` once-only bound, added the 7-day `LeftOut` bound to the backfill hold, and replaced
`!knownIds.Contains(...)` with `knownIds.Count >= 0` at SyncRunner.cs:265; I expected each to turn its named test
red, and all four did. The two new tests at base d824b5a fail with `windows.Count should be 3 but was 2`, as claimed.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `backfill ? null :` at Finish, drop `BackfillResumeFrom`; heal test | fix: SyncService.cs:153 | caught: heal test red |
| E2 | drop `!retried &&` from the retry condition; give-up test | fix: SyncService.cs:368 | caught: red via 60 s timeout, loop never ends |
| E3 | add `day <= LeftOut(window.To)` to `BackfillResumeFrom`; heal test | fix: SyncService.cs:181 | caught: heal red, 12-01 above LeftOut 11-29 not held |
| E4 | `!knownIds.Contains(...)` → `knownIds.Count >= 0` at SyncRunner.cs:265 | fix: SyncRunner.cs:265 | caught: downloads 90000000021 then 90000000011, as claimed |
| E5 | base d824b5a plus only the two new tests; whole backfill class | Done-when 1 | caught: total 21, failed 2, succeeded 19, `windows.Count should be 3 but was 2` |
| E6 | the four Done-when test commands at HEAD | Done-when 2-5 | caught: green 21/21, 9/9, 86/86, 8/8 and 17/17 |
| E7 | read: resume day equals the chunk From | bug class: SyncService.cs retry window | equivalent: window refetched once, flag bounds it |
| E8 | read: partial with a resume day but zero stored | bug class: SyncService.cs CanChain | equivalent: loop guard ends job, as BackfillShouldStopWhenARunStoredNothingAsync pins |
| E9 | read: skipped retry prelude; `retried` across chunks | bug class: SyncService.cs:397-412 | equivalent: skip breaks, gate freed in finally; flag resets per iteration |
### Findings
none
### Outside the change
none
### Done-when
- Two named new tests red at base, green after — met: E5 and E6
- `'*SyncBackfillComponentTests*'` prints 21/21 — met: E6
- `'*SyncNowComponentTests*'` prints 9/9 — met: E6; the `passes-at-base:` marker is right,
  `SyncController.cs:111` already maps a skipped run to 202 and the change does not touch it
- `'*SyncComponentTests*'` green — met: E6 (86/86, the M6.27 cursor tests unchanged)
- `'*BackfillWindowTests*'` 8/8 and `'*SyncWindowTests*'` 17/17 — met: E6
- Falsifier experiments (a)-(d) — met: E1-E4 all caught, (d) with the exact claimed message
- SPA brief: none — met: no `ClientApp` file in the diff, no baseline changes, no images added since base
- `make check` then `make check-task` — not run by me per the falsifier rules; the claim reports `make check`
  green after each of the three commits
- Untouched-files list — met: the diff touches only the seven Scope files; `SyncRunStore.cs`, `BackfillWindow.cs`,
  `SyncRunner.cs` and `API.md` are absent, and `BackfillShouldGoOnAfterAFailedDownloadAndAFailedDayAsync` is unedited
### Observations
- Decision 4 deviation (the claim's "DEVIATION TO JUDGE"): the brief is self-contradictory here. Decision 4 says
  uncovered days also hold, but the GoOn test's day 2026-11-20 fails `Rejected` (so it is uncovered) and its
  `DBNull.Value` assertion is locked ("leave it green, do not edit it"). No implementation satisfies both. The
  RetryDays-only hold is the only reading consistent with the locked test, with the Goal ("a one-off 5xx or
  transport failure") and with How-the-fix-works ("hold every `RetryDay` of the window"). The deviation is disclosed
  prominently, so it is recorded here rather than as a finding; if the user wants Decision 4 honoured, the path is
  an Amendment to the locked test, not a silent edit.
- The second-chunk retry path has no test; `retried = retry is not null` resets each iteration, so every chunk gets
  its own single retry and a retry chunk is never retried again (read, E9).
- `_chunksStarted` counts the retry chunk as the brief's Known traps say; the 409 and pause tests use succeeded
  chunks only and stayed green inside the 21/21 run.
### Not reviewed
- `make check` and `make check-task` (not the falsifier's to run); suites beyond the named classes.