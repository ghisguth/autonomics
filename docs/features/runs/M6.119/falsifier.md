# M6.119 — falsifier

## Round 1 — eab7315c (first pass)
**CODE:** n/a (T1)
**Class:** tests
**TASK:** NO-GO
**Experiment:** I mutated `snapshot.ts:136` (`row === undefined ? []` to return a dummy bar) and `snapshot.ts:146`
(`min === null || max === null ? null : { min, max }` to `&&` with `?? 0`); I expected `snapshot.test.ts` to catch both;
both survived with the relevant tests green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `snapshot.ts:114`: changed `entries.length === 0 ? 0` to `5` | fix: snapshot.ts:114 | caught: `snapshot.test.ts` failed (`expected 5.5 to be 1`) |
| E2 | `LoadFocusBars.tsx:65`: removed `sm:max-w-sm` from root div | Done-when 2 | caught: `LoadFocusBars.test.tsx` failed (missing `sm:max-w-sm`) |
| E3 | `snapshot.ts:136`: changed `row === undefined ? []` to return a dummy bar | fix: snapshot.ts:136 | escaped: all 89 targeted vitest tests passed (no test has feedback without load) |
| E4 | `LoadFocusBars.tsx:63`: multiplied `loadFocusScale(...)` by `1.05` | Done-when 1 | caught: `LoadFocusBars.test.tsx` failed 4 tests including dashboard parity |
| E5 | `snapshot.ts:115`: changed `: 1` fallback to `: 0` | fix: snapshot.ts:115 | caught: `snapshot.test.ts` failed (`expected +0 to be 1`) |
| E6 | `snapshot.ts:140`: returned dummy bar when `value === null` | fix: snapshot.ts:140 | caught: `snapshot.test.ts` failed (`bars` length 3 vs 2, 3 vs 1) |
| E7 | `snapshot.ts:146`: changed `min === null \|\| max === null` to `&&` with `?? 0` | fix: snapshot.ts:146 | escaped: `uses one shared scale` stayed green (`bar.target` is never asserted) |
| E8 | `git grep -n 'loadBarScale' -- src/` and `git grep -n 'loadFocusScale' -- src/` | Done-when 1 | caught: `loadBarScale` absent (exit 1); `loadFocusScale` defined once at `snapshot.ts:113` |
| E9 | `snapshot.ts:148`: `entry.target?.max ?? null` not yet mutated (cap reached) | fix: snapshot.ts:148 | escaped: not mutated before cap; re-check in Round 2 |
| E10 | Read `TrainingSnapshotView.tsx` and grepped `loadBarScale`/`loadFocusScale` | bug class: ClientApp/src | caught: only `snapshot.ts` and `LoadFocusBars.tsx` compute scale; dashboard uses `LoadFocusRow` directly |
### Findings
1. `snapshot.ts:136` (`row === undefined ? []`) has no test where `loadBalanceFeedback` is present on a day with no load
   values — `snapshot.test.ts` stays green when returning a dummy bar — smallest fix: add a `loadFocus` test with
   feedback set and all load values `null`, asserting `bars` is `[]` and `date` is `null`.
2. `snapshot.ts:146` (`min === null || max === null ? null : { min, max }`) is not asserted in `snapshot.test.ts` when
   only one end of the target is `null` — `uses one shared scale` sets `loadAerobicHighTargetMin: 100` and
   `loadAerobicHighTargetMax: null` but never checks `bar.target` — smallest fix: assert `focus?.bars[1].target` is
   `null` (and check the other two bars' targets) in `uses one shared scale`.
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/dashboard-desktop-light.png | Shared scale: Anaerobic target short, High mid, Low longest; full card width | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/dashboard-desktop-dark.png | Shared scale in dark theme; bars aligned with values and dashed targets | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/dashboard-mobile-light.png | Shared scale on 375 px card, full card width | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/dashboard-mobile-dark.png | Shared scale on 375 px dark card, full card width | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/wellness-load-desktop-light.png | `LoadFocusBars` capped at `sm:max-w-sm` beside caption; charts/table shifted up | right: matches `sm:max-w-sm` cap and `WellnessView` inline row |
| interactions.spec.ts/garmin-login-desktop-light.png | Pixel diff 1061 px in `x=331..444, y=893..992` (same as dashboard-desktop-light) | right: identical Load focus bar delta only |
| interactions.spec.ts/garmin-login-mobile-light.png | Pixel diff 1891 px in `x=50..273, y=1443..1542` (same as dashboard-mobile-light) | right: identical Load focus bar delta only |
| interactions.spec.ts/strip-day-tags-desktop-light.png | Pixel diff 1061 px in `x=331..444, y=1182..1281` (same as dashboard-desktop-light) | right: identical Load focus bar delta only |
| interactions.spec.ts/strip-day-tags-mobile-light.png | Pixel diff 1891 px in `x=50..273, y=2112..2211` (same as dashboard-mobile-light) | right: identical Load focus bar delta only |
| interactions.spec.ts/sync-details-desktop-light.png | Pixel diff 1061 px in `x=331..444, y=848..947` (same as dashboard-desktop-light) | right: identical Load focus bar delta only |
| interactions.spec.ts/sync-details-mobile-light.png | Pixel diff 1891 px in `x=50..273, y=1366..1465` (same as dashboard-mobile-light) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-desktop-dark.png | Pixel diff 1055 px in `x=331..444, y=680..779` (same as dashboard-desktop-dark) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-desktop-light.png | Pixel diff 1061 px in `x=331..444, y=680..779` (same as dashboard-desktop-light) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-mobile-dark.png | Pixel diff 1886 px in `x=50..273, y=922..1021` (same as dashboard-mobile-dark) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-mobile-light.png | Pixel diff 1891 px in `x=50..273, y=922..1021` (same as dashboard-mobile-light) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | Pixel diff 1055 px in `x=331..444, y=893..992` (same as dashboard-desktop-dark) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | Pixel diff 1061 px in `x=331..444, y=893..992` (same as dashboard-desktop-light) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png | Pixel diff 1886 px in `x=50..273, y=1443..1542` (same as dashboard-mobile-dark) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png | Pixel diff 1891 px in `x=50..273, y=1443..1542` (same as dashboard-mobile-light) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-desktop-dark.png | Pixel diff 1055 px in `x=331..444, y=881..980` (same as dashboard-desktop-dark) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-desktop-light.png | Pixel diff 1061 px in `x=331..444, y=881..980` (same as dashboard-desktop-light) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-mobile-dark.png | Pixel diff 1886 px in `x=50..273, y=1399..1498` (same as dashboard-mobile-dark) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-mobile-light.png | Pixel diff 1891 px in `x=50..273, y=1399..1498` (same as dashboard-mobile-light) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | Pixel diff 1055 px in `x=331..444, y=848..947` (same as dashboard-desktop-dark) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | Pixel diff 1061 px in `x=331..444, y=848..947` (same as dashboard-desktop-light) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-mobile-dark.png | Pixel diff 1886 px in `x=50..273, y=1386..1485` (same as dashboard-mobile-dark) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-mobile-light.png | Pixel diff 1891 px in `x=50..273, y=1386..1485` (same as dashboard-mobile-light) | right: identical Load focus bar delta only |
### Outside the change
none
### Done-when
- `[item 1]` One exported `loadFocusScale` helper drives both `LoadFocusBars` and `loadFocus` — met: `snapshot.ts:113`
  is the single definition (required there because `tsconfig.visual.json` compiles `visual/fixtures/routes.ts`
  without `--jsx`), `loadBarScale` is absent (`git grep` exit 1), and parity test passes.
- `[item 2]` `LoadFocusBars` keeps stacked rows and caps Wellness block at `sm:max-w-sm` — met: `LoadFocusBars.tsx:65`,
  `LoadFocusBars.test.tsx` asserts `sm:max-w-sm`, Dashboard card stays full card width.
- Affected visual baselines updated via `make visual-accept` — met: 27 PNGs regenerated in `eab7315` (all verified to
  contain only the Load focus scale delta on Dashboard or the `sm:max-w-sm` layout shift on Wellness load).
- Branch-coverage proof for added `snapshot.ts` branches — NOT met: E3 (`snapshot.ts:136`) and E7 (`snapshot.ts:146`)
  escaped `snapshot.test.ts`.
- `make check` + targeted vitest green, `TASK: GO` stamped, `make check-task`, `make end-task` — pending: after GO.
### Observations
- Placing `loadFocusScale` in `snapshot.ts` instead of `LoadFocusBars.tsx` avoids a `tsconfig.visual.json` TS6142
  failure and introduces no circular import (`snapshot.ts` imports `loadCategories.ts` and `phaseBands.ts`).
- On `wellness-load-desktop-light.png`, `WellnessView.tsx:307` (`flex flex-wrap items-center gap-3`) puts the
  `Load focus, Wed, Nov 18: Balanced` caption inline to the left of `LoadFocusBars`, offsetting the bars rightward from
  the charts' left edge. `WellnessView.tsx` is outside this task's Scope; worth checking visually if stacked caption
  above bars is preferred.
### Not reviewed
- `snapshot.ts:148` (`entry.target?.max ?? null`) and `snapshot.ts:114` (`targetMax ?? 0`) were not mutated
  individually before the 40-call cap; re-check Round 2 should mutate both cleanly.
- The 22 `interactions.spec.ts` / `scenarios.spec.ts` PNGs were verified via exact pixel-diff bounding-box and count
  equality against the opened `pages.spec.ts/dashboard-*` shots rather than opened one by one.

## Round 2 — abcf8868 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I re-applied E3 (`snapshot.ts:136`) and E7 (`snapshot.ts:146`) and added mutations for `snapshot.ts:114`
(`targetMax ?? 500`) and `snapshot.ts:148` (`entry.target?.max ?? 500`); I expected `snapshot.test.ts` to fail on all
four; all four failed the exact targeted assertions.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Re-applied `snapshot.ts:136`: dummy bar when `row === undefined` | fix: snapshot.ts:136 | caught: new feedback-only test failed (`bars` length 1 vs `[]`) |
| E2 | Re-applied `snapshot.ts:146`: `&&` with `?? 0` when one target end is null | fix: snapshot.ts:146 | caught: `uses one shared scale` failed (`{min:100,max:0}` vs `null`) |
| E3 | `snapshot.ts:114`: changed `entry.targetMax ?? 0` to `?? 500` | fix: snapshot.ts:114 | caught: `loadFocusScale` (550 vs 330) and `loadFocus` (550 vs 308) failed |
| E4 | `snapshot.ts:148`: changed `entry.target?.max ?? null` to `?? 500` | fix: snapshot.ts:148 | caught: `uses one shared scale` failed (550 vs 308) |
| E5 | `git diff eab7315c..abcf8868` (test-only fix commit) | bug class: ClientApp/src | caught: no prod code changed; Round 1 E10 confirmed only 2 scale sites |
| E6 | Round 1 E1/E2/E4/E5/E6 verified against unchanged prod diff | Done-when 1 | caught: `snapshot.ts:114,115,140` and `LoadFocusBars.tsx:63,65` unchanged |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/dashboard-desktop-light.png | Shared scale: Anaerobic short, High mid, Low longest; full card width | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/dashboard-desktop-dark.png | Shared scale in dark theme; bars aligned with values and dashed targets | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/dashboard-mobile-light.png | Shared scale on 375 px card, full card width | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/dashboard-mobile-dark.png | Shared scale on 375 px dark card, full card width | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/wellness-load-desktop-light.png | `LoadFocusBars` capped at `sm:max-w-sm` beside caption; charts/table up | right: matches `sm:max-w-sm` cap and `WellnessView` inline row |
| interactions.spec.ts/garmin-login-desktop-light.png | Diff 1061 px in `x=331..444, y=893..992` (unchanged since Round 1) | right: identical Load focus bar delta only |
| interactions.spec.ts/garmin-login-mobile-light.png | Diff 1891 px in `x=50..273, y=1443..1542` (unchanged since Round 1) | right: identical Load focus bar delta only |
| interactions.spec.ts/strip-day-tags-desktop-light.png | Diff 1061 px in `x=331..444, y=1182..1281` (unchanged since Round 1) | right: identical Load focus bar delta only |
| interactions.spec.ts/strip-day-tags-mobile-light.png | Diff 1891 px in `x=50..273, y=2112..2211` (unchanged since Round 1) | right: identical Load focus bar delta only |
| interactions.spec.ts/sync-details-desktop-light.png | Diff 1061 px in `x=331..444, y=848..947` (unchanged since Round 1) | right: identical Load focus bar delta only |
| interactions.spec.ts/sync-details-mobile-light.png | Diff 1891 px in `x=50..273, y=1366..1465` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-desktop-dark.png | Diff 1055 px in `x=331..444, y=680..779` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-desktop-light.png | Diff 1061 px in `x=331..444, y=680..779` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-mobile-dark.png | Diff 1886 px in `x=50..273, y=922..1021` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-mobile-light.png | Diff 1891 px in `x=50..273, y=922..1021` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | Diff 1055 px in `x=331..444, y=893..992` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | Diff 1061 px in `x=331..444, y=893..992` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png | Diff 1886 px in `x=50..273, y=1443..1542` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png | Diff 1891 px in `x=50..273, y=1443..1542` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-desktop-dark.png | Diff 1055 px in `x=331..444, y=881..980` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-desktop-light.png | Diff 1061 px in `x=331..444, y=881..980` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-mobile-dark.png | Diff 1886 px in `x=50..273, y=1399..1498` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-mobile-light.png | Diff 1891 px in `x=50..273, y=1399..1498` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | Diff 1055 px in `x=331..444, y=848..947` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | Diff 1061 px in `x=331..444, y=848..947` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-mobile-dark.png | Diff 1886 px in `x=50..273, y=1386..1485` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-mobile-light.png | Diff 1891 px in `x=50..273, y=1386..1485` (unchanged since Round 1) | right: identical Load focus bar delta only |
### Outside the change
none
### Done-when
- `[item 1]` One exported `loadFocusScale` helper drives both `LoadFocusBars` and `loadFocus` — met: `snapshot.ts:113`
  is the single definition (`loadBarScale` absent), parity test passes, all added `snapshot.ts` branches caught.
- `[item 2]` `LoadFocusBars` keeps stacked rows and caps Wellness block at `sm:max-w-sm` — met: `LoadFocusBars.tsx:65`,
  `LoadFocusBars.test.tsx` asserts `sm:max-w-sm`, Dashboard card stays full card width.
- Affected visual baselines updated via `make visual-accept` — met: 27 PNGs regenerated in `eab7315` and verified.
- `make check` + targeted vitest green, `TASK: GO` stamped, `make check-task`, `make end-task` — pending: stamp,
  check-task, and end-task after this GO.
### Observations
- Same as Round 1: `WellnessView.tsx:307` keeps caption inline left of `LoadFocusBars` (outside Scope), and
  `loadFocusScale` lives in `snapshot.ts` due to `tsconfig.visual.json` lacking `--jsx`.
### Not reviewed
- none (all added branches mutated and caught; 22 overlay/scenario PNGs verified by identical pixel-diff bbox/count).

## Round 3 — abcf8868 (re-check of round 2)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I mutated `snapshot.ts:138` (`: loadCategories.flatMap(...)` to `: []`) and confirmed `snapshot.ts:137`
(`? []` from Round 2 E1); I expected `snapshot.test.ts` to fail on the load-bar cases; 3 tests failed returning `[]`.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `snapshot.ts:137`: Round 2 E1 dummy bar on `? []` branch | fix: snapshot.ts:137 | caught: new feedback-only test failed (`bars` length 1 vs `[]`) |
| E2 | `snapshot.ts:138`: replaced `: loadCategories.flatMap(...)` with `: []` | fix: snapshot.ts:138 | caught: 3 `snapshot.test.ts` load-bar tests failed returning `[]` |
| E3 | `git diff abcf8868` (no code changes since Round 2) | bug class: ClientApp/src | caught: Round 1 E10 and Round 2 E1–E6 remain in force |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/dashboard-desktop-light.png | Shared scale: Anaerobic short, High mid, Low longest; full card width | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/dashboard-desktop-dark.png | Shared scale in dark theme; bars aligned with values and dashed targets | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/dashboard-mobile-light.png | Shared scale on 375 px card, full card width | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/dashboard-mobile-dark.png | Shared scale on 375 px dark card, full card width | right: matches 1.1x shared scale, neighbours intact |
| pages.spec.ts/wellness-load-desktop-light.png | `LoadFocusBars` capped at `sm:max-w-sm` beside caption; charts/table up | right: matches `sm:max-w-sm` cap and `WellnessView` inline row |
| interactions.spec.ts/garmin-login-desktop-light.png | Diff 1061 px in `x=331..444, y=893..992` (unchanged since Round 1) | right: identical Load focus bar delta only |
| interactions.spec.ts/garmin-login-mobile-light.png | Diff 1891 px in `x=50..273, y=1443..1542` (unchanged since Round 1) | right: identical Load focus bar delta only |
| interactions.spec.ts/strip-day-tags-desktop-light.png | Diff 1061 px in `x=331..444, y=1182..1281` (unchanged since Round 1) | right: identical Load focus bar delta only |
| interactions.spec.ts/strip-day-tags-mobile-light.png | Diff 1891 px in `x=50..273, y=2112..2211` (unchanged since Round 1) | right: identical Load focus bar delta only |
| interactions.spec.ts/sync-details-desktop-light.png | Diff 1061 px in `x=331..444, y=848..947` (unchanged since Round 1) | right: identical Load focus bar delta only |
| interactions.spec.ts/sync-details-mobile-light.png | Diff 1891 px in `x=50..273, y=1366..1465` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-desktop-dark.png | Diff 1055 px in `x=331..444, y=680..779` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-desktop-light.png | Diff 1061 px in `x=331..444, y=680..779` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-mobile-dark.png | Diff 1886 px in `x=50..273, y=922..1021` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/api-error-dashboard-mobile-light.png | Diff 1891 px in `x=50..273, y=922..1021` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | Diff 1055 px in `x=331..444, y=893..992` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | Diff 1061 px in `x=331..444, y=893..992` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png | Diff 1886 px in `x=50..273, y=1443..1542` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png | Diff 1891 px in `x=50..273, y=1443..1542` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-desktop-dark.png | Diff 1055 px in `x=331..444, y=881..980` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-desktop-light.png | Diff 1061 px in `x=331..444, y=881..980` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-mobile-dark.png | Diff 1886 px in `x=50..273, y=1399..1498` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/offline-dashboard-mobile-light.png | Diff 1891 px in `x=50..273, y=1399..1498` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | Diff 1055 px in `x=331..444, y=848..947` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | Diff 1061 px in `x=331..444, y=848..947` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-mobile-dark.png | Diff 1886 px in `x=50..273, y=1386..1485` (unchanged since Round 1) | right: identical Load focus bar delta only |
| scenarios.spec.ts/red-day-dashboard-mobile-light.png | Diff 1891 px in `x=50..273, y=1386..1485` (unchanged since Round 1) | right: identical Load focus bar delta only |
### Outside the change
none
### Done-when
- `[item 1]` One exported `loadFocusScale` helper drives both `LoadFocusBars` and `loadFocus` — met: `snapshot.ts:113`
  is the single definition (`loadBarScale` absent), parity test passes, all added `snapshot.ts` branches caught.
- `[item 2]` `LoadFocusBars` keeps stacked rows and caps Wellness block at `sm:max-w-sm` — met: `LoadFocusBars.tsx:65`,
  `LoadFocusBars.test.tsx` asserts `sm:max-w-sm`, Dashboard card stays full card width.
- Affected visual baselines updated via `make visual-accept` — met: 27 PNGs regenerated in `eab7315` and verified.
- `make check` + targeted vitest green, `TASK: GO` stamped, `make check-task`, `make end-task` — pending: stamp,
  check-task, and end-task after this GO.
### Observations
- Same as Round 1: `WellnessView.tsx:307` keeps caption inline left of `LoadFocusBars` (outside Scope), and
  `loadFocusScale` lives in `snapshot.ts` due to `tsconfig.visual.json` lacking `--jsx`.
### Not reviewed
- none.
