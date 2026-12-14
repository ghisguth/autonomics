# M6.21 — falsifier

## Round 1 — 3ae9afa0 (first pass)

**CODE:** n/a (T1)
**Class:** -
**TASK:** GO

**Experiment:** I mutated the scratch worktree four ways and ran
`cd src/Autonomics/ClientApp && npx vitest run src/tokens.test.ts` after each:
(1) light `--text-faint` back to `oklch(55.1% 0.027 264)` went red at
`:root --text-faint on --surface-muted` (4.394163); (2) light `--brand` back
to `oklch(62.3% 0.214 259)` went red at `:root --brand on --background`
(3.594705660808023 — bit-identical to the implementer's pre-fix red run);
(3) dark `--text-faint` back to `oklch(55.1% 0.027 264)` went red at
`.dark --text-faint on --background` (4.162816); (4) injecting the sRGB
transfer function the Amendment warns about into the helper failed the
reference pin (`expected 2.0526 to be close to 3.75`). After each
`git restore`: 7 passed, worktree clean. Independently of the test's helper I
reimplemented CSS Color 4 → WCAG 2.1 from the spec in a scratch Python
script: reference pins 3.7523 / 4.8353, hex anchors `#2580FF` → `#0F67E0` /
`#646C7C` / `#8A92A3`, and every BASE and NEW ratio on each theme's three
surfaces match the claim and the Amendment table to 2dp. I expected one
mutation to stay green or the independent math to diverge somewhere; neither
happened — the proof bites and the math is right.

### Findings

1. (non-blocking, documented by the implementer) The Amendment predicted both
   themes' visual baselines would change; under this harness they do not.
   Verified mechanism: `src/Autonomics/ClientApp/visual/support/test.ts:60`
   calls `toHaveScreenshot` with no `threshold`, so
   `node_modules/playwright-core/lib/coreBundle.js:8888`
   (`threshold: options.threshold ?? 0.2`) applies a YIQ distance that absorbs
   the same-hue lightness shift. Re-ran `make visual` at HEAD: 76 passed,
   20 skipped, 0 diffs, exit 0;
   `git diff BASE..HEAD -- src/Autonomics/ClientApp/visual/` is empty;
   `make check` reports `visual-baselines ok`. The report's
   "## Visual baselines" line (no PNG added, changed or deleted) is accurate;
   nothing fabricated, harness untouched as Scope requires. Smallest fix:
   none — pixel-faithful baselines would require a harness change, which the
   brief forbids; the discrepancy is recorded in the report under
   "Found, not fixed".

### Done-when

- `cd src/Autonomics/ClientApp && npx vitest run src/tokens.test.ts` green,
  ratios ≥ 4.5 on every background the tokens render on — met: re-ran at HEAD
  → "Tests 7 passed (7)"; the 12 asserted pairs cover all three surface
  tokens of both themes; mutations 1–3 above prove each changed token's
  assertion fails at its Base value (4.39 / 3.59 / 4.16), and dark `--brand`
  is asserted as the no-regression guard.
- Test shape: parses `oklch(L% C H)` with `Number(...)`, reuses the existing
  `block()` / `index.css?raw` helpers, no runtime dependency, fails at Base —
  met: diff reuses `block()` and parses with `Number(...)` after stripping
  `%`; `package.json` untouched (diff is two files); Base failure reproduced
  exactly (mutation 2).
- `index.css` values per the Amendment — met: the 6-line diff is exactly
  light `--brand` → `oklch(54% 0.2 259)`, light `--text-faint` →
  `oklch(53% 0.027 264)`, dark `--text-faint` → `oklch(66% 0.027 264)`; dark
  `--brand` and every other token untouched.
- Visual baselines: `make visual` then `make visual-accept`, changed
  baselines listed — met as the harness defines it: `make visual` re-run →
  76 passed, 20 skipped, 0 diffs (35 s); visual dir unchanged since BASE;
  `visual-accept`'s empty change list is the only information compare mode
  can add (I did not re-run accept: on any diff it rewrites tracked PNGs).
  See Finding 1 for the Amendment's expectation that does not reproduce.
- `make check` green — met: re-ran → "check: GREEN" (includes
  `visual-baselines ok`, `spa-format ok`, `spa-lint ok`). `make check-task`
  is the implementer's to run after this GO; the falsifier never runs it.

### Observations

- Commit message says "in both themes" where the pre-Amendment commit plan
  said "Dark brand and faint text…"; the actual message matches what the
  Amendment made the change. Wording only.
- The conversion helpers run ~22 lines where the body estimated "~15"; no
  runtime dependency was added, which was the point of the estimate.
  Wording only.

### Not reviewed

- `make check-task` and `make visual-accept` (process rule: the implementer
  runs them after this round; accept would rewrite tracked files if any diff
  existed).
- "Run this task alone and last in its batch" — batch ordering is the
  orchestrator's decision, not checkable from this task's diff.
