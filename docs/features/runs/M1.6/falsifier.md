# M1.6 — falsifier

## Round 1 — 7e62e09 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In the falsify worktree I broke the FIT-to-projector copy `ActivityProjection.ToValues`: swapped
`Z1S`/`Z2S`, set `DecouplingPercent = null` and `Fastest5kS = null`. I expected `ActivitiesComponentTests` to go
red (the run sample is 9.5 km with HR and power, so it has a FIT fastest 5 km, decoupling and distinct zones; on the
real archive 1,090 rows have decoupling, 783 a fastest 5 km and 1,390 have z1 != z2). Nothing went red: the
component tests passed 11/11 (`dotnet test` of the ComponentTests project, filter class `*ActivitiesComponentTests`)
and `src/Autonomics.Tests` passed 27/27. I also re-ran the Done-when invariants read-only
against the local Rancher database. They match the claim exactly: raw 1493 = activities 1493, sets 1259 = meta
entries 1259, weights 273 non-null with 0 zero, 0 mismatches and 0 missed, volumes 271 with 0 mismatches, strap 271,
zone_profile_id 1411 = z1_s 1411, 0 breaks, 0 start/date mismatches.

### Findings
1. No test checks the FIT-derived values in the app projection. `ToValues` (ActivityProjection.cs) is private and not
   unit-tested. The component test asserts only `Zones.ShouldAllBe(z => z != null)` and `ZoneProfileId != null`.
   `ReadActivitiesAsync` does not select `decoupling_percent` or `fastest_5k_s`, and the meta-first precedence hides
   the FIT fallbacks for `avg_hr_bpm`, `avg_power_w` and `w_per_bpm`. So a dropped `decoupling_percent` (a whole
   column null in production) or swapped zone seconds ships green. Shown by the mutation above. Smallest fix: in
   `ReprocessActivitiesShouldProjectTheSamplesAsync`, compute
   `FitScalarExtractor.Extract(ReadZip(id), <the seeded profile>)` at test time (as `ExpectedHrSource` already does).
   Then assert `z1_s`…`z5_s`, `zone_profile_id`, `decoupling_percent` and `fastest_5k_s` equal it for both samples, and
   add the two columns to `ReadActivitiesAsync`. Or make `ToValues` internal and pin it field by field, as
   `ActivityEntityMappingTests` does for `ToEntity`.

### Done-when
- Real archive invariants: met. The read-only SQL over the local seed (above) reproduces every count in the claim. I
  did not re-run the second-run md5 myself (it needs the app run).
- `ActivitiesComponentTests`: met as the brief words it. Samples, sha, `fit_version`, `hr_source` from the
  extractor, zones non-null, fastest 1 km within 0.05 s, sets derived from the file, repeat-identical, range edges
  (23:30 in, next-day 00:00 out, 00:00 of `from` in, 23:59:59 the day before out), moved start, no scope, three
  faults naming the id with rows unchanged, lock test. All 11 pass at HEAD. The proof gap is Finding 1 (CODE).
- `ActivityProjectorTests`, entity mapping, schema list, registration, wire contract: present in the diff. I ran
  `src/Autonomics.Tests` (27 pass); the analytics and vitest suites were not re-run by me.
- Docs: DATA-MODEL §4 and §7, ANALYTICS §3 and API reprocess contract describe what shipped. `make check-task` is
  the implementer's next step.

### Observations
- An activity whose raw start moves out of a ranged run loses its row until a full run. Its old row is dated in
  range and gets deleted, but the activity is not re-selected. This follows the brief's delete rule literally.
  Re-projecting the ids of the deleted rows as well would close it.
- `ExerciseName` returns "" for a category like `"_"` (empty after the split). It cannot happen in the archive
  (0 rows).
- The HR zone profiles are read before the transaction begins (harmless for a single user).

### Not reviewed
I did not re-run the analytics tests or vitest. I did not mutate the migration down. I did not run the second-run md5
on the real archive.

## Round 2 — 9a6dd7d (re-check of round 1)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In the falsify worktree at 9a6dd7d I mutated `ActivityProjection.ToValues` one line at a time and ran
`ActivitiesComponentTests`. Swapping `Z1S`/`Z2S`, `DecouplingPercent = null` and `ZoneProfileId = null` each turn
`ReprocessActivitiesShouldProjectTheSamplesAsync` red (10/11), which closes those parts of round 1. `Fastest5kS = null`
still passes 11/11, and so does `Fastest1kS = null` (a new mutation of the same kind). The unmutated HEAD passes 11/11.

### Findings
1. The FIT fastest splits are still unpinned. Both samples' metas carry `fastestSplit_1000`/`_5000`, so the meta
   fallback hides a dropped FIT value: the fallback gives the same 1-decimal value (and 1 km is only checked to
   within 0.05 s). On the real archive this would ship green while losing the value on 840 rows (`fastest_1k_s`) and
   564 rows (`fastest_5k_s`) whose meta has no split. Shown by a SQL count of activities with `fastest_1k_s` set whose
   raw meta has no
   `fastestSplit_1000` → 840 (5k: 564). Smallest fix: seed the run sample once with `fastestSplit_1000` and
   `fastestSplit_5000`
   removed from its meta, then assert that `fastest_1k_s` and `fastest_5k_s` equal `FitScalarExtractor.Extract(...)`
   output exactly.

### Done-when
- Unchanged since round 1 (the fix touches only the test). Every item met; the component tests pass 11/11 at
  9a6dd7d.

### Observations
- The new loop builds the expected profile from `row.ZoneProfileId!.Value`, so its `ZoneProfileId` check partly
  compares the row with itself. The `ZoneProfileId = null` mutation still goes red (through the `!`), so this is not
  blocking.
- Running the C# tests from `/tmp/...` fails on analyzer rules because `/tmp` is a symlink and the `.editorconfig`
  sections stop matching. Running them from `/private/tmp/...` works.

### Not reviewed
The analytics tests and vitest; the second-run md5 on the real archive.

## Round 3 — 0923096 (re-check of round 2)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the falsify worktree at 0923096 (run from `/private/tmp`) I edited `ActivityProjection.ToValues` one
line at a time and ran `ActivitiesComponentTests`. `Fastest1kS = null` and `Fastest5kS = null` each turn the new
`ReprocessActivitiesShouldTakeTheFastestSplitsFromTheFitWhenTheMetaHasNoneAsync` red (11/12), which closes round 2's
finding. As a new check, `Z3S = scalars.Z4S` turns `ReprocessActivitiesShouldProjectTheSamplesAsync` red. The
unmutated HEAD passes 12/12.

### Findings
none

### Done-when
- Unchanged since round 1 (the fix touches only the test); every item met. The component tests pass 12/12 at 0923096.

### Observations
- The FIT session fallbacks in `ToValues` (`AvgHrBpm`, `AvgPowerW`, `WPerBpm`) are still hidden by the meta-first
  precedence in the component tests; `ActivityProjectorTests` covers the precedence itself. On the local archive they
  fill 0 rows (the SQL counts rows with a value but no numeric meta source: 0, 0, 0), so this is not blocking. A
  meta-stripped seed like the new splits test would pin them.
- The samples test now pins `zone_profile_id` to the queried profile id, which removes round 2's self-comparison
  note.

### Not reviewed
The analytics tests and vitest; the second-run md5 on the real archive.
