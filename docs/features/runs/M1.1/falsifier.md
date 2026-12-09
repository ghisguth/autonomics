# M1.1 — falsifier

## Round 1 — b1020c8 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** In the worktree I added `[JsonIgnore]` to `SyncRunDto.Error` and changed `DailyUpserts` to `int?`. I
expected the C# test to fail and the regenerated contract to drop `error`. The test failed, but only on `dailyUpserts`:
the temp file it wrote still had `"error": "string | null"`, so a property that MVC never serializes stays in the
contract.
Other experiments, all red as they should be: `[JsonPropertyName("added")]` on `ActivitiesAdded` (contract shows
`added`); the round trip of `cp` the temp file, then prettier, then the C# test (green) and vitest (1 failed); TS
`finishedAt?:` and `error: string` (tsc TS2322); swapping the `SYNC_TRIGGERS` order (vitest 1 failed); a new `Extra`
enum in the JSON (tsc TS2741 on `TS_ENUMS`).

### Findings
1. `[JsonIgnore]` is not honoured, though a Done-when item says it is. `JsonTypeInfo.Properties` keeps properties that
   are always ignored and sets their `Get` to null. `WireContractTests.BuildContract` lists every entry, so an ignored
   DTO property shows up in `wireContract.json` and in the TS interface as a field that is always on the wire. To see
   it, add `[System.Text.Json.Serialization.JsonIgnore]` above `public string? Error` in `SyncRunDto.cs`, run
   `dotnet test src/Autonomics.Tests --filter-class '*WireContractTests'`, and read
   `$TMPDIR/autonomics-tests/wireContract.json`: `error` is still there. Smallest fix: iterate
   `options.GetTypeInfo(type).Properties.Where(p => p.Get is not null)`. I checked this in the worktree: `error` drops
   out and `added` (`JsonPropertyName`) stays. If cheap, add a test for it, for example a private nested model type
   with `[JsonIgnore]` passed through the same builder (it needs the builder to accept a type list).

### Done-when
- wireContract.json with sorted `enums` and `types`: met. The content matches the models, and prettier `--check` on
  `src/api` is clean.
- C# `WireContractShouldMatchTheModels`: semantic comparison, temp file, `cp` plus `make format` message: met.
  `ToJsonString` on both sides keeps key order, and the round trip works.
- Names from MVC `JsonOptions` and `GetTypeInfo(...).Properties`, honouring `[JsonPropertyName]` and `[JsonIgnore]`:
  NOT met for `[JsonIgnore]` (finding 1). Met for `[JsonPropertyName]`.
- Non-vacuous reflection test: met (`ReflectionShouldFindTheKnownModels`).
- types.ts runtime arrays, derived types, `StatusResponse` and `SyncRunDto` interfaces, new header: met.
- wireContract.test.ts with the enum map and `Descriptor`/`WireType`: met. tsc catches a wrong type, an optional field
  or a missing contract key; vitest catches order and value drift.
- Hand mutation proof: reproduced in kind (C# model change fails the C# test; TS edits fail tsc; JSON edits fail both).
- API.md rule 2: met.
- `make check` / `make check-task`: not re-run by me (the implementer's gate). `npm run typecheck` exit 0, vitest
  `src/api` 5 passed, C# 2 passed at HEAD.

### Observations
- `WireName` maps any generic `IEnumerable` to `T[]`, so a `Dictionary<K,V>` would come out as `K[]`, which is wrong.
  No DTO has one today; a later task that adds one should map it explicitly.
- `[JsonIgnore(Condition = WhenWritingNull)]` would make a field optional on the wire, which the contract cannot
  express. That is out of scope today.
- The TS `BaseWireType` also maps a narrower literal type (for example a field typed `"reachable"`) to
  `"DependencyStatus"`. This is harmless.

### Not reviewed
I did not run `make check` or `make check-task`. `App.test.tsx` compiling is covered only by `npm run typecheck`
passing.

## Round 2 — ae103af (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the worktree I changed the `WireProperties` filter to `Where(p => true)`. I expected the new test to
go red. `WirePropertiesShouldHonourIgnoreAndRename` failed with `["kept", "hidden", "added"]` (1 failed, 2 passed).
I also replayed the round 1 experiment (`[JsonIgnore]` on `SyncRunDto.Error`). The contract test now fails, and the
temp `wireContract.json` has no `"error"` key (count 0). Restored to HEAD, all 3 tests pass.

### Findings
none

### Done-when
- Names from MVC `JsonOptions` and `GetTypeInfo(...).Properties`, honouring `[JsonPropertyName]` and `[JsonIgnore]`:
  now met. The fix is commit 958dd3e, and the new `Sample` test fails without the filter.
- The other items are unchanged since round 1 and were met there. Commit 958dd3e touches only `WireContractTests.cs`.
  The private nested `Sample` is not an exported type, so it stays out of the contract: the contract test passes at
  HEAD.
- `make check` / `make check-task`: the implementer's gate, not re-run by me.

### Observations
The round 1 observations still hold (a dictionary comes out as an array; a "skip when null" ignore can't be expressed).
They are informational.

### Not reviewed
none
