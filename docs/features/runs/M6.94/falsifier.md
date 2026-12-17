# M6.94 — falsifier

## Round 1 — 09232c68 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** I mutated every added branch and each ring path; nine caught, the tagged Tags-span ring escaped (E13).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | marker guard to days.length > 0 | fix: ThrottleStripView.tsx:196 | caught: bar test red, 8 children |
| E2 | bar slot index shifted +1 | fix: ThrottleStripView.tsx:202 | caught: bar, roving, ArrowLeft red (3) |
| E3 | tabbableIndex to bare selectedIndex | fix: ThrottleStripView.tsx:123 | caught: roving, deselect red (2) |
| E4 | prev disabled clamp to false | fix: ThrottleStrip.tsx:56 | caught: prev/next test red |
| E5 | next disabled clamp to false | fix: ThrottleStrip.tsx:60 | caught: prev/next test red |
| E6 | moveSelection lower clamp dropped | outside: ThrottleStripView.tsx:125 | escaped: throw swallowed, 63 green |
| E7 | ArrowLeft to index + 1 | fix: ThrottleStripView.tsx:130 | caught: ArrowLeft test red |
| E8 | onFocus handler deleted | fix: ThrottleStripView.tsx:166 | caught: deselect test red |
| E9 | ring re-added to Condition cells | fix: ThrottleStripView.tsx:167 | caught: bar, roving red (2) |
| E10 | toolbar role and label removed | fix: ThrottleStripView.tsx:152 | caught: toolbar test red |
| E11 | BASE components, HEAD tests, suite run | Done-when 8 | caught: 7 failed / 56 passed |
| E12 | tabbableIndex clamp to bare lastFocused | fix: ThrottleStripView.tsx:123 | equivalent: index always in range |
| E13 | ring re-added to tagged Tags span | bug class: ThrottleStripView.tsx (ring over data) | escaped: 63 passed |
### Findings
1. The bar test's ring scan renders the view with no tags, so the tagged Tags row span — a path the old
   ringOf painted — can carry a ring with every test green.
   Command: in W add `ring-2 ring-inset ring-brand` to the tagged Tags span (ThrottleStripView.tsx:191),
   `npx vitest run src/throttle/` -> Tests 63 passed (E13).
   Smallest fix: give the bar test one tagged day via the `tags` prop so its scan covers the tagged span.
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| strip-day-tags-mobile-light.png | old: ring band over the Nov 4 column | right: bar under Tags row, fills kept |
| strip-day-tags-desktop-light.png | old: blue cells in the Nov 4 column | right: bar under Tags row, chevrons added |
### Outside the change
ThrottleStripView.tsx:125 (moveSelection clamp, pre-existing): with `Math.max(0, to)` removed, ArrowLeft on the
first day throws inside the handler, which jsdom swallows, and the suite stays 63 passed (E6); the clamp test
pins selection and focus, which the throw leaves unchanged. File with `tools/arg.py add --kind fix --fixes none`.
### Done-when
- Toolbar role and name — met: -t toolbar filter -> 1 passed; E10 shows the test bites.
- Bar, no ring — NOT met: a ring on the tagged Tags span passes all tests (E13); the scan renders tagless.
- Focus style on the cells — met: keyboard -t filter -> 1 passed (pins the three focus classes).
- Deselect keeps the clicked cell tabbable — met: -t deselect filter -> 1 passed; E3, E8 bite.
- ArrowLeft and clamps — met: -t ArrowLeft filter -> 1 passed; E7 (as +1) red.
- Prev/next buttons — met: -t prev/next filter -> 1 passed; E4, E5 bite; h-11 w-11 and labels in the diff.
- Comment on cellBase, selectedRing doc deleted — met: diff hunk at ThrottleStripView.tsx:9-12.
- Red first at Base — met: E11 -> 7 failed / 56 passed; claim says 6 / 57 (keyboard test, 2c5102c, is the 7th).
- Falsifier experiments — met: the five named ones re-run and red (E4, E7, E8, E9, E10).
- make visual green, baselines own commit — met: make visual 86 passed exit 0; f295964 holds only the PNGs.
- make check then make check-task — pending: gate re-runs after the GO; claim records check GREEN at 09232c68.
### Observations
The claim's red-at-base line says 6 failed / 57; measured 7 failed / 56 because the keyboard test modified by
2c5102c is also red at BASE; the report should list seven. Full SPA suite at HEAD: 85 files / 1220 passed.
### Not reviewed
make check and make check-task (gates after the GO).

## Round 2 — 409845bb (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied E13, ring on the tagged Tags span; expected the bar test red; it went red, clean passes.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E14 | In W added `ring-2 ring-inset ring-brand` to the tagged Tags span, ThrottleStripView.tsx:191 (E13 re-run); bar test clean first, whole src/throttle/ dir after restore | bug class: ThrottleStripView.tsx:191 (ring over data, the defect round 1's E13 escaped) | caught: with the ring the bar test is red (1 failed, 16 passed); clean 17 passed; dir 63 passed; W restored, status clean |
### Findings
none
### Outside the change
ThrottleStripView.tsx:125 (moveSelection clamp, pre-existing, unchanged by the fix diff): with `Math.max(0, to)`
removed, ArrowLeft on the first day throws inside the handler, which jsdom swallows, and the suite stays green
(round 1, E6); the clamp test pins selection and focus, which the throw leaves unchanged.
File it with `tools/arg.py add --kind fix --fixes none`.
### Done-when
- Toolbar role and name — met: round 1 -t toolbar filter -> 1 passed; the fix diff touches only the bar test.
- Bar, no ring — met: E14 — ring on the tagged Tags span turns the bar test red; clean 17 passed.
- Focus style on the cells — met: round 1 keyboard -t filter -> 1 passed; untouched by the fix diff.
- Deselect keeps the clicked cell tabbable — met: round 1 -t deselect filter -> 1 passed; E3, E8 bite; untouched.
- ArrowLeft and clamps — met: round 1 -t ArrowLeft filter -> 1 passed; E7 as +1 red; untouched.
- Prev/next buttons — met: round 1 -t prev/next filter -> 1 passed; E4, E5 bite; untouched.
- Comment on cellBase, selectedRing doc deleted — met: round 1 diff hunk at ThrottleStripView.tsx:9-12; untouched.
- Red first at Base — met: round 1 E11 -> 7 failed, 56 passed; untouched.
- Falsifier experiments — met: round 1 re-ran the five named ones red; E14 re-applies the defect round 1 found.
- make visual green, baselines own commit — met: round 1 make visual 86 passed exit 0; f295964 holds only the PNGs.
- make check then make check-task — pending: gates after the GO; claim records make check GREEN at 409845bb.
### Observations
none
### Not reviewed
make check and make check-task (gates after the GO); the full SPA suite outside src/throttle/ (the fix diff touches
only the bar test; round 1 ran it green at 85 files, 1220 passed).