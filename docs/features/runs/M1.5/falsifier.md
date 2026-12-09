# M1.5 — falsifier

## Round 1 — 44c3e9f (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I made 6 new production mutations, one at a time, in a throwaway worktree and ran
`dotnet test --project src/Autonomics.Garmin.Tests` for each. I expected each to turn a test red. 4 did: W/bpm rounded
to 1 decimal, decoupling rounded to 1 decimal (both caught by the baseline), the HR flag moved behind the gap check
(14 red), and `gap >= 300` (red). 2 survived: (a) `catch (FitException) { throw; }` in
`FitReader.Decode` in place of the
wrap into `FitDecodeException` (0 red), and (b) `GetSpeed() ?? GetEnhancedSpeed()` in place of
`GetEnhancedSpeed() ?? GetSpeed()` (0 red). I also ran malformed FITs through the unmutated extractor: empty member,
header only, truncated, data size too large, undefined local message with a valid CRC, a zero-size field and a
compressed timestamp first. Each one threw `FitDecodeException` or returned scalars. None leaked another exception
type. The undefined-local input reaches the `FitException` catch, which is the path that mutant (a) removes. I lowered
`ZoneToleranceSeconds` to 4.1 and zone 3 went red, which confirms the claimed 4.125 s deviation. Finally, my own
scratch harness over the archive gave zips 1,493, FIT 1,437, throws 0, strap 271, files with HR 1,411, meta
`fastestSplit_1000` 223, within 0.05 s 219, FIT faster than meta 1, FIT null 1. These match the claim.

### Findings
1. The brief's contract (Rules, Zip) says SDK `FitException` is wrapped in `FitDecodeException`. That path is
   reachable, but no test covers it. The flipped-CRC test is caught earlier by `CheckIntegrity`, so it never gets to
   `decode.Read`. Mutant (a) survives. Command: in the worktree, replace the catch body with `throw;`, then run
   `dotnet test --project src/Autonomics.Garmin.Tests`: 0 failed. Smallest fix: one `FitScalarExtractorTests` fact.
   Build a FIT of a 12-byte header (data size 5), then the data bytes `00 01 02 03 04` (a data message for an
   undefined local type), then a valid CRC (`Dynastream.Fit.CRC.Get16`). Zip it and assert
   `Should.Throw<FitDecodeException>`.
2. The brief's contract (Rules, Decoupling) says "speed = enhanced speed else speed". `FitZipBuilder` only ever writes
   `enhanced_speed`, so swapping the order (mutant b) survives, and the `speed` fallback is never exercised. Smallest
   fix: write `speed` and `enhanced_speed` with different values in one decoupling fact (or `speed` only in a second
   fact) and assert the result.

### Done-when
- `FitScalarExtractorTests` on synthetic FITs: met. The file has every listed case: zones at 1 s and irregular steps,
  the 300 s gap, floors, below z1, the Z5 open end, null without a profile or HR, Strap/Optical/Unknown, 250.0/1250.0,
  faster middle km, 285.7, backwards distance, never 5 km, 20.00 by power and by speed, 99 samples, 2.00, two
  sessions, gpx-only, two members, non-zip, flipped CRC. Red at BASE because the types do not exist.
- `FitSampleGoldenTests`: met, with a justified deviation. The sample ids swapped after M0.17: the meta shows
  `90000000010` is running and `90000000011` is strength_training. The zone tolerance is 5 s, not 2 s; tightening it
  to 4.1 s turns zone 3 red. Fastest 1k/5k, avgPower, averageHR and Strap are checked against the meta, and the
  baseline is pinned with `BaselineFile.Verify`.
- Manual archive proof: met in substance. My independent harness reproduces the claim (see Experiment). The archive
  now holds 1,493 zips, not the 1,503 in the brief, so the brief's 1,447/281/1,421/228 are now 1,437/271/1,411/223.
  The report must give "files with record HR 1,411" explicitly, and must not name an id.
- `git grep -n -w 185 -- src` prints nothing, rc 1: met. GARMIN.md §5 names `Garmin.FIT.Sdk` and the output, and
  ANALYTICS.md §3 states the rules: met.
- `make check` / `make check-task`: check-task has not run yet, as intended (it runs after this verdict).

### Observations
- ANALYTICS.md §3 puts "a gap over 300 s between records is skipped" in the shared inputs sentence. It applies only
  to zone seconds, not to fastest splits or decoupling. It belongs in the zone bullet.
- ANALYTICS.md §3: "This also fills the fastest splits when the meta has none" decides meta-vs-FIT precedence. The
  brief leaves that to M1.6.
- Archive: in 1 of 223 runs the FIT fastest 1 km is more than 0.05 s faster than the meta, and in 1 run the FIT has
  no 1 km while the meta has one. The brief said "never faster" on its 27-run probe. M1.6 should know this.
- A FIT with an empty data section (header only, data size 0) is reported as "failed its integrity check". That is
  acceptable, but the reason text is slightly off.
- `FastestSplit` also drops points whose timestamp goes backwards. The brief does not name this rule, but it is
  harmless.
- The worktree build at `/tmp` needed `-p:RunAnalyzers=false`: StyleCop SA1633 fires outside the repo directory. This
  is an environment quirk, not a finding.

### Not reviewed
Decoupling halves split by time vs count on smart-recorded files (not mutated; the baseline pins 12.83 on the run).
WireContract and other projects are unaffected by the diff.

## Round 2 — ad8e30c (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the worktree at ad8e30c I re-ran the two mutants that survived round 1. I expected both to go red.
(a) `catch (FitException) { throw; }` in `FitReader.Decode`: 1 of 40 failed,
`ExtractShouldWrapADecoderErrorAfterAValidCrc`.
(b) `GetSpeed() ?? GetEnhancedSpeed()`: 1 of 40 failed, `DecouplingShouldPreferEnhancedSpeedOverPlainSpeed`.
I also tried a new mutant on the new fallback test: I dropped `?? record.GetSpeed()` entirely, and
it survived (0 of 40).
The reason is that the SDK fills `enhanced_speed` from `speed` while decoding. That is the only way the plain-speed
test can return 20.00 instead of null without the fallback, since the test has no power. Unmutated baseline: 40 passed.

### Findings
none

### Done-when
- Round 1 finding 1 (FitException wrap untested): fixed, and mutant (a) now goes red.
- Round 1 finding 2 (speed fallback untested): fixed for the stated behaviour. Mutant (b) goes red, and a file with
  plain `speed` only now has a test proving it gives the right decoupling.
- The other items are unchanged since round 1 (met). `make check-task` comes after this verdict.

### Observations
- `?? record.GetSpeed()` in `FitReader` is unreachable through the SDK decoder, because `enhanced_speed` is expanded
  from `speed`. It is harmless belt-and-braces. `DecouplingShouldUsePlainSpeedWhenThereIsNoEnhancedSpeed` proves the
  behaviour, not that line.
- Round 1's doc observations are resolved: the 300 s gap is now in the zone bullet, and the precedence sentence has
  been removed.

### Not reviewed
none (no production code changed since round 1; the docs diff was read)
