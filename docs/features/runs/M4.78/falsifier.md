# M4.78 — falsifier

## Round 1 — a91007f3 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I mutated `WellnessPage.tsx`'s `<h1>`, `WellnessView.tsx`'s trailing-window and peak-count logic, and
both `{ timeout: 15000 }` options in `WellnessView.test.tsx` in the scratch worktree, checked other paths into the
timeout class, and ran one clean full parallel `npm test`; all three mutations failed with the expected errors, no
other lazy import or 100+-row test in the two files was missed, and the clean suite passed 98/98 files (1375/1375).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Changed `WellnessPage.tsx:28` `<h1>Wellness</h1>` to `Wellbeing`; ran `npx vitest run src/App.test.tsx` | Done-when 1, 5 | caught: 2 failed at 3004–3011ms (`keeps the /autonomics/wellness page title...` and `renders the wellness families...`) |
| E2 | In `WellnessView.tsx`, changed `1 - window` to `2 - window` (lines 94, 134) and `MIN_MEAN_READINGS` to `MIN_MEAN_READINGS - 1` (line 153); ran `npx vitest run src/wellness/WellnessView.test.tsx -t "multi-year"` | Done-when 2, 5 | caught: 2 failed (steps mean `1394` vs `1393`; max HR peak `122` vs `—`) |
| E3 | Changed both `{ timeout: 15000 }` to `{ timeout: 1 }` in `WellnessView.test.tsx`; ran `npx vitest run src/wellness/WellnessView.test.tsx -t "multi-year"` | Done-when 2 | caught: 2 failed with `Error: Test timed out in 1ms.` (proves Vitest 4.1.12 honors the 2nd-arg option) |
| E4 | Restored all mutations (`git status --porcelain` empty); ran `uptime && npm test` in `src/Autonomics/ClientApp` | Done-when 4 | caught: 98/98 files, 1375/1375 tests passed in 49.92s at load `11.49 8.34 5.21` (`App.test.tsx` 9886ms, `WellnessView.test.tsx` 25213ms) |
| E5 | Grepped `lazy(` in `App.tsx`, `findBy` in `App.test.tsx`, and `length: [0-9]{3,}`/`multi-year` in `WellnessView.test.tsx` | bug class: `App.test.tsx`, `WellnessView.test.tsx` | caught: all 7 lazy routes preloaded and all 13 lazy-boundary waits timed; only untimed non-dashboard `findBy` (`App.test.tsx:228`) queries the eager shell nav link; only lines 319 and 379 build 100+-row ranges |
### Findings
none
### Outside the change
none
### Done-when
- `App.test.tsx` preloads lazy route modules and passes `{ timeout: 3000 }` on lazy-boundary `findBy*` calls without
  weakening assertions — met: `git diff 7c0d2892..HEAD` confirms `beforeAll` preloads all 7 lazy imports from
  `App.tsx:14-20`, duplicate per-test `SummaryPage` import removed, all 13 lazy-boundary `findBy*` calls pass
  `{ timeout: 3000 }`, assertions unchanged, E1 caught heading regression at ~3000ms.
- `WellnessView.test.tsx` BASE lines 318 and 377 have explicit per-test timeouts without altering assertions or
  production code — met: HEAD lines 319 and 379 pass `{ timeout: 15000 }` with assertions unchanged; E2 caught both
  regressions and E3 confirmed Vitest enforces the option.
- Zero production code, config, or unrelated test files changed — met: `git diff --stat 7c0d2892..HEAD` with exclusions
  for `App.test.tsx` and `WellnessView.test.tsx` printed no files.
- At least 5 consecutive full parallel `npm test` runs pass in `src/Autonomics/ClientApp` — pending: report to record
  the 5 claimed runs (loads `3.32`–`18.13`); E4 independently passed 1 full run at load `11.49 8.34 5.21` (`Summary`
  1458ms, `Settings` 331ms, `Runs` 320ms, `Strength` 359ms, `Wellness` 326ms, `Body` 323ms, `Hypotheses` 331ms; steps
  multi-year 3873ms, max HR multi-year 3836ms).
- Falsifier experiment proves stabilised assertions still catch regressions — met: E1 and E2 both failed with exact
  expected errors.
- `make check` and `make check-task` green — pending: `make check` claimed green in lane; falsifier stamp and
  `make check-task` (after `make land`) follow GO.
### Observations
- Minor line-number drift in the implementer's claim summary: actual HEAD lines for `{ timeout: 3000 }` in
  `App.test.tsx` are 79 (existing), 89, 116, 124, 159, 165, 180, 190, 200, 210, 244, 257, 265 (not
  77/177/187/197/207/241/254/262).
### Not reviewed
- Only 1 of the 5 consecutive full parallel `npm test` runs was re-executed independently (the remaining 4 are left to
  the report and `make check-task`).
