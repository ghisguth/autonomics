# M1.44 — falsifier

## Round 1 — 6c39abe6 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I applied 11 one-line mutations in `worktrees/falsify-M1.44` and ran the charts, wellness and format
vitest suites (191 tests, all green at HEAD) for each: tooltip status on every entry, no tone order in the key, no
range values in `chartPoints`, earliest instead of latest caption day, no range ends in `yScale`, `dots` ignored,
`strokeDasharray` removed, a status-less dot filled `good`, range ends dropped from the collision check, status source
dropped from `metricsOf`, duplicate range keys allowed. 9 went red as expected; 2 survived (both equivalent at the
current call sites, see Observations). I then rendered a `TimeSeriesChart` with a `Balanced range` in jsdom, mocked the
wrapper's box and fired `mouseMove`; I expected the tooltip to read the band in a readable colour; it renders
`<p style="color: var(--surface-muted)">Balanced range: 50.0–60.0 ms</p>` on the `bg-surface` card.
### Findings
1. The tooltip line of every range is drawn in the band's subtle fill colour, so it cannot be read. Recharts gives an
   `Area` with `stroke="none"` the colour `fill` (`node_modules/recharts/lib/cartesian/Area.js:155-156`,
   `getLegendItemColor`), and `ChartTooltip` sets `style={{ color: entry.color }}`. That gives `--surface-muted`
   (oklch 96.7%) or `--good-subtle` (96.2%) text on `--surface` (100%) in light mode, and 27.8% / 26.6% on 21% in
   dark mode: a contrast of about 1.1:1. The brief's tooltip item (`52–60 ms`) is in the DOM but not visible. The
   legend had the same problem and was fixed by its `formatter`; the tooltip was not. To reproduce: a jsdom render
   with `ranges`, the `.recharts-wrapper` `getBoundingClientRect` mocked to 500x240, `fireEvent.mouseMove`, then read
   `.recharts-tooltip-wrapper`. Smallest fix: in `ChartTooltip`, give an array-valued entry (or a range key)
   `text-secondary` and no inline series colour, and add a vitest that asserts the style of that line.
### Done-when
- Charts vitest red/green (`TimeSeriesChart`, `yDomain`, `ChartTooltip`): met. All 191 tests in charts, wellness and
  format pass at 6c39abe6, and the mutations above turn the named tests red (the two-`M` break, the band raising the
  top tick, the dashed legend, the four dot fills and the muted dot, the key order, the `dots` series, the collision
  throw, `52–60 ms`, and `· Balanced` on one series only).
- Wellness vitest (`wellnessFamilies`, `WellnessView`, `labels`): met. The caption, range values and metrics tests go
  red under mutation. The M1.38 three-lines test is replaced; the claim names it.
- No hex colours, `npm run build`: taken from the claim (`make check` is green). I did not re-run them.
- Screenshots: NOT met. (a) The four `*-375-*.png` files are 375 px crops of a wider layout. The 375 px recovery
  capture cuts off the tab row, the toolbar and the chart's right edge. The brief asks for "a true 375 px viewport" and
  its Known traps say to use device emulation; the claim admits it is not a true viewport. (b) The data is synthetic
  from a mock API, not local Postgres after `POST /api/reprocess` as the brief asks. The claim's blocker (the local
  deployment predates M1.43) needs main or the user to accept it, or `make dev-server` against local Postgres with the
  M1.43 migrations applied.
- `make check` / `make check-task`: `make check` green per the claim; `make check-task` is main's job.
### Observations
- Two equivalent mutants. `metricsOf` without the status source passes because `hrvStatus` is already a recovery
  column. A duplicate range key throw is not covered by any test; it is beyond the brief.
- The legend icon of `Overnight HRV` is a teal (`--chart-2`) circle, but every dot on that chart is coloured by
  status, so the teal in the legend matches nothing in the plot (see `recovery-1280-light.png`). Consider a muted
  legend icon for a status-coloured series.
- `hasStatus(data, s)` runs once per dot, which is O(n^2) over the days. That is harmless at a year of days; it could
  be computed once per series.
- The `Balanced range` legend swatch (`--surface-muted`) is faint on the light card but visible in the screenshot.
### Not reviewed
Dark-mode contrast of the bands themselves beyond the screenshots, and `WeeklyRollupsView`/`BodyView` beyond their
suites passing (they are in the `src/components/charts` suite).

## Round 2 — 121c34ca (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** NO-GO
**Experiment:** In `worktrees/falsify-M1.44` at 121c34ca I reverted the `ChartTooltip` colour fix back to
`style={{ color: entry.color }}`. I expected "reads a range value as lo–hi with the unit" to go red, and it did:
1 failed, 6 passed. I restored the fix and replaced `byStatus.has(s.key)` with `false` in `TimeSeriesChart`. I expected
"fills each dot by its status token and a point without status muted" to go red, and it did: 1 failed, 79 passed. The
charts, wellness and format suites pass at HEAD (191/191).
### Findings
1. Round 1 Finding 1 (the tooltip range line was unreadable) is fixed. An array value gets `var(--text-secondary)`, and
   the test checks `style.color` with an entry colour of `var(--surface-muted)`, so it would catch a regression.
### Done-when
- Charts and wellness vitest red/green: met (191/191 at HEAD; the two new lines are proven by the mutations above).
- Screenshots: partly met.
  - 375 px viewport: met. All four `*-375-*.png` captures are 500 px wide images whose page is 375 CSS px, with a grey
    margin on the right. The tabs wrap to three rows, the toolbar fits and the HRV chart fits its card
    (`recovery-375-dark.png`). The 1280 captures and both themes are there.
  - Data source: NOT met. Every capture uses synthetic data from a mock API, not local Postgres after a local
    `POST /api/reprocess` (scope `daily`) as the item says. The stated blocker is real: the local deployment predates
    M1.43 and rejects `acuteLoad`, and a redeploy on the shared cluster is main's decision.
  - I do not accept this gap as met. Waiving it belongs to main or the user, not to me. If it is waived (or main
    redeploys and the captures are redone on local data), nothing else blocks: CODE is GO and every other item is met.
- `make check` / `make check-task`: as in round 1 (main runs `make check-task`).
### Observations
- Still open from round 1, informational only. The `Overnight HRV` legend icon is a teal circle that matches no dot on
  the plot. The duplicate-range-key throw has no test.
### Not reviewed
none (the diff since 6c39abe6 is two lines of production code and one test line).

## Round 3 — 121c34ca (re-check of round 2)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** HEAD has not changed since round 2 (121c34ca, no code change), so round 2's two reversions still hold:
the tooltip colour fix and the status lookup each turned their test red when undone. This round I checked the eight
real-data captures in `/tmp/autonomics/M1.44-screens/` (dated 17:39) against the brief's four visual claims. I expected
a band to be missing or cropped, a legend to leave out a band, or a 375 px layout that is really wider. None of these
happened.
### Findings
none
### Done-when
- Screenshots: met. The captures use local data after a local `POST /api/reprocess` (scope `daily`), the run the
  implementer reports on the user's word via main. I did not repeat it. They cover load and recovery, at 1280 px and at
  a true 375 px (a 500 px image whose page is 375 CSS px, with a grey margin to the right), light and dark.
  - The three load-focus lines each sit on a per-day `Target range` band, and the y axis fits the band.
  - `Acute load` is drawn with dots on its `Optimal range`.
  - The HRV dots are coloured green, orange or red by status, with the `Balanced / Unbalanced / Low` key under the
    legend, on a grey `Balanced range`, with a dashed `Low threshold` and the 7-day line.
  - The legends name every band (`Target range`, `Optimal range`, `Balanced range`, `Low threshold`).
  - The `Load focus` caption shows above the charts.
  - Bands read in both themes without a stroke, as the amendment asks.
- The other items are as in round 2 (vitest 191/191, `make check` green per the claim). `make check-task` is main's job.
### Observations
- In light mode the `Balanced range` band (`--surface-muted`) is faint on the white card, but it is visible.
- The `Overnight HRV` legend icon is still a teal circle that matches no dot on the plot.
- The report draft has no real values; its only figure is the row count of the reprocess. One line in its Screenshots
  bullet is over 120 columns (`target-range, focus-phrase ... through a`); rewrap it before committing.
### Not reviewed
none

## Round 4 — 5c234fe1 (NEW ROUND after make land)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I compared the lane's patch before and after the rebase.
`git diff beafbfd0 121c34ca | git patch-id --stable` and `git diff a60d5016 5c234fe1 | git patch-id --stable` both give
`56da6095`, so the six commits are the same change. In a fresh worktree at 5c234fe1 the full vitest suite passes: 54
files, 609 tests. I then re-applied my round 1 experiment there. I reverted the `ChartTooltip` range colour back to
`entry.color` and expected "reads a range value as lo–hi with the unit" to go red. It did: 1 failed, 6 passed.
### Findings
none
### Done-when
- Unchanged from round 3. All items are met. The vitest suite is now 609/609 on the rebased tree, and
  `make check-task` is main's job.
### Observations
- `git diff 121c34ca 5c234fe1 -- src/Autonomics/ClientApp` is not empty. Main brought in M1.36's SPA changes:
  `api/client.ts`, `api/queries.ts` and `settings/` (HR zones, reprocess), with their tests. So "main's incoming changes
  touch no ClientApp files" is not accurate. None of those files is in M1.44's Scope or in the lane's diff. The lane's
  patch-id is unchanged, and the full suite passes on the merged tree, so nothing conflicts.
- Still open from round 3: the `Overnight HRV` legend icon is a teal circle.
### Not reviewed
none
