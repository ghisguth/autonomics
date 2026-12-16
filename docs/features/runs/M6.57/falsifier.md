# M6.57 — falsifier

## Round 1 — d6de5884 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I put `text-brand` back on the toggle in my worktree; I expected the guard test to go red; it failed
with a non-empty offender list. I moved the scan panel back after the table; I expected the placement case to go red; it
failed with `expected '' to be 'h4-lag-scan'`. I planted `text-brand` in `src/components/FamilyTabs.tsx`; the guard
named it, proving the scan root reaches every nested directory. I moved the lag-scan flag to `{ H1: true }`; the six H4
and flag tests went red and no literal key comparison remains in the changed code.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Re-added `text-brand` to the LagToggle className in the worktree, ran `npx vitest run src/textBrand.test.ts` | Done-when 5 (guard), brief-named experiment | caught: guard red, offenders non-empty |
| E2 | Removed the in-table `<tr id="h4-lag-scan">` panel and re-added the single panel at the BASE position after the list, ran the view tests | Done-when 2 (panel placement), brief-named experiment | caught: `expected '' to be 'h4-lag-scan'`, 2 failed / 9 passed |
| E3 | Planted `text-brand` on a div in `src/components/FamilyTabs.tsx`, ran the guard | Done-when 5 (guard scan root) | caught: `expected [ './components/FamilyTabs.tsx' ] to deeply equal []` |
| E4 | Moved `lagScanTests` to `{ H1: true }` in the worktree, ran the hypotheses tests, and grepped the changed files for literal `=== "H4"` comparisons | bug class: literal test-key special-case — the other paths are sites still comparing the key literal | caught: 6 red (H4 toggle, both panels, best-lag text, H1 flag test); no literal comparison remains, every site reads the flag |
### Findings
none
### Outside the change
none
### Done-when
- LagToggle uses the M6.51 affordance, underline trio, focus-visible ring, `h-11` / `sm:h-8`, no `text-brand` — met:
  `dateButton` carries the trio, ring and target sizes, toggle adds `text-xs` only; guard green at HEAD and E1 shows it
  fails on `text-brand`; all four baselines show a quiet underlined toggle.
- Open panel right after the H4 row and the H4 card, `aria-controls` names the panel id and the panel carries it — met:
  `<tr id="h4-lag-scan">` follows the H4 row, `<li id="h4-lag-scan-cards">` follows the H4 card, toggles pass
  `controls`; tests assert `nextElementSibling` id and `aria-controls`; E2 shows both can go red.
- labels.ts one case rule, dates via `formatDayRange`, H4 flag from the label entry not `key === "H4"` — met: phrases
  stored lower case with `statementFor` capitalising the predictor; `weekRange` calls `formatDayRange` (em dash on
  null); `lagScanTests` in labels.ts drives all three former sites and `grep` finds no `=== "H4"` left in view code.
  Strongest other reading considered: a `lagScan` field on a `seriesLabels` entry — impossible, since H4 is a test key
  and series entries are keyed by predictor/outcome series; the brief's "e.g." leaves the shape open and the data lives
  in labels.ts.
- Table headers `text-secondary` — met: both tables' `th` changed; headers visibly darker in all four baselines.
- Guard test scans `src/**/*.tsx` excluding `StatusBar.tsx` and tests, red at Base, green after — met:
  `import.meta.glob("./**/*.tsx")` from `src/`, literal exclusions; E1/E3 red, green at HEAD; red at Base per the
  claim's run (`HypothesesView.tsx:134`).
- `npx vitest run src/hypotheses/ src/textBrand.test.ts` green; `make check` green — met: re-ran, 4 files / 22 passed;
  `make check` → `check: GREEN`.
- `make visual` hypotheses shots accepted and listed in the report — met: 86 passed / 26 skipped re-run; the four
  accepted PNGs opened old-vs-new, each showing only the claimed deltas (range header, toggle restyle, header colour,
  lower-case outcomes, taller H4 row), no layout shift, no identifiers; the report's `## Visual baselines` section is
  written after this GO and `make end-task` checks it against this same list.
- Falsifier experiments in the scratch worktree — met: E1 and E2 run exactly as the brief names, in
  `/tmp/autonomics/Autonomics/worktrees/falsify-M6.57`, tree restored and `git status --porcelain` empty afterwards.
- `make check-task` green — not run here (forbidden for the falsifier); the implementer runs it after this GO.
### Observations
none
### Not reviewed
none