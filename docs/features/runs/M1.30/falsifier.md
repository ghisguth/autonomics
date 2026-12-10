# M1.30 — falsifier

## Round 1 — 65dbe530 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I made five mutations in `worktrees/falsify-M1.30` and ran the matching vitest files. (a) I restored
BASE `StatusBar.tsx` (no tick). I expected the age test to go red, and it did: "Unable to find ... Synced · 6 min ago".
This is the red-before the implementer could not measure. (b) I replaced `clearInterval(id)` with a no-op. I expected
the unmount assertion to fail, and it did: `expected 1 to be +0`. (c) I set the tick to 90 s. The test went red, so it
proves the age moves on within 60 s. (d) I restored BASE `WellnessPage.tsx` and `WellnessView.tsx`. Both new wellness
tests went red (focus/identity while loading, tabs on 500). (e) I restored the old "A catch-up sync has started" text.
3 tests went red (the panel test and two overlay tests). A weaker mutation survived: keep `useNow()` but pass
`now={new Date()}`. That is still correct behaviour, because the hook's interval forces the re-render, so it is not a
defect.
### Findings
none
### Done-when
- (1) fake-timer age test, interval cleared on unmount, only `setInterval`/`clearInterval`/`Date` faked: met. The test
  fails at BASE and with the clear removed (mutations a and b).
- (2) the tabs stay mounted and keep focus while a family loads; the tabs show on an error; no placeholder data
  (`WellnessPage` has no `placeholderData`): met. Mutation d turns both tests red.
- (3) the connected answer says "Connected to Garmin." and has no catch-up claim (`queryByText(/catch-up/)` is
  absent): met. Mutation e turns 3 tests red.
- (4) `sticky top-0` is gone from DailyTable, WeeklyRollupsView, RunGroupView and StrengthRoutineView: met.
  `grep sticky` finds only the strength row header `sticky left-0` (horizontal, kept). The DailyTable doc comment says
  the page scrolls as a whole. AppShell is untouched. There is no test, and the brief does not ask for one.
- vitest (shell, wellness, components, summary, runs, strength): 24 files, 205 passed, re-run by me. I did not re-run
  `make check` (the claim says it is green). `make check-task` and `end-task` are still for the implementer.
### Observations
- Scope: `WellnessView.tsx` and `GarminLoginOverlay.test.tsx` are outside the Touch list. Both are needed (the tabs
  live in WellnessView; the overlay test asserted the old text) and the claim says so. Neither is a contract file.
- Small behaviour changes from keeping WellnessView mounted: (i) the "Only days with data" checkbox state now carries
  across family changes (before, it reset to checked after each load); (ii) if a background refetch fails while data
  is cached, the cached data shows instead of the error box (before, the error won). Both seem acceptable. Neither is
  tested.
- Brief M2.8 still quotes the old connected text. Briefs are historical, so no change is needed.
### Not reviewed
The rendered layout at 375 px and the visual effect of removing sticky (jsdom cannot show either).
