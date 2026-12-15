# M2.26 — falsifier

## Round 1 — ef08bc16 (first pass)
**CODE:** GO
**Class:** ->
**TASK:** GO
**Experiment:** I mutated each hunk the brief's experiments (a)-(k) name in my scratch worktree and ran the one test
each must turn red; I expected every test to go red and the worktree to restore clean. All twelve went red, the two
known-unpinned lines read as the brief says, and both changed baselines differ from Base exactly as the claim says.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Dropped `.Take(MaxStoredFailedSteps)` in `ToFailedStepsJson`; ran the 200-cap test | fix: SyncRunState.cs | caught: red, `jsonb_array_length` 400 vs expected 200 |
| E2 | Dropped `FailedStepsJson: failedSteps` from the Partial call; ran the store test | fix: SyncService.cs | caught: red, stored `[]` vs the four expected elements |
| E3 | Dropped it from the Failed call; ran the open-failure test | fix: SyncService.cs | caught: red, `DeepEquals` false on the `open` element |
| E4 | Set `entity.FailedSteps` to the constant `"[]"` instead; ran the store test | fix: SyncRunStore.cs | caught: red, `DeepEquals` false; earlier blank-line and `//` forms died on SA1028/SA1515 first |
| E5 | `status` as `failure.Detail?.Status`, no `> 0` guard; ran the store test | fix: SyncRunState.cs | caught: red, the Transport element reads 0 vs null; an earlier form died on IDE0007 |
| E6 | Passed `null` as the day at the daily `FailCall`; ran the store test | fix: SyncRunner.cs | caught: red, `error` loses the day: `first: ServerError at sleep` |
| E7 | Put `failure.Detail?.Title` into the stored JSON; ran the no-secret test | fix: SyncRunState.cs | caught: red, `SENTINEL-TITLE-c05a` found in the stored row |
| E8 | Made `ParseFailedSteps` skip an element whose day is unparseable; ran the API test | fix: SyncRunStore.cs | caught: red, the `broken` run reads `[]` vs the one expected element |
| E9 | Renamed `SyncRunDto.FailedSteps`; ran `WireContractTests` | fix: SyncRunDto.cs | caught: red, build CS1574 on the unresolved `cref`, so the contract test cannot pass |
| E10 | Made `dayRuns` list every day alone; ran `syncError.test.ts` | fix: syncError.ts | caught: red, 2 tests, ranges became `;`-lists |
| E11 | Dropped `run.failedSteps.length === 0 &&` from the row condition; ran the sheet test | fix: StatusBar.tsx | caught: red, `Failed endpoints` present beside `Failed steps` |
| E12 | Deleted the `and N more not stored` `<li>`; ran the sheet test | fix: StatusBar.tsx | caught: red, the text is gone from the sheet |
| E13 | Read the two known-unpinned Skipped and Succeeded `SyncRunFinish` calls | fix: SyncService.cs:131,146 | equivalent: both carry `FailedStepsJson: failedSteps` as the brief says; `failures` is 0 there, so `[]` |
| E14 | `make visual` at HEAD; opened both changed PNGs and their Base versions | gate: visual baselines | caught: the two sync-details shots differ from Base by `Failed endpoints` becoming `Failed steps`, 3 lines, both viewports |

### Findings
none

### Outside the change
none

### Done-when
- Column, entity, DbContext mapping — met: `SchemaMappingTests` 8/8 at HEAD; migration matches the brief's SQL.
- Wire DTO, `wireContract.json`, `types.ts`, `wireContract.test.ts`, every `SyncRunDto` literal — met:
  `WireContractTests` 3/3; the vitest wire contract passes inside `make test-client` 1069/1069.
- Storage write and read — met: `SyncStoresComponentTests` 7/7; `EveryRunShouldCarryItsStoredFailedStepsAsync`
  inside the 9/9 run.
- Runner records endpoint and day; `ToFailedStepsJson`; `SyncService.Finish` — met: `SyncComponentTests` 58/58,
  including the 200-cap and the no-secret test.
- The sheet, fixtures, `fixtures.test.ts` — met: inside `make test-client` 1069/1069; E10-E12 show the new rows and
  the `and N more` line are load-bearing.
- Docs (DATA-MODEL, API, GARMIN) — met: read in the diff, matches the brief's snippets.
- Green commands — met, re-run by me at HEAD: 58/58, 9/9, 7/7, 8/8, 3/3, `make test-client` 1069/1069,
  `make visual` 76 passed (20 skipped), every exit 0.
- Visual accept — met: exactly the two `interactions.spec.ts/sync-details-*-light.png` baselines changed, both
  explained by the claim; no PNG added outside `visual/baselines/`.
- Scope — met: the seven claimed commits touch only files on the brief's Touch list; `registry.yaml` and the new
  M4.x briefs in the BASE..HEAD diff come from interleaved `task(M4.x)` registry commits, not from these seven.
- `make check` / `make check-task` — not re-run by me (the implementer's gates; the claim says `make check` green
  at every commit).

### Observations
none

### Not reviewed
- `InternalSyncComponentTests` and the rest of `dotnet test` beyond the five named classes (the implementer's
  `make check` at each commit covers them; not re-run here).
- `make check`, `make check-task`, `make end-task` (the implementer's gates).

## Round 2 — b47f36c2 (re-check of round 1)
**CODE:** GO
**Class:** ->
**TASK:** GO
**Experiment:** I diffed ef08bc16..HEAD (`--stat`, then `-- src db tools`) and read the registry.yaml hunk; I expected
workflow-only files and an empty code diff; exactly five files changed, all under docs/features/ (batches/B013.md,
briefs M4.45/M5.24/M6.46, registry.yaml adding M5.27 and M6.49 to B013 with the M2.26 entry untouched), the code diff
is empty, so round 1's fourteen experiments and its verdicts stand unchanged for the code at HEAD.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `git diff ef08bc16..HEAD --stat`; `git diff ef08bc16..HEAD -- src db tools`; read the registry.yaml hunk | Done-when all round-1 items (carried over) | equivalent: registry/briefs only, `src db tools` diff empty; the code is byte-identical to ef08bc16, so round 1's experiments and Done-when re-runs still apply and no Done-when item moved |
### Findings
none
### Outside the change
none
### Done-when
- All round-1 Done-when items — carried over met: the code at HEAD is byte-identical to ef08bc16 (empty
  `git diff ef08bc16..HEAD -- src db tools`), so round 1's re-run commands and outputs remain the proof; the
  registry diff touches no M2.26 field and drops no item.
### Observations
none
### Not reviewed
- Contents of the new briefs (M4.45, M5.24, M6.46) and B013.md — outside M2.26's scope.
- Round 1's experiments were not re-run; the code is byte-identical (per the re-check instruction).
