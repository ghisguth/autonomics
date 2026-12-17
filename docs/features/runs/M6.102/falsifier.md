# M6.102 — falsifier

## Round 1 — 6329bfa0 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated `StrictJsonStringEnumConverter` to `base(allowIntegerValues: true)` and corrupted
the `DayTagNames` wire-name lookup in my worktree; I expected the new in-range-number rows and the
message-pinning test to go red; day-tags `total: 7, failed: 1` and posthr `total: 12, failed: 1` under the
converter mutant, `DayTagNamesTests total: 1, failed: 1` under the name mutant, and the unreachable `??`
fallback mutant stayed green (equivalent, 6/6 members carry the attribute).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Converter -> `allowIntegerValues: true` | fix: StrictJsonStringEnumConverter.cs:10 | caught: day-tags 7/1, posthr 12/1 |
| E2 | Wire-name lookup -> `?.Name?.ToUpperInvariant()` | fix: DayTagNames.cs:17 | caught: DayTagNamesTests 1/1 red |
| E3 | Fallback text -> `+ "!"` | fix: DayTagNames.cs:17 | equivalent: unreachable; 6/6 have attribute |
| E4 | Ran the wire-contract gate | gate: WireContractShouldMatchTheModels | caught: 1/0, json unchanged |
| E5 | Reverted ActivityKind to lenient | bug class: src/Autonomics.Models/ActivityKind.cs | equivalent: full suite 694/0 |
### Findings
none
### Outside the change
none
### Done-when
- Failing example `total: 7, failed: 0` — met: PutDayTagsShouldRejectABadRequestAsync -> `total: 7, failed: 0`
- Settings baselineExcludedTags — met: PutSettingsShouldRejectABadBaselineExcludedTagsListAsync -> 5/0
- Hr-zones — met: Post + PutHrZonesShouldRejectInvalidProfilesAsync -> 12/0 and 4/0
- Invalid bodies — met: PutSettingsShouldRejectInvalidBodiesAsync -> `total: 39, failed: 0`
- Reprocess — met: ReprocessShouldRejectAnInvalidRequestAsync -> `total: 8, failed: 0`
- Wire contract green, json unchanged — met: WireContractShouldMatchTheModels 1/0; `git diff BASE` empty
- `DayTagNamesTests` pins the message — met: 1/0; message exists once (`grep` finds only `DayTagNames.cs:20`)
- Falsifier experiment: converter `allowIntegerValues: true` reddens day-tags `[0]` + hr-zones — met: E1
- `make check` + `make check-task` green — pending: check-task after this GO (claim: check GREEN 6329bfa)
### Observations
none
### Not reviewed
none