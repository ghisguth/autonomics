# M1.15 — falsifier

## Round 1 — 6d055e4 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the worktree `/tmp/autonomics/Autonomics/worktrees/falsify` at 6d055e4 I applied 13 mutations of my
own, one at a time, each followed by vitest on src/runs src/format src/components src/App.test.tsx src/api
src/summary. The ones that should go red did: deltaTone colouring from the raw value instead of the rounded one (red,
"rounds to zero as 0.0, uncoloured"), RunsPage rendering groups reversed (red, API order), the App.test mock with no
`/api/runs/comparisons` body (red in 2 tests), Avg HR no longer peak context (red, header class/title), W/bpm table
cell at 1 decimal (red, column row), easierAtSlowerPace tone set to text-good (red). Eight survived. Four of those are
equivalent mutants and need no test: formatSigned taking its sign from the raw value (the zero branch returns first),
the strap check written as "not optical and not unknown", the summary ignored for one session, and the dropped abort
signal (nothing to observe). The other three survived because the fixtures cannot tell them apart; see Observations.
None of the survivors breaks a Done-when item.

### Findings
none blocking

### Done-when
- Refactor: plural once, Value in components with optional `missing` — met: `git grep -n "function plural"` gives only
  `format/number.ts:33`; `summary/Value.tsx` is gone and nothing imports it; `components/Value.test.tsx` covers the
  default and the given title; no `summary/*.test.tsx` in the diff stat.
- formatClock/formatPace — met: `format/time.ts:82-93` rounds before splitting; time.test covers 271.6, 59.6, 3599.6,
  3725 and 5:31/km.
- fetchRunComparisons, queryKeys.runComparisons, runComparisonsQuery, client.test URL — met: client.test asserts
  `/autonomics/api/runs/comparisons?from=2026-08-14&to=2026-11-18`; queries.test pins the key.
- RunGroupView and its tests — met: labels, basis lines, five verdict tones with icon, null-summary texts, strip
  label/dates, signed deltas with units, per-basis colouring, the -0.04 delta shown as an uncoloured 0.0, null versus
  zero z4Min, optical/unknown marker, same-date rows, zebra at 11 and not at 10, peak header emphasis. Each one has an
  assertion, and the mutations above showed those assertions go red.
- RunsPage on /runs — met: loading text, alert, count line, API order, empty state are tested; App.test drops /runs
  from the placeholder list and its mock now answers the route (my mutation 4 went red).
- frontend-ux §5 — build and hex met: `npm run build` exit 0 in the worktree; hex grep on the changed .ts/.tsx files
  exit 1 (empty). Visual check: I did not re-do it and take the claim on trust.
- make check / check-task — the claim reports check GREEN; check-task runs after this round. Full vitest at HEAD in my
  worktree: 27 files, 244 tests, all passed.

### Observations
- A defect outside this task's scope that this task makes more visible: `summary/SummaryCardsView.tsx:24,43`.
  `changeTone(vo2.change)` still picks its colour from the raw value. Now that formatSigned rounds first, a VO2 change
  of 0.04 shows "0.0" in text-good, and -0.04 shows "0.0" in text-bad. Before this task it showed "+0.0" green and
  "-0.0" red. The brief keeps summary edits to imports only, so the fix belongs in a registry row: colour from the
  rounded value, as `deltaTone` does.
- Weak fixtures: in `comparisons`, totalRuns 5 equals the sum of the groups' sessions (4+1). A RunsPage that summed
  sessions in the browser instead of showing `totalRuns` would pass. In `group()`, windowSize 2 × 2 = 4 = sessions,
  so "of {n}" built from windowSize would also pass. A fixture with totalRuns different from the session sum, and
  windowSize × 2 different from the session count, would pin both.
- The "never 0" rule for nulls is tested only on z4Min. Every column goes through the same `num()` helper, so this is
  not a defect today. A column-level null case (for example decouplingPercent) would guard a column edited later.
- In steady-state groups the non-basis columns (Fast 1 km, Fast 5 km, Max HR) get text-secondary. The brief does not
  say what they should get, so this is acceptable.

### Not reviewed
The two-theme visual check (taken on the claim). I did not run make check or make check-task (by rule).
