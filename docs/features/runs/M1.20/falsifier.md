# M1.20 — falsifier

## Round 1 — 7a31854 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** In a detached worktree at 7a31854 I mutated production lines one at a time and ran
`npx vitest run src/settings src/api` (110 tests). Red, as expected: no form reset after 201, `ruleCount` guard
removed, 409 routed to the form alert instead of `validFrom`, `typeKeys` not trimmed, reprocess status ignoring
`activityRows`. Still GREEN (expected red): (a) the **Move rule N down** button wired to `moveRule(rules, index, -1)`;
(b) `activityResources` cut to `["summary", "runs"]` (no `weekly`, no `strength`); (c) `SettingsPage.submit` ignoring
client-side rule parse errors (`if ("errors" in request)` only, sending `rules: []`, i.e. wiping every rule);
(d) `setRulesDraft(null)` removed from the save's `onSuccess`; (e) HR 400 `others` lines dropped.
### Findings
1. Move down is unproven: the Done-when test item says "move up/down swaps order in PUT payload"; only Move up is
   clicked (`RunRulesEditorView.test.tsx`, `SettingsPage.test.tsx`), `rules.test.ts` tests `moveRule` but not the
   button wiring — mutation (a) stays green. Smallest fix: click "Move rule 1 down" in a `SettingsPage` run-rules test
   and assert the PUT order (or assert `onChange` with `[second, first]` in the view test).
2. Reprocess invalidation of `["weekly"]` and `["strength"]` is unproven: the test seeds only `summary` and `runs`
   — mutation (b) stays green. Smallest fix: seed `["weekly", …]` and `["strength", …]` too and assert
   `isInvalidated`.
3. Vacuous test: "sends nothing for a rule number that is not a number" never clicks Save (and `type="number"` in
   jsdom drops "x" anyway), so `puts()` is empty whatever the code does — mutation (c), which would PUT `rules: []`,
   stays green. Smallest fix: type a value the client rejects that jsdom keeps (e.g. `2.5` into "HR zone (1-5)
   (rule 1)"), click Save, assert no PUT and the "Enter a whole number" description on that input.
### Done-when
- `api/client.ts` + test (`postJson`, `fetchHrZoneProfiles`, `appendHrZoneProfile`, `reprocessActivities`) — met:
  client.test.ts asserts method, headers, body and the 201 body; reprocess body is exact.
- `HrZonesSectionView` table, empty state, append-only form, 201/400/409 — met: view + page tests; mutations of
  reset, `$.` strip and 409 routing go red.
- `RunRulesEditorView` inputs, icon buttons (`min-h-11 min-w-11`, aria-labels), single Save, rule-error binding —
  code met; proof NOT met for Move down (finding 1).
- Reprocess button (disabled while running, status, alert with detail or title, invalidation of four resources) —
  code met; proof NOT met for `weekly`/`strength` invalidation (finding 2).
- Co-located tests list — NOT met in full: "move up/down" reorder (finding 1). Others present and red under mutation.
- `npm run build` 0 errors, hex grep empty — met (worktree at 7a31854: build=0, tsc=0, lint=0, vitest 40 files /
  336 tests pass, hex grep exit 1). Scope: no file outside `ClientApp/src` changed.
- Both themes on `make dev-server` — NOT met: no output. Not a code defect; either do it or record it in the report as
  a deviation handed to the user (the brief lists it, so it cannot be silently dropped).
- `make check` / `make check-task` — check claimed green; check-task is run after the stamp (not mine to run).
### Observations
- Mutation (d): after a save the rules draft is cleared; without it the page still looks pristine because the stored
  rules equal the draft. Harmless today; a test would only matter if the server ever normalizes rules.
- Mutation (e): HR 400 keys with no input go to the form alert, untested; not a Done-when item.
- Rule rows use `key={index}`: after a move, focus stays on the row index, not the moved rule. Cosmetic.
- Field errors left from a 400 stay keyed by index after a move/remove until the next save.
- `activityRows: null` renders "Reprocessed 0 activities".
### Not reviewed
- Visual/theme rendering and touch-target layout in a browser.

## Round 2 — 9ca73e0 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the worktree at 9ca73e0 I re-applied each round-1 mutation that had stayed green and ran
`npx vitest run src/settings src/api` (111 tests; 111 pass unmutated). Move-down button wired to offset -1: red
("moves a rule down in the PUT"). Invalidation list cut to `["summary", "runs"]`: red; cut only `strength`: red.
Submit guard ignoring rule parse errors (PUT with `rules: []`): red ("sends nothing for a fractional rule zone and
says why"). Variant that still sets the field errors but also sends the PUT: red (that test plus the two throttle
"sends nothing" tests), so the new `puts()` assertion bites as well as the description assertion.
### Findings
none
### Done-when
- Rules editor reorder (move up and move down in the PUT): met, both directions are now tested and go red under
  mutation.
- Reprocess invalidates `summary`, `weekly`, `runs`, `strength`: met, each is asserted (dropping one goes red).
- Client-side rejection of a bad rule number: met, a real test now (Save clicked, field error, no PUT).
- Both themes on `make dev-server`: not run (headless). The implementer is recording it in the report as a deviation
  handed to the user. I accept that as disclosed, not as done; the user should do the visual check.
- Other items: unchanged since round 1 (met). Production code is unchanged since 7a31854: only
  `SettingsPage.test.tsx` and `registry.yaml` changed.
### Observations
Round-1 observations stand (the rules draft reset after a save, HR 400 `others`, `key={index}` focus, stale indexed
errors after a move, "Reprocessed 0 activities" on null).
### Not reviewed
- Visual/theme rendering in a browser.
