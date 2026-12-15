# M4.4 — falsifier

## Round 1 — f808bdc5 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated 14 points in BodyGoal, BodyGoalService, BodyController and the DI registration and ran
the unit or component suite after each; 12 mutations went red in exactly the covering test (both brief-required
ones included),
2 escaped: the ETA cap boundary and the 14-day span minimum are not pinned by any test.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Drop Rate's 28-day lower bound; unit tests | Done-when 1 (rule 3 window) | caught: OutsideTheWindow, AnchorFatFree red |
| E2 | losingLean before nearFloor; unit tests | Done-when 1 (rule 6 order) | caught: PreferNearFloor red, 14 green |
| E3 | MaxEtaDays 3650 to 36500; unit tests | Done-when Amd 2.2 cap | escaped: 15/15 green; cap test projects ~560000 days |
| E3b | MaxEtaDays to 1000000; unit tests | Done-when Amd 2.2 cap | caught: CapEta red; cap pinned only below 560000 |
| E4 | Drop the <= date keep filter; unit tests | Done-when 1 (rule 1) | caught: IgnoreReadingsAfterTheDate red |
| E5 | Span guard to span < 0; unit tests | Done-when 1 (rule 3 span) | escaped: 15/15 green; every fixture spans 21+ days |
| E6 | LeanShareLimit 0.50 to 0.70 (with E7) | Done-when 1 (rule 5 share) | caught: CutEatingLeanMass LeanStatus ok red |
| E7 | CutRateKgPerWeek -0.25 to -0.55 (with E6) | Done-when 1 (rule 5 cut) | caught: OkMostlyFat, CutEatingLeanMass share null |
| E8 | Key fat-free trend at last; unit tests | fix: BodyGoal.cs:56 | caught: 2 red via KeyNotFoundException |
| E9 | Round to identity (with E5); unit tests | Done-when 1 (rule 7) | caught: 6 red; unrounded rates fail rate asserts |
| E10 | Anchor fat-free rate at own last; unit tests | Done-when 1 (rule 3 anchor) | caught: AnchorFatFreeRateAtLastWeight red |
| E11 | Drop Kind == scale from query (with E13) | bug class: BodyGoalService.cs:39 | caught: ScaleReadingsWithAWeight red |
| E12 | Drop WeightKg != null; component tests | bug class: BodyGoalService.cs:39 | caught: ScaleReadingsWithAWeight red (500) |
| E13 | Drop CheckSupported (with E11); components | Done-when contract (400 bad year) | caught: RejectBadDate 1899-12-31 red |
| E14 | Drop DI registration; component tests | Done-when contract (503) | caught: all 5 component tests red |

### Findings
1. The ETA cap boundary is unpinned: set `MaxEtaDays = 36500` in `src/Autonomics.Analytics/BodyGoal.cs` and run
   `dotnet test src/Autonomics.Analytics.Tests --filter-class '*BodyGoalTests'` and all 15 stay green, because the cap
   test's projection is ~560000 days; nothing proves the cap is 3650 (E3; E3b pins it only below 560000).
   Smallest fix: add a unit fixture projecting between 3650 and 560000 days (weights 0.01 kg/week under max 72.0
   gives ~5600) expecting a null `BandEta`.
2. The 14-day span minimum is unpinned: replace `span < MinimumSpanDays` with `span < 0` in
   `src/Autonomics.Analytics/BodyGoal.cs` and the same run stays 15/15 green, because every fixture spans 21 days
   or more (E5). Smallest fix: add a fixture of four readings inside one 14-day span (four consecutive days)
   expecting both rates null.

### Outside the change
none

### Done-when
- BodyGoalTests fixture values incl. the Amendment-2 eta-cap test — met: 15/15 green at HEAD; values match the
  brief's table.
- BodyGoalComponentTests both tests, targets-only PUT — met: 5/5 green; GET-then-PUT changes only targets (Amd 2.1).
- Golden case, baseline, inventory, Build date — met: 17/17 golden, 98/98 inventory green; baseline date 2026-12-06
  equals GoldenDataset.To.
- Wire regenerated plus TS lock — met: WireContractTests 3/3, vitest 68/68; both enum branches precede the string
  branch.
- API.md row and paragraph; ANALYTICS.md section 11 rules 1-7 plus BIA caveat — met: both diffs present and match
  the code.
- Falsifier experiments (window filter, nearFloor swap) — met: E1 and E2 this round, both caught.
- Visual none — met: no PNG in the diff stat; no SPA component changed.
- make check then make check-task green — check-task is forbidden for the falsifier; make check is claimed green and
  every gate I re-ran is green.

### Observations
- Amendment 2.2's overflow rationale is off: -0.0001 kg/week projects ~560000 days (year ~2560), which DateOnly
  holds; the 3650 cap is implemented as written.
- The brief's trap that decimal least squares keeps -0.50 exact is off: -35/490 is inexact in decimal and E9 shows
  unrounded rates fail; the output rounding is what holds.
- Adding the TS lock branches made prettier re-indent the whole BaseWireType chain and split two branches over
  lines; vitest is green.
- The controller answers 503 before parsing the date, so without a database a bad date gives 503 not 400; the brief
  does not order these and the outage case uses a valid date.

### Not reviewed
- make check and make check-task as a whole (the skill forbids redoing check; every sub-gate re-ran green),
  make visual (no PNG change claimed), and the reformatted TS chain beyond vitest.

## Round 2 — 803e6fce (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied both of round 1's escaped mutations in the scratch worktree and added three boundary
probes; I expected the two new tests to go red, and each mutation turned exactly its covering test red: the cap and
span boundaries are now pinned on both sides.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | MaxEtaDays 3650 to 36500; BodyGoalTests (baseline 18/18 green, 501/501 project-wide) | Done-when Amd 2.2 cap (round-1 E3 re-check) | caught: only EvaluateShouldCapTheEtaAboveTheTenYearCapForASlowerSlope red (17/18) |
| E2 | MaxEtaDays 3650 to 3599; BodyGoalTests | Done-when Amd 2.2 cap | caught: only EvaluateShouldGiveAnEtaWithinTheTenYearCap red; the 3600-day projection exceeds the cap |
| E3 | `span < MinimumSpanDays` to `span < 0`; BodyGoalTests | Done-when 1 (rule 3 span) (round-1 E5 re-check) | caught: only EvaluateShouldNeedFourteenDaysOfSpan red |
| E4 | MinimumSpanDays 14 to 13; BodyGoalTests | Done-when 1 (rule 3 span) | caught: EvaluateShouldNeedFourteenDaysOfSpan red; the 13-day fixture pins the boundary |
| E5 | expected ETA 2036-10-08 to 2036-10-09 (neutered the new assertion) | fix: BodyGoalTests.cs:281 | caught: EvaluateShouldGiveAnEtaWithinTheTenYearCap red on line 281 |
| E6 | BandEta.ShouldBeNull to ShouldNotBeNull (neutered the new assertion) | fix: BodyGoalTests.cs:295 | caught: EvaluateShouldCapTheEtaAboveTheTenYearCapForASlowerSlope red on line 295 |

### Findings
none

### Outside the change
none

### Done-when
- BodyGoalTests fixture values incl. the Amendment-2 eta-cap test — met: 18/18 BodyGoalTests green at 803e6fc
  (501/501 project-wide); the cap is pinned both sides (E1, E2) and the span minimum both sides (E3, E4).
- Falsifier experiments (window filter, nearFloor swap, the two round-1 escapes) — met: round 1's E1 and E2 still cover
  the window and order rules; both round-1 escapes are now caught (E1, E3 above).
- The remaining Done-when items — unchanged: the diff touches only `src/Autonomics.Analytics.Tests/BodyGoalTests.cs` and
  the registry reject marker; no production, wire, docs or baseline change since round 1.

### Observations
- The cap is pinned to the integer interval [3600, 11186] by the two fixtures; 3650 itself is not uniquely pinned, but
  every value in the interval is indistinguishable to these tests, which is the strongest pin the pair can give.
- The `rejections: {tests: 1}` registry line is the round-1 NO-GO marker, as expected.
- The slower-slope test asserts `BandPosition.Above` before the null ETA, so the null is attributable to the cap, not to
  the band logic.

### Not reviewed
- make check and make check-task as a whole (forbidden); the component and SPA suites, untouched by this diff.
