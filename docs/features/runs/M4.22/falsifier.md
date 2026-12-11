# M4.22 — falsifier

## Round 1 — 2324098a (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I made `isMonday` read the browser zone (`new Date(day).getDay()`); I expected the divider test to go
red; it did in PST (1 failed) but passed under `TZ=UTC` and `TZ=Asia/Tokyo`. I made the margin tone follow the sign;
the fired-above-threshold test went red. I dropped the baseline mark; the bar test went red. I set `PADDING = 0`; two
gateScale tests went red. I moved the end-of-strip label anchoring out of reach (`days.length + endCells`); all 11
strip tests stayed green. A throwaway render with `hrv.lowStatusDays: null` and settings loaded gave the HRV gate
text `HRVClear52.3 ms+7.8 vs floor60d base 50.1` with no `—` at all.
### Findings
1. A null HRV status count now disappears silently. At Base it was `—` with the title
   `No night in the window has an HRV status` (`ThrottleCardView.tsx:101` at f35b52c7). Now
   `settings !== null && day.hrv.lowStatusDays !== null && …` drops the ` · n/5 low` part, so a day with no HRV
   status reads as if the status rule did not exist. That breaks the Done-when "A null keeps today's `—` with a
   `title` saying why", and the claim's behaviour changes do not name it. Shown by rendering `greenDay` with
   `hrv: { ...greenDay.hrv, lowStatusDays: null }` and `throttleSettings`, then reading the HRV group's text.
   Smallest fix: when settings are loaded, always render ` · ` + `<Value value={lowStatusDays} format={String}`
   ` why="No night in the window has an HRV status" />` + `/5 low`, and add a test with a null count that asserts the
   dash and its title, next to the `1/5 low` case.
### Done-when
- (1) One strip, `grid-cols-2 sm:grid-cols-4`, no border or rounded box, `role="group"` with `aria-label` — met:
  `ThrottleCardView.test.tsx` and the mobile and desktop baselines.
- Order: label and verdict, hero `text-2xl`, margin in the verdict tone, bar, meta — met. Tone-from-sign mutation
  went red. Short sleep `+1h 30m vs 5h`, `+31m vs 5h` and `-50m vs 5h` are tested. Margin and bar are left out on
  null (tested).
- Bar and `gateScale.ts`: padded domain, null without a value — met. The padding and baseline-mark mutations went red.
- Meta lines with and without settings — met for the cases tested. NOT met for a null HRV status count (Finding 1).
- No wrap at 375 px in either theme — met: `new-dashboard-mobile-light.png` shows all four gates on one line each.
  A null keeps `—` with a title — NOT met for the HRV status count (Finding 1). Value and `prev` keep it.
- (2) Month ticks replace `strip-first`/`strip-last`, aligned to the 1st — met: indices 11 and 42 are tested, and the
  90-day shots show `Sep Oct Nov`.
- Monday dividers through all 5 rows, no width change, UTC parts — met. In the zoomed red-day desktop dark baseline
  there is a divider every 7 cells in each row. The zone mutation goes red only in a negative zone (see Observations).
- Softer light fills by `bg-good/80 dark:bg-good` on cells and legend — met (tested; Decision 2 A).
- Vitest tests that fail on Base — met by the claim (13 red at Base). My own mutations went red, except the end
  anchor.
- `make visual-accept` in its own commit (2324098 holds PNGs only), 18 PNGs, each listed in full in the report — met.
  The two extra `interactions.spec.ts/garmin-login-*-light.png` were opened old against new: only the dashboard
  behind the scrim changed. The report explains them under "Found, not fixed".
- Phone check — met: in the new mobile light baseline the by-day card top is about y 537, against about 1081 at Base.
- `make check` green — taken from the claim, not re-run. `make check-task` — pending, not mine to run.
### Observations
- The weekday test only catches a zone-dependent `isMonday` when the runner is in a negative zone, which is true
  of this Mac (PST). A `vi.stubEnv`/`TZ` pin is not needed, but note it.
- The end-of-strip right anchoring (`endCells`) has no test. A label near the right edge could overflow and nothing
  would turn red.
- The Short sleep hero uses `formatDurationHm`, which floors, while the margin rounds to the nearest minute. So
  18 040 s reads `5h 00m` with `+1m vs 5h`, and 4h 59m 40s would read `4h 59m` with `0m vs 5h` on a fired gate.
  This is cosmetic.
### Not reviewed
`make check` and `make visual` were not re-run. Of the 18 PNGs I opened only the mobile light dashboard (old and
new), the red-day desktop dark, and the garmin-login mobile (old and new). The 365-day label spacing at `sm` width
was checked only by reasoning: 12 labels over about 550 px.

## Round 2 — d34d6287 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** At d34d6287 I put back the round-1 HRV line (a bare `{day.hrv.lowStatusDays}` with no `Value`); I
expected the new null-count test to go red, and it did (1 failed, 12 passed). I put back the unfloored
`formatSignedDuration(value - thresholdS)`; the new rounding test went red (1 failed). Without mutations,
`npx vitest run src/throttle src/format` gave 119 passed.
### Findings
none
### Done-when
- A null keeps today's `—` with a `title` saying why — now met for the HRV status count too. The new test asserts
  the title `No night in the window has an HRV status` and the text `60d base 50.1 · —/5 low`. It goes red without
  the fix.
- The other items are unchanged since round 1 and still met. The fix touches only `ThrottleCardView.tsx` and its
  test, and no baseline changed (`git diff 2324098a..HEAD --stat`).
### Observations
The round-1 observations on the weekday test's zone dependence and on the untested `endCells` anchoring still stand
(informational). The Short sleep rounding observation is resolved: both sides floor to the minute, so 4h 59m 50s
now reads `4h 59m` and `-1m vs 5h`.
### Not reviewed
`make check` and `make visual` were not re-run (taken from the claim).
