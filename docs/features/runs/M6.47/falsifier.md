# M6.47 — falsifier

## Round 1 — 26874564 (first pass)
**CODE:** n/a (T1)
**TASK:** GO
**Experiment:** I put `text-brand` back in TileLink; the new assertion went red exactly as the brief predicts.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | put `text-brand` back in TileLink, ran trend test | Done-when 7 | caught: red on `not.toHaveClass("text-brand")` |
| E2 | dropped `text-muted` from `actionLink`, ran 3 files | Done-when 2, 3 | caught: both `toHaveClass("text-muted")` red |
| E3 | dropped `decoration-hairline-strong` from `inlineLink` | Done-when 4 | caught: "Show it" red on its class |
| E4 | BASE 550b00a8 + the three HEAD test files, vitest | Done-when 6 | caught: 3 failed, 27 passed — red at Base |
| E5 | ran `make visual` compare at HEAD | gate: make visual | caught: exit 0, 76 passed 20 skipped; 26 PNGs match claim |
| E6 | ran `make check` | gate: make check | caught: GREEN, no FAIL |
| E7 | Done-when grep + link inventory | Done-when 5 | caught: one line, `StatusBar.tsx:24`; no other brand links |

### Findings
none

### Outside the change
none

### Done-when
- linkStyles.ts — met: exports, doc comments, brief classes + Amendment `outline-none focus-visible:outline-2`.
- TileLink — met: `actionLink` + layout classes, `ChevronRight aria-hidden size-4` after children; name query passes.
- ThrottleStrip — met: `actionLink` + `min-h-11 px-1`, no chevron; role/name query passes.
- Pages/BodyPage/RunGroupView — met: `className={inlineLink}` at all three sites (diff).
- text-brand grep — met: one line, `shell/StatusBar.tsx:24`; constants keep `focus-visible:outline-brand`.
- Red-first — met: E4 red at BASE, 30 passed at HEAD.
- Falsifier experiment — met: E1.
- make visual — met: E5; 26 changed PNGs equal the claim's list, reason link colour on the dashboard pair.
- make check — met: E6 GREEN; `make check-task` is the implementer's post-GO step.

### Observations
- linkStyles.ts keeps each constant on one long line; prettier accepts it — the brief sample wraps, cosmetic.
- HEAD moved to 7cfd654 (M6.27 brief) during review; M6.47 files unchanged since 2687456.

### Not reviewed
- `make check-task` (implementer's step); the 20 skipped visual shots (fixture-skipped).
