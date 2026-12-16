# M6.61 — falsifier

## Round 1 — cbcacbc0 (first pass)
**CODE:** n/a (T1)
**Class:** ->
**TASK:** GO
**Experiment:** I dropped the `<title>` from the marker shape in my scratch worktree; the title test should time out. It
went red. Dropping `justify-center` reds only the key test; a `<desc>` before `<title>` reds the first-child assertion;
both drops together reproduce base and red both new tests. Pixel-diff of the baselines puts
every changed pixel in 13-row bands that are the key row moving left to centred; I opened old/new crops of all 16 shots.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Dropped the `<title>` from the marker shape; ran tests | done-when 2 | caught: title test red (waitFor null) |
| E2 | Dropped `justify-center` from the key `<p>`; ran tests | done-when 1 | caught: key test red (toHaveClass) |
| E3 | Put a `<desc>` before the `<title>`; ran tests | done-when 2 | caught: first-child assertion red |
| E4 | Applied E1+E2 (base state); ran tests | done-when 3 | caught: both new tests red (2 failed) |
| E5 | Ran `npx vitest run src/components/charts/ src/wellness/` at HEAD | done-when 4 | caught: 222 passed 13 files |
| E6 | Ran `make check` at HEAD | done-when 4 | caught: check GREEN |
| E7 | Pixel-diffed the 16 baselines; opened each changed band | gate: make visual | caught: only key rows moved |
| E8 | Swapped title text order (label first); ran tests | bug class: divergent title text | caught: title test red |
### Findings
none
### Outside the change
none
### Done-when
- Key row centred like the legend, swatch and name kept — met: diff adds `justify-center` to the key `<p>`;
  E2 reds the class test; baselines show the row centred with swatch and name intact.
- Each marker line carries a `<title>` with the sr-only text; sr-only unchanged — met: title template is identical to
  the sr-only `<li>` template; E1, E3, E8 red the tests; sr-only markup untouched in the diff.
- Vitest red at Base, green after — met: E4 reproduces both reds at the base state; E5 green at HEAD.
- `npx vitest run src/components/charts/ src/wellness/` green; `make check` green — met: E5, E6.
- `make visual` key row centred in the marker shots, baselines accepted and listed — met for the baselines:
  16 PNGs committed under `visual/baselines/pages.spec.ts/`, every changed band is the centred key row (E7);
  the container run itself was not re-run here (claim: exit 0, 86 passed).
- Falsifier experiment: drop the `<title>`, title assertion red — met: E1.
- `make check-task` green — not run by me by design: the implementer runs it after this GO.
### Observations
none
### Not reviewed
Full `make visual` container re-run (substituted by E7); `make check-task` (implementer's gate after this round).