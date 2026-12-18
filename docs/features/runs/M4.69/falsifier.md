# M4.69 — falsifier

## Round 1 — 9da1ad9f (first pass)
**CODE:** n/a (T1)
**Class:** —
**TASK:** GO
**Experiment:** I reverted the two fixes the brief names in the scratch worktree (`== "optical"` back to
`!= "strap"`, the `no Z4` literal block restored), printed the limit instead of the measured HR, and made
the unflagged export cell always append `(no strap)`; I expected the named pins to go red — all four
probes went red on named tests (2, 4, 5, 2 failures). Done-when commands re-run at HEAD matched the claim,
and the 6 changed baselines differ from BASE only in the flag text.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | guard → `!= "strap"` in worktree | fix: RunComparisons.cs:101 | caught: CalculateShouldFlagOnlyOpticalHardRuns, 2 |
| E2 | restore no-Z4 block | fix: RunComparisons.cs:130-133 | caught: CalculateShouldNameTheMeasuredZ4AndALimitOfZero |
| E3 | export cell always `(no strap)` | Done-when 3 | caught: unflagged-unknown guard red, 2 |
| E4 | grep leftovers under src/ | Done-when 2 | caught: no matches, exit 1 |
| E5 | limit instead of measured HR | bug class: RunComparisons.cs:125 | caught: AboveTheHeartRateCeiling red, 5 |

E1: `CalculateShouldFlagOnlyOpticalHardRuns` red on `intervals/unknown` and `threshold/unknown`.
E2: plus 3 sibling wording pins (`Order…Parts`, `FormatAFractional…`, `NeverFlagAMissing…`).
E3: `RenderShouldMarkAnUnflaggedUnknownHrSourceWithoutTheNoStrapSuffix` plus the flagged-run pin.
E4: `git grep -n "no Z4\|avg HR over\|Z4 over" -- src/`, exit 1; the Z4-hint title reword keeps it clean.
E5: `CalculateShouldFlagAPlannedZ2RunAboveTheHeartRateCeiling` plus 4 pins on the HR measured value.
E2/E5 rows name the other paths into the flag-wording defect: Z4 part, HR part, and the guard itself.

### Findings
none

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/runs-desktop-light.png | flag: `over 130` → `140/138 bpm (limit 130)` | right: text only |
| pages.spec.ts/runs-desktop-dark.png | same two flag lines, dark theme | right: single change, colors ok |
| pages.spec.ts/runs-mobile-light.png | same flag lines, mobile column | right: single change |
| pages.spec.ts/runs-mobile-dark.png | same flag lines, mobile dark | right: single change |
| interactions.spec.ts/activity-run-desktop-light.png | two flag lines behind drawer | right: drawer identical |
| interactions.spec.ts/activity-run-mobile-light.png | two flag lines behind drawer | right: drawer identical |

Each shot was diffed pixel-wise against `git show 10e022c:<path>` (union bbox + stacked crops): the only
changed pixels are the orange flag lines; measured values match each row's Avg HR (140.0, 138.0).

### Outside the change
none

### Done-when
- Z2Flag states measurement and limit per part, `(limit 0)` form, `0.##` limits; pins for 12.5 min,
  limit 0, measured HR, compliant null — met:
  `dotnet test --project src/Autonomics.Analytics.Tests --filter-class '*RunComparisonsTests*'`
  total 116, failed 0; pins at RunComparisonsTests.cs:147, :198, :253; red-at-Base via E1/E2/E5.
- Export and every pin move; no `no Z4` or `avg HR over` under src/ — met: E4 grep exit 1;
  `MarkdownReportTests` 24/0; `ExportComponentTests` 13/0; `RunComparisonsComponentTests` 9/0;
  `ApiGoldenSnapshotTests` 20/0 (golden carries only `z2ComplianceFlag: null`); ExportMarkdown.md
  diff is exactly the 2 rows `unknown (no strap)` → `unknown`.
- [item 2] `HrSourceFlagged` true only for optical on a hard run; null keeps SPA marker, no `(no strap)`;
  each surface pinned — met: E1 (flag computation), E3 (`MarkdownReport.cs` cell), RunGroupView.test.tsx
  guard pins the SPA surface (63/63); the two surface guards are correctly commented `passes-at-base`
  (they guard rendering the change keeps; the red-at-Base piece is the flag computation, E1).
- `make check` GREEN; `dotnet format` unpiped; both named mutations caught — met: `make check` in the
  lane → `check: GREEN` (visual-baselines INFO 1, tests-fail-at-base INFO 1);
  `dotnet format Autonomics.slnx --verify-no-changes` exit 0 unpiped; E1/E2 caught by named tests.

### Observations
- The claim calls the drawer shots "drawer opens on a flagged hot run", but the drawer's run
  (Sat Aug 22) is `HR source: Strap` and unflagged; the changed flag text is the table behind it.
  Shot diffs are flag-text-only, so the baselines are right; only the claim wording is loose.
- `Rounded(z4 / 60m, 1)` can print `Z4 5 min (limit 5)` for a measured 5.04 min (flagged but reads
  compliant); inherited from the brief's prescribed format plus the `Rounded` reuse — informational.
- A fourth commit (9da1ad9) beyond the 3-commit plan rewords the Z4-hint test title so the literal
  grep stays clean; each commit's tests pass.

### Not reviewed
- `make visual` not re-run end-to-end (Playwright re-accept); compared each changed PNG to its BASE
  version pixel-wise (diff bbox plus stacked crops) instead.
- Red-at-Base verified by reverting the fix at HEAD (E1, E2, E5) rather than checking out 10e022c
  with the new tests applied.
- The SPA surface mutation (RunGroupView.tsx chain) not re-run in the worktree (no node_modules
  there); the SPA pin was only re-run green in the lane.
