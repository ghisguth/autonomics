# M6.60 — falsifier

## Round 1 — 44be0bf1 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I moved the help `<p>` back between label and input in the worktree (byte-identical to BASE,
so this also proves red-at-Base); the DOM-order test went red at the field-before-help assertion. I moved the
error `<p>` above the input too (the other path into the class); that went red as well.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | worktree: help `<p>` above input (== BASE) | fix: SettingsFormView.tsx | caught: DOM-order red |
| E2 | worktree: error `<p>` above input | bug class: label-input gap | caught: help-before-error red |
| E3 | `npx vitest run src/settings/` at HEAD | Done-when 2, 3 | caught: green, 96 passed |
| E4 | `make check` at HEAD | Done-when 3 | caught: check: GREEN |
| E5 | 4 new PNGs vs BASE baselines opened | Done-when 4, gate: visual baselines | caught: only two help cells moved |
### Findings
none
### Outside the change
none
### Done-when
- help `<p>` after input, before error; id and aria-describedby unchanged — met: diff moves only the help block;
  the describedBy line is untouched; the new test pins the exact string and passes
- Vitest red at Base, green after — met: E1 (mutation == BASE byte-for-byte, red at field-before-help) + E3 green
- `npx vitest run src/settings/` green; `make check` green — met: E3 (96 passed), E4 (GREEN at HEAD)
- `make visual` shots change, accepted, PNGs listed — met: 4 PNGs differ; 44be0bf1 touches exactly those 4;
  the report's Visual baselines section is written after this GO and checked by `make end-task`
- Falsifier experiment in the /private/tmp worktree — met: E1, DOM-order case red
- `make check-task` green — not run by the falsifier (implementer runs it after this GO); constituents green
### Observations
none
### Not reviewed
`make check-task` and the visual report (both run after the falsifier GO by design).