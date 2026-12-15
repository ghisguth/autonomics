# M4.42 — falsifier

## Round 1 — a10f7241 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated the five key lines the brief names and the two ThrottleStrip wiring lines its test plan
never pins; the brief's five all went red as predicted, the two wiring mutations survived the full 1091-test suite.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `toggleTag` appends on add (`dayTags.ts:5`) | Done-when 4(d), 6(a) | caught: both enum-order tests red on the appended order |
| E2 | dropped the mutation's `onSuccess` invalidation | Done-when 6(a) | caught: `waitFor` times out, only one day-tags GET |
| E3 | Tags row tagged cell without `bg-muted` | Done-when 5(a) | caught: `toHaveClass("bg-muted")` red |
| E4 | deleted the `day-tags` route (`routes.ts:64`) | gate: fixtures.test.ts | caught: 3 red incl. `UnmappedRequestError` |
| E5 | removed `disabled={disabled}` | Done-when 4(c) | caught: `toBeDisabled()` red |
| E6 | `toggleTag` back in `DayTagToggles.tsx`, then eslint | fix: DayTagToggles.tsx | caught: react-refresh error, move is lint-forced |
| E7 | `tags={[]}` instead of `dayTags.data` (`ThrottleStrip.tsx:45`) | Done-when 5 | escaped: 1091/1091 green, only baselines would see it |
| E8 | `return null` when `dayTags` errors | Done-when 5 | caught: history-unavailable test red |
| E9 | dropped the `dayTags.isError` branch of `tagError` | Done-when 5 | escaped: 1091/1091 green, no test fails the GET |

### Findings
1. The strip-to-view wiring `tags={dayTags.data ?? []}` is unpinned: E7 kept 1091/1091 green with the strip
   never passing tags, so a regression is caught only by the visual baselines.
   Smallest fix: in `ThrottleStrip.test.tsx`, mock the day-tags GET with a tag on a day inside the range
   and assert the strip shows the titled marker, `getByTitle("Thu, Oct 15: Travel")`.
2. The read-failure path is unpinned: E9 kept 1091/1091 green with the "Tags unavailable: …" branch and the
   `dayTags.isError` chip-disable gone.
   Smallest fix: in `ThrottleStrip.test.tsx`, mock only `/api/day-tags` to 503, tap a day, and assert the strip
   still renders with the alert text and disabled chips.

### Outside the change
none

### Done-when
- client.ts two functions — met: code matches the brief; `client.test.ts` pins both URLs, the PUT method, body.
- queries.ts key, resources, query — met: `queries.test.ts` pins `["day-tags", from, to]` and `["day-tags"]`.
- labels.ts `dayTagLabel`/`dayTagList` — met: `labels.test.ts` pins the six pairs and the join.
- DayTagToggles.tsx — met: component matches the brief; `toggleTag` lives in `src/throttle/dayTags.ts`
  because E6 shows the lint rule forbids it beside the component; the claim documents the move.
- ThrottleStrip.tsx — code met: hooks before early returns, chips between the Viewing row and the card,
  `tags` passed; proof gap for the wiring and the read-failure path (findings 1 and 2).
- ThrottleStripView.tsx — met: Tags row, legend last, sr-only Tags column with "None", summary names the row.
- Visual fixtures — met: `dayTags.ts` entries match the brief; route added; test plan 15/DTO-set/empty present.
- New shot — met: light-only "strip day tags"; both PNGs show the chips and the Tags row.
- Red first — met as far as observable: new test files absent at BASE; E1–E5 prove the tests are not tautological.
- Falsifier experiment — met: all five brief experiments run in the scratch worktree, all caught (E1–E5).
- `make visual` green, baselines listed — met: 22 PNGs, 20 modified + 2 added + 0 deleted as the claim lists;
  `empty-dashboard-*` untouched; opened the 2 new plus `dashboard-desktop-light` and
  `api-error-dashboard-light` (Tags row, legend, invented dates, no identifiers); baselines accepted alone in
  `a10f724`.
- `make check` then `make check-task` green — `make check` GREEN per the claim and my runs; `make check-task`
  not met at review time by process: it runs after the stamp.

### Observations
- `src/throttle/dayTags.ts` is outside the brief's Touch list; E6 proves the move was forced by
  `react-refresh/only-export-components`, follows the `hrZones.ts` precedent, and the claim documents it.
- The run dir held no visual-report file; the baseline list was checked against the claim's "Visual baselines"
  line and the diff stat.
- The 19 modified PNGs I did not open are theme/device variants of the four scenarios I did open.

### Not reviewed
- `make visual` and `make check` not re-run; my runs: targeted 274/274 and full 1091/1091 green at HEAD,
  and the same suites red under each of E1–E5, E7–E9 as tabled.
- C# suites: untouched by the diff, not run.

## Round 2 — 46d4e468 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied the two round-1 escapes to the production lines at HEAD (E7 `tags={[]}`, E9 dropped the
`dayTags.isError` branch of `tagError`); each now reddens exactly the new test that pins it, and the 9-case file is
red at BASE b994569 (6 failed | 3 passed, as claimed) and green at HEAD (9/9).

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | re-applied E7 `tags={[]}` (`ThrottleStrip.tsx:45`) at HEAD | fix: ThrottleStrip.tsx:45 (round-1 E7) | caught: new "draws the read day tags on the strip's Tags row" red, `Unable to find an element with the title: Thu, Oct 15: Travel`; 1 failed, 8 passed |
| E2 | re-applied E9, dropped `dayTags.isError` from `tagError` (`ThrottleStrip.tsx:42`) at HEAD | fix: ThrottleStrip.tsx:42 (round-1 E9) | caught: new "says the tags are unavailable and disables the chips when the read fails" red, `Unable to find an element with the text: Tags unavailable: No database is configured.`; 1 failed, 8 passed |
| E3 | checked out BASE b994569, applied the BASE→HEAD test delta (9 cases), ran `ThrottleStrip.test.tsx` | Done-when 5, 6 (red first) | caught: 6 failed, 3 passed of 9, both new tests among the failures — matches the implementer's scratch-worktree claim |
| E4 | ran `src/throttle/` then `ThrottleStrip.test.tsx` at HEAD, worktree clean | Done-when 5, 6 | caught: 49/49 then 9/9 green; no production line changed since a10f724 |

### Findings
none

### Outside the change
none

### Done-when
- Round-1 findings 1 and 2 (strip-to-view wiring and read-failure path unpinned): met — E1 and E2 show each new test
  reds on exactly its escape; E3 shows both red at BASE, so neither is tautological.
- All other Done-when items: met per round 1. The diff a10f724..46d4e46 touches only `ThrottleStrip.test.tsx`
  (+40/−1) and the registry line `rejections: {tests: 1}`; no production, fixture, or baseline change.

### Observations
- The second new test also pins `dayTags.isError` in the chips' `disabled` prop (its `toBeDisabled` loop reddens if
  the read-error disable is dropped even when the alert text is kept).
- E3's three passing tests are the pre-existing navigation cases that never touch day tags; the six failures are the
  two URL-list cases plus all four day-tags cases, exactly as the missing wiring predicts.

### Not reviewed
- C# suites and `make visual`: untouched by the range (no such files in the diff), not re-run.
