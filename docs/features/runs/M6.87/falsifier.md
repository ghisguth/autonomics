# M6.87,M6.88 — falsifier

## Round 1 — cc7bce7b (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.87):** GO
**TASK (M6.88):** GO
**Experiment:** I re-ran every Done-when command at HEAD (wrap, both filtered suites, `make check`) and probed the
changed files for the defect class's other paths — other history ids, stale "per channel" wording, unnamed literals
in the wait helper, other `SHOT_THRESHOLD` consumers; I expected each probe to show the requirement met, and each
did. No mutation was possible beyond reads: the diff adds no production branch and touches no baseline.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `check.py wrap docs/features/visual-testing.md` at HEAD; measure lines 59-60 | Done-when 3 (M6.87) | caught: check: GREEN, exit 0; the new sentence is 116 and 68 cols |
| E2 | `grep -rn SHOT_THRESHOLD` over all repo code | fix: test.ts:51 | caught: only test.ts:51/55/74 reference it; no spec imports it, so the dropped export cannot break `tsc -b` |
| E3 | `grep -nE` for batch ids, run numbers and hex shas in both test files | bug class: CalendarComponentTests.cs:157 | caught: sole hit is SyncRunStatus's "cceeded" (false hex); the targeted grep for B009, B010, run-15 and 610863f8 exits 1 |
| E4 | `grep channel` in test.ts; every threshold mention in the doc | bug class: test.ts:47 | caught: no "per channel" left; the doc's one mention names both knobs as the code sets them |
| E5 | `dotnet test --project src/Autonomics.ComponentTests --filter-class '*Calendar*'` | Done-when 4 (M6.88) | caught: 8 succeeded, 0 failed, exit 0 |
| E6 | `dotnet test --project src/Autonomics.Analytics.Tests --filter-class '*StrengthProgression*'` | Done-when 4 (M6.88) | caught: 49 succeeded, 0 failed; the diff removes exactly one case, so BASE's 50 |
| E7 | `make check` at HEAD | Done-when 3 (M6.87), 4 (M6.88) | caught: check: GREEN, exit 0 (dotnet-build, spa-types) |
| E8 | read the wait helper and its consts against the BASE literals | Done-when 2 (M6.88) | caught: 2000/2 unchanged from BASE, both uses named; passes-at-base marker kept |
| E9 | read the new race comment against the test body | Done-when 1 (M6.88) | caught: it names what interleaves (BuildHost's return to StartAsync's prologue) and what it breaks (ObjectDisposedException for OptionsValidationException) |
| E10 | read the renamed tests; the diff drops the `[34,37]` InlineData | Done-when 3 (M6.88) | caught: :263 named for the inner scan, :279 a Fact for the outer guard at 37m/34m, `[34,37]` gone |

### Findings
none

### Outside the change
none

### Done-when
M6.87:
- `visual-testing.md:59` describes what the code does: `maxDiffPixels 0` AND the `SHOT_THRESHOLD` YIQ distance —
  met: lines 59-60 read the new sentence naming both knobs, 116 cols (E1, E4)
- `test.ts`'s comment says per-pixel YIQ distance; the export goes per the Amendment — met: the comment reads "The
  per-pixel YIQ distance a shot tolerates" and :51 is `const SHOT_THRESHOLD = 0.05;` (E2)
- wrap GREEN; the type check covering `test.ts` green; `make check` green — met: wrap exit 0 (E1); `make check` GREEN
  with spa-types (E7); the Amendment retires `npx vitest run src/visual/`
- falsifier experiment — met: E1-E4, E7
- `make check-task` — pending: the implementer's gate after this round
M6.88:
- the race is described (what interleaves, what it breaks), no batch ids, run numbers or shas — met: E3, E9; the
  passes-at-base marker is kept with its history dropped, per the Amendment
- the timings are named constants, the bound kept minimal — met: `DisposalWaitBoundMs = 2000` /
  `DisposalWaitPollMs = 2`, values unchanged from BASE (E8); the Amendment replaces "twenty consecutive runs"
- the :263 name covers the inner guard; `[34,37]` merged or distinct — met: the Amendment decides drop, rename
  :263 for the inner scan, :279 a Fact for the outer (E10)
- both filtered suites and `make check` green — met: E5 (8), E6 (49), E7 GREEN
- falsifier experiment — met: E3-E10
- `make check-task` — pending: the implementer's gate after this round

### Observations
none

### Not reviewed
none
