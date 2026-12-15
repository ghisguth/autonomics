# M4.49 — falsifier

## Round 1 — 8dd3a190 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated each load-bearing line the brief and the Done-when name (p-value threshold, the p (BH)
column, the sign marker, the route entry, the visual fixture route, row order, the isBest marker, the alert role,
the responsive wrapper class, the header's family size), checked the feature out absent at BASE, and re-ran the
gates; every mutation turned exactly its named test red, every gate re-ran green, and the four new PNGs show the
page with no identifiers.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | number.ts threshold `0.0001` → `0.001` | Done-when 4, brief (a) | caught: number.test 1 failed |
| E2 | view p (BH) cell reads `pRaw` | Done-when 2, brief (b) | caught: p-columns view test red |
| E3 | view drops sign marker from table row | Done-when 2, brief (c) | caught: sign-marker view test red |
| E4 | routes.ts drops the `/hypotheses` entry | Done-when 4, brief (d) | caught: App.test hypotheses title red |
| E5 | visual routes.ts drops `get("hypotheses")` | gate: fixtures.test | caught: 2 failed (count 17, DTO set) |
| E6 | view reverses `data.tests` in tbody | Done-when 2 (API order) | caught: order view test red |
| E7 | view drops the `isBest` best marker | Done-when 2 (isBest marked) | caught: H4 view test red |
| E8 | page error `role="alert"` → `status` | Done-when 3 (503 alert) | caught: page alert test red |
| E9 | view wrapper `hidden sm:block` → `block` | Done-when 2 (class split) | caught: class-split view test red |
| E10 | view header prints `tests.length` as family size | Done-when 2 (header) | caught: header view test red |
| E11 | BASE `bd518ff` + the three new test files | Done-when 1 (red first) | caught: 3 files fail to resolve import |
| E12 | count changed PNGs per spec dir vs claim | Done-when 8 (baselines) | caught: 5+27+15 changed, 4 new, 0 deletions |
### Findings
none
### Outside the change
none
### Done-when
- Red first — met: E11, at BASE the three test files fail with "Failed to resolve import", 3 failed files.
- View tests — met: 7 pass at HEAD; each clause proven sensitive (E2, E3, E6, E7, E9, E10); the header prints
  weeks, both weeks, "12 of 14 tests evaluable" and "BH q = 0.05".
- Page tests — met: 3 pass (loading line, mocked `/autonomics/api/hypotheses` answer, 503 `role="alert"` with
  the problem title); E8 proves the alert pin.
- App/queries/client/format pins — met: route entry + mock body, key and `syncResources` pinned, bare URL
  pinned, four p values pinned; E1 and E4 prove two of them red.
- `npm test` green — met: 84 files / 1153 passed / 0 failed in the scratch worktree at HEAD.
- Visual fixture, route, `pages.spec.ts` — met: count 17 and `HypothesesResponse` in the DTO set (E5),
  scenario-independent `get("hypotheses", {}, …)`, eight routes and the comment updated.
- Falsifier experiments (a)–(d) — met: E1–E4 all red.
- `make visual` green — met: exit 0, 86 passed, 26 skipped in the scratch worktree; the four new PNGs opened:
  page renders as designed, nav item between Body and Settings, no identifiers; E12 matches the claim's list.
- `make check` then `make check-task` green — `make check` met: GREEN at the tree, incl. `spa-types` (`tsc -b`);
  `check-task` runs after the stamp by the implementer, as the claim states.
### Observations
- `HypothesesView` inlines `data.tests.length > 10` where `WeeklyRollupsView` names it `ZEBRA_ABOVE_WEEKS`;
  same convention, one literal instead of the constant — informational.
- `shell/FitIndexUpload.test.tsx` and `shell/StatusBar.test.tsx` are edited but absent from the brief's Touch
  list; both pins are forced by the mandated `bodyResources`/`syncResources` join and would otherwise be red —
  the Design section mandates the join, so this is the brief's list being incomplete, not scope drift.
- On the mobile shots the nav cuts "Hypotheses" at the 375 px fold — the existing edge-fade scroll behaviour,
  the run is authoritative and green.
### Not reviewed
- Pixel-level diffs of the 43 changed baselines beyond counts and the four new shots (the run is green and
  `make visual-accept` produced them; the report lists them after the GO).
- `make check-task` (runs after the stamp, by design not now).