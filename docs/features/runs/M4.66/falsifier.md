# M4.66 — falsifier

## Round 1 — ccc48159 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I mutated every branch the diff adds in `snapshot.ts` and `TrainingSnapshotView.tsx` (13 mutations, each
restored) plus the two brief-named experiments and the projector's key line; 13 went red and 1 is inert-by-construction,
but the tile's sub-line renders the judged count as met ("5 days met" beside a "3 / 5" hero), which no test catches
because the test pins the wrong string.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | per-day `day.stepGoal` replaced with the window-latest goal (`snapshot.ts:180-185`) | Done-when 7 (brief exp 1) | caught: snapshot.test.ts 3 failed |
| E2 | `StepGoal = null` in the projector (`DailyWellnessProjector.cs:132`) | Done-when 7 (brief exp 2) | caught: DailyWellnessProjectorTests 2 failed (row.StepGoal null) |
| E3 | `stepGoal > 0` → `>= 0` (`snapshot.ts:183`) | fix: snapshot.ts:183 | caught: "skips" judged the goal-0 day (Nov 8 met) |
| E4 | `if (day.met)` → `if (!day.met)` (`snapshot.ts:193`) | fix: snapshot.ts:193 | caught: "3 / 5"→"2 / 5", "1 / 1"→"0 / 1", skips met 1→0 |
| E5 | `range.to === today` → `false` (`TrainingSnapshotView.tsx:210`) | fix: TrainingSnapshotView.tsx:210 (Amendment 1) | caught: window became Nov 6–12, "1 / 1" gone (today judged missed) |
| E6 | strip ternary: `met===null`→`false` and good/bad swapped (`TrainingSnapshotView.tsx:200`) | fix: TrainingSnapshotView.tsx:200 | caught: class array ["met","missed","unjudged",…] assertion red |
| E7 | label: `"no steps"`→`"null"`, goal-null branch → `", no goal"` (`TrainingSnapshotView.tsx:196`) | fix: TrainingSnapshotView.tsx:196 | caught: aria-label diff shows both flips |
| E8 | `if (latest === null)` → `if (judgements.length === 0)` (`snapshot.ts:201`) | fix: snapshot.ts:201 | caught: "is nothing" got an object instead of null |
| E9 | `.filter(inWindow)` → `.filter(() => true)` (`snapshot.ts:181`) | fix: snapshot.ts:181 | caught: out-of-span Nov 5/Nov 13 entered the judgements |
| E10 | sort comparator reversed (`snapshot.ts:182`) | fix: snapshot.ts:182 | caught: day order and `latest` flipped |
| E11 | `span ? "sm:col-span-2 xl:col-span-1" : undefined` inverted (`TrainingSnapshotView.tsx:97`) | fix: TrainingSnapshotView.tsx:97 (Amendment 2 grid) | caught: grid test line 87 `toContain("sm:col-span-2")` red |
| E12 | dropped `steps !== null &&` and `stepGoal !== null &&`, `>=`→`>` (`snapshot.ts:183`) | fix: snapshot.ts:183 | caught: "skips" array [met,missed,met,missed] instead of [null,null,null,true] |
| E13 | removed `if (compliance === null) return null;` (`TrainingSnapshotView.tsx:282`) | fix: TrainingSnapshotView.tsx:282 | caught: 11 view tests died on `compliance.met` of null, incl. the empty-state test |
| E14 | `${className ?? ""}` fallback dropped (`TrainingSnapshotView.tsx:53`) | fix: TrainingSnapshotView.tsx:53 | equivalent: removes only a literal "undefined" token from the four tiles' class list; no CSS rule, test or shot reacts at any captured viewport (375 px: `sm:` inert; 1280 px: `xl:` overrides) |
| E15 | the `day.steps === null \|\| day.stepGoal === null` half of the `continue` guard (`snapshot.ts:188`) | fix: snapshot.ts:188 | equivalent: `met` is null exactly when steps or goal is null or the goal is not positive, so whenever `met !== null` both are non-null and the extra guards cannot fire; they only narrow types for `latest` |
### Findings
1. The Daily steps sub-line states the judged count as met: `TrainingSnapshotView.tsx:289` renders
   `{plural(compliance.judged, "day", "days")} met`, so the brief's own example shape (3 met of 5 judged, pinned in
   `TrainingSnapshotView.test.tsx` as hero "3 / 5" + "5 days met") reads "5 days met" beside "3 / 5" — plain-English
   wrong under both other readings of Done-when 5 ("+ `days met`" as a literal label, or as the met count). —
   `cd src/Autonomics/ClientApp && npx vitest run src/dashboard/TrainingSnapshotView.test.tsx` (test pins "5 days met"
   while 3 days are met) — smallest fix: render `{plural(compliance.met, "day", "days")} met` (or the literal "days
   met") and update the pinned string in the same commit.
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/dashboard-desktop-light.png | 5-tile grid: VO2 max, Load focus, Acute:chronic, Last 7 days + Daily steps (Nov 5–11, hero, 7-cell green/red/grey strip, Steps trend); page +8 px | right: fifth tile sits in the xl row, no overlap, strip mixes met/missed/unjudged |
| pages.spec.ts/dashboard-desktop-dark.png | same five tiles on dark surface; strip colours keep contrast | right: theme-consistent, tile geometry matches light |
| pages.spec.ts/dashboard-mobile-light.png | full-page capture +242 px: tile stacked full-width under Last 7 days (one-column grid) | right: span behaviour, strip and link intact at 375 px |
| pages.spec.ts/dashboard-mobile-dark.png | same stacked tile on dark | right: no clipping, colours legible |
| interactions.spec.ts/garmin-login-desktop-light.png | login dialog over dashboard; five-tile grid below | right: overlay unchanged, tile not disturbed |
| interactions.spec.ts/garmin-login-mobile-light.png | login dialog over full page; tile at bottom | right: dialog unchanged, stacked tile below intact |
| interactions.spec.ts/sync-details-desktop-light.png | sync drawer open; tile below | right: drawer unchanged, five-tile grid below |
| interactions.spec.ts/sync-details-mobile-light.png | drawer over full page; tile at bottom | right: drawer unchanged, stacked tile below |
| interactions.spec.ts/strip-day-tags-desktop-light.png | day-tag popover open; tile below | right: popover anchored as before, five-tile grid below |
| interactions.spec.ts/strip-day-tags-mobile-light.png | popover over full page; tile at bottom | right: popover unchanged, stacked tile below |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | Condition Red banner + five tiles; tile shows judged strip | right: banner and tile coexist |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | Condition Red on dark + tile | right: banner and tile coexist on dark |
| scenarios.spec.ts/red-day-dashboard-mobile-light.png | Condition Red, full page +242 px, tile at bottom | right: banner intact, stacked tile below |
| scenarios.spec.ts/red-day-dashboard-mobile-dark.png | Condition Red dark, tile at bottom | right: banner intact, stacked tile below |
| scenarios.spec.ts/empty-dashboard-desktop-light.png | tile reduced to "No step goals in the last 7 days" + link (smallest diff, 6.8k px: text-only tile) | right: empty state per brief |
| scenarios.spec.ts/empty-dashboard-desktop-dark.png | same empty line on dark | right: empty state per brief, dark surface |
| scenarios.spec.ts/empty-dashboard-mobile-light.png | empty line in stacked tile | right: empty state per brief at 375 px |
| scenarios.spec.ts/empty-dashboard-mobile-dark.png | empty line on dark, stacked | right: empty state per brief, dark |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | expired-session banner + full tile | right: banner intact, five-tile grid below |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | expired banner on dark + tile | right: banner intact, five-tile grid below |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png | banner + stacked tile | right: banner intact, stacked tile below |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png | banner dark + stacked tile | right: banner intact, stacked tile below |
| scenarios.spec.ts/api-error-dashboard-desktop-light.png | api-error banner + tile | right: banner intact, five-tile grid below |
| scenarios.spec.ts/api-error-dashboard-desktop-dark.png | api-error dark + tile | right: banner intact, five-tile grid below |
| scenarios.spec.ts/api-error-dashboard-mobile-light.png | api-error + stacked tile | right: banner intact, stacked tile below |
| scenarios.spec.ts/api-error-dashboard-mobile-dark.png | api-error dark + stacked tile | right: banner intact, stacked tile below |
### Outside the change
none
### Done-when
- migration adds nullable `step_goal` with down drop, no app_settings — met: diff of
  `db/migrations/20261217000200_daily_wellness_step_goal.sql` (ADD COLUMN / DROP COLUMN); no settings file in
  `git diff --stat`
- projector v4 + mapping + carry-through — met:
  `dotnet test src/Autonomics.Analytics.Tests --filter-class '*DailyWellnessProjectorTests'` → Passed! in falsify
  worktree; E2 red proves the line
- wire contract + golden baselines — met: `dotnet test src/Autonomics.Tests --filter-class '*WireContractTests'` →
  Passed!; `api-wellness.json` stepGoal 11968/12021/12074… (+53/day, varying)
- snapshot.ts metrics + stepsCompliance — met: 19 metrics incl. steps/stepGoal; E1/E3/E4/E8/E9/E10/E12 all red; green
  suite 4 files 133 passed
- TrainingSnapshotView tile — NOT met: sub-line renders judged as met ("5 days met" beside "3 / 5"); Finding 1. Hero,
  strip colours, aria labels, latest line, empty state, link, `xl:grid-cols-5` + below-xl span all met
  (E5/E6/E7/E11/E13)
- red-first tests — met: implementer's red-at-base plus 13 mutations red in my worktree, green after restore
- falsifier experiments — met: E1 (3 failed) and E2 (2 failed) re-run here
- the two dotnet test commands — met: both Passed! from the falsify worktree
- make visual green + spec grep — met (grep): `pages.spec.ts:17`, `scenarios.spec.ts:6,15,43,54`,
  `interactions.spec.ts:8,19,31` exactly; make visual itself not re-run here (cost) — 26 baselines judged from pixels
  above and size deltas (mobile +242 px full-page, desktop +8 px)
- make check then check-task — pending: check-task and the report run after this round
### Observations
- the new migration lacks the trailing newline every other migration ends with (`tail -c1` shows `;` vs `\n`).
- Amendment 2's "check that `snapshotWindows` fetches back to seven days before today" is satisfied view-side
  (`stepsWindow` in `TrainingSnapshotView.tsx:210`) rather than inside `snapshotWindows`; that placement is the safer
  one — `windows.week` is shared with WeekTile — and the behaviour is pinned by "never counts today as missed".
- The three documented deviations (Row/Entity/DbContext/ToEntity riding in the migration commit,
  `WellnessComponentTests.cs:76` 53→54 outside the Touch list, type mirrors in the storage commit) are each forced by an
  existing pin or by keeping intermediate commits green; none changes behaviour.
### Not reviewed
- `make visual` not re-run (server + Playwright cost); the 26 accepted baselines were judged from pixels instead.
- `ReprocessComponentTests` end-to-end backfill not re-run here (heavy build); covered by the implementer's green run
  and my WireContractTests run.
- the 640–1279 px viewport has no shot and no test; the span class is the only thing that would differ there.

## Round 2 — 0103a80d (re-check of round 1)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I re-applied Round 1's Finding 1 in the falsify worktree at 0103a80 — sub-line back to
`plural(compliance.judged, "day", "days")} met` — expecting the moved pin to go red; it did (1 of 16 failed,
"Unable to find an element with the text: 3 days met"), and after `git restore` the full SPA suite passes (1333).
I pixel-diffed all 22 baselines 0103a80 re-accepted against ccc4815: each differs only in one 7x9 px glyph box
(the sub-line digit 7→3), the 4 empty-state shots are byte-identical, and the three shots I opened full-size read
"3 days met" beside hero "3 / 7" with 3 of 7 green strip cells.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `plural(compliance.met, …)` → `plural(compliance.judged, …)` at `TrainingSnapshotView.tsx:292` in the falsify worktree, `npx vitest run src/dashboard/TrainingSnapshotView.test.tsx`, then `git restore` | fix: TrainingSnapshotView.tsx:292 (Round 1 Finding 1, Done-when 5) | caught: 1 failed of 16, `Unable to find an element with the text: 3 days met` (mutation renders "5 days met" beside "3 / 5") |
| E2 | `magick compare -metric AE` plus a difference bounding box for all 22 baselines 0103a80 re-accepted, `cmp` for the 4 empty-dashboard shots | gate: make visual baselines (the re-acceptance) | caught: every changed shot's whole diff is one 7x9 px box at the sub-line (digit 7→3, AE 10–13 px); the 4 empty shots AE=0 — the re-acceptance moved exactly the wording and nothing else |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/dashboard-desktop-light.png | opened full-size: tile hero "3 / 7", sub-line "3 days met", 3 green + 4 red strip cells, "7,781 / 10,000 steps", Steps trend link; vs ccc4815 only the 7x9 px digit box differs | right: sub-line equals the met count and the green cells; five-tile xl row intact |
| pages.spec.ts/dashboard-desktop-dark.png | same tile on dark; only the sub-line digit box differs (AE 10) | right: theme-consistent, met 3 equals green cells |
| pages.spec.ts/dashboard-mobile-light.png | opened full-size: stacked tile, "3 / 7", "3 days met", 3 green + 4 red; only the digit box differs | right: one-column stack and span behaviour unchanged at 375 px |
| pages.spec.ts/dashboard-mobile-dark.png | same stacked tile on dark; only the digit box differs | right: no clipping, colours legible |
| interactions.spec.ts/garmin-login-desktop-light.png | login dialog over dashboard; tile below; only the digit box differs (bbox y 906) | right: overlay unchanged, wording correct below it |
| interactions.spec.ts/garmin-login-mobile-light.png | dialog over full page; only the digit box differs | right: dialog unchanged, stacked tile below |
| interactions.spec.ts/sync-details-desktop-light.png | drawer open; tile below; only the digit box differs | right: drawer unchanged, five-tile grid below |
| interactions.spec.ts/sync-details-mobile-light.png | drawer over full page; only the digit box differs | right: drawer unchanged, stacked tile below |
| interactions.spec.ts/strip-day-tags-desktop-light.png | day-tag popover open; tile below; only the digit box differs (bbox y 1195) | right: popover anchored as before, wording correct |
| interactions.spec.ts/strip-day-tags-mobile-light.png | popover over full page; only the digit box differs | right: popover unchanged, stacked tile below |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | Condition Red banner + tile; only the digit box differs | right: banner and tile coexist, wording correct |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | opened full-size: Condition Red on dark, tile "3 / 7", "3 days met", 3 green + 4 red on dark surface; only the digit box differs | right: banner intact, wording correct on dark |
| scenarios.spec.ts/red-day-dashboard-mobile-light.png | Condition Red, full page, stacked tile; only the digit box differs | right: banner intact, stacked tile below |
| scenarios.spec.ts/red-day-dashboard-mobile-dark.png | Condition Red dark, stacked tile; only the digit box differs | right: banner intact, stacked tile below |
| scenarios.spec.ts/empty-dashboard-desktop-light.png | AE=0 vs ccc4815: byte-identical; the empty state shows "No step goals in the last 7 days" and no plural sub-line, so the wording change cannot reach it | right: empty state per brief, untouched (Round 1 judged the pixels) |
| scenarios.spec.ts/empty-dashboard-desktop-dark.png | AE=0: byte-identical, same reason | right: empty state per brief on dark (Round 1) |
| scenarios.spec.ts/empty-dashboard-mobile-light.png | AE=0: byte-identical, same reason | right: empty state per brief at 375 px (Round 1) |
| scenarios.spec.ts/empty-dashboard-mobile-dark.png | AE=0: byte-identical, same reason | right: empty state per brief on dark, stacked (Round 1) |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | expired-session banner + tile; only the digit box differs | right: banner intact, wording correct |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | expired banner on dark + tile; only the digit box differs | right: banner intact, wording correct |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png | banner + stacked tile; only the digit box differs | right: banner intact, stacked tile below |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png | banner dark + stacked tile; only the digit box differs | right: banner intact, stacked tile below |
| scenarios.spec.ts/api-error-dashboard-desktop-light.png | api-error banner + tile; only the digit box differs | right: banner intact, wording correct |
| scenarios.spec.ts/api-error-dashboard-desktop-dark.png | api-error banner on dark + tile; only the digit box differs | right: banner intact, wording correct |
| scenarios.spec.ts/api-error-dashboard-mobile-light.png | banner + stacked tile; only the digit box differs | right: banner intact, stacked tile below |
| scenarios.spec.ts/api-error-dashboard-mobile-dark.png | banner dark + stacked tile; only the digit box differs | right: banner intact, stacked tile below |
### Outside the change
none
### Done-when
- migration adds nullable `step_goal` with down drop, no app_settings — met: `git diff ccc4815..0103a80` touches the
  migration only to add the trailing newline (`od -c` now ends `;\n`, Round 1 observation closed); no settings file in
  the lane diff
- projector v4 + mapping + carry-through — met: carried from Round 1 (no C# change since ccc4815; Round 1 E2 red
  proves the line)
- wire contract + golden baselines — met: carried from Round 1 (no C# or golden change since)
- snapshot.ts metrics + stepsCompliance — met: carried from Round 1 (E1/E3/E4/E8/E9/E10/E12 red there); `snapshot.ts`
  is absent from `git diff --stat ccc4815..0103a80`
- TrainingSnapshotView tile — met: sub-line is now `plural(compliance.met, "day", "days")} met`
  (`TrainingSnapshotView.tsx:292`); Round 1 Finding 1 re-applied goes red on the moved pin (E1 here); full SPA suite
  1333 passed in the falsify worktree; shots read "3 days met" == hero met count == green cells
- red-first tests — met: carried from Round 1; the moved pin "3 days met" fails on the judged-count mutation (E1)
- falsifier experiments — met: Round 1 E1/E2 (brief's two) re-run green there on unchanged code; this round's E1/E2
  above
- the two dotnet test commands — met: carried from Round 1 (no C# change since those green runs)
- make visual green + spec grep — met: specs untouched since Round 1's grep (`diff --stat` lists no `.spec.ts`);
  0103a80 re-accepts in its own `tests:` commit per Amendment 2; E2 here shows the accepted shots carry only the
  wording fix; implementer's `make visual` green (86 passed, 26 skipped) per claim, not re-run here
- make check then check-task — pending: check-task and the report run after this round
### Observations
- the trailing-newline fix rides in the `spa:` commit 4d7f247 rather than a db commit; harmless, informational.
- 0103a80's message says 26 baselines re-accepted; 22 files change and the 4 empty-dashboard shots stay byte-identical
  (AE=0) because the empty state has no plural sub-line — consistent, informational.
### Not reviewed
- `make visual` not re-run (server + Playwright cost); judged from the AE/bounding-box diff and three full-size shots.
- the two dotnet test commands not re-run (no C# or migration-semantics change since Round 1's green runs).
- the 640–1279 px viewport still has no shot and no test (carried from Round 1).
