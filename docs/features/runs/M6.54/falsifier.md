# M6.54 — falsifier

## Round 1 — 626ddc9f (first pass)
**CODE:** n/a (T1)
**TASK (M6.54):** GO
**TASK (M6.55):** GO
**TASK (M6.83):** GO
**TASK (M6.86):** GO
**Experiment:** I mutated each fix back to its BASE behaviour in the scratch worktree (unconditional `tagError`,
chip `disabled`, dropped ring, always "days", removed click guard, all-tabbable cells, restored `save.reset()`)
and pixel-diffed all 23 changed baseline pairs; every mutation went red in the test the brief names except the
`selectedDate === null` disjunct, which cannot change behaviour, and every baseline pair differs by ≤0.045%
confined to the Tags-row band or the selected-day ring column.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Rendered `save.isError` unconditionally, dropping the date binding | fix: `ThrottleStrip.tsx:46` | caught: the switch-day test went red, the error rendered under the day switched to |
| E2 | Put `disabled={disabled}` back on the chip | Done-when: M6.55 chip keeps focus while saving | caught: the focus test and the DayTagToggles focus test went red, the chip was not focusable |
| E3 | Made `ringOf` return `""` | Done-when: M6.83 selected ring | caught: the ring assertion went red |
| E4 | Reverted the summary to always `"days"` | Done-when: M6.86 singular summary | caught: the drops-preview test went red, "1 days:" rendered |
| E5 | Removed the chip click guard | bug class: `DayTagToggles.tsx:26` | caught: the second click fired a second PUT (2 vs 1) and called `onToggle` while disabled |
| E6 | Made every cell `tabIndex={0}` | bug class: `ThrottleStripView.tsx:165` | caught: the `-1` tabindex assertion and the View keyboard test went red |
| E7 | Added `|| selectedDate === null` to the error binding | bug class: `ThrottleStrip.tsx:46` | equivalent: the error line only mounts inside `DayTagToggles`, which renders only for a selected day, so the disjunct has no consumer |
| E8 | Restored the old `save.reset()` in `selectDay` | Done-when: M6.54 in-flight test red at Base | caught: three tests went red, including the in-flight test's return leg ("Unable to find … Tag not saved") |
| E9 | Pixel-diffed all 23 changed baseline pairs (BASE vs HEAD, d9094d8 vs HEAD for the ring) and opened the Tags-row, ring and api-error crops | gate: visual baselines | caught: every pair ≤0.045% in the Tags-row band or the selected-day column; ticks gone, ring on Wed Nov 4 in every row |

### Findings
none

### Outside the change
none

### Done-when
- M6.54 error bound to the PUT's day, reset dropped, doc comment updated — met: diff at `ThrottleStrip.tsx:27-32`
  and `:46`; E1 and E8 show both directions of the binding red.
- M6.54 in-flight test red at Base and green after — met: E8 reproduces the Base red on the return leg;
  `npx vitest run src/throttle/ src/test/` re-run → 57 passed, exit 0.
- M6.54 M4.52 tests updated and the replacement said — met: both switch-day tests now expect the error on return
  with comments naming M4.52 decision 3; the report prose lands after this round.
- M6.55 chip `aria-disabled` + click guard + conditional `opacity-60` — met: diff; E2 and E5 red.
- M6.55 Tags row draws no divider in either branch — met: diff; the View divider test asserts none on the Tags row.
- M6.55 one `mockStrip` helper every test calls — met: 17 `it` blocks and 17 `mockStrip(` calls plus the definition;
  the two structurally different mocks call it then override.
- M6.55 focus test red at Base — met: E2.
- M6.55 changed baselines accepted in their own commit and listed — met: d9094d8 holds exactly the 21 tick PNGs;
  the report's list lands after this round and the claim lists them.
- M6.83 ring on the selected day in every row — met: diff; E3 red; the ring crop shows the column in all six rows.
- M6.83 roving tabindex with arrow keys — met: diff; E6 red; the roving test green.
- M6.83 Target-size paragraph quoted in commit message or report — not in any commit body; the group context says
  the report quotes it and the report is written after this round.
- M6.83 ring baselines accepted and listed — met: bcb1b82 holds exactly the 2 strip-day-tags PNGs; report list
  after this round.
- M6.86 pluralised summary, singular pinned, plural kept — met: diff; E4 red; the "2 days:" assertions are kept.
- M6.86 Widen-to-October test passing at Base — met: test present with the `// passes-at-base:` comment.
- M6.86 shared `renderWithNavigate` built on `renderWithProviders` — met: new file builds on it, the local copy is
  gone and `renderWithProviders` is untouched.
- Group gates `make check`, `make test-client`, `make visual`, `make check-task` — not re-run (claim outputs;
  expensive); baselines verified by pixel diff and commit separation instead.

### Observations
1. The in-flight test's "no error under the new day" assertion runs in the same tick as its `findByRole` resolve
   and can pass before React commits the rejection (E1 left it green while the sibling caught the same
   mutation); the return leg is the discriminating assertion and the suite pins the behaviour either way.
2. The briefs' Touch lists omit `DayTagToggles.test.tsx`, `ThrottleStripView.test.tsx` and the
   `interactions.spec.ts/` + `scenarios.spec.ts/` baselines; both were forced by the behaviour change (chip
   contract, ticks in every strip shot) and the Do-not-touch lists were honoured.
3. The claim's "21 dashboard PNGs" counts the login, sync-details and strip shots too; the count matches d9094d8
   exactly.

### Not reviewed
- Opening all 23 baseline PNGs whole (replaced by the per-pair pixel diff plus opened crops of the Tags-row band,
  the ring column and the api-error band).
- Re-runs of `make check`, `make test-client` and `make visual`.
- The M4.52 report prose.