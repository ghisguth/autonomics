# M4.17 — falsifier

## Round 1 — ed786ea3 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** NO-GO
**Experiment:** In `worktrees/falsify-M4.17` I did two mutations of the `usePower` line in `AerobicDecoupling.cs`, one
at a time, running `dotnet test --project src/Autonomics.Garmin.Tests --filter-method "*Decoupling*"` after each.
(1) Back to BASE `points.Any(p => p.Power is not null)`: I expected the new fallback test red; it went red
(`should be 20.00m but was null`, 8 of 9 green). (2) Dropped the heart-rate half of the count
(`points.Count(p => p.Power is not null) >= MinSamples`): I expected a test to catch it, since the brief's title and
Fix say "both power and HR"; all 9 decoupling tests stayed green, so the HR half of the new condition is unproven.
### Findings
1. The "records have HR above 0 and power" half of the fix has no test: a file with 100 or more power records of which
   fewer than 100 have HR above 0 (strap dropout), plus speed and HR on 100 or more records, must give the speed value
   (the mutant gives null). — mutation (2) above, then
   `dotnet test --project src/Autonomics.Garmin.Tests --filter-method "*Decoupling*"`: 9 passed — smallest fix: one
   test in `FitScalarExtractorTests.cs`, e.g. 200 records, speed 3 and HR 100/125 halves on all, power 200 on all but
   HR 0 on 150 of them (or HR only where power is null), expecting the speed-based value.
### Done-when
- New tests red at BASE, green after — partly met: the 10-power fallback test is red with the fix reverted
  (mutation 1) and green at HEAD; the 150 power+HR and the null cases are locks that pass at BASE by nature. The
  "both power and HR" condition the brief names is not proven (Finding 1).
- `FitSampleGoldenTests` still pass — met: `dotnet test --project src/Autonomics.Garmin.Tests` at ed786ea3, 253 of 253
  passed, no golden file in `git diff --stat`.
- Report gives the reprocess count; `make check` GREEN — not checkable yet: no report in the lane; the implementer is
  measuring the count. `make check` taken from the claim, not re-run.
- Scope — met: `git diff --stat` touches only `AerobicDecoupling.cs`, `FitScalarExtractorTests.cs`, `ANALYTICS.md`;
  the ANALYTICS decoupling line states the new rule.
### Observations
The boundary (`>= MinSamples` vs `> MinSamples`) has no exactly-100 test; reasoned from the test sizes (10, 60, 150,
200 power records), not run. Informational.
### Not reviewed
none

## Round 2 — af65dbad (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M4.17` at af65dbad I did two mutations of the `usePower` line in
`AerobicDecoupling.cs`, one at a time, running the decoupling tests (`--filter-method "*Decoupling*"`) after each
and restoring the file between them. (1) Removed the HR check
(`points.Count(p => p.Power is not null) >= MinSamples`), the round-1 survivor: I expected the new HR test red; 1 of 10
failed, `DecouplingShouldFallBackToSpeedWhenThePowerRecordsHaveNoHeartRate`. (2) Restored the BASE line
`points.Any(p => p.Power is not null)`: I expected both fallback tests red; 2 of 10 failed (the fewer-than-100-power
test and the no-heart-rate test). Unmutated: 254 of 254 Garmin tests pass.
### Findings
none
### Done-when
- New tests red at BASE, green after — met: both fallback tests red under the BASE line (mutation 2), the HR half is
  proven by mutation 1; the power test (250 points, power on 150) now tells power from speed (speed would differ).
- `FitSampleGoldenTests` still pass — met: `dotnet test --project src/Autonomics.Garmin.Tests`, 254 passed, no golden
  file in the diff.
- Reprocess count; `make check` GREEN — the implementer reports 0 of 1495 local activities changed; it must appear
  in the report (none written yet). `make check` taken from the claim, not re-run.
- Scope — met: af65dbad touches only `FitScalarExtractorTests.cs`.
### Observations
The four new tests now call `AerobicDecoupling.Compute` on built points, not through a FIT file, so the fallback is
not exercised through decoding. The implementer's note says file-based tests with mixed field sets failed when run in
parallel; that suggests a builder or decoder quirk outside this scope, worth a look on its own. The exactly-100
boundary still has no test. Informational.
### Not reviewed
none
