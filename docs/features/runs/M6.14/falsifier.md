# M6.14 — falsifier

## Round 1 — eab68fff (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I neutered the fix in my scratch worktree three ways and ran the new tests each
time. (1) Removed `tone: "good"` from the band in `weightBand`: `bodyFamilies.test.ts` →
`draws the weight band between both bounds` red (1 failed | 9 passed). (2) Removed
`references={chart.references?.(targets)}` from `BodyView.tsx` `charts()`: exactly
`draws the Settings targets on the Weight and Fat-free mass charts` and
`asks for the settings on the scale tab and draws the targets from them` red, the two
`passes-at-base` pins stayed green
(2 failed | 33 passed). (3) Removed `references: leanMassFloor` from the Fat-free mass spec:
`draws the lean-mass floor on the fat-free mass chart only` and the BodyView targets test red
(2 failed | 31 passed). I expected each mutation to kill the test that pins it; each did, and
`git status --porcelain` in the worktree was empty after `restore`. I also re-ran the narrow
suite at HEAD in the worktree: `Test Files 17 passed (17)`, `Tests 260 passed (260)`, matching
the claim, and opened all four changed baselines against their BASE versions.

### Findings
1. none

### Done-when
- bodyFamilies `describe("scale chart targets")` (three tests, `!` calls, exact labels/tones) —
  met: the three tests exist with the brief's exact objects (`tone: "good"`,
  `Weight band low`/`Weight band high`/`Weight band`, `Lean mass floor`, the `flatMap` titles
  `["Weight", "Fat-free mass"]`); experiments (1) and (3) above prove each can fail.
- BodyView tests (`Weight references` / `Fat-free mass references` lists, en-dash text,
  `passes-at-base` pin) — met: both tests present; the en-dash is U+2013 on the asserted lines
  and `referenceText` (`TimeSeriesChart.tsx:204`) emits it for a band; experiment (2) proves the
  targets test fails without the wiring.
- BodyPage tests (settings on scale / none on tape / three narrowed fetch-count assertions) —
  met: the two new tests carry the required mock and `passes-at-base` comment; the three existing
  assertions (`fetches once for both tabs`, `names the last reading`,
  `makes no extra request when the range has readings`) now filter to `/api/body` via `bodyUrls()`
  with names and meaning
  kept ("one body fetch", "no extra body request"); the full diff shows no other assertion
  dropped; experiment (2) proves the scale-tab test fails without the wiring.
- Narrow run green — met: re-ran `npx vitest run src/body src/components/charts src/wellness` in
  the scratch worktree at eab68fff: 17 files / 260 tests passed.
- `make visual` after `visual-accept ONLY=body`; exactly the four named PNGs — met in substance:
  `git diff BASE --stat -- '*.png'` shows exactly `body-desktop-light/dark`,
  `body-mobile-light/dark` under `pages.spec.ts/` and nothing else; I opened each new PNG against
  its BASE version: the shaded `Weight band` (y axes extended to 70.0–76.0) and the dashed
  `Lean mass floor` at 58 (Fat-free mass axis extended to 57.0) are visible in both themes, no
  other chart or layout moved, fixture data only. The report's `## Visual baselines` section is
  not yet written (`docs/features/reports/M6.14.md` absent — the close-out deliverable, enforced
  by `make end-task`); the implementer must list the four PNGs with the brief's reason before
  ending. Full `make visual` exit 0 is claimed, not re-run here (Playwright container, expensive).
- `make check` then `make check-task` green — claimed GREEN at both commits; `check-task` is the
  implementer's gate after this round and I never run it, so not independently re-run.

### Observations
none

### Not reviewed
Full `make visual` re-run (claimed exit 0; the four baselines were verified by opening them);
`make check`/`make check-task` (the implementer's gate); the BASE red runs (the three HEAD
mutations above are the stronger falsifiability proof).
