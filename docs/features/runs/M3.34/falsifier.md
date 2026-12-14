# M3.34 — falsifier

## Round 1 — 8f106b61 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I reverted the fix in the falsifier scratch worktree — `FitZipBuilder.cs` edited back to be
byte-identical to BASE (tracker declaration, `WriteMessage` call and helper removed; `git diff 116d9a68` on that file
empty) with HEAD's tests kept; I expected all three tests red on the 65535 poison; the pair filter gave
`failed: 2`, both `content.Points[150].Power should be null but was 65535`, and the restored test `failed: 1` on the
decoupling mismatch; after `git restore` the pair ran green in 6 of 6 runs at HEAD, both method names confirmed in an
xunit report, restored filter 3/3, `FitScalarExtractorTests` 47/47, `FitSampleGoldenTests` 4/4, baselines unchanged.
### Findings
none
### Done-when
- Pair filter green at least 5 runs with both tests present — met: 6 runs at HEAD, each `Test run summary: Passed!`
  with `total: 2 failed: 0 succeeded: 2`; `--filter-method "*DecouplingFileBased*"` matches only the two new test
  files, and both method names appear in the xunit report.
- Restored file-based test fails at BASE and passes after — met: the undone builder gives `failed: 1`
  (`Extract(zip).DecouplingPercent` mismatch); at HEAD the filter gives `failed: 0` (3 matches, all pass). The
  restored form reuses `ZipOfSamples(TwoHalves(...))` as the Scope requires.
- Report names the shared state and says whether production decode was affected — met at claim level: the report file
  is written after the GO and `make end-task` checks it against this round; the claim names `Profile.m_mesgLookup` as
  the shared state, the encode-side mutation site, and states production decode is not affected — verified
  independently: `new Encode` exists only in `src/Autonomics.Garmin.Tests/FitZipBuilder.cs`.
- `make check` then `make check-task` green — consistent: `make check` green before each commit per the claim (the
  gate is not re-run here); `make check-task` runs after this GO.
### Observations
- The two new tests carry `passes-at-base:` waivers although they test the change itself. For a test-only change that
  is mechanically forced: the batch-base verdict copies every changed test file — including the `FitZipBuilder.cs`
  fix — in, so the new tests pass there and an unwaived pass FAILs `make check` (DECISIONS #42); DECISIONS #31 makes
  the falsifier's experiment the evidence, and this round's undo experiment is it: 3 of 3 red without the fix. The
  comment form follows the M6.32 precedent and points at the red proof.
- Residual hazard, unexercised: a shrinking `sessions` field set (e.g. `[(125, 250), (null, 260)]`) would still poison
  through the same encoder subset path; no test passes one — all three session tests use uniform `(hr, power)` pairs.
  The report should keep its "Found, not fixed" note.
- The restored test's filter `*DecouplingShouldFallBackToSpeed*` matches three tests; the two siblings
  (`...WithoutPower`, uniform file-based; `...WhenThePowerRecordsHaveNoHeartRate`, hand-built) pass at BASE as
  expected — only a mixed field set poisons, so the claim's `failed: 1` is the right reading.
### Not reviewed
- `make check` and `make check-task`: gates that run after this round; `make check` is claimed green before commits.
- The claim's cross-file "green alone, red together" reproduction (3/3 runs); this round's undo experiment covers the
  self-poison red the Done-when items rest on.
- The batch-base verdict run itself: its copy-in behaviour was read in `tools/check.py`, not executed.