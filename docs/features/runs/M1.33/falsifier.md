# M1.33 — falsifier

## Round 1 — 3e95288d (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** In my worktree I ran four mutations, each alone. (E1) In `BodyMeasurementProjection.ReadUploadsAsync`
I gave the planner `null` for every span backfilled in this pass, and passed those parsed ids on as needed. That runs
the needed-ids helper before the backfill, which the brief forbids. I expected a red component test. All 52
Body/Reprocess/BodyRead component tests stayed green, so nothing pins the brief's order rule. (E2) The backfill wrote
`last_reading_local = First`; I expected red, and `ReprocessBodyShouldBackfillTheSpanOfARowStoredWithoutOneAsync` went
red. (E3) In `FitIndexSpanSet.FirstEndingAtOrAfter` I changed `<` to `<=`; I expected red, and 3 FitIndexSpanSetTests
plus 2 projector tests went red. (E4) I reverted everything and re-ran the suites: Analytics.Tests 376/376, the 52
component tests above green.

### Findings
1. The brief requires the null-span rows to be parsed and backfilled first, then the needed-ids helper to run over every
   span including the ones just backfilled, "so an unbackfilled newer export still covers the older files in the same
   pass". The code does this, but no test fails without it: E1 reverses the order and stays green. The brief's own
   example ("first projection after the migration, all spans null, parses each file once and skips nothing") is only
   half covered. `TheSameStoredFiles...` proves "skips nothing" but not "parses once" or "covers in the same pass".
   Shown by: apply E1 (in the null-span branch pass `null` as the span to `spans.Add`, iterate
   `NeededIds(spans).Concat(parsed.Keys).Distinct().Order()`) and run
   `dotnet test --project src/Autonomics.ComponentTests -- --filter-class "*BodyMeasurementsComponentTests"`. All 31
   pass. Smallest fix: one component test. Insert an older row with `raw_csv` `not a csv` and a stored span inside
   R1..R2. Insert a newer row with InsertUploadAsync and no span columns, holding R1..R4. Then
   `POST /api/reprocess {"scope":"body"}` must give 200 and 4 rows (E1 gives 500).

### Done-when
- Migration, EF mapping, DATA-MODEL.md sections 2 and 7: met. The migration has both nullable `timestamp` columns, a
  header comment and a down. Entity and context map `DateTime?` as `timestamp without time zone`. Both docs sections
  are updated.
- Rank by last reading then sha256 (ordinal), `FitIndexUploadInput.Sha256`, Version 2, VersionShouldBeTwo, ANALYTICS.md
  section 2: met (diff read; E3 and the implementer's undo runs show the rank tests have teeth).
- Merged disjoint closed intervals, binary search, touching-only merge, a one-microsecond unit test: met.
  `ProjectShouldKeepAReadingOneMicrosecondOutsideASpan` and
  `CoversShouldNeedOneIntervalAndContainsShouldMissOneTickOutside` cover it, and E3 turned them red.
- The upload writes both columns: met (`UploadShouldStoreTheSpanOfTheFileItselfAsync`; the file order R4,R1,R2 would
  catch a first/last-in-file-order bug).
- The projection reads spans first, backfills, parses only the needed ids, and the needed-ids helper lives in
  Analytics: the behaviour is met, the proof of the order is NOT met (Finding 1).
- Unit tests: met, with one accepted deviation. The implementer argues that a union of two touching spans never decides
  coverage under this rank. That holds: a higher-ranked span that contains the file's first reading ends no earlier
  than the file, so it covers the file alone. FitIndexSpanSetTests pins the touching merge directly instead.
- Component tests (a) to (d), and the broken-file test kept green: met (31/31 at HEAD; the claim reports red at BASE).
- Existing tests rewritten, not deleted: met (diff read).
- Real archive check: NOT met. The report has no md5-twice, row-count or upload-timing output. The claim defers it to
  the batch gate, but it is a Done-when item of this task. Run it against the local seeded DB (dev-server under the
  resource lock), or have the orchestrator record that it moves to the batch gate with the user's agreement, then quote
  the output.
- `make check` / `make check-task`: the claim says `make check` passed; `make check-task` comes after the stamp, not
  reviewed.

### Observations
- `FitIndexSpanPlanner.NeededIds` uses `Covers` (one merged interval). Under this rank, `Covers(span)` is the same as
  `Contains(span.First)`, so a mutation that checks only the first reading is an equivalent mutant. That is not a
  defect.
- `BodyMeasurementProjector.Project` computes the rank from `u.Readings`, while the planner uses the cached columns.
  They agree as long as the cache is right, and nothing writes the cache other than the upload and the backfill.

### Not reviewed
I did not run `make test` in full or `make check`, and did not review the docs prose beyond the sections named in the
brief.

## Round 2 — 7b852d2f (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** NO-GO
**Experiment:** I applied E1 from round 1 again at 7b852d2f. In the null-span branch the planner gets `null` as the
span, and the parsed ids are still passed on: `NeededIds(spans).Concat(parsed.Keys).Distinct().Order()`. I expected the
new test to go red. `ReprocessBodyShouldBackfillANewerFilesSpanBeforeDecidingWhichFilesToParseAsync` failed: 31 of 32
passed. With the mutation reverted, 32 of 32 BodyMeasurementsComponentTests pass.

### Findings
1. Real archive check: still NOT met, and it is the only item left. A falsifier cannot waive a Done-when item. A task
   cannot record the user's agreement to move it, so "not measured in the lane" is a gap in the record, not a
   deferral. It does not strictly need a deploy: the check can run with `make dev-server` against the local seeded
   DB, under the resource lock. That is a shared-cluster action, so it belongs to the orchestrator. Smallest way out:
   the orchestrator either runs the check and the report quotes the md5-twice, row-count and upload-timing output, or
   it gets the user's word to move the item to the batch gate and records that word in the report (or uses
   `tools/arg.py note`). After either one, TASK is GO with no new code round.

### Done-when
- Proof that the backfill runs before the needed-ids helper (round 1, Finding 1): met. The new test is red under E1 and
  green at HEAD.
- Real archive check: NOT met (Finding 1 above).
- Every other item: unchanged since round 1 and met. The new commit only adds a test.

### Observations
none

### Not reviewed
`make check` and `make test` in full (the claim reports both green); I re-ran only BodyMeasurementsComponentTests.

## Round 3 — 7b852d2f (re-check of round 2, TASK only; no code change since round 2)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I looked in `archive-verify.log` for each of the three things the item asks for. I expected at least one
to be missing or to contradict the claim. All three are present and agree with it:
- **Row count:** 754 before, 754 after.
- **Two reprocesses:** both runs give md5 `41ffe09c…`. Run 1 filled in the spans that were NULL, and run 2 left them
  unchanged.
- **The md5 change:** with `projector_version` put back to 1, the after-rows hash to the before value
  `5ea3563e…`, so the version is the only difference.
- **Upload timing:** base and lane were timed on the same DB.

### Findings
none

### Done-when
- Real archive check: met (`docs/features/runs/M1.33/archive-verify.log`). The md5 minus `projected_at` is the same
  over two runs, the row count is 754 against 754 with the md5 change explained, and the upload wall time is given
  before and after.
- Every other item: met, as in rounds 1 and 2 (no code change since 7b852d2f).

### Observations
- Upload wall time went up on this archive: base was about 0.13–0.16 s per upload, the lane about 0.21–0.27 s
  (6 uploads each). The archive has only 2 files and both are needed, so nothing is skipped. The lane then pays one
  extra query for the spans, plus one `raw_csv` query per file. The brief only asks for the time to be reported, and it
  is. The skipping only helps once a file is covered. It is worth one line in the report as a known cost on a small
  archive.

### Not reviewed
I did not re-run the archive check myself (it is a shared-cluster job); I took the log as given.
