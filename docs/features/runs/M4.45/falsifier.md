# M4.45 — falsifier

## Round 1 — a115eb00 (first pass)
**CODE:** n/a (T1)
**Class:** ->
**TASK:** GO
**Experiment:** I re-ran the four test commands at HEAD (all green), rebuilt the red state at
bacd00b3 with the new test file (12 errors, 7 passed — the base really refused nothing), and ran the
brief's four falsifier mutations in the scratch worktree; each made exactly the mandated rows red.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `dotnet test` unit + 3 component commands at HEAD in the main tree | Done-when 7 | caught: green — 19/19, 106/106, 5/5, 105/105, exit 0 each |
| E2 | `git checkout --detach bacd00b3` in worktree + the new test file; ran the unit class | Done-when 2 (Red first) | caught: 12 failed (errors.Keys empty), 7 succeeded — matches the claim's red run |
| E3 | floor rule `>=` -> `>` | fix: SettingsValidator.cs:172 | caught: row `70, 80, 70` red (plus `null, 80, 80`, same equal-edge shape) |
| E4 | drop `&& IsTarget(lowEdge)` | fix: SettingsValidator.cs:172 | caught: row `0, 80, 55` red (plus `-70, 80, 55`) — refused low edge no longer guards the floor rule |
| E5 | `IsTarget`: drop `and <= MaxTargetKg` | fix: SettingsValidator.cs:187 | caught: rows `1e30, null, null` and `70, 1001, 55` red, exactly the two mandated |
| E6 | `IsTarget` -> `kg >= 0 && kg <= MaxTargetKg` | fix: SettingsValidator.cs:187 | caught: all three `0.0` rows red; the literal form without a pragma does not compile (IDE0078 error), so the mutant carried a pragma in the scratch worktree only |
| E7 | read DATA-MODEL.md:171 cell, API.md joined paragraph, line widths, backtick parity | Done-when 3, 4 | caught: cell text exact on one line; both new clauses verbatim; all paragraph lines <= 120 cols; no split code span |
| E8 | read SettingsValidator.cs around the diff; `git diff --stat` | Done-when 1, 6 | caught: `MaxTargetKg` after `MaxShortSleepNights`; three methods after `CheckPercentile` in the mandated order with tabs and exact comments; diff touches only the 4 scoped files, none under ClientApp |
| E9 | temporary worktree probe: `Validate(NaN, 80, 55)` and `Validate(70, 1001, 75)` | bug class: validator accepts out-of-range targets or a floor not below the band, on paths no committed row covers | caught: NaN rejected with exactly `targets.weightMinKg` + R (the "NaN fails too" comment holds); `70, 1001, 75` gives both `targets.weightMaxKg` R and `targets.leanMassFloorKg` B, in rule order |

### Findings
none

### Outside the change
none

### Done-when
- Validator (const, `ValidateTargets` call, three methods, null-allowed rule) — met: file read; matches the
  brief's exact text, order, comments and tabs; order is range checks, old min-max rule, floor rule.
- Red-first test file — met: shape as mandated (12 reject rows with full keys and message literals, 7 accept
  rows, `passes-at-base` comment directly above `[Theory]`, helper `Settings(min, max, floor)`); E2 proves the
  red state, E1 the green at HEAD.
- DATA-MODEL.md:171 — met: exact cell text, backticks included, one line.
- API.md:191-192 — met: replacement verbatim (checked on the joined paragraph), rewrapped <= 120 cols, code
  spans intact.
- Falsifier experiments (a)-(d) — met: E3-E6, all caught.
- SPA untouched, no visual baseline change — met: diff stat shows 4 files, none under `ClientApp/`.
- `make check` / `make check-task` + component tests stay green — component tests re-run green (E1);
  `make check` claimed GREEN and its analyzer/test facets independently verified (worktree builds at HEAD
  compile with analyzers as errors); `make check-task` pending by design until after this GO (step 7).

### Observations
- The brief's "known trap" `kg >= 0` form is also enforced by the gate: IDE0078 fails the build for the
  non-pattern comparison, so mutation (d) only runs with a pragma in the mutant (E6).
- The `passes-at-base` comment on the accept theory is correct: it guards behaviour the change keeps.

### Not reviewed
- Full `make check` re-run (expensive; the claim reports GREEN and the facets that cover these files were
  verified independently). `make check-task` — the implementer runs it after this GO.
