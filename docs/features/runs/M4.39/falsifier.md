# M4.39 — falsifier

## Round 1 — fa4f7bed (first pass)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I mutated each key line of the fix in `worktrees/falsify-M4.39` (empty guard, element order, verbatim
text, fixture week, last-vs-first full week, empty-scenario branch) and ran HEAD's tests at BASE; I expected the
tests named by the brief to go red for each; all seven probes went red exactly where claimed, and the untouched
tree is green (61, then 1029).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Drop the empty-guard return in `WeeklyDigest.tsx` | Done-when 1c | caught: (c) + quiet-week red |
| E2 | Move `<WeeklyDigest>` below `SummaryCardsView` | Done-when 2 | caught: "digest above cards" red |
| E3 | Render `${observation.text}.` in `WeeklyDigest.tsx` | Done-when 1a | caught: verbatim test (a) red |
| E4 | Set `digestWeekStart: null` in `buildWeekly` | Done-when 3 | caught: fixtures test red, wanted 2026-11-09 |
| E5 | `.at(-1)` to `.at(0)` in the full-week filter | Done-when 3 | caught: first full week came back; red |
| E6 | Serve the digest in the empty scenario too | bug class: `summary.ts` empty branch | caught: empty clause red |
| E7 | BASE `7bb931d` + HEAD tests, vitest | gate: red-at-base proof | caught: 3 files red; quiet test green at base |
### Findings
none
### Outside the change
none
### Done-when
- New `WeeklyDigest.test.tsx`, tests (a) verbatim/order, (b) "week of Nov 9", (c) empty container — met: red at
  base (E7); (a) and (c) proven falsifiable by E3/E1; (b) passes at HEAD.
- `SummaryPage.test.tsx`: default mock carries `digestWeekStart`/`digest`, both new tests — met: E2 proves the
  order assertion fails on reorder; the quiet test passes at base (E7) with the required comment above it.
- `fixtures.test.ts` "serves a weekly digest for the last full week, none in the empty scenario" — met: red at
  base (E7); all three clauses falsifiable (E4, E5, E6).
- `npx vitest run src/summary visual/fixtures` all pass; `make test-client` green — met: 61 passed in the
  worktree; `npm test` 77 files / 1029 passed, matching the claim.
- Brief's four falsifier experiments — met: all four run (E1–E4), each turned the named test red.
- `make visual` green after `make visual-accept`; spec grep — met: `grep -n '/summary' visual/*.spec.ts` gives
  `pages.spec.ts:18` and `scenarios.spec.ts:22`, none in `interactions.spec.ts`; diff-stat shows exactly the 4
  expected `pages.spec.ts/summary-*.png` baselines changed, no `empty-summary-*` touched; `summary-mobile-light.png`
  is 3015 px as the report says (was 2669). `make visual` itself not re-run (Not reviewed).
- `make check` then `make check-task` green — implementer's gate after this GO; not run here by rule.
### Observations
- The claim says the fixture strings were "copied from `WeeklyDigestTests.cs:184/111/386/299`"; `:111`, `:386`,
  `:299` are exact (verified), but the `hrv` fixture string is `:184`'s string plus the load clause — which is
  what the brief prescribes ("hrv follows the templates `WeeklyDigest.cs:109` + `:278`"), so the brief wins;
  wording only.
### Not reviewed
- `make visual` was not re-run (Playwright container, expensive): baselines verified via `git diff --stat` (only
  the 4 expected PNGs), `sips` heights, and the claim's report lines; `make check`/`make check-task` left to the
  implementer per the skill.