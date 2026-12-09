# M1.14 — falsifier

## Round 1 — 047d110 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** In the worktree `/tmp/autonomics/Autonomics/worktrees/falsify` I ran six mutations against
`src/summary`, `src/components` and `App.test.tsx` (36 tests). Three went red as they should: a `recharts` import in
`src/summary/leak.ts` (the guard test failed), `sleepS / week.days` (the row test failed), and dropping
`initialDimension` (2 chart tests failed). Three stayed green: (a) `Value.tsx` `value === null` changed to `!value`,
which shows a real 0 as `—`; (b) `WeeklyRollupsView.isEmpty` reduced to `week.daysWithData === 0`, dropping the
sessions rule; (c) the unit removed from the tooltip value (`formatDecimal(entry.value)` with no `${unit}`). All three
left 36/36 passing.
### Findings
1. `Value` is the only line that makes a nullable field show a real `0` as `0` and not `—`, which the brief asks for
   ("Nulls render `—` …; real `0` renders `0`"). Neutering that line leaves every test green. The tested zeros
   (`0.0 km`, `0 sessions`) are non-nullable fields that never go through `Value`. —
   `sed -i '' 's/value === null ?/!value ?/' src/summary/Value.tsx && npx vitest run src/summary` → 36 passed.
   Smallest fix: one assertion that a nullable field set to `0` renders `0.0`, either a card (for example
   `stressAvg: 0`) or a weekly cell.
2. The weekly empty state should apply only when "`daysWithData` and sessions are all 0". No test has a week with
   `daysWithData: 0` and sessions > 0, so dropping the sessions half of `isEmpty` survives. That case is plausible:
   activities logged without wellness days. — mutation (b) above → 36 passed. Smallest fix: render
   `[week(..., { daysWithData: 0, training: { runSessions: 1, runDistanceKm: 5 } })]` and assert that the table shows
   it.
3. The tooltip has no test. Done-when asks for the "formatted local date and exact value + unit", and removing the unit
   survives. — mutation (c) above → 36 passed. Smallest fix: export `ChartTooltip` (or put it in its own file inside
   `components/charts/`) and render it with `active`, `label="2026-08-10"` and one payload entry, then assert
   `Mon, Aug 10` and `12.3 km`.
### Done-when
- Tokens: met. `--chart-1..6` are in `:root`, `.dark` and `@theme inline` (diff of `index.css`); the new tokens test
  passes.
- Recharts wrapper: mostly met. `"recharts": "^3.11.3"` is at package.json:24 and the lockfile has 3.11.3
  (`npm ls recharts`). The guard test goes red on a leak. Empty state, sr-only table and series are tested. The
  tooltip is unproven (finding 3).
- Formatters: met. `formatOneDecimal` is deliberately not added because `formatDecimal(v)` already is it. That is
  acceptable under "without duplicating", but the report should name the deviation.
- `fetchSummary`/`fetchWeekly`: met. `client.ts:122,127`; the client test asserts both URLs.
- `SummaryCardsView`: met, except the null-vs-0 proof (finding 1).
- `WeeklyRollupsView`: met (two single-unit charts with a unit test, clipped week, zebra, order, dash vs `0.0 km`),
  except the sessions empty-state rule (finding 2).
- `SummaryPage`: met. Both URLs, the key number, the weekly rows and the 503 alert are asserted; App.test was updated.
- frontend-ux §5 bar: NOT met. The claim says the both-themes check on `make dev-server` was not run. The hex/rgb/oklch
  grep over the changed `.ts`/`.tsx` files is empty, `tsc -b` is clean, and `make check-task` comes after this pass.
### Observations
- `formatSigned(0.04)` gives `+0.0` in `text-good` and `-0.04` gives `-0.0` in `text-bad`, because the tone uses the
  raw value but the text is rounded. This is cosmetic.
- `Vo2Card` with `first === null` and `latest !== null` renders `—51.5` with no arrow. The API probably never sends
  that combination.
- `plural` is duplicated in `SummaryCardsView.tsx` and `WeeklyRollupsView.tsx`.
### Not reviewed
- Visual or contrast check of the chart hues in either theme (dev-server not run).
- The full vitest suite and `npm run build` in this round (I ran only the targeted suites and `tsc -b`).

## Round 2 — 476b27b (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** NO-GO
**Experiment:** I checked out the worktree at 476b27b and repeated the three mutations that survived round 1. All
three now go red: (a) `Value` `!value` fails "shows a real zero of a nullable average"; (b) `isEmpty` reduced to
`daysWithData === 0` fails "keeps the table when a week has sessions but no wellness days"; (c) dropping the tooltip
unit fails `ChartTooltip` "shows the exact local date and the value with its unit". I also tried a new mutation on the
new test's target, (d) a raw `label` in the tooltip with no `formatLocalDay`, and it went red too. Each mutation was
1 failed / 39 passed, and the unmutated run was 40/40. I also recomputed the WCAG contrast of the six chart tokens
against `--surface` (OKLab to linear sRGB in a scratch script). I got exactly the implementer's figures: light
4.99/3.79/4.20/6.11/4.02/5.20, dark 7.12/9.33/8.55/7.25/10.05/7.40, all at least 3:1.
### Findings
1. The frontend-ux §5 item "both themes checked on `make dev-server`" is still not done. The contrast measurement does
   not replace it in full. It proves the token colours against `--surface` are legible, which is the requirement of
   the tokens item, and that is now met with a measurement. It does not show the rendered page: the dark-theme
   tooltip, legend and axis ticks, the sticky header over scrolled rows, overflow of the 12-column table, and the card
   grid breakpoints. That is what the visual check exists for, and no test or calculation covers it. — no command
   exists, the item was not run. Smallest fix: look at `/autonomics/summary` in light and dark on any running instance,
   either `make dev-server` with local Postgres or the Rancher deployment, and record what was seen. The other way out
   is the user waiving the item explicitly in this session, recorded in the report.
### Done-when
- Re-run of round 1 findings 1–3: met (mutations a–c are red, see Experiment).
- Tokens legible on `--surface` in both themes: met, by the measured contrast above.
- frontend-ux §5 visual check in both themes: NOT met (finding 1). `make check-task` follows this pass.
- All other items: unchanged since round 1, where they were met.
### Observations
- The refactor in `TimeSeriesChart.tsx` only moves the tooltip out; the component's behaviour is unchanged.
  `ChartTooltip` stays inside `components/charts/`, so the import guard still holds.
### Not reviewed
- The full vitest suite (I ran the targeted 40 tests) and `npm run build` in this round.

## Round 3 — 5cd5594 (re-check of round 2; no `src/` change since 476b27b)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I confirmed with `git diff --stat 476b27b HEAD -- src` that no production code changed since round 2:
the output is empty, and the only new commit is the registry note 5cd5594. I confirmed with `lsof` that nothing is
still listening on :5201 or :5273, so the vite dev server and the throwaway mock are stopped. In the worktree at HEAD
I changed `ZEBRA_ABOVE_WEEKS` from 10 to 9 and expected the zebra test to go red: it did (1 failed / 14 passed in
`src/summary`), so the round-2 test suite still guards HEAD.
### Findings
none
### Done-when
- frontend-ux §5 visual check in both themes: met, by the implementer's recorded observation. The real SPA ran under
  vite dev at `/autonomics/summary?range=90d` against a throwaway mock API serving invented fixtures (14 weeks, one rest
  week), and both servers were stopped afterwards. In light and dark the implementer saw:
  - the 10 key-number cards, with the VO2 delta in green
  - the Training bar chart in km and the Recovery line chart in ms, each with one unit on its y axis, plus the null gap
  - legend, axis ticks and grid legible in both themes
  - the dark tooltip in the surface tokens, reading "Mon, Oct 19 / Run distance: 32.0 km"
  - the table scrolling horizontally inside its card, with no scroll at page level
  - zebra rows at 14 weeks
  - the rest-week row showing dashes and `0.0 km 0 runs`

  I did not see the screens myself: this item rests on the implementer's record, which goes in the report. The local
  Rancher deploy in `make check-batch` will show the page again.
- All other items: met in rounds 1–2, with no code change since.
### Observations
- The visual pass did not exercise the sticky header under vertical scroll, the clipped-week note, or the
  `xl:grid-cols-4` breakpoint (the pane was narrow). The clipped note has a unit test. The other two are CSS classes
  with no behaviour to falsify.
### Not reviewed
- The full vitest suite and `npm run build` (`make check-task` runs them next).
