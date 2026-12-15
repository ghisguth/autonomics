# M6.28 — falsifier

## Round 1 — 346967a2 (first pass)
**CODE:** GO
**TASK:** GO
**Experiment:** I reverted each key line of the fix alone in the scratch worktree
`/tmp/autonomics/Autonomics/worktrees/falsify-M6.28` (HRV baseline window, Floor baseline window, the
`ThrottleService` fetch guard, the validator range check), forced `baselineGapDays` in `toRequest`'s spread, and
dropped the key from `wireContract.json`. I expected each targeted test to go red; all six mutations went red
exactly where claimed, and the untouched tree re-ran green (Analytics 483/0, Component 579/0, Autonomics.Tests
229/0, vitest 1043/1043 in 77 files, `make check` GREEN with `tests-fail-at-base` 3).

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Revert the HRV baseline hunk alone: `Hrv` back to `Window(byDate, date, …)` at `ReadinessThrottle.cs:151`, run the HRV trough test | fix: `ReadinessThrottle.cs:151` | caught: `AThreeWeekHrvTroughShouldStayRed…` red (1 failed); green after `git restore` |
| E2 | Revert the Floor baseline hunk alone (`ReadinessThrottle.cs:205`), run the sleep trough test | fix: `ReadinessThrottle.cs:205` | caught: `ASleepTroughShouldStayBelowTheFloor…` red (1 failed) |
| E3 | Revert the fetch to `from.AddDays(-settings.BaselineDays)` (`ThrottleService.cs:42`), run the new component test | fix: `ThrottleService.cs:42` | caught: `GetThrottleShouldReadAFullBaselineWindowBeforeTheGapAsync` red — the guard pins the read window |
| E4 | Delete the gap range check and its const from `SettingsValidator.cs`, run `PutSettingsShouldRejectInvalidBodiesAsync` | fix: `SettingsValidator.cs:114` | caught: `throttle:baselineGapDays=-1` and `=366` failed (2 of 38), rest green |
| E5 | Force `baselineGapDays: 28` in `form.ts` `toRequest`'s throttle spread (save resets the key instead of carrying it) | bug class: save resets a key the form has no field for | caught: the "carries a baselineGapDays…" vitest case red (1 failed, 47 passed) |
| E6 | Delete `"baselineGapDays": "number"` from `wireContract.json`, run both locks | gate: wire contract | caught: `wireContract.test.ts` 1 failed (62) and `WireContractShouldMatchTheModels` red (1 of 3) |

### Findings
none

### Outside the change
none

### Done-when
- `ThrottleSettings.BaselineGapDays` default 28 with the required summary — met: diff adds the property after
  `BaselineDays` with the exact summary.
- Baseline windows start at `date.AddDays(-_settings.BaselineGapDays)` in `Hrv` and `Floor`; value, `previous`
  and status unchanged; class summary updated — met: diff; E1/E2 prove both hunks are the tested behaviour.
- `ThrottleService` fetch `from.AddDays(-(BaselineDays + BaselineGapDays))` with the why-comment — met: diff; E3.
- Validator refuses outside 0..365 with "Must be between 0 and 365.", new component cases, API.md rule — met:
  E4 plus `-1`/`366` rejected and `0`/`365` accepted; API.md diff lists the rule.
- Wire contract in `types.ts`, `wireContract.json`, `wireContract.test.ts`, `testFixtures.ts`,
  `visual/fixtures/settings.ts`; `make test-client` green — met: E6 shows both locks bite; `npm test`
  1043/1043, 77 files.
- Red-first trough tests with the brief's exact numbers — met: E1/E2 show they pin the gap; asserted values
  match the worked example (3444/53, count 53, floor 70); `make check` `tests-fail-at-base` 3.
- Helper `Settings(..., int baselineGapDays = 0)` — met: all call sites use named args, so the inserted
  position is safe; the 35 existing cases pass (483/0).
- Component tests: new full-window test, existing ones store `BaselineGapDays = 0` via `StoreNoGapAsync`,
  `AStoredSettingShould…` gap 0 — met: diff; E3.
- Goldens: `FirstGeneratedDay` moved 28 days earlier (2026-10-19 → 2026-09-21), coverage test green, every
  changed baseline listed with a reason — met: 8 baseline files changed, all 8 explained in the claim;
  spot-read `api-settings.json` (+1 key) and `api-throttle.json` (hrv verdict clear→fired, count 48→49,
  value 56.71 < threshold 58.54); ComponentTests 579/0 includes the coverage and golden tests.
- ANALYTICS.md §8 Windows/Baseline bullets, November note after the Backtest note, table rows — met: diff;
  API.md too.
- `make check` green — met: GREEN (dotnet-build, spa-types, cs-format, visual-baselines, registry all ok).
  `make check-task` runs after this GO, as designed.
- Amendment 1 (rule B, default 28, 0..365; no form field) — met: no `throttleFields` entry for the gap;
  `fields.ts` builds no `ThrottleSettings` literal (only `keyof ThrottleSettings`), spa-types green.
- Amendment 2.1 (carry-through + vitest case) — met: `form.ts:40` spreads `{ ...loaded.throttle }`; E5 proves
  the new case bites.
- Amendment 2.2 (GoldenDataset move required, list every changed golden) — met above.
- Amendment 2.3 (`Steady(90)` ends on `Last`; query `Last` = 2026-03-10, assert `baselineCount` 60) — met:
  diff; E3.

### Observations
- `fields.ts` is on Amendment 2's Touch list but unchanged; correct, since it builds no `ThrottleSettings`
  literal and the form field is M6.46's — the claim says exactly this.
- The new vitest case carries a `passes-at-base:` comment; it guards behaviour the change keeps (the spread
  carry-over existed at Base, M6.28 only makes the key required), so the comment is legitimate.
- I initially used `sed` for E1 instead of the edit tool; reverted with `git restore` before proceeding
  (worktree verified clean at that point).

### Not reviewed
- `make check-task` (runs after this GO), the E2E suite (opt-out, out of scope), visual screenshots (no PNG
  added or changed; `visual-baselines` ok in `make check`).
