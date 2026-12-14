# M3.42 — falsifier

## Round 1 — b2564419 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M3.42):** GO
**TASK (M6.40):** GO
**TASK (M6.41):** GO
**Experiment:** Reverted `steps` in `visual/fixtures/summary.ts` to the `column` mean in the scratch worktree and ran
`npx vitest run visual/fixtures/fixtures.test.ts`; expected red, got `steps: expected 9534 to be 28603` (1 failed |
20 passed). Applied mutation D (cache the last found day in a `useRef` placed before the
early returns, fall back to it) and ran `npx vitest run src/throttle/ThrottleStrip.test.tsx`; expected the new test
red via the stale preview, got `expected document not to contain element, found <p ... Viewing` (2 failed | 3
passed). Re-ran the Done-when commands at HEAD: 61 vitest tests passed (21 fixtures + 40 throttle), `make visual` 76
passed, `make check` GREEN.
### Findings
none
### Done-when
- M3.42 fixtures.test.ts green with a stated count — met: 21 passed (within the 61-test run; the red run reproduced
  above shows the lock bites).
- M3.42 summary shots re-accepted, baselines listed, `make visual` green — met: the diff carries exactly the four
  `summary-*.png` baselines; `make visual` → 76 passed; the report's `## Visual baselines` list is written after the
  GO (run dir was empty at review).
- M3.42 diff lists only summary.ts, fixtures.test.ts and baseline PNGs — met: `git diff 9a7f62e8..HEAD --stat` shows
  those plus the M6.40/M6.41 group files only.
- M6.40 `make visual` green; regenerated baselines listed — met: 76 passed; 55 baseline PNGs changed (48 light + 7
  dark = the 4 summary shots + the claimed 51 re-rendered).
- M6.40 control quoted; threshold policy recorded — met via the claim (A: same-hue lightness shift 2 failed at 0.05,
  4 passed at 0.2; C: different-hue shift fails under both); `SHOT_THRESHOLD = 0.05` with its doc comment records the
  one-global-default policy; the report quotes both runs after the GO.
- M6.41 new test green at HEAD and red under mutation D — met: green (40 passed); red under my correctly-placed
  mutation D on the stale `Viewing` preview assertion (see Experiment).
- All three `make check` then `make check-task` green — `make check` met: GREEN; `make check-task`/`make check-batch`
  are post-GO by process.
### Observations
- The claim's mutation-D red quote (`Unable to find role="button" and name "Thu, Oct 15: Green"`, 4 failed | 1
  passed) matches a `useRef` placed after the early returns — a hooks-order crash, not the stale-preview mechanism.
  A correctly-placed `useRef` fails the new test on the `Viewing` assertion instead (2 failed | 3 passed). The
  Done-when is met either way; the report's quote would be stronger with the correctly-placed mutation.
### Not reviewed
`make check-task` / `make check-batch` (post-GO, never run here); the report file itself (written after the GO); the
visual-report baseline comparison (post-GO).