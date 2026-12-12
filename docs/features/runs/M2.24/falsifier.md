# M2.24 — falsifier

## Round 1 — abba7f7d (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In `falsify-M2.24` I replaced `entity.Source == _source` in `SyncRunStore.StartsCoolDown` with an
always-true clause (`_source.Length >= 0`). I expected `EveryRunShouldCarryItsWindowFailedEndpointsAndCoolDownAsync`
to go red, because the brief says the test is there to catch drift from `GetLastStopAsync`. All 8
`SyncRunsComponentTests` stayed green. I also replaced the status clause with `entity.Status.Length > 0`: still 8
green. Removing the ordinal `OrderBy` from `ParseFailedEndpoints` turned the test red (line 157), so that claim
holds. In `StatusBar.tsx`, rendering `e.section` instead of `e.name` and dropping the `!running` guard on Stored
turned 2 vitest cases red, so those claims hold too.

### Findings
1. The source clause of the cool-down twin is not covered by any test, and it does matter in practice.
   `RecentAsync` lists rows from every source. `sync` and `mock` rows share one database locally (that is why
   `make mock-clean` exists). So deleting the clause would put a cool-down on another source's RateLimited row
   that `GetLastStopAsync` ignores, and nothing would go red. — mutation above, then run:
   ```
   dotnet test --project src/Autonomics.ComponentTests --no-build -- --filter-class "*SyncRunsComponentTests"
   ```
   Smallest fix: in the same test, seed a `RateLimited at …` failed run under another source. Use a second
   `SyncRunStore` built with `Options.Create(new SyncSourceOptions { Source = "mock" })`, or insert straight
   through the context. Assert that its `coolDownUntil` is null and that `GetLastStopAsync` did not move, using the
   existing `FinishAsync` bookkeeping. Optionally, seed a partial or skipped run whose error starts with
   `RateLimited` so the status clause gets a test too.

### Done-when
- DTO fields and `SyncFailedEndpointDto` match the spec (defaults, types). C#, `types.ts`, `wireContract.json` and
  `wireContract.test.ts` changed together in 7c84e3e. Met. `WireContractTests` passed (4 with the cool-down test).
- ToDto: FailedEndpoints keeps only failed > 0, sorted daily, profile, activities and then ordinal by name. The
  activities section becomes one entry. `{}`, a missing section or a wrong shape gives `[]` (the test seeds
  `{"daily":[],"activities":"x"}`). Malformed JSON cannot reach this code because jsonb rejects it, and the catch
  covers it anyway. CoolDownUntil uses the shared constants. Met (with the test gap in finding 1).
- Component test: partial, Blocked, RateLimited, ServerError and succeeded runs are all seeded. The ServerError
  run's null is asserted, and picked-vs-coolDown is checked for each row. Met. I ran it: 8 passed.
- Unit test `SyncRunStore.CoolDown.ShouldBe(SyncService.CoolDown)`: present and passes. Met.
- SPA sheet: a `Dialog.Trigger` named by the full text, the title "Last sync", every row the brief lists, the
  "(over)" suffix, a running run showing only start and window, and no extra fetch (test at line 252). Met.
  vitest over `src/shell src/api visual/fixtures`: 242 passed.
- `describeSyncError` table covers every listed kind, all 8 `GarminFetchFailure` names, the partial form and
  unknown kinds. Met.
- `StatusBar.test.tsx`: tooltip tests kept, the pill is a button, partial and failed runs open the sheet, Escape
  closes it and gives focus back. Met.
- Visual: `git diff d2c1680f --name-status -- '*.png'` shows only the 2 added `interactions.spec.ts` baselines and
  no page PNG modified. They were accepted in their own commit, d9b43d2. I opened both: the header row and the pill
  look unchanged and the sheet shows every section. Met. The report still needs its `## Visual baselines` list.
- API.md lists the new fields plus the sentence that failures are not stored one by one. Met.
- `make check` was claimed green and `make check-task` is left to main after `make land`. Not re-run by me.
- Scope: nothing changed under `Sync/`, `deploy/`, `db/migrations` or `SyncController`, and no write method or
  query changed. Out of the touch list: `api/client.test.ts`, `shell/syncPolling.test.ts`,
  `shell/testFixtures.ts` and `visual/fixtures/fixtures.test.ts`. These are fixture literals the new required TS
  fields force, plus one fixture test. That is acceptable.

### Observations
- The `sync-failed` fixture shows a state the server never produces. It is a partial run whose first failure is
  `Blocked`, which per GARMIN.md always stops the run as failed, and it has `coolDownUntil` set, which `ToDto`
  never sets on a partial run. The baseline therefore shows "Garmin calls paused" under a partial status. The same
  goes for the vitest row "1 failure; first: Blocked …", which says calls stop for 30 minutes. A `Transport` first
  failure, with no cool-down on the partial run, would be faithful. Showing the cool-down row would then need a
  second failed-run shot, or that row stays covered by vitest only.
- The fixture dates disagree with each other: it started 2026-11-18 but its window is Dec 3 – Dec 9.
- Section order daily-before-profile is untested: the profile entry in the seed has failed 0.
- On mobile the trigger is only about icon plus "11m" in size, well under a 44 px touch target. The brief asked
  for the footprint to stay the same, so this is noted only.

### Not reviewed
`make check` and `make visual` were not re-run. The C# duplicate-key `ArgumentException` path in `JsonObject` was
not tried, since jsonb removes duplicate keys.

## Round 2 — 9a84e3cb (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** At 9a84e3cb I re-applied both round-1 mutations in `falsify-M2.24`, one at a time. First I replaced
`entity.Source == _source` with `_source.Length >= 0`. I expected red, and
`EveryRunShouldCarryItsWindowFailedEndpointsAndCoolDownAsync` failed on `json[mock.Id]["coolDownUntil"]`. Then I
replaced the status clause with `entity.Status.Length > 0`. I expected red, and it failed on the picked-vs-coolDown
loop (the partial `RateLimited` row). With the code unmutated: 8 passed.

### Findings
none

### Done-when
- Round 1 finding 1 (source and status clauses had no test): fixed in 5d6423a. The test now seeds a mock-source
  failed `RateLimited` run through a second `SyncRunStore`. It asserts `GetLastStopAsync` is unchanged and that the
  mock row's `coolDownUntil` is null. It also seeds a partial run with a `RateLimited` error, which must not be picked
  and has a null `coolDownUntil`. Both mutations above now go red.
- Visual: `git diff d2c1680f --name-status -- '*.png'` still shows only the 2 added `interactions.spec.ts`
  baselines. The re-accept is in its own commit, 9a84e3c, and holds only those 2 PNGs. I opened both. The sheet
  shows a failed Blocked run: window Nov 12 – Nov 18, no resume row, and a cool-down 30 min after the finish. That
  is a state the server produces. The header pill is unchanged in size and position.
- vitest over `src/shell visual/fixtures`: 156 passed (this includes the updated scenario test).
- All other items are unchanged since round 1 and stay met. `make check-task` is left to main after `make land`.

### Observations
- The "Next run resumes from" row is no longer in any baseline. Vitest still covers it ("opens the last sync of a
  partial run").

### Not reviewed
`make check` and `make visual` were not re-run by me.
