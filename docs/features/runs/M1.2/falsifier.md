# M1.2 — falsifier

## Round 1 — abc55ee3ebfd08778e2eabb0ab13da1566234b65 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** I added a throwaway component test in my worktree that sends malformed bodies the validator does not
anticipate. I expected 400 problem+json for each, as the brief asks for `namePattern` ("a 400, never a 500"). Three of
them failed. (a) POST hr-zones with `"method": 7` throws `ArgumentOutOfRangeException` from `HrZones.Floors`, and with
five floors given it throws `KeyNotFoundException` from `WireValues.ToText`, so both are 500s. (b) PUT
`{"runClassification":{"rules":[null]}}` throws `NullReferenceException` in `SettingsValidator.ValidateRule`, a 500.
(c) PUT a rule with `"workoutType": 99` returns 200, and the value is stored and returned on GET as the number `99`,
outside the `WorkoutType` wire union. The null-section bodies (`throttle: null`, `rules: null`, body `null`) do return
400. Second experiment: I changed the validator's `floors[^1] > request.MaxHrBpm` to `>=` (it then rejects
z5 == max, which the contract and the DB CHECK allow). All 31 SettingsComponentTests stayed green.
### Findings
1. Integer enum values are accepted. `JsonStringEnumConverter` allows integer values by default, so an undefined
   `HrZoneMethod` reaches `HrZones.Floors` and `WireValues.ToText` and causes a 500, and an undefined `WorkoutType` is
   persisted into `app_settings.run_classification` and served back as a bare number. Later readers (M1.7, M1.13 and the
   TS `WorkoutType` union) cannot handle that. Shown by a probe test POSTing
   `{"validFrom":"2017-01-01","method":7,"maxHrBpm":190,"restingHrBpm":50}` and PUTting
   `{"runClassification":{"rules":[{"name":"a","workoutType":99}]}}`. Smallest fix: in `SettingsValidator`, reject
   `!Enum.IsDefined(request.Method)` and `!Enum.IsDefined(rule.WorkoutType)` with 400 (or turn off integer values on
   the converters). Add both cases to the two Reject theories.
2. A null rule element returns 500. PUT `{"runClassification":{"rules":[null]}}` throws NRE in `ValidateRule`.
   Smallest fix: answer 400 for a null rule (`rules[i]` is null) and add the case to
   `PutSettingsShouldRejectInvalidBodies`.
3. (tests) The boundary z5Floor == maxHrBpm, which the contract and the DB CHECK accept, is never exercised, so
   tightening `>` to `>=` survives. Smallest fix: one accepted POST with given floors whose z5 equals `maxHrBpm`.
### Done-when
- SettingsComponentTests: met. `dotnet test src/Autonomics.ComponentTests --filter-class '*SettingsComponentTests'`
  gives 31 total, 0 failed. I did not reproduce red at base (taken from the claim: 404).
- HrZonesTests: met. `dotnet test src/Autonomics.Analytics.Tests` gives 12 total, 0 failed. Floors 95/114/133/152/171
  and 120/134/148/162/176 match the code by hand.
- SchemaMappingTests + WireContractTests: met. Filtering both classes gives 7 total, 0 failed.
- ClientApp: met. `npm run typecheck` exits 0, and `npm test` passes 16/16 in 2 files.
- `git grep -n -w 185 -- db src`: met (no output, exit 1). The migration seeds only `'{}'` sections, and the fixtures
  use 190/50/70/80/55.
- DATA-MODEL.md §5 and API.md say the tables and routes exist and carry the rules: met (diff read).
- make check / check-task / batch gate: not mine to run.
### Observations
- Outside my worktree's control: in a fresh worktree under /tmp, analyzers reported SA1633/CS1591 and a clean build of
  ComponentTests wrote a deps.json without Npgsql.EntityFrameworkCore/EF Relational. Pre-existing ApiComponentTests
  failed the same way, so this is environmental or pre-existing and not caused by M1.2. I worked around it by copying
  the
  main tree's deps.json and dlls. The implementer saw the same symptom.
- PUT returns 200 with the stored body, not 204. This is consistent with API.md as now written.
- A concurrent POST with an equal `validFrom` would reach the UNIQUE index and cause a 500 (DbUpdateException) instead
  of
  a 409. With a single user this is unlikely. Informational only.
### Not reviewed
I did not re-run the implementer's mutation list (I accepted it as claimed). I also did not check the Postgres-side
CHECK/UNIQUE or the seed row against a real database (the batch gate covers them).

## Round 2 — bc96382964f92e291c98f49faee238527a0a15ef (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran the round-1 probe test at bc96382. Every malformed body now gets a 400 problem+json and
nothing is stored: method 7 with or without floors gives `method`, `rules:[null]` gives
`runClassification.rules[0]`, and
workoutType 99 gives `rules[0].workoutType`. I then made four mutations in my worktree, one at a time, restoring the
file after each. (A) I changed `floors[^1] > request.MaxHrBpm` to `>=`, and
PostHrZonesShouldAcceptTheTopFloorEqualToTheMaximumAsync went red. (B) I replaced the `Enum.IsDefined(request.Method)`
guard with false, and the numericMethod and numericMethodWithFloors cases went red. (C) I replaced the
`Enum.IsDefined(rule.WorkoutType)` guard with false, and workoutTypeNumber went red. (D) I disabled the null-rule
check, and nullRule went red. Every new test fails without its fix.
### Findings
none
### Done-when
- SettingsComponentTests: met. Main tree run of the SettingsComponentTests class gives 36 total, 0 failed, exit 0.
- `git grep -n -w 185 -- db src`: met (no output, exit 1).
- The other items are unchanged since round 1 (only SettingsValidator.cs and SettingsComponentTests.cs changed):
  still met as recorded there. make check-task and the batch gate are the implementer's to run.
### Observations
- API.md's "Settings contract" 400 list does not mention an unknown `method` or `workoutType` value or a null rule.
  This is informational only.
### Not reviewed
none
