# M6.58 — falsifier

## Round 1 — 900383b7 (first pass)
**CODE:** n/a (T1)
**Class:** —
**TASK:** GO
**Experiment:** I reverted the neutral chip class to the base string in my scratch worktree and ran the vitest
StatusChip file plus `make visual ONLY=wellness`; I expected the new-class assertions and the dark baseline diff to
go red; both did (2 vitest failures, wellness light+dark baseline diff, exit 1), and with the class restored
`make visual ONLY=wellness` is green at HEAD, so the accepted baselines track the shipped code.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | In W, revert `StatusChip.tsx:8` to `border border-hairline bg-surface-muted text-muted`; `npx vitest run src/components/StatusChip.test.tsx` | fix: StatusChip.tsx:8 | caught: 2 failed (neutral tone row asserts `bg-surface`; outline test asserts `border-hairline-strong`), matching the claim's red-at-base |
| E2 | W clean at HEAD; `npx vitest run src/components/` | Done-when 3 | caught: 173 passed, green |
| E3 | Same revert as E1; `make visual ONLY=wellness` in W | Done-when 5 | caught: `wellness-desktop-dark` and `-light` diff the accepted baselines, exit 1 — the dark baseline diff goes red |
| E4 | W clean at HEAD; `make visual ONLY=wellness` | gate: visual baselines | caught: 20 passed, exit 0 — accepted baselines match HEAD code, gate moves with the change |
| E5 | Decode all 6 changed baseline pairs (BASE vs HEAD) with a stdlib PNG decoder; pixel bbox and new-pixel colors | Done-when 4 | caught: diffs confined to the narrow chip column (≤1.7% of pixels, identical canvas sizes, no layout shift); dominant new colors match the `surface` (fill) and `hairline-strong` (border) tokens; light diffs are chip pixels only |
| E6 | Compute WCAG ratios from `index.css` tokens (oklch→sRGB) for the pairs the claim names | Done-when 2 | caught: dark text-muted/bg-surface 6.81:1, dark hairline-strong/stripe 1.43:1 (base hairline/stripe 1.00:1), dark fill/stripe 1.21:1 (base 1.00:1); light text/bg-surface 7.49:1, improved from 6.81:1 on the old fill |
| E7 | Crop the chip band of `wellness-desktop-dark` old vs new and view both | Done-when 1 | caught: OLD chip merges into striped rows; NEW chip shows a visible border and distinct fill on every row, striped or not |
| E8 | In W, fill path regression: `bg-surface` back to `bg-surface-muted`, border kept; vitest StatusChip | bug class: components/StatusChip.tsx | caught: 2 failed (tone row and outline row assert `bg-surface`) |
| E9 | In W, border path regression: drop `border-hairline-strong`, keep `border bg-surface`; vitest StatusChip | bug class: components/StatusChip.tsx | caught: outline test failed (asserts `border-hairline-strong`) |
### Findings
none
### Outside the change
none
### Done-when
- Neutral chip uses `border border-hairline-strong bg-surface text-muted` — met: `StatusChip.tsx:8` carries exactly
  that string; E1/E5/E7 show it makes the chip distinct on striped rows in dark.
- Contrast checked, report names the pairs — met: claim names the pairs; E6 recomputes them independently
  (6.81:1 dark text/fill, 1.43:1 border/stripe, 1.21:1 fill/stripe; light text/fill 7.49:1). The report itself is
  written after this GO per repo convention (`make end-task` checks its Visual baselines list).
- `npx vitest run src/components/` green; `make check` green — met: vitest re-run green (173 passed, E2);
  `make check` GREEN at 900383b per the claim, not re-run here (expensive; the change is a client class string only).
- Every dark shot with a neutral chip on a striped row changes, accepted and listed; no light shot changes —
  met with the orchestrator-approved expansion: all 6 changed PNGs (3 dark + 3 light) are M, listed in the claim's
  Visual baselines line, and E5/E7 show the light diffs are chip pixels only. The literal "no light shot changes"
  is unsatisfiable together with the mandated `bg-surface` class (light `--surface` 100% ≠ `--surface-muted` 96.7%),
  so the brief is self-contradictory here; Main approved accepting all 6 and listing each.
- Falsifier experiment: revert the chip class, a dark baseline diff goes red — met: E3.
- `make check-task` green — pending by design: the implementer runs it after this GO.
### Observations
- The brief's Done-when "no light shot changes" conflicts with its own mandated class string; the deviation is
  documented in the claim and approved by Main, and E5 verifies the light change is chip-pixels-only with improved
  text contrast. Informational only.
- Recomputed light text/fill is 7.49:1 vs the claim's 7.56:1 (formula detail); both clear AA/AAA. Not a finding.
- The outline test's negative assertion moved from `border-hairline` to `border-hairline-strong` for the toned chips;
  the stronger `not.toHaveClass("border")` check remains, so the neutral-only outline is still pinned.
### Not reviewed
- `make check` not re-run (claimed green at HEAD; expensive; client-only change). `make check-task` is the
  implementer's post-GO gate. `hypotheses-*` baselines checked programmatically (E5), not opened as images; their
  diff pattern is identical to the wellness pair that E7 inspected visually.