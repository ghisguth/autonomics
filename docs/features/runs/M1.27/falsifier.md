# M1.27 — falsifier

## Round 1 — 3e0646f (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** NO-GO
**Experiment:** I made four changes in my worktree and ran `npx vitest run src/components/charts` for each.
(1) I dropped the `ticks` prop from `<YAxis>`, which brings back the BASE behaviour. I expected the two tick tests to go
red, and they did: "draws whole-number ticks" and "draws 0.1-step ticks" failed. (2) I set `MAX_TICKS` to 500, which
turns thinning off. Both thinning tests went red. (3) I made `axisWidth` use a fixed 1 character. Three width tests went
red, including the new "sizes the axis from the widest drawn tick". (4) I reverted `axisWidth` to the domain ends. All
38 tests stayed green, as the claim says. Once the ticks lie on the grid inside the domain, no tick label is wider than
the domain ends. `formatDecimal` always keeps 1 decimal, so the label length depends only on the integer digits and the
sign. The width change is a correct refactor, but with the new ticks no test can tell it apart from the old code. I
also called `yScale` directly on 12 data sets: constant values, 0, negative values, ranges that cross zero, 5-digit
values, 0.01..0.04, 12000..98000 and 49.9..51.85. Every tick list was on the 1/0.1 grid with 1/2/5 steps, had 7 ticks
or fewer and stayed inside the domain, with no binary noise (for example `1.2`, not `1.2000000000000002`).
### Findings
1. The visual check Done-when item is not met. `docs/features/runs/M1.27/visual.md` says no browser was driven and the
   check ran in jsdom. jsdom does not lay out or measure text, so it cannot show that "the unit label never touches a
   tick" at 375 px and 1280 px, which is what the item asks for. The width check there restates the unit-test formula.
   This is feasible here: M1.16 ran its visual check under `vite` with a mock API, and Playwright chromium is cached in
   `~/Library/Caches/ms-playwright`. Smallest fix: render VO2 (a span of 2 or more) and Steps or Active kcal at 375 px
   and 1280 px in a real browser. Add screenshots or a description of the real render to `runs/M1.27/`.
### Done-when
- Red test first: met. My mutation (1) reproduces BASE, and both tick tests fail without the `ticks` prop. They pass at
  HEAD with ticks `["50","51","52","53"]` and 0.1-step ticks for 1.31..1.72.
- Label clears the widest drawn tick: met as worded. The test reads the rendered tick texts and the axis width. It
  passes at BASE too (see Observations).
- Existing y-axis tests unchanged: met. `git diff 8fbf182 -- '*.test.ts*'` only adds lines.
- Bar axes unchanged: met. `yScale` returns `[0,"auto"]` with `ticks` `undefined` for bars and for no data. The
  five-digit width test is green.
- Visual check at 375/1280 px: NOT met (Finding 1).
- `make test-client`: re-run, 45 files and 431 tests passed. I did not re-run `make check` (the claim says it is green).
  `make check-task` and `end-task` come later.
- Scope: the diff touches exactly the 4 files the brief names, plus `runs/M1.27/visual.md`.
### Observations
- Mutation (4): the width test cannot fail on the width code alone. The bug in the brief (the `52.25` label) is fixed by
  the ticks change, not by the width change. This is acceptable because the brief does not ask for this test to fail at
  BASE.
- `axisWidth` measures `formatDecimal(tick)` (`"50.0"`), but Recharts draws `"50"`. This overestimates by 2 characters,
  so it is safe, and it is the formatter the brief asked for.
- A constant series (span 0) gets fractional ticks, for example `[49, 49.5, 50, 50.5, 51]`. This follows the brief's
  0.1 rule for spans below 2.
### Not reviewed
- A real browser render. That is the Finding.

## Round 2 — 75dbecd (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I checked both new screenshots for the two failures that Finding 1 was about. The first is fractional
VO2 ticks. The second is the rotated unit label touching the widest tick, which is the 5-digit `16000` on Steps. I
expected to see one of them at 375 px or 1280 px. Neither appears. VO2 shows only 50, 51, 52, 53 at both widths.
`ml/kg/min`, `steps` and `kcal` each sit clear of their tick column. I also re-applied mutation (1) at 75dbecd: I
dropped the `ticks` prop from `<YAxis>`. The 2 tick tests still go red (2 failed, 36 passed), so the proof still holds.
`git diff 3e0646f 75dbecd --stat -- src` is empty, so production code has not changed since round 1.
### Findings
none
### Done-when
- Visual check at 375 and 1280 px: met. `runs/M1.27/vo2-steps-kcal-375.png` and `vo2-steps-kcal-1280.png` are real
  headless Chrome renders of VO2, Steps (5 digits) and Active kcal. `visual.md` describes them.
- The other items are unchanged from round 1 and still met. Round 1 re-ran `make test-client` (431 passed). The
  `make check-task` and `end-task` items come after this round.
### Observations
- In the 375 px screenshot the chart cards run past the right edge of the window. `visual.md` says the page was
  clipped. The left axis, which is the subject of this task, is fully visible. The throwaway page may not have reflowed
  the cards to 375 px, so this image is not evidence about the right side of the chart at that width.
- Round 1's observation still holds: the width test passes at BASE as well. The implementer's report will say so.
### Not reviewed
none
