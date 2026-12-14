# M6.23 — falsifier

## Round 1 — defc75aa (first pass)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** In `worktrees/falsify-M6.23` I mutated the strip's baseline window from
`full.slice(-(BASELINE_WEEKS + 1), -1)` to `full.slice(-BASELINE_WEEKS)` (W inside the mean); I expected the
4-week-mean test to go red. It did:
`expected 'Total load400.0+50.04-week mean: 312.5' to be 'Total load400.0+50.04-week mean: 237.5'`, and the
clipped-week test's "mean of the 3 weeks before" branch
flipped to "4-week mean". Two more neuterings: `weekToDate: null` reddened "names the week to date when the
last week is clipped" (`Unable to find an element with the text: week to date: 400.0 load · 6 runs · 3d`);
reverting the Training series to `runDistanceKm`/`km` reddened "plots total load on the Training chart" and the
rollups unit-consistency test (`expected [ 'runDistanceKm' ] to deeply equal [ 'totalLoad' ]` — the claim's
Base-red message verbatim). A fourth probe: removing the `!isEmpty(last)` guard on weekToDate kept all 7
strip+SummaryPage tests green (untested branch, observation 1). Restored after each;
`git status --porcelain` clean each time. At HEAD in my worktree the four summary suites are 24/24 green and
`make visual` is `76 passed`, exit 0.

### Findings
None blocking.

### Done-when
- Strip between `SummaryCardsView` and `<h2>Weekly rollups</h2>`, accessible name "Weekly review", six metrics
  with value, signed change vs the prior full week and a muted mean sub-line, plus the clipped week-to-date
  sub-line — met: `WeeklyReviewStrip.test.tsx` and `SummaryPage.test.tsx` green (24/24 across the four summary
  suites in my worktree); all 8 changed `/summary` baselines opened — card position, tiles, `week of Nov 9` and
  `week to date: 156.2 load · 1 run · 3d` render as claimed.
- Training chart plots `totalLoad`, unit `load` — met: `weeklyCharts.test.ts` "plots total load on the Training
  chart" green; EXP3 revert reddens it; shots show the load axis (`428 load · avg 441.4`) with faded partial bars.
- The named vitest tests fail on Base and pass after — met: 4/4 green at HEAD in my worktree; at Base the
  component and its test file do not exist (diff shows `new file mode`), so the strip and SummaryPage tests fail
  on import; EXP3 reproduces the claimed weeklyCharts Base-red message verbatim.
- Falsifier experiment on the baseline window — met: this round. The literal "last four → last five" variant is
  clamped by the five-week fixture (`slice(-6, -1)` equals `slice(-5, -1)` over five elements, by slice
  semantics), so I ran the set-changing window mutation (include W); the 4-week-mean test went red. Restored.
- `make visual` green; every `/summary` shot may change, every other shot byte-identical — met: re-ran at HEAD in
  my worktree, `76 passed`, exit 0; the diff stat shows exactly the 8 `/summary` baselines changed (pages
  desktop/mobile × light/dark, empty-summary × 4), none added or deleted; all 8 opened and match their claim
  lines; the other shots pass against unchanged baselines.
- `make check` then `make check-task` green — not re-run by me: `make check` is reported GREEN in the claim and
  the skill forbids the falsifier redoing it (the diff carries no C# or Python file); `make check-task` is the
  implementer's gate after this GO, by process.

### Observations
- The week-to-date sub-line is pinned only in its positive case. Two branches carry no test: the
  `!isEmpty(last)` guard (removing it keeps all 7 strip+SummaryPage tests green — run this round) and the
  `days < 7` condition (a full trailing week wrongly gaining a sub-line is caught by nothing). Both behaviours
  are sensible; a fixture with two full non-empty weeks plus an empty clipped trailing week would pin the first.
- The claim's fixture disclosure checks out: `visual/fixtures/summary.ts` builds weekly `sleepS` as the mean of
  daily sleep while the wire contract (`WeeklyRollups.cs:74`) is a weekly sum, so the shots' Sleep tile
  (`0h 56m`) and the table's `total 6h 37m` disagree semantically. The product code follows the contract per the
  Amendment; the fixture is outside Scope and pinned by `fixtures.test.ts`.
- Subject-reword disclosure verified: `tools/check.py` `AREAS` contains no `summary`, so `spa:`/`tests:` are the
  gate-valid areas and all four subjects match `SUBJECT`.
- Old (Base) versions of the other five PNGs were not opened: their byte sizes match the diff stat's before side,
  and the three I opened (`summary-desktop-light`, `summary-mobile-dark`, `empty-summary-desktop-light`) confirm
  the delta pattern — no strip card, Training chart on the km axis, identical table rows.

### Not reviewed
- `make check` / `make check-task` re-runs (skill and process; claim reports `make check` GREEN).
- Red-first runs at Base (files absent at Base per the diff; EXP3 output matches the claimed Base red verbatim).
- Full client suite re-run (the four affected summary suites were re-run; claim reports 1017/1017).
