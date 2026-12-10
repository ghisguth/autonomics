# M1.17 — falsifier

## Round 1 — 79f5fa2 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In the worktree `/tmp/autonomics/Autonomics/worktrees/falsify` I applied 13 mutations one at a time
and ran vitest after each one (none were among the implementer's hunk undos). Seven went red: `metricsOf` limited to
the first key, the wellness query key without `family`, the tab click dropping `range`, the first reading of a day
instead of the last, `timeOf` taking `MM:SS`, body charts drawing `rows` instead of `ofKind`, and `aria-pressed` always
false. I expected the band drawing to be pinned too, but it is not. Deleting the whole the `<ReferenceArea>` map
block from `TimeSeriesChart.tsx` left 308/308 green. Swapping the `bandFill` tokens for good and bad also left 308/308
green. A throwaway probe test showed that jsdom does render `.recharts-reference-area`, so this is testable.
### Findings
1. The shaded VO2 phase bands (the visible half of the `bands` prop) and the tone-to-token mapping (the brief's "never
   by sign" trap, `var(--good-subtle)` / `var(--bad-subtle)` / `var(--surface-muted)`) have no test that can fail. Today
   only the sr-only list is pinned. — mutate `TimeSeriesChart.tsx`: remove the `<ReferenceArea>` map, or swap
   `good`/`bad` in `bandFill`, then `npx vitest run` → 308 passed. — smallest fix: in the band test of
   `TimeSeriesChart.test.tsx`, assert that the container's `.recharts-reference-area` rects exist, with fills
   `var(--good-subtle)` and `var(--bad-subtle)` in band order.
2. Nothing tests the empty-intersection clip (`from > to` in `clipBand`, for a band that lies entirely between two
   data dates). — delete `|| from > to` → 308 passed. Without it, a band between Aug 10 and Aug 17 reads
   "Aug 17–10" and is drawn reversed. — smallest fix: add a band `2026-08-11`..`2026-08-16` to the existing band test
   and expect it to be absent from the list.
3. Nothing tests that the VO2 section appears only on the VO2 tab. — change `{family.id === "vo2" && <Vo2Section` to
   `{<Vo2Section` → 308 passed. Every other tab would then show an empty "VO2 max" chart, because `vo2Trend` is `null`
   when `vo2Max` is not requested. — smallest fix: in the Sleep case of `WellnessView.test.tsx`, add
   `queryByRole("heading", { level: 3, name: "VO2 max" })` is null.
### Done-when
- `/wellness?range=30d`: h1, tabs, VO2 chart, URL `/autonomics/api/wellness?from=` with `metrics=vo2Max`. Met
  (`App.test.tsx`, green in the full run).
- `/body?range=30d`: h1 "Body", `/autonomics/api/body?from=`. Met (`App.test.tsx`).
- `git grep -n PlaceholderPage -- src/Autonomics/ClientApp/src`. Met: no output, exit 1.
- `WellnessView.test.tsx` items (Sleep with `7h 30m`, null cell `—` with a title, only-days-with-data toggle,
  "Tapering", `vo2Trend: null` empty state, phases table with kind and signed change). Met: all are asserted.
- `WellnessPage.test.tsx` (family set with range kept, `nope` falls back to VO2, metrics equal the family keys, 400
  alert). Met. M1 and M3 above went red.
- `BodyView.test.tsx` (one row by default, two when unchecked, Weight sr-only has both, Tape columns only). Met. M4, M5
  and M7 went red.
- `TimeSeriesChart.test.tsx` (bands in the sr-only summary and clipped, repeated dates, no key warning). Met as
  worded. See finding 1 for what it leaves out.
- `labels.test.ts`, `queries.test.ts`, `client.test.ts`. Met. M2 went red.
- New tests fail on Base. Met by construction: each new test file imports a module that is missing at ecf23ff2, and
  `App.test.tsx` imports `./body/testFixtures` and `./wellness/testFixtures`. `noDirectRecharts.test.ts` and
  `wireContract.test.ts` are unchanged in the diff.
- The hex grep on the changed tsx files prints nothing (exit 1). `npm run build` passes (exit 0) in the worktree.
- `make check` / `make check-task`. I did not re-run these (`make check` is claimed GREEN). `make check-task` is
  pending; the implementer runs it after GO.
### Observations
- Scope deviations are acceptable: `components/FamilyTabs.tsx` is shared by both pages, `wellness/phaseBands.ts` is
  pure and lets the tone be tested, and `body/BodyPage.test.tsx` covers the single fetch per tab and the 400 alert.
  All of them stay inside the brief's folders and intent.
- `PageFor` now falls back to `NotFoundPage` instead of `PlaceholderPage` for a route it does not know. No route in
  `routes.ts` reaches it today, so nothing is visible.
- A Wellness family switch changes the query key, so `data` is `undefined` and the whole view, including the tabs, is
  replaced by "Loading the wellness data…" until the fetch returns. `placeholderData: keepPreviousData` (or keeping
  the tabs outside the loading branch) would avoid the flicker. This is UX only, not a Done-when item.
### Not reviewed
I did not re-run `make check`. I did not look at the rendered layout in a browser (44px tabs and sticky header are
checked only by their classes).

## Round 2 — 24ee22a (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** At 24ee22a in the falsify worktree I re-applied each round-1 mutation that had survived, one at a
time, and ran vitest after each. Each now turns exactly one test red (307/308): swapping `good`/`bad` in `bandFill`,
deleting the `<ReferenceArea>` map, removing `|| from > to` in `clipBand`, and rendering `<Vo2Section>` on every tab.
I also tried one new mutation, setting the `neutral` fill to `var(--good-subtle)`. It stays green (308/308), because
both neutral bands in the test clip away and nothing draws a neutral band.
### Findings
none
### Done-when
- Unchanged from round 1, because the fix commit 938dd7e only touches tests. The full vitest run at 24ee22a passes,
  308/308 (exit 0). `make check-task` is still pending; the implementer runs it.
### Observations
- The neutral (plateau) fill `var(--surface-muted)` is still not pinned. If you want it pinned, the smallest addition
  is a plateau band that overlaps the data in the band test, with its fill checked.
- Not acted on, carried over from round 1: the loading line replaces the tabs on a family switch (`keepPreviousData`).
  This is UX only.
### Not reviewed
none
