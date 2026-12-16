# M6.93 — falsifier

## Round 1 — 46e3937a (first pass)
**CODE:** n/a (T1)
**Class:** tests
**TASK:** NO-GO
**Experiment:** I mutated the fix in the scratch worktree `/private/tmp/autonomics/Autonomics/worktrees/falsify-M6.93`
and expected every mutation to redden a test. The error-rule mutation reddened the target test at HEAD and left it
green at BASE — the per-test escape is real; the disabled-chip pins redden for the dropped hover and cursor, and the
off-chip pin redden for the kept hover. But adding the hover pair to enabled ON chips — the `on ? ""` branch of the
new ternary — kept all 58 tests green: that branch is unpinned, and the verified one-line pin (Findings 1) is the fix.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `tagError = save.isError` unconditional | Done-when 1 | caught: target test red, `2 failed, 15 passed (17)` |
| E2 | same mutation at BASE | bug class: pre-settle assert | caught: sibling red, target green at BASE |
| E3 | hover back on disabled chip | Done-when 3 | caught: disabled pin red, `1 failed, 3 passed (4)` |
| E4 | drop `cursor-default` | fix: DayTagToggles.tsx:32 | caught: cursor pin red, `1 failed, 3 passed (4)` |
| E5 | drop `chipHover` from off branch | fix: DayTagToggles.tsx:32 | caught: off-chip hover pin red |
| E6 | add hover to on branch | fix: DayTagToggles.tsx:32 | escaped: hover on ON chips, 58 green |
| E7 | `git grep -n selectDay -- src/throttle/` | Done-when 2 | caught: exit 1, no matches; only `setSelectedDate` |
| E8 | `npx vitest run src/throttle/` at clean HEAD | Done-when 4 | caught: `58 passed (58)`; `make check` GREEN |
| E9 | `git diff --name-only 4db0646..HEAD` | Done-when 5 | caught: four .tsx files only; no PNG or baseline path |
| E10 | `?? []` fallback | fix: ThrottleStrip.tsx:46 | equivalent: BASE text; only onSelectDay changed |

### Findings
1. The `on ? ""` branch of `DayTagToggles.tsx:32` is unpinned: giving enabled ON chips the hover pair (E6) keeps
   `npx vitest run src/throttle/` at 58 passed, so "an enabled chip keeps today's hover" has no test for the ON state.
   — shows it: in the scratch worktree set the ternary to `on ? chipHover : chipHover`, run the suite, 58 pass —
   smallest fix: add to the first test of `DayTagToggles.test.tsx` (Illness is ON there) the pin
   `expect(screen.getByRole("button", { name: "Illness" })).not.toHaveClass("hover:bg-surface-muted");`
   — verified: the pin passes at HEAD (4 passed) and turns the first test red under E6 (1 failed, 3 passed).

### Outside the change
none

### Done-when
- 1 — met: E1, the reviewer's mutation reddens the target test at HEAD (`2 failed, 15 passed (17)`); E2 confirms the
  BASE escape (target green, sibling red).
- 2 — met: E7, `git grep -n selectDay` exits 1; both call sites call `setSelectedDate`, comment sits on the state.
- 3 — NOT met: the enabled-ON half of "an enabled chip keeps today's hover" is unpinned — E6 escaped (Findings 1).
- 4 — met: E8 `58 passed (58)`; `make check` re-run in the lane: `check: GREEN`.
- 5 — pending: E9 shows no PNG changed; the `make visual` container re-run and the report's runtime follow the fix.
- 6 — met: E1 and E3 ran the two demanded mutations in the scratch worktree under /private/tmp.
- 7 — pending: `make check` GREEN (E8); `make check-task` runs after the NO-GO clears, on main after make land.

### Observations
none

### Not reviewed
The `make visual` container run (claim: 86 passed, 26 skipped, 1m36.75s) and the report file (not written yet).

## Round 2 — 0f5e4282 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** —
**TASK:** GO
**Experiment:** I re-ran the escaped E6 at 0f5e4282 in my scratch worktree (checkout moved 46e3937a → 0f5e4282);
I expected the one added pin to redden the first DayTagToggles test. It did: `1 failed, 57 passed (58)`, the failure
being the pin itself (`expect(element).not.toHaveClass("hover:bg-surface-muted")` on the Illness chip). The clean
suite is green, `make visual` passes, and mutating the ternary's other side (chipOn → chipOff) also reddens the
same test. The only change since round 1 is that one test line, so round 1's pins stand.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E11 | E6 re-run at 0f5e4282: hover pair forced onto ON chips | fix: DayTagToggles.tsx:32 | caught: new pin red, `1 failed, 57 passed (58)` |
| E12 | `npx vitest run src/throttle/` at clean 0f5e4282 | Done-when 4 | caught: `58 passed (58)` |
| E13 | `make visual` re-run at 0f5e4282 | Done-when 5 | caught: 86 passed, 26 skipped, exit 0 |
| E14 | ON side `chipOn` → `chipOff` (same ternary) | bug class: unpinned branch | caught: bg-surface-muted pin red, 1 of 58 |

### Findings
none

### Done-when
- 1 — met: round 1 E1/E2 (error-rule mutation red at HEAD, escaped at BASE); no production code changed since
  (`git diff 46e3937a..HEAD` is one test line).
- 2 — met: round 1 E7, `git grep -n selectDay -- src/throttle/` exits 1.
- 3 — met: E11 — the ON branch now has a pin that reddens under E6 (`1 failed, 57 passed (58)`); the off branch
  stays pinned by the Travel chip (round 1 E5).
- 4 — met: E12 `58 passed (58)` at 0f5e4282; round 1 E8 ran `make check` GREEN and the only change since is a test line.
- 5 — met: E13 `make visual` 86 passed, 26 skipped, exit 0; round 1 E9 shows no PNG or baseline path in the change.
- 6 — met: E11 ran the demanded mutation in the scratch worktree under /private/tmp.
- 7 — pending: `make check-task` runs on main after make land, not in the falsifier's work.

### Observations
none

### Not reviewed
The report file (not written yet).
