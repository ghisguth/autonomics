# M6.2 — falsifier

## Round 1 — 24a9f99e (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** NO-GO
**Experiment:** I did two mutations in `worktrees/falsify-M6.2`. (1) I reverted the row-header class to the BASE
`whitespace-nowrap`; I expected the new vitest case to go red; it did (1 failed, 17 passed), restored. (2) I removed
`max-w-40` and `sm:max-w-none` from `exerciseWidth` and ran `make visual ONLY=strength`; I expected the mobile
shots to change if the cap does anything; all 4 strength shots passed unchanged (4 passed): the cap is inert, restored.
### Findings
1. The "narrow-screen max width" caps nothing. `max-width` on a table cell does not size an auto-layout column, so on
   a phone the Exercise column collapses to its min-content width (the longest word, about 72 px, not 160 px). The
   new mobile baselines show every multi-word name wrapped, short ones included: "Goblet Squat", "Overhead Press",
   "Farmer Carry", "Bench Press" now take two lines where they took one at BASE, and the synthetic long name takes six
   lines, one word each. The vitest case locks a class that has no rendered effect, so it proves the class string,
   not the cap the brief asks for. — `make visual ONLY=strength` with `max-w-40` deleted: 4 passed — smallest fix:
   give the cell a width the table layout honours below sm (for example `w-40 min-w-40` or a `block max-w-40` wrapper
   inside the cell, `sm:` reset), so names up to about 160 px stay on one line and only longer ones wrap; re-accept
   the two mobile strength baselines and keep the vitest case on the classes that do the work.
### Done-when
- A vitest case fails at BASE and passes after — met as written: mutation (1) turns it red; at HEAD
  `npx vitest run src/strength/` 27 passed. But the asserted `max-w-40` is inert (finding 1).
- `make visual` updates only the strength baselines; mobile shows Δ kg next to the wrapped name — partly met: only the
  4 strength PNGs changed and Δ kg is visible on mobile, but the column is not capped at a width, it is squeezed to
  one word per line (finding 1). Desktop changes are only the fixture rename (the long name on one line, Δ kg column
  shifted right in Full Body B), as intended.
- `make check` GREEN — not re-run (claimed GREEN; nothing in this round depends on it).
- Images opened: `strength-mobile-dark.png`, `strength-mobile-light.png`, `strength-desktop-dark.png`,
  `strength-desktop-light.png` (new, in the lane), and the BASE `strength-mobile-dark.png` and
  `strength-desktop-dark.png` from `git show 5bdcc3b9:…`. No identifiers visible; the fixture names are synthetic.
### Observations
The header no longer uses the shared `th` constant and repeats its classes inline minus `whitespace-nowrap`; a
`thBase` without the whitespace rule would keep one source. Scope matches the brief's file list.
### Not reviewed
`make check` and the full `make visual` run (only `ONLY=strength` was run, under mutation).

## Round 2 — 71a33caf (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I deleted `w-40` and `min-w-40` from `exerciseWidth` (kept `max-w-40`) at 71a33caf and ran
`make visual ONLY=strength`; I expected the mobile shots to go red if the new width classes do the work; mobile-light
and mobile-dark failed, both desktop shots passed (2 failed, 2 passed). Restored: 4 passed; strength vitest 27 passed.
### Findings
none. Round 1 finding 1 is fixed: the width now comes from classes the table layout honours, and my mutation shows
the mobile baselines depend on them.
### Done-when
- A vitest case fails at BASE and passes after — met: it asserts `w-40 min-w-40 max-w-40 whitespace-normal` and the
  `sm:` resets; `npx vitest run src/strength/` 27 passed; round 1 mutation of the row class turned it red.
- `make visual` updates only the strength baselines; mobile shows Δ kg next to the wrapped name — met: since BASE only
  the 4 strength PNGs changed (desktop unchanged since 24a9f99e); on mobile short names stay on one line, the long
  synthetic name wraps to 3 lines with Δ kg and the first session column beside it.
- `make check` GREEN — not re-run (claimed GREEN).
- Images opened: `strength-mobile-dark.png`, `strength-mobile-light.png`, `strength-desktop-dark.png`,
  `strength-desktop-light.png` (lane baselines at 71a33caf). No identifiers visible.
### Observations
The header still repeats the `th` classes inline instead of sharing a base constant (round 1 note).
### Not reviewed
`make check` and the full `make visual` run.
