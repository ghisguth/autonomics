# M1.40 — falsifier

## Round 1 — f7e6364c (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktree falsify-M1.40 I made three mutations of `WellnessView.tsx` and ran
`npx vitest run src/wellness` each time: (a) `{hiddenCount > 0 && (` -> `{true && (`: I expected red; "shows no
checkbox when every day has data" failed (1 failed, 18 passed). (b) the label `Hide {plural(...)}` ->
`Hide {hiddenCount} days`: I expected red; the singular test "Hide 1 day without data" failed. (c)
`checked={onlyWithData}`
-> `checked={true}`: I expected red; it stayed green (19 passed), see Observations. I also put the BASE
`WellnessView.tsx` (0b97012) under the new tests: the 3 new/changed tests failed, 16 passed, as claimed.
### Findings
none blocking
### Done-when
- Red vitest first, failing at BASE — met: BASE component under HEAD tests gives 3 failed (label 1 day, plural
  3 days, no checkbox when none hidden).
- No checkbox when no day is empty — met: test "shows no checkbox when every day has data"; mutation (a) turns it red.
- Label carries the count (`1 day`, `3 days`) via `plural` — met: both tests; mutation (b) turns the singular one red.
- Unticking shows the hidden rows — met: test clicks the box and finds "Wed, Nov 11"; HEAD 19 passed.
- Default stays on — met: `expect(box).toBeChecked()` in two tests; `useState(true)` unchanged.
- Scope — met: `git diff 0b97012 --stat` touches only `WellnessView.tsx` and `WellnessView.test.tsx`; `number.ts`,
  `BodyView.tsx`, charts and `wellnessFamilies.ts` untouched. `make check`, `make check-task`, report and end-task
  are the implementer's later steps.
### Observations
- Mutation (c) survives: the untick test never asserts `expect(box).not.toBeChecked()` after the click, so a checkbox
  that shows the rows but stays visually ticked would pass. One extra assertion would close it; not a Done-when item.
- The checkbox stays rendered after unticking (hiddenCount does not depend on `onlyWithData`), so the user can tick it
  again; correct, though no test pins it beyond (c).
### Not reviewed
`make check` (taken from the claim; not re-run per the skill).
