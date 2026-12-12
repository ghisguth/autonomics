# M4.14 — falsifier

## Round 1 — 5729a251 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I made three Edits in worktrees/falsify-M4.14, one at a time, restoring each before the next. (1) In
`ExportService` I filtered hikes out of the input to `ActivityList.Calculate`. I expected the new `data.Activities`
vs route compare to go red. `ExportServiceShouldReturnWhatTheReadRoutesReturnAsync` failed on "activities", and the
ExportMarkdown golden failed at `### Other (1)`. (2) In `ActivityStore` I mapped `Z3S = a.Z2S`. I expected only the
golden to catch it. `api-activities` failed with z3Min 11.3 expected and 24.5 actual. (3) In `ActivityStore` I changed
`ThenBy(s => s.Ordinal)` to `ThenByDescending`. I expected that the entry order is not pinned. It is pinned: the
`api-activities` golden failed (Leg Press vs Weighted Leg Curl) and so did the ExportMarkdown golden (the Exercises line
was reversed). After each restore, `git status --porcelain` was empty.
### Findings
none
### Done-when
- 200 / 400 / 503 / SPA route — met. `ActivitiesReadComponentTests` plus `EndpointInventoryComponentTests`: 89/0 at
  HEAD. The 400 theory covers a missing from, a missing to, a bad, a reversed and an over-3660-day range, and checks the
  field key. The controller reuses `DateRange.TryParse`. `WithoutDatabase` removes `IActivityStore`.
- Golden `api-activities` in `Cases` with its baseline — met. Mutation (2) turned it red. Ids are made up
  (`900000000xx`), and no name is in it.
- Inventory row and `isRange` entry — met (diff of `EndpointInventoryComponentTests.cs`).
- Component test with run, strength with sets, `lap_swimming` and `hiking` — met. It asserts kinds in order, nulls for
  missing values (hike distance, duration, HR, z1) and that "Invented" names are absent. At BASE it asserts `200`
  before reading the body, so a 404 fails it.
- 13th section `## Activities` with the always-present heading — met. It has the heading list, the baseline and the
  `data.Activities` route compare; mutation (1) turned the compare red. `RenderShouldPrintOnlyTheNoDataLine...` covers
  the empty case.
- `MarkdownReportTests` cover one row per kind, a dash for a missing value and the escaped `Row \| Cable` — met.
- Wire contract: `ActivityKind` has JsonStringEnumMemberName lowercase, and types.ts, wireContract.json and the test
  move together — met. This is from the diff and the implementer's runs; I did not rerun vitest.
- API.md: the route row, the "Activities contract (exists)" subsection, thirteen sections, and the not-included
  sentence with "Swim and other activities, per-activity detail" dropped — met (diff).
- SPA: no page and no baseline PNG in `git diff --stat` — met. `make check` and `make check-task` belong to the
  implementer.
- Scope: every changed file is on the Touch list, or is the `ExportMarkdown.md` baseline that the Done-when asks for.
  Nothing changed under db/, the projector, sync, poc_parity or an SPA component. Options 1A, 2A and 3A are respected:
  no Name column is selected, and the export has one table per kind plus an Exercises line.
### Observations
- Deviation accepted: the Exercises label uses `HH:mm` from StartTimeLocal rather than `Clock` (m:ss of seconds,
  wrong for a time of day), with the date added. Two sessions on one day stay apart unless they start in the same
  minute.
- The date filter in `ActivityList.Calculate` duplicates the store's filter (the strength calculator does the same).
  Removing either one alone is not observable at the route.
### Not reviewed
I did not rerun vitest or WireContractTests myself. The controller 503 branch was not mutated (the inventory theory
covers it, 89/0).
