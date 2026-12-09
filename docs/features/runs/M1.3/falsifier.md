# M1.3 — falsifier

## Round 1 — ffb09e4 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** In a throwaway worktree at ffb09e4 I added a component test that upserts one extra
`training_readiness` day with `recoveryTime: 60000` (1000.0 h, outside `numeric(4,1)`) and POSTs `{}`. I expected
that day's `recovery_time_h` to be null, as ANALYTICS.md:40-41 (written in 8dddec1) promises for out-of-range values.
Instead the whole run fails: `Npgsql.PostgresException 22003: numeric field overflow` in `SaveChangesAsync`, HTTP 500,
and no row is written for any day (the rollback is safe, but nothing is rebuilt). In the same run a POST with no body
and no Content-Type gave 200 `{"dailyWellnessRows":3}`, and the 11 existing reprocess tests passed. I also mutated the
projector's device merge across the two training-status maps: `known.Flagged || flagged` -> `flagged`, and
`Later(known.CalendarDate, calendarDate)` -> `calendarDate`. All 39 analytics tests stayed green for both mutants (see
Observations). Removing the readiness object branch made
`ProjectShouldAcceptAReadinessObjectAndAnEntryWithoutATimestamp` fail, as it should.

### Findings
1. One out-of-range value breaks the whole reprocess, against the doc's own rule. `JsonPath.Integer` returns null when a
   value is outside `int`, but `RecoveryTimeH`, `Vo2Max` and `FitnessAge` go into `numeric(4,1)` columns with no range
   guard (DailyWellnessProjector.cs, the `RecoveryTimeH`, `Vo2Max` and `FitnessAge` lines). Any rounded value with
   |x| >= 1000 makes `SaveChangesAsync` throw, so the endpoint returns 500 for every range that contains that day.
   Raw data is immutable and M2 sync will reuse the same projection, so a single bad payload blocks reprocessing until
   that payload is fetched again. ANALYTICS.md:40-41 says "a value of the wrong JSON kind or out of range is `null`".
   To reproduce: a component test that upserts `training_readiness`
   `[{"timestamp":"2026-03-04T07:00:00.0","recoveryTime":60000}]` and POSTs `{}` gets 500 with
   `22003 numeric field overflow`. Smallest fix: in the projector, map a rounded value with |x| >= 1000 to null for
   the three `numeric(4,1)` columns (one helper). Add a projector unit test (60000 min -> null, vo2 1000 -> null) and
   optionally the component case above.

### Done-when
- Curl returns N, `daily_wellness` holds N rows, all version 1: met (re-checked read-only on the Rancher Desktop DB).
  The distinct raw dates over the 14 endpoints = 3438; `daily_wellness` = 3438 rows, 3438 with version 1; a full
  outer join of raw dates and rows finds 0 mismatches; one `projected_at`. The curl output itself is from the claim:
  I did not start the app.
- Recovery mismatch query = 0 and the md5 is unchanged after a second POST: the brief's query (`payload->0`) gives 0.
  A stricter version that uses the entry with the newest `timestamp` also gives 0, and 0 days have a null
  `recovery_time_h` while raw has a value. Further spot checks: resting HR raw vs projected 0 mismatches; the flagged
  `primaryTrainingDevice` id differs from `training_device_id` on 0 days. The second-POST md5 comes from the claim and
  from `ReprocessTwiceShouldGiveIdenticalRowsAsync` (green in my run). I did not re-POST against the cluster.
- Red-on-Base component tests (named tests, FakeTimeProvider, real Postgres, 400 problem+json, empty body / `{}`, 503):
  met. All 11 run green in my worktree. The brief's single invalid-request test is split into reject and empty-body
  theories, which covers the same ground. The red state comes from the claim (404 at 28d787c).
- `DailyWellnessProjectorTests` cases, entity copy by reflection, `SchemaMappingTests` lists `daily_wellness`, wire
  contract on both sides: met (39 analytics tests green; the listed cases are present).
- `make check` then `make check-task`: the implementer runs these after the stamp (not my gate).
- D1 A (flag, else latest `calendarDate`, else smallest id; key order ignored) and D2 A (JSON body, typed DTO): met.
  C# models, `wireContract.json` and `types.ts` agree. The EF column types match the migration (`numeric(4,1)` x3,
  `numeric`, `text[]`, `bigint`, `timestamptz`). Raw tables are only read (`AsNoTracking`). POC defects not ported:
  no `date.today()`, 0 stays 0, a day exists when any of the 14 endpoints has data, and a range is replaced rather
  than skipped.

### Observations
- Test gap, not blocking: how a device's flag and `calendarDate` combine across the two training-status maps is not
  pinned. Both mutants named in the Experiment survive because every test fixture puts the same flag and date in both
  maps. The archive cannot reach this case (at most one device per map, shared keys). One test with the flag only in
  the load map and another device dated later only in the status map would pin it.
- `ReprocessRequest` in `types.ts` makes `from`, `to` and `scope` required-but-nullable, although the body allows each
  to be absent. This is consistent with the generator's convention for nullable members.
- Out of scope: the working tree has an uncommitted change to `docs/features/briefs/M0.3.md`.
- Environment note: a worktree under `/tmp` (a symlink to `/private/tmp`) restores with no project references and
  ignores `.editorconfig`. Using the `/private/tmp/...` path fixes it. This is not a repo defect.

### Not reviewed
- Did not start the app or re-POST against the cluster DB: the idempotence md5 on real data comes from the claim.
- Did not re-check the vitest suite or `wireContract.test.ts` changes beyond the diff.
- Did not re-run the implementer's 37 mutants.

## Round 2 — a088ec8 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran the round 1 experiment at a088ec8 in a throwaway worktree. The component test adds a
`training_readiness` day with `recoveryTime: 60000` and POSTs `{}`. I expected 200, 4 rows, and that day's
`recovery_time_h` null with `readiness_score` 50. That is what happened. The test passed alongside the 10 existing
reprocess tests, where round 1 got 500 with `22003 numeric field overflow`. I then mutated the targets of the new
tests:
- `OneDecimal` without its guard (`return rounded;`) makes `ProjectShouldNullAValueTheNumeric41ColumnsCannotHold`
  fail.
- `<` changed to `<=` makes the same test fail.
- `known.Flagged || flagged` -> `flagged` makes `ProjectShouldCombineTheFlagAndDateOfBothMapsPerDevice` fail.
- `Later(known.CalendarDate, calendarDate)` -> `calendarDate` survives: all 41 analytics tests pass. This is
  non-blocking (see Observations).

### Findings
none (round 1 finding 1 is fixed and the fix is pinned)

### Done-when
- Every item is unchanged since round 1 and met. Only the projector's `numeric(4,1)` rounding changed. The archive's
  maximums are 89.0 / 54.4 / 36.6, far below the 1000 bound, so the cluster row counts and the mismatch query are
  unaffected.

### Observations
- The `dates` case of `ProjectShouldCombineTheFlagAndDateOfBothMapsPerDevice` cannot fail. Without the date merge,
  devices 10 and 20 both end up dated 2026-01-01, and the smallest-id tie-break picks 10 anyway. Making the device
  with the later load-map date the larger id (swap 10 and 20 in that case and expect 20) would pin the `Later` merge.
  This is the round 1 observation, still informational.

### Not reviewed
- Same as round 1: no re-POST against the cluster DB, and the vitest suite was not re-run.
