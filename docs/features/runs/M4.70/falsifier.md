# M4.70 — falsifier

## Round 1 — 287084a1 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I mutated each boundary comparison of `RunClassifier.InZone` in a scratch worktree of HEAD —
`zone <= zones.Count` → `zone < zones.Count`, then `zone >= 1` → `zone >= 2`, then the seconds seam
`seconds >= minSeconds` → `seconds > minSeconds` — and ran `--filter-class '*RunClassifierTests*'` after each; I
expected each bound mutation alone to redden exactly its named test; each redden only its named test (1 failed /
77, nothing else red), and unmutated the suite is 77/77 green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | In `InZone` changed `zone <= zones.Count` → `zone < zones.Count` (upper bound); ran `dotnet test src/Autonomics.Analytics.Tests --filter-class '*RunClassifierTests*'` | Done-when 1 (last-zone case red under its E16 mutation alone) | caught: only `ClassifyShouldMatchARuleOnTheLastZone` failed (1 failed / 77); no other test reddened |
| E2 | In `InZone` changed `zone >= 1` → `zone >= 2` (lower bound); ran the same filter | Done-when 1 (first-zone case red under its E16 mutation alone) | caught: only `ClassifyShouldMatchARuleOnTheFirstZone` failed (1 failed / 77); no other test reddened |
| E3 | In `InZone` changed `seconds >= minSeconds` → `seconds > minSeconds` (the seconds seam, the third boundary comparison); ran the same filter | bug class: RunClassifier.cs:104 — every boundary comparison of `InZone` unpinned or pinned | caught: only the pre-existing `ClassifyShouldApplyTheSecondsInTheNamedZone(600, true)` failed (1 failed / 77) — the brief's trap pin at :235 is real; with E1/E2 every boundary of `InZone` is now pinned |
### Findings
none
### Outside the change
none
### Done-when
- Two cases added — a rule on zone 1 with a matching duration classifies, and a rule on the last zone of a 5-zone
  array with a matching duration classifies — each red under its E16 mutation alone, green unmutated — met: in the
  scratch worktree at 287084a1, E1 reddened only `ClassifyShouldMatchARuleOnTheLastZone` and E2 only
  `ClassifyShouldMatchARuleOnTheFirstZone` (each 1 failed / 77); both tests assert live `RunClassifier.Classify`
  output (`result.Rule.ShouldBe("Zone1"/"Zone5")` against `Zones = [100, 200, 300, 400, 500]`), so they are not
  tautologies, and they follow the file's tabbed Arrange/Act/Assert style, no trailing whitespace, ≤240 columns.
- `dotnet test src/Autonomics.Analytics.Tests --filter-class '*RunClassifierTests*'` green at HEAD — met:
  unmutated at 287084a1, `total: 77, failed: 0, succeeded: 77`.
- `make check` GREEN at HEAD; falsifier TASK pass (T1) with the two bound mutations each caught by a named test —
  met: `check.py quick --base 33398802` run in the lane (the code under review, on branch `lane/M4.70`) prints
  `check: GREEN` with `dotnet-build`, `cs-format`, `spa-types/lint/format`, `registry`, `images` all ok and
  `tests-fail-at-base` INFO "test-only change"; the falsifier TASK pass is this round (E1/E2 caught). (A detached
  scratch worktree trips `visual-baselines` spuriously — it resolves every in-progress task's report instead of
  M4.70's — so the lane on its own branch is the right place for this gate.)
### Observations
none
### Not reviewed
none