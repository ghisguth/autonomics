# M4.43 — falsifier

## Round 1 — 604e55b7 (first pass)
**CODE:** GO
**TASK:** GO
**Experiment:** I ran the brief's seven mutations in my scratch worktree
`/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.43` (built from the `/private/tmp` path, `node_modules`
symlinked to the main checkout plus `resolve.preserveSymlinks: true` in the worktree `vite.config.ts`); I expected
each to turn its named test red; all seven did — E1-E3 on `ReadinessThrottleTests`, E4 on the component test
(55 expected, 60 actual), E5 on the reject theory's duplicate row, E6/E7 on the two vitest files — and every
control class and gate matched the claim exactly (41/41, 21/21, 106/106, 3/3, 19/19, vitest 1097/1097 in 78
files, `make visual` 78 passed).

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `Hrv` baseline `Window` → `byDate` (+discard); run test 1 | fix: ReadinessThrottle.cs:158 | caught: red at `Near`, HRV numbers |
| E2 | `Floor` baseline `Window` → `byDate` (+discard); run test 1 | fix: ReadinessThrottle.cs:213 | caught: red on Sleep.BaselineCount |
| E3 | `Hrv` value `Window` → `baselineByDate`; run test 3 | fix: ReadinessThrottle.cs:159 | caught: test 3 red |
| E4 | tags read from `from` not `first`; run component test | fix: ThrottleService.cs:53 | caught: red, 55 expected 60 actual |
| E5 | validator duplicate branch deleted; run reject theory | fix: SettingsValidator.cs:174 | caught: dup row red (200 not 400), 3 green |
| E6 | `toRequest` line dropped; run SettingsPage.test.tsx | fix: form.ts:59 | caught: enum-order save test red |
| E7 | `dayTagResources` → ["day-tags"]; run ThrottleStrip.test.tsx | fix: queries.ts:47 | caught: reload-after-tag-write test red |
| C1 | control classes, vitest full run, make visual | gate: check-adjacent classes | caught: nothing, all match the claim |

### Findings
none

### Outside the change
none

### Done-when
- `ThrottleSettings.cs` property with the brief's summary and `= []` — met: diff at d3c090a matches verbatim.
- `SettingsValidator.CheckExcludedTags` with the three messages — met: verbatim in diff; E5 proves the
  duplicate row is live.
- `ReadinessThrottle.Evaluate(days, dayTags, from, to)` with `baselineByDate` in only the two baseline windows
  — met: diff; E1-E3 prove each window is the tested one.
- `ThrottleService` tag read over `first..to` only when the setting lists a tag — met: diff; E4 proves the
  range; default `[]` skips the read (api-throttle.json, api-throttle-history.json and ExportMarkdown.md
  untouched in `git diff --stat`).
- Wire contract on both sides in one commit (d3c090a), golden one line, fixtures — met: diff;
  WireContractTests 3/3.
- Settings form: `NumericThrottleKey`, `EXCLUDED_TAGS_ID`, `toValues`/`toRequest` lines, `ExcludedTagsField`
  in the card — met: diff; vitest (a)(b)(c) green, E6 proves (b).
- `dayTagResources = ["day-tags", "throttle"]` — met: diff; vitest (e) green, E7 proves the invalidation
  path.
- Unit tests 1-4, component throttle test, settings store/reject tests — met: 41/41, 21/21, 106/106 in my
  worktree.
- Goldens: api-settings.json one line; throttle goldens unchanged — met: diff stat.
- vitest (a)-(e) — met: 1097/1097; E6/E7 prove (b)/(d).
- Docs ANALYTICS.md / API.md / DATA-MODEL.md — met: diff at 604e55b carries the Excluded days bullet with
  both worked rows, the API.md rule and the day_tags reader sentence.
- Falsifier experiments (1)-(7) — met: E1-E7 above, all caught.
- SPA: `make visual` green; grep finds only `pages.spec.ts:23`; four settings PNGs show the new group with
  Illness checked — met: `make visual` 78 passed in my worktree; grep prints one line; I opened all four
  PNGs at HEAD and each shows "Leave out of the baseline" with Illness checked and the card grown; the
  accept is the PNG-only commit 393f0b1.
- `make check` then `make check-task` green — met for `make check` by the claim and by every class and gate
  above passing in my worktree; `make check-task` is the implementer's gate after my round and I must not
  run it.

### Observations
- The brief's Reuse line names `toggleTag` as living in `throttle/DayTagToggles.tsx`; it actually lives in
  `throttle/dayTags.ts`, and the diff imports from there correctly. Brief wording, not a defect.
- E1/E2 as literally written (swap the `Window` argument) do not compile: IDE0060 removes the now-unused
  `baselineByDate` parameter; the probes needed a `_ = baselineByDate;` discard. Informational about the
  mutation shape only.

### Not reviewed
none