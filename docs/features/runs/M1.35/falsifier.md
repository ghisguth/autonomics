# M1.35 — falsifier

## Round 1 — 5624cc7a (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In worktree `falsify-M1.35` at 5624cc7a I ran three mutations of my own, not the implementer's.
(1) `ReplaceHrZoneProfileAsync` kept only `MaxHrBpm` and `Note`, so floors and method stayed stale. I expected the
PUT test and the reprocess test to go red, and they did: `PutHrZonesShouldReplaceTheProfileKeepingItsIdAsync` and
`ReprocessComponentTests.ReplacedProfileShouldChangeZoneSecondsOnReprocessAsync` failed (2 of 34). (2) The 23505
catch filter matched `ForeignKeyViolation` instead of `UniqueViolation`. I expected the race test to go red, and it
did: `PostHrZonesRacingForTheSameFreeValidFromShouldConflictNotFailAsync` failed (1 of 33). (3) I added Decision 1
option (b), which refuses a date strictly between two profiles. I expected the between case to go red, and it did:
`PostHrZonesBeforeBetweenOrAfterShouldBeCreatedAsync` failed for `2018-06-01` and `2019-01-01` (2 of 33). The
unmutated baseline was 34/34 green, and the Seeder component suite was 82/82 green.
### Findings
none
### Done-when
- POST before the oldest gives 201; POST on an equal date gives 409 with a title that names PUT. Met:
  `PostHrZonesBeforeTheOldestShouldBeCreatedAsync` and the between/after theory run on Postgres, and
  `PostHrZonesOnAnExistingValidFromShouldConflictAndNameTheReplaceRouteAsync` asserts `ShouldContain("PUT")`. The
  23505 race maps to null, which the controller turns into 409, and mutation 2 shows this is pinned.
- PUT gives 200 with the same id, 404, 400 when the dates differ, 400 ValidationProblem for a bad route date, and 503.
  Met: there is one test for each case. The id is kept and the fields are replaced (mutation 1 is red). The bad route
  date gives `errors.validFrom` (theory over `not-a-date`, `2017-13-01`, `20170101`). The 503 test relies on the
  factory now removing `ISettingsStore`, which matches production: `StorageServiceCollectionExtensions.cs:69`
  registers it only when a database is configured.
- The affected range is documented in API.md. Met: from = validFrom, to = the next newer profile's validFrom minus one
  day (after the write), or open; DATA-MODEL.md says the same.
- db-sync then db-seed prints Unchanged, and a stale file refuses with "make db-sync". Met:
  `SyncThenSeedAfterAReplacedProfileShouldLeaveItUnchangedAsync` checks the stale refusal (exit 1, message, "Nothing
  was written."), then sync `[2,1,1]`, then seed `[2,0,0,0,2,2]`. It passed in my run.
- The named red tests exist. Met. The Postgres fixture is used for the insert and replace tests, as Amendment 1 asks.
  No ClientApp file was touched (`git diff --stat`).
- API.md, DATA-MODEL.md section 5 and DATA.md are updated in the same commits as the behaviour. Met (docs commit
  b9aa861; DATA.md is in the seeder commit).
- `make check` then `make check-task`: the claim says `make check` is green. `check-task` runs after this round (not my
  job).
### Observations
- The brief names the seeder round-trip test as part of the Seeder `SettingsComponentTests`. It lives in
  `SyncComponentTests` instead, which is the right home because it drives `sync`.
- The old 409 theory case for `2016-12-31` now gives 201, as disclosed. It is covered by the new tests, not silently
  dropped.
- `TryParseExact("yyyy-MM-dd")` is strict, as the brief asks. The PUT body/route mismatch is checked only after the
  body validates, so an invalid body with a different date reports only the body errors. That is acceptable.
### Not reviewed
- I did not rerun `make check`. I did not run the full component suite beyond the `*HrZones*` and reprocess filters.
