# M6.103,M6.104 — falsifier

## Round 1 — 22f6a79d (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.103):** GO
**TASK (M6.104):** GO
**Experiment:** Restored the old refusal rule in the worktree; shape tests and banner pin went red (3 and 1 failures).

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Restored old refusal rule | fix: DiTokenClient.cs:84 | caught: shape tests + pin red; 20/23, 53/54 |
| E2 | Swapped `??` operands to outage-first | fix: DiTokenClient.cs:84 | caught: stay-blocked + cf-then-503 red |
| E3 | Swapped ternary arms | fix: DiTokenClient.cs:84 | caught: 8 + 5 tests red, both arms |
| E4 | Planted wide line in API.md, ran wrap | gate: wrap | caught: 1 lines wrapped |
| E5 | 429 + success returns precede the rule | bug class: DiTokenClient.cs:84 | caught: 429 test green at HEAD |
| E6 | Blob-DB path only with stored FIT | bug class: ActivitiesController.cs:81 | caught: zip gated on FitSha256 |
| E7 | Read the two fixed lines | Done-when M6.103-1,2 | caught: phrases present, rest unchanged |

### Findings
none

### Outside the change
none

### Done-when
- M6.103 API.md wording + 120 cols — met: line 326 reads the new phrase, diff shows only it changed; wrap GREEN
- M6.103 ANALYTICS.md held at 53 + 120 cols — met: line 370 reads `trough held at 53`; wrap GREEN
- M6.103 only the two docs — met: `git diff --name-only 2987c88..ac79ab9` lists API.md and ANALYTICS.md
- M6.103 make check green — met: `make check` in the lane, `check: GREEN`, exit 0
- M6.103 make check-task green — pending: runs after the GO (make land, then main)
- M6.104 expression replaces the rule, refusal gone — met: DiTokenClient.cs:84 verbatim; `grep -c refusal` is 0
- M6.104 shape tests red-first — met: E1 restores the old rule; they go red; the return is the sole production change
- M6.104 banner pin — met: pin red under E1; GarminWire.cs:43-44 banners re-derived
- M6.104 both filter-class commands green — met: 23/23 and 54/54, exit 0
- M6.104 make check green — met: `check: GREEN`, exit 0
- M6.104 make check-task green — pending: runs after the GO (make land, then main)

### Observations
- The M6.103 brief notes T0 needs no falsifier round; the group assignment asked for this TASK pass.
- The pure-removal variant of the `??` probe does not compile: IDE0059 flags the write-only `blockStep`.

### Not reviewed
none
