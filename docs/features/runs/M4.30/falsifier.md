# M4.30 — falsifier

## Round 1 — 35f78113 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M4.30` I made nine mutations, running the matching vitest files after each and
restoring the tree in between. (1) `isRed` changed to HRV-only: the new rule test went red, 1 failed of 19.
(2) `isRed` with sleep OR readiness: 2 red. (3) The tooltip range low end back on the default 1 decimal: 1 red.
(4) BodyView renders `ChangeStrip` beside the notice on an empty scale tab: the scale `it.each` case went red.
(5) BodyPage drops `!earlier.isError`: "keeps a notice when the earlier request fails" went red.
(6) BodyPage passes `known={true}`: the same test went red ("No readings yet" instead of the range text).
(7) The chevron loses `aria-hidden="true"`: still green. lucide-react sets `aria-hidden` itself when no a11y prop is
given (`buildLucideIconNode.mjs`), so the rendered DOM is the same. Not a defect.
(8) Chevron removed: red. (9) `list-none` removed: red.
Base production files (BodyView, BodyPage, ChartTooltip, StrengthRoutineView) with the HEAD tests: 9 red. That matches
the claim: tooltip 4, strength 1, BodyView 2, BodyPage 2.

### Findings
none

### Done-when
- (1) chevron — met: `group`, `list-none`, `[&::-webkit-details-marker]:hidden`, `group-open:rotate-90`; test is red
  without the chevron or without `list-none`.
- (2) tooltip decimals — met: `grep -n 'formatDecimal(value)' …/ChartTooltip.tsx` has no match. Test strings
  `52–60 ms`, `55 ms · Balanced` and `53 ms` are there, plus bpm, mmHg, brpm and an unknown unit. `units.test.ts` covers
  all 18 units of the Decision 3 table plus `widgets` (1).
- (3) `isRed` rule test — met: it calls `isRed` with `signal(...)` over all 8 RULE keys, and the HRV-only mutation turns
  it red. `throttle.ts` is untouched.
- (4) and (5) — met: the comment no longer says footer; the test title was changed and the assertions were not.
- (6) — met: `expectNoSidewaysScroll(page)` runs before `expectShot` in the family loop.
- (7) — met: one code path for both tabs, which renders the tabs plus `emptyNotice` only. On error, BodyPage shows
  "No readings in this range." with the upload button and no link, and shows nothing while pending (mutations 5 and 6).
- Base-failing vitest tests — met: 9 red on Base production code, green at HEAD (245 passed across 16 files).
- Visual pin — met: the `beforeRange` route matches the page's `from`/`to` formula; `earlierBodyReadings` reuses
  `blank`. The `body-tape` shot is light-only and waits for "Show it". I opened `empty-body-tape-mobile-light.png`:
  tabs plus the notice "Last reading Sat, Jun 27. Show it" plus upload, with no cards and no table.
  `strength-mobile-light.png` vs Base: the only change is a chevron in front of both "Sessions (13)" lines.
- Baselines — exactly the 6 listed files. They are in their own commit 35f7811 (PNGs only), not mixed into code.
  The report's `## Visual baselines` section is not written yet: `make end-task` checks it.
- `make visual` / `make check` / `make check-task` — I did not re-run them (`make check-task` is the implementer's
  step).

### Observations
- The `svg[aria-hidden="true"]` assertion in the StrengthRoutineView test cannot tell an explicit `aria-hidden` from
  lucide's default. The behaviour is right either way.
- The brief's commit plan put the strength baselines in the chevron commit; the implementer gave them a commit of
  their own. That is allowed, and better.

### Not reviewed
I did not re-run `make visual` (the claim says 70 passed after the accept). I opened only the mobile-light images:
I did not look at the dark or desktop strength PNGs or the desktop empty-body-tape PNG.
