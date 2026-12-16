# M6.52 — falsifier

## Round 1 — e7311ade (first pass)
**CODE:** n/a (T1)
**Class:** ->
**TASK:** NO-GO
**Experiment:** I put `formatDecimal` back on Avg HR in the falsify worktree (the brief's own experiment); I expected
the whole-bpm case red; it went red with exactly the claimed strings. I neutered the strength branch and the zone-hint
guard (over-hide, then swim-hide), each as the table says. The one Done-when that does not hold is the Sheet grep: the
overlay string still lives in two shell files the brief's Touch list forbids touching.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | worktree: Avg HR `formatDecimal` | Done-when 1, 8 | caught: red '139.0 bpm' vs '139 bpm'; restored |
| E2 | worktree: strength branch `!== "run"` | Done-when 2 | caught: swim case red; restored |
| E3 | worktree: drop the strength early-return | Done-when 4 | caught: hint case red; restored |
| E4 | rerun Done-when vitest + `make check`, unpiped | Done-when 7 | caught: 281 passed, check GREEN |
| E5 | grep the overlay string in ClientApp src | Done-when 5 | escaped: two shell files match, outside Touch |
| E6 | grep `dateButton` in ClientApp src | Done-when 6 | caught: export + two imports only; consts gone |
| E7 | worktree: hint off for every kind | bug class: ActivityDrawerView | caught: run-empty case red; restored |
| E8 | worktree: hint guard `!== "run"` (swim) | bug class: ActivityDrawerView | escaped: swim hint unpinned; restored |

### Findings
1. Done-when 5's grep clause fails as written: the overlay string still lives in `shell/GarminLoginOverlay.tsx:115`
   and `shell/StatusBar.tsx:175`, files the brief's Touch list excludes, so it cannot be fixed inside Scope — a
   brief-internal contradiction (Done-when overreaches Touch), escalated by the implementer and pending.
   — `grep -rn "bg-scrim fixed inset-0 z-50" src/Autonomics/ClientApp/src` — smallest fix: an Amendment, either
   narrowing the grep clause to the two named consumers (the review named only ActivityDrawer <-> RangeSheet) or
   extending Touch to the two shell files if they can carry `Sheet` (GarminLoginOverlay is a centered modal).
2. The swim side of "hidden for strength only" is unpinned: E8 hid the hint for swim and all 17 activity tests
   stayed green. — `npx vitest run src/activity/` at the E8 mutation — smallest fix: one assertion in the swim case
   (its fixture has `zones: []`) pinning that the hint still renders for a non-strength, non-run kind.

### Outside the change
none

### Done-when
- Avg/Max HR whole bpm, vitest pins the string — met: E1 red proves the pin; the view renders `formatWhole(v)} bpm`.
- run/strength/swim-other branches, Duration shared, swim case — met: E2 red proves the pin; the swim case asserts
  the six kind rows absent.
- `hrSourceLabel` in labels.ts, used by the view, pinned — met: map, pass-through and `constructor` cases green.
- zone hint only for non-strength, pinned — met: E3 red proves the pin; E7 red proves the run side.
- shared `Sheet`, both consumers, grep lists only Sheet.tsx — NOT met on the grep clause (finding 1); `Sheet.tsx`
  exists and `RangeSheet.tsx` + `ActivityDrawer.tsx` both render through it.
- `dateButton` in linkStyles.ts, local consts gone — met: E6; button JSX untouched.
- vitest + make check green — met: E4 (281 passed exit 0; check GREEN exit 0).
- falsifier experiment formatDecimal red — met: E1.
- make visual drawer shots changed, own commit, listed; others match — met as far as cheap checks go: `e7311ad`
  holds exactly the 4 drawer PNGs; I opened all 4 (run: Duration after Elevation, 139/164 bpm, zone table;
  strength: Duration after Tonnage, 108/151 bpm, no hint); no other baseline changed since BASE; the report list is
  pending by process (`make check` visual-baselines INFO); the full-suite re-run is the claim's (86 passed).
- make check-task green — not run by the falsifier; the implementer runs it after this verdict.

### Observations
- Brief typos, read as slips not out-of-scope work: Touch lists `activity/ActivityDrawer.test.tsx` but the Done-when
  cases live in `activity/ActivityDrawerView.test.tsx` (the shell test has no bpm/hint assertions); Scope names
  `visual/baselines/pages.spec.ts/` while the drawer shots live in `interactions.spec.ts/`, as the claim says.

### Not reviewed
- `make visual` full suite (playwright) not re-run; `make check-task` not run (falsifier rule).

## Round 2 — b41e90e7 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** ->
**TASK:** GO
**Experiment:** I replayed E8 (the mutation that escaped in round 1) at b41e90e7 in the falsify worktree: the zone-hint
guard `kind === "strength"` changed to `kind !== "run"`, hiding the hint for swim too. I expected the swim pin to go
red; it did — exactly one test failed, the swim case, on the new `getByText(/Zone minutes need an HR zone profile/)`
at ActivityDrawerView.test.tsx:282. Restored, worktree clean. Finding 2 is closed. Finding 1: I re-ran the grep at
HEAD — `Sheet.tsx:8` plus the two shell literals, unchanged — and judged it under the documented interpretation: the
Diagnosis names only `ActivityDrawer.tsx:53` <-> `RangeSheet.tsx` as the duplication, both are clean (Sheet.tsx is the
only in-Scope owner), the shell files are outside Touch and go to Found-not-fixed in the report.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | worktree: hint guard `!== "run"` (E8 replay) at b41e90e7; clean run first: green | bug class: ActivityDrawerView (finding 2) | caught: swim pin red at :282, 1 failed / 9 passed; restored |
| E2 | rerun Done-when vitest, five folders, unpiped, at HEAD | Done-when 7 | caught: 281 passed, 13 files, exit 0 |
| E3 | `make check` at HEAD | Done-when 7 | caught: GREEN, exit 0 |
| E4 | grep `dateButton` + `const dateButton` at HEAD | Done-when 6 | caught: only the exported const; view-local consts gone |
| E5 | grep the overlay string at HEAD | Done-when 5 | caught (under the documented interpretation): the two named consumers clean; shell literals outside Touch, report carries Found-not-fixed |

### Findings
none

### Outside the change
none

### Done-when
- Avg/Max HR whole bpm, vitest pins the string — met: round 1 E1; code and test unchanged since.
- run/strength/swim-other branches, Duration shared, swim case — met: round 1 E2; the swim case now also pins the
  hint (round 2 E1 red).
- `hrSourceLabel` in labels.ts, used by the view, pinned — met: round 1; unchanged since.
- zone hint only for non-strength, pinned — met: round 1 E3/E7; the swim side is now pinned too (round 2 E1 red).
- shared `Sheet`, both consumers, grep — met under the documented interpretation: `Sheet.tsx` is the only in-Scope
  owner; `RangeSheet.tsx` + `ActivityDrawer.tsx` render through it; `shell/GarminLoginOverlay.tsx:115` and
  `shell/StatusBar.tsx:175` keep the literal, outside the Touch list and outside the Diagnosis's named duplication,
  and the report/hand-back list them as Found-not-fixed (reversible; an Amendment can convert them later).
- `dateButton` in linkStyles.ts, local consts gone — met: round 2 E4.
- vitest + make check green — met: round 2 E2, E3.
- falsifier experiment formatDecimal red — met: round 1 E1.
- make visual drawer shots — met as far as cheap checks go (round 1); the diff since holds no PNGs.
- make check-task green — not run by the falsifier; the implementer runs it after this verdict.

### Observations
- The new pin lives in `ActivityDrawerView.test.tsx`, the same file the existing pins live in; the Touch-list typo
  (`ActivityDrawer.test.tsx`) from round 1 still stands, read as a slip.
- The report is written after this GO; its Found-not-fixed note for the two shell literals is the one obligation the
  interpretation carries — verify it lands there.
- `registry.yaml` gains `rejections: {tests: 1}` for M6.52: round 1's finding recorded; process file, not Scope.

### Not reviewed
- `make visual` full suite (playwright) not re-run; `make check-task` not run (falsifier rule); the report body did
  not exist yet at review time.
