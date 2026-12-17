# M6.98 — falsifier

## Round 1 — 26e3c644 (first pass)
**CODE:** n/a (T1)
**Class:** —
**TASK:** GO
**Experiment:** I mutated every line the diff adds in my worktree — removed the Tags line, matched the marker by
index instead of date, dropped the `tagged !== undefined` guard, lower-cased the label, removed the `markers`
prop pass, dropped the `?.` — and ran the tests that assert each behaviour; I expected each mutation to go red
in exactly the tests that cover it, and all seven did. I detached my worktree to Base f13c147, re-applied only
the two new tests, and ran them; I expected red, they were red (2 failed, exactly the two new tests). A probe of
a partial tagged day showed the partial line and the Tags line together. The Done-when commands re-ran green in
the lane: 154 passed, check: GREEN, visual exit 0 with 86 passed and 26 skipped on a clean tree.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Removed the `Tags:` line (ChartTooltip.tsx:29) in the worktree; ran both chart test files | Done-when 1; fix: ChartTooltip.tsx:29 | caught: red — exactly the two Tags tests ("lists the day's tags…", "lists the hovered tagged day's tags…"), 89 passed |
| E2 | `markers?.find((day) => day.date === row.date)` → `markers?.[0]` (index, not date) | fix: ChartTooltip.tsx:23 | caught: red — the date-not-index test showed "Tags: Race" and the guard test red |
| E3 | Dropped the `tagged !== undefined &&` guard, rendered `Tags: {tagged?.label}` unconditionally | fix: ChartTooltip.tsx:29 | caught: red — "shows no Tags line on a day without a marker" |
| E4 | `tagged.label` → `tagged.label.toLowerCase()` | Done-when 1 (label as it comes from the wire) | caught: red — "Tags: illness, fast" ≠ expected "Tags: Illness, Fast" |
| E5 | Removed `markers={marked}` from the Tooltip content at TimeSeriesChart.tsx:391 | fix: TimeSeriesChart.tsx:391 | caught: red — "lists the hovered tagged day's tags in the chart tooltip" |
| E6 | Worktree at Base f13c147 + only the two new tests; ran both files | Done-when 2 (red at Base) | caught: red — 2 failed, 89 passed, exactly the two new tests; the passes-at-base guard green at Base |
| E7 | `markers?.find` → `markers.find` (dropped `?.`, the markers-undefined path) | fix: ChartTooltip.tsx:23 | caught: red — the 8 pre-existing tests that render without markers (TypeError) |
| E8 | Probe: partial tagged day (row has `partial` and a matching marker), scratch test, then removed | bug class: ChartTooltip.tsx (tags unreachable off the 1px dash) | caught: probe showed the partial line and "Tags: Illness, Fast" together (1 passed) — the card path is independent of the partial guard |
### Findings
none
### Outside the change
none
### Done-when
- ChartTooltip shows the hovered day's marker label as a Tags line when that day has a marker, an untagged day
  shows none, and the label is used as it comes from the wire — met: E1-E4 (every mutation of the line red);
  the exact-label and guard tests are green at HEAD.
- Red-first test, red at Base — met: E6 — Base f13c147 with only the two new tests applied ran "2 failed, 89
  passed", exactly the two new tests red; both green at HEAD.
- Falsifier experiment: remove the Tags line and the test goes red — met: E1 — both Tags tests red, 89 passed.
- `npx vitest run src/components/charts/` green and `make check` green — met: lane re-run gave "Tests  154
  passed (154)" and "check: GREEN".
- `make visual`: pointer-only tooltip, no shot changes — met: lane re-run exit 0, "86 passed", "26 skipped",
  `git status --porcelain` empty and no baseline PNG since BASE; the report sentence (runtime and "none")
  lands with report.md, which is written after this GO.
- `make check` then `make check-task` green — pending: `make check` re-run green at HEAD; `make check-task`
  runs on main after make land, per the claim.
### Observations
none
### Not reviewed
none — `make check-task` is pending by design (main, after make land); the tooltip's trigger mechanism itself
(touch and keyboard reachability of the card) is pre-existing recharts behaviour outside the four Scope files,
and recharts' CategoricalChart carries the touch handlers, so the diff does not move it.
