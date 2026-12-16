# M6.84 — falsifier

## Round 1 — 1aac9d27 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.84):** GO
**TASK (M6.85):** GO
**Experiment:** I reverted each fix's key line in the scratch worktree
`/private/tmp/autonomics/Autonomics/worktrees/falsify-M6.84` and ran the tests the claim names; I expected both
prescribed reverts to go red in exactly their named test. Both did (E1, E2; the old expression pins seed % 16 to
{0,8} when seed % 8 == 0, so reds collapse to {10,18}). E3 flips the parity mapping the refactor introduced and
reds the alternation assertion. E4-E7 show the remaining changed branches are reference-only or private-index
changes. E8 reverts the sibling devices loop into the same defect class and the full suite stays green: every
DeviceInfoMesg the tests write sets only deviceType, so no field-set mismatch can poison that kind.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | old score bits (seed % 16); run filter | fix: SampleVariation.cs:72 | caught: 1 failed, exit 2; reds {10,18} |
| E2 | sessions loop → encode.Write; run filter | fix: FitZipBuilder.cs:106 | caught: 1 failed, exit 2 |
| E3 | flip TemplateId arms; Sample filter class | fix: SampleStore.cs:99 | caught: alternation red; 1 failed of 5 |
| E4 | grep DateFormat decls | fix: MockEndpoints.cs:120 | equivalent: one decl, same literal; parse unchanged |
| E5 | same swap at the calendarDate ternary | fix: MockEndpoints.cs:133 | equivalent: same literal; render unchanged |
| E6 | slot ternary vs BASE caller (read) | fix: SampleStore.cs:135 | equivalent: BASE caller passed isRun ? 0 : 1 |
| E7 | cache guard vs BASE (read) | fix: SampleStore.cs:136 | equivalent: guard as BASE; E3 exercised it |
| E8 | revert devices loop; suite | bug class: FitZipBuilder.cs chain | equivalent: 303/303; device sets identical |

### Findings
none

### Outside the change
none

### Done-when
M6.84:
- red score uses other bits, a test proves three distinct red scores, red at Base — met: `SampleVariation.cs:72`
  reads `(seed >> 3) % 16u`; the new test asks ≥3 distinct red scores in 10-25 over the 60-day window; E1 reds the
  old expression (1 failed, exit 2)
- SampleStore: one parity rule, named constants, cache kept with a reason, DateFormat once — met: `IsRun`/
  `TemplateId` (SampleStore.cs:97-99; E3 reds a flip); `StartHourBase`, `LocalOffsetHours`, `RunMetersPerSecond`
  (:26-33); cache comment "Kept on purpose…" (:35); grep finds one `DateFormat` decl
- GARMIN.md §6 documents VarySamples, what it varies and the flag's shape — met: prose :366-370 plus the table row
  at :379 in the AccessToken row's style (varies hrv/sleep/training_readiness by date, red spread 10-25, default off)
- Sample filter class and make check green — met:
  `dotnet test --project tools/Autonomics.MockGarmin.Tests --filter-class '*Sample*'` → total 5, failed 0 (re-run);
  `make check BASE=ac1055b2` → check: GREEN (re-run)
- Amendment: DateFormat declared once in SampleStore, used by all three — met: one decl (SampleStore.cs:13);
  `SampleVariation.cs:24` and `MockEndpoints.cs:120,133` read `SampleStore.DateFormat`
- falsifier experiment — met: E1 (old expression restored, the distinct-scores test reds)
- `make check-task` — pending: the implementer's gate after this round; the falsifier never runs it
M6.85:
- every message through WriteMessage, encode.Write gone, type says never null — met: all five loops call
  `WriteMessage` (FitZipBuilder.cs:39,45,79,88,106); `grep -n "encode.Write"` → only :157 and :160 inside
  `WriteMessage` itself; it returns `List<byte>` with a nullable parameter and a single `return fieldNums;`
- red-first test pins the power drop, assertion names what the template must carry — met:
  `SessionPowerDropMustNotPoisonTheTemplate` decodes `(125,250),(130,null)` to `[250, null]` and a follow-up
  `(125,null)` file extracts null AvgPowerW; E2 reds the revert
- the two decoupling classes say why they are separate — met: the same comment in both files (xUnit runs classes in
  parallel; the M3.34 guard needs both running at the same time)
- FitZip filter class, full suite and make check green — met: `--filter-class '*FitZip*'` → 1/0; full
  `dotnet test --project src/Autonomics.Garmin.Tests` → total 303, failed 0 (both re-run); `make check` GREEN
- Amendment: per-kind chains, waiver on the new test — met: device/record/event/session fieldNums are separate
  chains; the test carries the `// passes-at-base:` reason comment
- falsifier experiment — met: E2 (sessions back to encode.Write, the power-drop case reds)
- `make check-task` — pending: the implementer's gate after this round

### Observations
- the main worktree carries an uncommitted two-line append to docs/features/batches/B013-implementer-effort.md
  (effort rows for two other implementer sessions); it is not among the three reviewed commits; I left it as found
- the round names 1aac9d27, HEAD of the group's three commits (798043f, 8952409 = M6.84; 1aac9d2 = M6.85)

### Not reviewed
- `make check-task` (the implementer runs it after this round); the full MockGarmin.Tests suite (the Done-when asks
  only the Sample filter class, re-run 5/0); visual baselines (the diff stat holds no PNGs)
