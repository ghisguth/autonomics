# M6.116 — falsifier

## Round 1 — b313d689 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I reverted the ceiling to `Rounded(z4 / 60m, 1)`, flipped `>` to `>=`, swapped `Math.Ceiling` for
`Math.Floor`, and folded the nested if back into BASE's compound condition, in the scratch worktree; I expected the
named pin to go red for every behaviour-changing mutation; it did (1/120, 4/120, pin+probe), the compound fold
stayed 120/120 green, and the pin itself fails at BASE with `Z4 5 min (limit 5)`.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Replaced the ceiling line with BASE's `Rounded(z4 / 60m, 1)!.Value.ToString("0.#", …)` in scratch; ran the class | Done-when 5 (`fix: RunComparisons.cs:184`) | caught: only the pin red — `should be ["planned Z2, Z4 5.1 min (limit 5)", null] but was ["planned Z2, Z4 5 min (limit 5)", null]`; other 119 green, so existing values are exact to 1 decimal and the pin is the sole catcher |
| E2 | Detached scratch to BASE 7e1250f0, added the pin test, ran it | Done-when 2 | caught: red at BASE, `but was ["planned Z2, Z4 5 min (limit 5)", null]` — the pin reproduces the brief's defect; green at HEAD (Done-when 3 run) |
| E3 | Mutated the inner `>` to `>=` | bug class: `RunComparisons.cs:181` (eligibility branch) | caught: 4 tests fail incl. the pin — a run exactly at the limit (300 s) flags as `Z4 5 min (limit 5)`, reintroducing the defect at the boundary; the diff keeps `>` |
| E4 | Mutated `Math.Ceiling` to `Math.Floor` plus a temporary probe (304 s = 5.0667 min, expects `5.1`; green at HEAD, removed after) | bug class: `RunComparisons.cs:184` (rounding direction) | caught: pin and probe both red at `Z4 5 min (limit 5)`; the probe separates floor from AwayFromZero rounding, which renders 304 s as 5.1 and would stay green |
| E5 | Folded the nested if back into BASE's compound `if (r.Z4S is { } z4 && z4 / 60m > …)`; ran the class | fix: `RunComparisons.cs:178` (outer null-guard branch) | equivalent: `minutes` is exactly `z4 / 60m` and `&&` short-circuits as the nested `if` did; 120/120 green, and the null-Z4 path stays pinned by `CalculateShouldNeverFlagAMissingHeartRateOrZ4AsViolated` |

### Findings
none

### Outside the change
none

### Done-when
- Z4 part never reads at-or-below the limit while flagged — met: ceiling at `RunComparisons.cs:183-184`
  (`Math.Ceiling(minutes * 10m) / 10m`, `0.#`, InvariantCulture, `(limit 0.##)` kept); the flag needs
  `minutes > limit`, so the shown value is always ≥ minutes > limit; E1 and E4 show rounding or floor turn the
  pin red.
- Pin 5.0333 min vs limit 5 reads `Z4 5.1 min (limit 5)`, fails at Base, passes at HEAD — met: E2 red at BASE
  (`but was ["planned Z2, Z4 5 min (limit 5)", null]`), green at HEAD (120/120). The brief's 5.04 min = 302.4 s is
  unrepresentable — `RunFacts.Z4S` is `int?` seconds (`RunFacts.cs:60`) — 302 s is the nearest value and shows the
  same defect; the DTO `Z4Min` column stays `Rounded` per Scope (flag text only, no wire change).
- `dotnet test src/Autonomics.Analytics.Tests --filter-class '*RunComparisonsTests*'` green at HEAD — met:
  `total: 120, failed: 0, succeeded: 120` in the lane (matches the claim's 120).
- `make check` GREEN — met: `check: GREEN` (17.5s) in the lane, incl. `visual-baselines ok` (no shot changed;
  the diff is 2 `.cs` files).
- Mutation back to `Rounded(z4 / 60m, 1)` caught by the named pin — met: E1 in scratch only
  (`git status --porcelain` empty after restore; scratch back at b313d689).

### Observations
none

### Not reviewed
none
