# M2.10 — falsifier

## Round 1 — 3add039 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** In the worktree `/tmp/autonomics/Autonomics/worktrees/falsify` (HEAD cd4d225) I made two changes.
(C) I put the inner cause back into the messages: `cannot be decoded: {ex.Message}` in `ActivityProjection` and
`cannot be parsed: {ex.Message}` in `BodyMeasurementProjection`. (D) I widened the controller's
`catch (ProjectionIntegrityException)` to `catch (InvalidOperationException)`. Then I ran ReprocessComponentTests,
ActivitiesComponentTests, BodyMeasurementsComponentTests and SyncComponentTests. I expected the integrity tests to go
red on the leaked driver/parser text, and some test to go red on the widened catch. Result: 80/80 passed. Both
mutations survive. (Note: a build from the `/tmp` path fails on SA1633/SA1413 because the editorconfig path does not
match through the `/tmp` symlink; build from `/private/tmp/...`.)

### Findings
1. The Done-when says the `detail` names the id only, "no file content, no inner Npgsql or EF message", and the claim
   says "inner cause text no longer in the message". No test proves it. Putting `{ex.Message}` back into both
   projection messages, where a `FitIndexCsvException` or `FitDecodeException` message can quote file content, leaves
   every test green. The tests only check `ShouldContain(id)`. — mutation C above, then
   `dotnet test` in `src/Autonomics.ComponentTests` with the filters for the Activities and Body classes
   → all pass. Smallest fix: in `ReprocessActivitiesShouldFailNamingTheActivityAndChangeNothingAsync` (corrupt-zip
   case) and `ReprocessBodyShouldFailAndChangeNothingWhenAStoredFileNoLongerParsesAsync`, assert the exact `detail`
   string (for example `ShouldBe($"The stored FIT file of activity {StrengthId} cannot be decoded.")`). Asserting only
   `ShouldNotContain(":")` or no inner text is weaker.
2. The Done-when says the controller "catches **only** `ProjectionIntegrityException` … any other exception still
   surfaces as an unhandled 500". No test proves it. Widening the catch to `InvalidOperationException`, which would
   turn every bug-class InvalidOperationException into a reported integrity problem, leaves every test green
   (mutation D). Smallest fix: add a component test that registers a projection throwing a plain
   `InvalidOperationException`, the same pattern as `ThrowingProjection` in `SyncComponentTests`. Assert that
   `POST /api/reprocess` does not answer `problem+json` with `type` `urn:autonomics:problem:reprocess-integrity`
   (under TestServer: `Should.ThrowAsync<InvalidOperationException>` on the post).

### Done-when
- Single transaction, one `projectedAt`, scope-order locks, one commit — met in code (`ReprocessService.cs` diff). The
  implementer's undo experiments cover the per-projection commit (rollback test) and the locks (collision and
  lock-order tests). "One projectedAt" is checked only under `FakeTimeProvider`, which never moves during a run, so
  reading the clock once per projection would also pass. See Observations.
- `ProjectionIntegrityException : InvalidOperationException`, and the controller catches only it and answers 500
  problem+json with this type, title and an id-only detail — the code is met; the proof is NOT met for "id only"
  (finding 1) and for "only" (finding 2).
- Factory `blobConnectionString` keeps real Npgsql `BlobDbContext` — met (factory diff; both new tests use
  `CreateBlobDatabaseAsync`).
- Full before/after and cross-scope rollback tests — met. The rollback test is red at base (`red.log`, 5 failed of 6).
  The wipe-and-rebuild test passes at base, and the implementer marked and explained that. The rollback test checks
  the snapshot of all four tables plus the unchanged `projected_at`, so body rows rolling back is covered.
- Real archive verification — met as logged (`archive-verify.log`): 3438/754/1493 rows, strength_sets 1259, identical
  md5 after a wipe, one `projected_at`, 81/77/67 s. "Zero Garmin calls" is stated but not shown in the log.
- API.md §5 atomicity and the 500 contract — met (`git diff c353948f..HEAD -- docs/architecture/API.md`).
- `make check` / `make check-task` — the implementer runs them after this verdict; I did not run them.

### Observations
- The comment in the `ReprocessController` catch says the inner cause "stays in the log of the unhandled path". On
  this path the exception is caught and never logged, so the decode or parse cause is lost to the operator. Consider
  `logger.LogWarning(ex, …)` there, or fix the comment.
- `SyncComponentTests.cs` and `SyncRegistrationTests.cs` are outside the brief's Touch list. Both edits are forced by
  the `ReprocessService` and `IProjection` signature change and are mechanical.
- Single `projectedAt`: no test can tell one clock read from one read per projection. An optional unit test with a
  ticking `TimeProvider` would pin it.
- The falsify worktree still carries mutations C and D (the reset was not permitted in this session). Run
  `git -C /private/tmp/autonomics/Autonomics/worktrees/falsify checkout -- .` before the next round.

### Not reviewed
I did not rerun the full ComponentTests and Autonomics.Tests suites unmutated, and I did not rerun the archive
verification. Deadlock behaviour under real concurrent unscoped and scoped runs is argued from the code only.

## Round 2 — 6661160 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I moved the falsify worktree to 6661160, which contains e180c0b and 58e8fdd, and kept both round-1
mutations applied. (C) puts `{ex.Message}` back into the decode and parse messages. (D) widens the controller catch to
`InvalidOperationException`. Then I ran ReprocessComponentTests, ActivitiesComponentTests and
BodyMeasurementsComponentTests. I expected each new assertion to go red for its own mutation. Result: 3 failed of 54,
each for the right reason. `ReprocessBodyShouldFailAndChangeNothingWhenAStoredFileNoLongerParsesAsync` and
`ReprocessActivitiesShouldFailNamingTheActivityAndChangeNothingAsync(fault: "corrupt-zip")` failed on the exact
`detail` string (mutation C). `ReprocessShouldLeaveAnyOtherFailureUnhandledAsync` failed with "should throw
System.InvalidOperationException", because the widened catch turned the failure into problem+json (mutation D). The
other 51 tests passed. Log: `/tmp/autonomics/Autonomics/mutCD2.log`.

### Findings
none

### Done-when
- Controller catches only `ProjectionIntegrityException`, and the detail names the id only — now met and proven:
  e180c0b pins the exact detail per fault (missing-blob, sha-mismatch, corrupt-zip, the Body parse failure) and adds
  the unhandled-failure test. Both round-1 mutations now go red (above).
- All other items — unchanged since round 1, where they were met. 58e8fdd changes a comment only (the diff shows
  that one line).
- `make check` and `make check-task` — the implementer runs them (claim: ComponentTests 318/318, make check
  green). I did not rerun the unmutated suite.

### Observations
- Round-1 observations stand: the caught integrity exception is never logged (the comment is now accurate), and the
  single `projectedAt` cannot be told apart under `FakeTimeProvider`.
- The falsify worktree still carries mutations C and D: the auto-mode classifier denied `git restore` there again.
  Clean it with `git -C /private/tmp/autonomics/Autonomics/worktrees/falsify restore -- src` before you reuse it.

### Not reviewed
I did not run the full unmutated suites; I rely on the implementer's 318/318 and the gate that follows.
