# M4.26 — falsifier

## Round 1 — 6f8c4884 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I made two mutations in worktrees/falsify-M4.26. (1) In `StrengthProgression.Calculate` I changed
`s.MovingS` to `s.MovingS ?? s.DurationS`, the option Decision 2 rejected. I expected the new rates test to go red.
It stayed green: `StrengthProgressionTests` 37/37 passed. The component seed gives every session both durations,
so that test cannot tell the two rules apart either. (2) In `repsPerSet` I changed `Math.round` to `Math.floor`.
I expected a vitest failure. `npx vitest run src/strength` stayed green, 25/25. As a control I removed the
`sets === 0` guard, and that went red (`40.0 ×NaN`), so the harness does catch a broken line.

### Findings
1. Nothing proves the "MovingS only" rule from Decision 2. The untimed session in
   `CalculateShouldAnswerSetsAndWorkMinutesPerWeekSkippingSessionsWithoutAValue` has no `DurationS`, so falling back
   to duration gives the same 11.7. To reproduce, apply mutation (1) and run the command below: it passes.
   ```bash
   dotnet src/Autonomics.Analytics.Tests/bin/Debug/net11.0/Autonomics.Analytics.Tests.dll --filter-class "*StrengthProgressionTests"
   ```
   Smallest fix: build the untimed session as
   `Rebase(Session(2, …), durationS: 1200m)` and keep the 11.7 expectation.
2. Nothing proves the `Math.round` in `round(reps / sets)`. Every count in the tests divides to x.0 or x.33
   (31/3, 16/2, 30/3), so floor and round agree. To reproduce, apply mutation (2) and run
   `npx vitest run src/strength`: it passes. Smallest fix: add a cell with `sets: 3, reps: 32` that must read
   `×11` (floor would give `×10`).

### Done-when
- (1) Matrix first, then a closed `details` with `Sessions (n)`, its summary at `min-h-11` with the focus classes:
  met. Tests use `compareDocumentPosition`, check the `open` attribute and click to open. The baselines show it.
- (2) KPIs Sessions, Cadence, Sets per week and Work time in `grid-cols-2 xl:grid-cols-4`, with no Total tonnage
  card: met. The baselines show a 2x2 grid on a phone. `totalTonnageKg` is still on the wire, and `MarkdownReport.cs`
  is untouched. The rates use range days / 7 and are null without a value: met, but see Finding 1 for MovingS.
- (2) Pills: a `nav aria-label="Routines"`, links to `#routine-<index>`, the section `id` and `scroll-mt-20`,
  `flex-wrap`, focus classes: met. A vitest test covers it.
- (3) Cell Sets and Reps summed over duplicates, null without counts: met (the unit test turned red under the
  implementer's undo). `50.0 ×5`, `BW ×8`, weight alone with 0 or missing counts, the title, the legend: met.
  The rounding is untested (Finding 2).
- Wire contract: met. The C# DTOs, `wireContract.json`, `types.ts`, the descriptors, both fixtures,
  `api-strength.json`, API.md and ANALYTICS.md all carry the four fields.
- The listed tests exist and change at BASE: met. The component test asserts `sets: 3, reps: 30` on the Squat cells.
- Baselines: only the four `strength-*` PNGs changed, in their own commit (6f8c488). I viewed mobile-light and
  desktop-dark: matrix first, pills, 2x2 KPIs, `×reps` cells, `Sessions (13)` collapsed. Nothing else moved.
- `make check` green, as claimed. I did not re-run it.

### Observations
- The summary is `flex`, which removes the native disclosure triangle (Chromium). In the baselines `Sessions (13)`
  looks like plain text, with no sign that it opens. It is still a button with `aria-expanded` for assistive tech.
  A chevron would make it look clickable.
- The report is not written yet. It must name the rewritten assertions and list the four PNGs under
  `## Visual baselines`.

### Not reviewed
I did not run the component tests (Postgres) myself; I read their seed instead. I did not run the Markdown export
test. I looked at two of the four PNGs.

## Round 2 — ce765599 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In worktrees/falsify-M4.26 at ce765599 I re-applied both mutations from round 1.
(1) `s.MovingS` changed to `s.MovingS ?? s.DurationS`. I expected the rates test to go red, and it did:
`CalculateShouldAnswerSetsAndWorkMinutesPerWeekSkippingSessionsWithoutAValue` failed, 36 of 37 passed.
(2) `Math.round` changed to `Math.floor` in `repsPerSet`. I expected vitest to go red, and it did:
`averages the reps over the sets…` got `42.5 ×10` where it expected `42.5 ×11`, 24 of 25 passed.
With both mutations reverted, 37 of 37 and 25 of 25 pass.

### Findings
None. The fix commit changes only two test files, and production code is unchanged since 6f8c4884.

### Done-when
- Round 1 findings 1 (MovingS only) and 2 (`Math.round`): both now proven, as shown by the mutations above.
- The rest is unchanged since round 1 and still met.

### Observations
- Not fixed: the summary is `flex`, so it has no disclosure marker. The implementer noted it and left it, because a
  fix would need another baseline re-accept. Informational only.

### Not reviewed
The component tests (Postgres) were not run by me.
