# M4.1 — falsifier

## Round 1 — f1b9c7ef (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I dropped the delete in `ReplaceAsync`, added a `day_tags` delete to `DailyWellnessProjection`, sorted
`GetAsync` by text instead of the enum, removed the migration CHECK, and narrowed the controller's tags-null check; I
expected each to go red in its named test, and every one did (the last one cannot even compile, CS8604). I re-ran
every Done-when test command; all outputs match the claim.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Deleted the `ExecuteDeleteAsync` line in `DayTagStore.ReplaceAsync` (scratch worktree) | fix: `src/Autonomics.Storage/DayTagStore.cs:53`, Done-when Replace-in-full | caught: `PutDayTagsShouldReplaceTheDaysTagsAsync` failed |
| E2 | Added `context.DayTags.ExecuteDeleteAsync` to `DailyWellnessProjection.ReprocessAsync` next to the daily-wellness delete | Done-when: tags survive reprocess | caught: `DayTagsShouldSurviveAReprocessAsync` failed |
| E3 | Changed `GetAsync`'s tag sort from `(int)tag` to `tag.ToString()` (text order) | Done-when: tags in enum order | caught: `PutDayTagsShouldStoreTheDaysTagsInEnumOrderAsync` failed |
| E4 | Removed the inline `CHECK (tag IN (...))` from `db/migrations/20261214000000_day_tags.sql` | Done-when: CHECK keeps the six texts | caught: `TheDayTagsTableShouldRejectAnUnknownTagAsync` failed |
| E5 | Narrowed `request?.Tags is null` to `request is null` in `DayTagsController.PutAsync` | Done-when Amendment 2: `{}` and `{"tags":null}` give 400 `tags` error | caught: build error CS8604 — nullable reference types make the check load-bearing; the 400s are pinned by the two InlineData cases |
| E6 | Re-ran all Done-when test commands on HEAD (unit 7/7, 19/19, 3/3; component 10/10, 16/16, 96/96, 17/17; vitest 65/65) | Done-when commands | caught: all outputs match the claim |
### Findings
none
### Outside the change
none
### Done-when
- Migration `20261214000000_day_tags.sql` with inline CHECK, header comment, `DROP TABLE` down — met: file read; E4
  pins the CHECK; header and down present as written.
- Models (`DayTag` in order illness..fast, `DayTagsDto`, `DayTagsRequest`, XML summaries) — met: files read; enum
  member order and JSON member names match; `Tags` is nullable per Amendment 2.
- Storage (entity, EF mapping `day_tags`/`date`/`tag`/composite key, `WireValues.ToText`/`ParseDayTag`, store with
  ascending Get and transactional Replace, DI registration after `IActivityStore`) — met: diff read; E1 and E3 pin
  the Replace and ordering behaviour; registration line present.
- API controller (route, null-store 503 checked first in both actions, `DateRange` helpers, `ProducesResponseType`) —
  met: file read; the 503-first order is visible in both actions; DbOutage 17/17 and inventory 96/96 pass.
- Wire contract (`wireContract.json`, `types.ts` `DAY_TAGS`/interfaces, test.ts branches `DayTag` after
  `ActivityKind` and `DayTagsDto` before `DayTagsRequest`, TS_ENUMS/TS_TYPES) — met: diff read; branch order
  verified at `wireContract.test.ts:95,189,191`; vitest 65/65.
- Red-first `DayTagsComponentTests` (five named tests incl. the bad-request theory and the CHECK test) — met:
  10/10 green on re-run; the claim's red-first evidence (404 at BASE) is consistent with the routes being new.
- Unit tests (`SchemaMappingTests` table list + `DayTagsShouldBeMappedAndMigrated`, `WireValuesTests` six
  InlineData) — met: diff read; 7/7 and 19/19 pass; assertions compare mapped vs migrated descriptions, not echoes.
- Inventory and outage (`Inventory` rows, `Build` `{date}` replace + `isRange` + case body, DbOutage InlineData) —
  met: diff read; 96/96 and 17/17 pass.
- Golden (`GoldenDataset` inserts, summary updated, `Cases` row, accepted baseline with two entries) — met:
  baseline `api-day-tags.json` holds exactly `2026-11-28 [illness]`, `2026-11-29 [illness, travel]`; 16/16 pass; no
  other baseline and no PNG appears in the diff.
- Docs (DATA-MODEL.md §5 + §7 path, API.md §1 mutating list, §6 rows, Day tags contract subsection) — met: diff
  read; all four pieces present and accurate to the code.
- Falsifier experiments (1)-(4) — met: all four re-run by me in the scratch worktree, all red (E1-E4 above).
- SPA brief (`make visual` runs, no shot changes, no component reads the types) — met by inspection: the diff
  touches only `ClientApp/src/api/` plus server files; no component, no fixture route, no PNG added, changed or
  deleted, so no shot can move; `make visual` runs inside `make check-task`, pending after this GO.
- `make check` then `make check-task` green — met (in flow): claim shows `make check` GREEN and I re-ran its test
  constituents green; `make check-task` runs after the GO, as the process intends.
### Observations
- `wireContract.test.ts` shows 208 changed lines but the substance is one inserted branch plus re-indentation of the
  nested conditional chain; the non-indent diff is the imports, the two descriptors and the two TS_TYPES entries.
- `ReplaceAsync`'s single transaction (`BeginTransactionAsync`/`CommitAsync`) is visible in the code; no test can
  distinguish it without fault injection, which the brief does not ask for.
### Not reviewed
- The full `make check` run (claim: GREEN; all test constituents re-run green by me) and `make visual`/
  `make check-task` (implementer's post-GO steps).
