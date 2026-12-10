# M1.38 — falsifier

## Round 1 — 69e76625 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M1.38` I reverted each production line on its own (the first load series back
to `bar(`, `lg:grid-cols-2` back in WellnessView, then in BodyView) and ran `npx vitest run src/wellness src/body`;
I expected one red test per mutation; each gave exactly 1 failed / 24 passed, naming the matching new test. I then
swapped both grids to `md:grid-cols-2` (still two columns on desktop): 25/25 passed, so the mutation survived (see
Observations).
### Findings
1. The 1280 px screenshot (Done-when, report item) is still owed, and the claim's reason for skipping it, "no API
   data", does not hold: the local deploy answers `readyz` 200, and
   `curl -sk "https://localhost/autonomics/api/wellness?from=2026-09-10&to=2026-12-09"` returns 70 days, all 70 with
   `loadAerobicLow`. That deploy runs pre-fix code, so the shot needs the lane deployed locally (or the dev API on
   5201 against the cluster Postgres) — smallest fix: take it there before `make end-task`, or have the orchestrator
   take it at `make check-batch` and add it to the report then. Not a NO-GO now: it is a report item that comes
   after this pass.
### Done-when
- Red vitest first — met: each of the three production reverts turns its one new test red (above); at HEAD
  `npx vitest run src/wellness src/body` gives 25 passed (25).
- Load family has no `kind: "bar"` series — met: all three use `line(...)`, same labels and colours 1/2/3; `bar` is
  kept because Steps and Vigorous minutes (lines 155-156) use it, as the brief allows.
- Wellness and Body chart containers have no `lg:grid-cols-2` — met: `grep -rn grid-cols src/wellness src/body` finds
  it only in the two tests.
- Scope — met: `git diff --stat` touches exactly the six allowed files; Summary, Strength, Runs, chart components,
  `phaseBands.ts`, `bodyFamilies.ts` untouched.
- `make check`, `make check-task`, report, `make end-task` — not reviewed here (after this pass).
- 1280 px screenshot — owed, see Finding 1.
### Observations
The grid tests assert only the absence of the literal `lg:grid-cols-2`; `md:grid-cols-2` or `xl:grid-cols-2` would
pass them. Asserting that no `*grid-cols-*` class sits on the chart container would pin the intent, not just the
brief's wording.
### Not reviewed
The rendered result at 1280 px (no screenshot taken by me; no deploy allowed in this role).

## Round 2 — 69e76625 (re-check of round 1: same HEAD, screenshots added)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I re-used the round 1 experiment at the unchanged HEAD: each of the three production reverts in
`worktrees/falsify-M1.38` turns its one new test red (1 failed / 24 passed), and `md:grid-cols-2` survives (25/25).
I then checked `wellness-load-1280.png` against its own table: on Aug 20 the blue line sits near 720 and the teal
line near 610, matching the Aerobic low 722.8 and Aerobic high 612.1 rows. I expected the colours might be swapped
against the legend; they were not.
### Findings
none. Round 1 Finding 1 is resolved: the run dir now has `wellness-load-1280.png` (Load balance, 2026-08-20 to
2026-11-18, about 90 days, three lines, one chart at full width), plus `wellness-load-375.png`, `body-1280.png`
and `body-375.png`.
### Done-when
- Red vitest first, no bar series in load, no `lg:grid-cols-2` in Wellness and Body — met (round 1, re-run).
- Scope — met: only the six allowed files changed.
- 1280 px screenshot of Load balance on 90 days — met: `wellness-load-1280.png` in the run dir.
- `make check-task`, report, `make end-task` — after this pass, not reviewed.
### Observations
The legend lists Aerobic high before Aerobic low, but the series are declared low, high, anaerobic. This comes from
the shared chart component, which is out of scope here. Round 1's note about `md:grid-cols-2` still applies.
### Not reviewed
The pixels of `body-*.png` and `wellness-load-375.png` beyond noting that they exist.
