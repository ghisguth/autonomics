# M6.96 — falsifier

## Round 1 — e25ab19a (first pass)
**CODE:** n/a (T1)
**Class:** —
**TASK:** GO
**Experiment:** I put the matrix header's `aria-label` back in my worktree and ran the new accessible-name test;
I expected red, it went red (name "Details for 10-05"). I detached my worktree to BASE 30aaa52f, added only the
new test, and ran it; I expected red, it was red. I deleted the shared sr-only span and the description assertion
went red. Other paths into the class: the file's only other `aria-label` is the session button (:54), out of the
diff and excluded by the brief; the matrix has one header-button source (the map at :183-188), every button there
carries the hint. The diff adds no branch (a hook call, a span, an attribute swap), so no `fix:` rows are needed.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | aria-label back on the header (:185); ran the new test | Done-when 6 | caught: red — name "Details for 10-05" |
| E2 | worktree at BASE 30aaa52f + only the new test; ran it | Done-when 3 | caught: red, "name 10-05" not found |
| E3 | span deleted (:171); ran the new test | bug class: StrengthRoutineView.tsx | caught: red, no description |
### Findings
none
### Outside the change
none
### Done-when
- Item 1: `aria-label` removed at the matrix header, one shared sr-only + describedby — met: grep at HEAD shows
  :161 `const hintId = useId();`, :171 the sr-only span, :185 `aria-describedby={hintId}`; no aria-label on the
  matrix button; the only remaining one is :54, the session button the brief's fix does not name (out of scope).
- Item 2: the six "Details for" queries updated — met: grep leaves only the session test :253 (name the fix
  keeps) and the component :54; Base count re-derived (`git grep -c` = 2 + 4 = 6); five matrix queries now use
  the visible label (StrengthPage.test.tsx:93,110 unique `getByRole`; StrengthRoutineView.test.tsx:252,269,270
  via `within(matrix())`); :253 targets the session button, which the brief keeps named, click proof unchanged.
- Item 3: new test fails at Base — met: E2, red at BASE with only the new test added.
- Item 4: vitest and make check green — met: `npx vitest run src/strength/` in my worktree → 3 files, 34 passed;
  `tools/check.py quick --base 30aaa52f…` (the make check body) → `check: GREEN`, exit 0.
- Item 5: make visual, no shot changes — met: `git diff --name-only` since BASE = the three in-scope tsx files;
  no PNG changed, so nothing to judge and "none" stands; the claim reports 86 passed.
- Item 6: falsifier experiment, aria-label back → test red — met: E1.
- Item 7: make check then make check-task green — pending: runs after make land (main).
### Observations
- StrengthRoutineView.test.tsx:251 comment ("the session table by its visible date (Oct 1)") already existed at
  Base, when the matrix query was still "Details for 10-01"; it is accurate at HEAD. Wording only, unchanged line.
### Not reviewed
- `make visual` not re-run (no shot changed, proven by `git diff --name-only`); `make check-task` runs after land.
