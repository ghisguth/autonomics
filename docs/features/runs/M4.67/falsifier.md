# M4.67 — falsifier

## Round 1 — 6ffbf437 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated every branch line the diff adds (54 lines in 12 production files) plus each Done-when
behaviour in my scratch worktree and re-ran the owning suite each time, verifying each mutation was applied; I expected
every one to go red. 26 went red on the named tests and 3 are behaviour-preserving, but 17 survived: the client-side
route-input validation in `routes.ts`, the 400-error split for route fields, seven `RoutesEditorView` display/validation
branches, the slug fallback and the null-route guard. The brief's own collapse experiment went red 2 failed / 117
succeeded, exactly as claimed, and planting the raw Garmin name into the session DTO reddened the GET name-absence
assertions 2/8, so that pin is not vacuous. The proof gaps are the finding.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `RunComparisons.cs:79` pattern forced to `(?!)` so no run matches (grouping collapses to WorkoutType); ran RunComparisonsTests | Done-when 2, fix: RunComparisons.cs:79 | caught: 2 red / 117 (both per-route tests), the brief's demanded experiment |
| E2 | `RunComparisons.cs:65` `type != WorkoutType.LongZ2` flipped to `==` | fix: RunComparisons.cs:65 | caught: 3 red / 116 (threshold run routed) |
| E3 | `RunComparisons.cs:65` `settings.Routes.Count == 0` to `== -1` | fix: RunComparisons.cs:65 | equivalent: with no rules the split loop yields the same single unrouted group; 119 green |
| E4 | `RunClassifier.cs:66` band min `>= low` to `> low` (inclusive edges falsified) | Done-when 2, fix: RunComparisons.cs:79 | caught: 1 red / 118 (edge run 100 left its band) |
| E5 | `RunComparisons.cs:80` `break` removed (last match wins) | fix: RunComparisons.cs:79 | caught: 1 red / 118 (overlapping rules inverted) |
| E6 | `RunComparisons.cs:87` unmatched runs pushed into `matched[0]` | fix: RunComparisons.cs:86 | caught: 2 red / 117 |
| E7 | `RunComparisons.cs:90` `else` to `else if (rule > 5)` (matched runs dropped) | fix: RunComparisons.cs:90 | caught: 2 red / 117 |
| E8 | `RunComparisons.cs:92` `(matched[rule] ??= [])` to `= []` (list overwritten per run) | fix: RunComparisons.cs:92 | caught: 2 red / 117 |
| E9 | `RunComparisons.cs:97` route yield loop reversed | fix: RunComparisons.cs:99 | caught: 2 red / 117 (rule order not honoured) |
| E10 | `RunComparisons.cs:99` `matched[i] ?? []` to `matched[i]!` (null list yielded) | fix: RunComparisons.cs:99 | caught: 1 red / 118 |
| E11 | `WeeklyRollups.cs:117` pooling back to `FirstOrDefault(...)?.Sessions` | Done-when 3 | caught: 1 red / 40 (DigestShouldPoolTheLongZ2SessionsOfEveryRoute) |
| E12 | `RunComparisonStore.cs:41,49` `Name`/`ElevationGainM` selects removed | Done-when 2, fix: RunComparisonStore.cs:41 | caught: 1 red / 9 (GET split) and 1 red / 13 (export heading) |
| E13 | `RunClassifier.cs:90` `TypeKeys.Count == 0` to `> 0` | fix: RunClassifier.cs:90 | caught: 42 red / 31 (RunClassifierTests) |
| E14 | `RunClassifier.cs:95` `structured ==` to `!=` | fix: RunClassifier.cs:95 | caught: 4 red / 69 |
| E15 | `RunClassifier.cs:99` `gain /` to `-gain /` | fix: RunClassifier.cs:99 | caught: 2 red / 71 |
| E16 | `RunClassifier.cs:104` `zone <= zones.Count` to `<` and `zone >= 1` to `>= 2` | outside: RunClassifier.cs:104 | escaped: 73 green both ways; the only zone test uses zone 4 of 5, so both bounds are untested — pre-existing logic, relocated verbatim by this diff |
| E17 | `SettingsValidator.cs:51-56` route validation call removed | fix: SettingsValidator.cs:289-294 | caught: build refuses (IDE0051 unused `ValidateRoute`), so the per-check probes E18-E20 stand in |
| E18 | `SettingsValidator.cs:289` empty-name check to `route.Name is null` | fix: SettingsValidator.cs:289 | caught: 1 red / 35 (SettingsValidatorTests) |
| E19 | `SettingsValidator.cs:293` duplicate check neutered | fix: SettingsValidator.cs:293 | caught: 1 red / 35 |
| E20 | `SettingsValidator.cs:300` pattern check neutered (`Length > 1000 &&`) | fix: SettingsValidator.cs:300 | escaped: 36/36 green with the mutation grep-verified in the source; anomaly, see finding 4 |
| E21 | `SettingsValidator.cs:284` `errors.Add(path, "Must not be null.")` removed (null route skipped silently) | fix: SettingsValidator.cs:283 | escaped: 36/36 green; a stored `routes:[null]` would 500 on the next comparison read instead of 400 |
| E22 | `MarkdownReport.cs:302` route suffix forced to empty | fix: MarkdownReport.cs:302 | caught: 1 red / 24 (MarkdownReportTests heading) |
| E23 | raw name planted: `Name` on `RunComparisonSessionDto` + `Name = r.Name` in `RunComparisons.cs:146` + heading | Done-when 2 | caught: 2 red / 8 (GET text now contains the name, pin not vacuous); export side stayed 14 green, anomaly, see finding 4 |
| E24 | `verdicts.ts:26` `route === null \|\| route === ""` to `\|\| true` (section id ignores route) | fix: verdicts.ts:26 | caught: 2 red / 70 (section-id tests) |
| E25 | `verdicts.ts:35` slug fallback `\|\| "route"` to `\|\| "z"` | fix: verdicts.ts:35 | escaped: 72/72 green; no route name of punctuation-only or case-variant pairs is tested |
| E26 | `RunGroupView.tsx:309` heading label condition to `group.route === "x"` | fix: RunGroupView.tsx:309 | caught: 11 red / 61 |
| E27 | `RunStrip.tsx:18` key fallback `?? ""` to `?? "z"` | fix: RunStrip.tsx:18 | equivalent: a key only has to separate the one null-route group of a type from its routed siblings; 72/72 green |
| E28 | `RunStrip.tsx:29` pill suffix `? "" :` to `? "z" :` | fix: RunStrip.tsx:29 | caught: 1 red / 71 (pill text) |
| E29 | `RunsPage.tsx:36` key fallback `?? ""` to `?? "z"` | fix: RunsPage.tsx:36 | equivalent: as E27; 72/72 green |
| E30 | `SettingsPage.tsx:98` `routesDraft ??` dropped (draft ignored) | fix: SettingsPage.tsx:98 | caught: 1 red / 113 (Save never enables for a route edit) |
| E31 | `SettingsPage.tsx:115` `routesPristine` clause dropped | fix: SettingsPage.tsx:115 | caught: 1 red / 113 (same save gate) |
| E32 | `SettingsPage.tsx:136` route errors dropped from the 400 split | fix: SettingsPage.tsx:132-136 | escaped: 114/114 green; no test feeds a server route error through `/settings` |
| E33 | `SettingsPage.tsx:146` route edits added to `rulesChanged` | fix: SettingsPage.tsx:146 | caught: 1 red / 113 (reprocess must not fire for routes) |
| E34 | `form.ts:130` `?? matchRoutePath(bare, routeCount)` removed | fix: form.ts:130 | escaped: 114/114 green |
| E35 | `routes.ts:22` `text()` forced to `""` (draft bands lost) | fix: routes.ts:22 | caught: 3 red / 111 (band summary text) |
| E36 | `routes.ts:27` `rule.namePattern ?? ""` to `!` (null kept) | fix: routes.ts:27 | escaped: 114/114 green; a null pattern (legal per the validator) would crash the summary |
| E37 | `routes.ts:47` empty-pattern-to-null normalisation removed | fix: routes.ts:47 | escaped: 114/114 green |
| E38 | `routes.ts:51` client climb errors ignored (`return { routes }`) | fix: routes.ts:51 | escaped: 114/114 green; "abc" in a climb would send null instead of blocking |
| E39 | `routes.ts:56` empty-climb arm falsified | fix: routes.ts:56 | escaped: 114/114 green (empty would send 0) |
| E40 | `routes.ts:61` non-finite arm falsified | fix: routes.ts:61 | escaped: 114/114 green (NaN would serialise as null) |
| E41 | `routes.ts:74` `match === null` to `=== undefined` (crash on 400) | fix: routes.ts:74 | caught: 2 red / 112 (TypeError on the server-error path) |
| E42 | `routes.ts:80` bounds check dropped | fix: routes.ts:80 | escaped: 114/114 green |
| E43 | `RoutesEditorView.tsx:19` "any name" to "any pattern" | fix: RoutesEditorView.tsx:19 | caught: 1 red / 113 |
| E44 | `RoutesEditorView.tsx:22` both-empty arm falsified | fix: RoutesEditorView.tsx:22 | caught: 1 red / 113 |
| E45 | `RoutesEditorView.tsx:24,26` `≥`/`≤` conditions falsified | fix: RoutesEditorView.tsx:24-26 | escaped: 114/114 green; no min-only or max-only route is rendered by any test |
| E46 | `RoutesEditorView.tsx:26` to `else if (true)` (range arm unreachable) | fix: RoutesEditorView.tsx:26-28 | caught: 3 red / 111 |
| E47 | `RoutesEditorView.tsx:39` `?? false` to `?? true` | fix: RoutesEditorView.tsx:39 | caught: 4 red / 110 |
| E48 | `RoutesEditorView.tsx:40` edit applied to the wrong row | fix: RoutesEditorView.tsx:40 | caught: 2 red / 112 |
| E49 | `RoutesEditorView.tsx:43` toggle dead | fix: RoutesEditorView.tsx:43 | caught: 3 red / 111 |
| E50 | `RoutesEditorView.tsx:60` help id dropped from describedby | fix: RoutesEditorView.tsx:60 | escaped: 114/114 green |
| E51 | `RoutesEditorView.tsx:70` `step="any"` dropped | fix: RoutesEditorView.tsx:70 | escaped: 114/114 green; in a browser a fractional climb would be blocked by the default step |
| E52 | `RoutesEditorView.tsx:74` empty describedby always emitted | fix: RoutesEditorView.tsx:74 | equivalent: an empty aria-describedby references nothing and describes nothing; 3/3 green |
| E53 | `RoutesEditorView.tsx:76` error border class removed | fix: RoutesEditorView.tsx:76 | escaped: 114/114 green |
| E54 | `RoutesEditorView.tsx:78` help paragraph never rendered | fix: RoutesEditorView.tsx:78 | escaped: 114/114 green |
| E55 | `RoutesEditorView.tsx:83` error paragraph never rendered | fix: RoutesEditorView.tsx:83 | caught: 1 red / 113 |
| E56 | `RoutesEditorView.tsx:100` errored row no longer opens | fix: RoutesEditorView.tsx:100 | caught: 1 red / 113 |
| E57 | `RoutesEditorView.tsx:107` "unnamed" label removed | fix: RoutesEditorView.tsx:107 | escaped: 114/114 green |
| E58 | `RoutesEditorView.tsx:126` fields never render | fix: RoutesEditorView.tsx:126 | caught: 4 red / 110 |
| E59 | probe: `slug("Hills")`, `slug("hills")`, `slug("River bend")`, `slug("River  bend")` | fix: verdicts.ts:30-35 | escaped: the first pair and the second pair each slug to one id (`hills`, `river-bend`), so two legal route rules share an HTML id; no test and no validator rule prevents it |
| E60 | clean re-runs at HEAD: RunComparisonsTests 119, RollupsTests 41, SettingsValidatorTests 36, MarkdownReportTests 25, vitest settings+runs+wireContract 271 | Done-when 4 | caught: all green, matching the claim's numbers |

### Findings
1. `SettingsValidator.cs:283` — the null-route guard has no test: deleting its `errors.Add` left SettingsValidatorTests
   36/36 green (E21), so a PUT with `"routes": [null]` would store the null and the next `GET /api/runs/comparisons`
   would 500 on `routes[i].NamePattern` instead of answering 400 — smallest fix: add a `routes: [null]` InlineData case
   to `PutSettingsShouldRejectBrokenRouteRulesAsync` (or the validator unit test) expecting
   `runClassification.routes[0]`.
2. The client-side route-input validation and the route 400-error split have no test (E32, E34, E36-E40, E42): removing
   each left 114/114 green, so "abc", an empty or a null pattern in the `/settings` routes editor silently change the
   PUT body (null climb, 0 climb, "" pattern) or the server's field errors never reach the inputs — smallest fix: extend
   the existing route save test with a non-finite climb and a server 400 keyed `runClassification.routes[0].name`,
   asserting the client error and that no PUT is sent (the cadence-lock refusal test is the pattern to copy).
3. `verdicts.ts:30-35` — the slug can collide: `slug("Hills") == slug("hills")` and
   `slug("River bend") == slug("River  bend")` (E59), so two route rules whose names differ only in case or spacing
   produce two sections with the same HTML id, breaking the Amendment's "two `longZ2` sections never share an HTML id"
   and making the second pill scroll to the first section; the validator accepts such names — smallest fix: append the
   group index (or a counter) to the slug, or reject slug-equal names in `SettingsValidator`.
4. Two probes came back inexplicably green and need a re-look before the stamp: E20 (the `namePattern` check neutered,
   36/36 green though the mutation was grep-verified in source) and the export half of E23 (planted name,
   ExportComponentTests 14 green while the GET half went red 2/8) —
   `dotnet test src/Autonomics.ComponentTests --filter-class '*ExportComponentTests*'` and the SettingsValidator unit
   test against those mutations; if reproducible, the export name-absence assertion and the unit pattern assertion are
   the vacuous ones.

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/runs-desktop-light.png | five pills (Threshold, Intervals, Long run Z2, Long run Z2 · Midweek hills, Trail), unrouted longZ2 first, routed section with its own verdict/deltas/table, Wednesday vs Saturday dates, "52 runs in 5 comparisons", no raw name | right: opened at full size; matches the fixture split and the Amendment's ordering |
| pages.spec.ts/settings-desktop-light.png | "Long-run routes" card, collapsed "Route 1 · Midweek hills" with "(?i)\\bhills?\\b · ≥ 100 m", 44px move/edit/remove buttons, "Add route", privacy copy | right: opened at full size; the ≥ band arm renders and the card sits between Run classification and HR zones |
| pages.spec.ts/runs-desktop-dark.png | same routed sections in dark | right: 65k px changed (1.7%), same sections as the light shot, no new structure |
| pages.spec.ts/runs-mobile-light.png, runs-mobile-dark.png | routed sections stacked on mobile | right: 16-18k px (1.2-1.3%), the extra group plus pill row |
| pages.spec.ts/settings-desktop-dark.png, settings-mobile-light.png, settings-mobile-dark.png | routes card at other viewports/themes | right: 11-43k px (0.7-1.2%), the card's presence, not a layout shift |
| pages.spec.ts/dashboard-*.png (4) | dashboard run counts after the fixture gained 13 routed Wednesday runs | right: 450-490 px (0.04-0.07%), a count-text-sized delta, same family as the opened pages |
| pages.spec.ts/summary-*.png (4) | summary run aggregates changed by the extra runs | right: 2-5k px (0.19-0.2%), aggregate-text sized |
| scenarios.spec.ts/red-day-dashboard-*.png (4), garmin-expired-dashboard-*.png (4) | dashboards whose background run counts moved | right: 450-490 px each, identical deltas across the two scenarios, count-text sized |
| interactions.spec.ts/garmin-login-*.png (2), strip-day-tags-*.png (2), sync-details-*.png (2) | overlays sitting on the changed dashboard/runs pages | right: 470-490 px, the same count delta showing through the overlay |
| interactions.spec.ts/activity-run-*.png (2) | drawer over the changed runs page | right: 15-51k px (1.1-1.3%), the runs content behind the drawer changed |

### Outside the change
- `RunClassifier.cs:104` (`zone >= 1 && zone <= zones.Count`): both bounds untested — E16's two mutations left
  RunClassifierTests 73/73 green because the only zone test uses zone 4 of a 5-zone array. The logic is pre-existing and
  was relocated verbatim by this diff (`git show a77efe82:src/Autonomics.Analytics/Projections/RunClassifier.cs`), so it
  does not move the verdict; a zone-boundary case in RunClassifierTests would close it.

### Done-when
- D1-D3 answered and followed — met: Amendments record D1/D2/D3 Option A; the implementation matches (user rules in
  `runClassification.routes`, inclusive total-gain band matched on read in `RunComparisons.Calculate`, `route` on the
  DTO with the digest pooling every longZ2 group, E11/E12/E18-E19).
- longZ2 compared on matched route and band only, no GPS, no raw name leaked — met: E1 (collapse red), E4 (inclusive
  edges), E12/E23 (store reads the name for matching; the GET pin reddens when the name leaks), no GPS or coordinate
  token anywhere in the diff (`grep -inE "gps|latitude|longitude|coordinates" ` over the diff: none).
- RunsController, ExportService, MarkdownReport, WeeklyRollups handle per-route groups — met: RunsController already
  passes the stored settings (unchanged file, E12 proves the path), E12 export heading red, E22 heading red, E11 digest
  pooling red.
- A test that fails on Base and passes after — met: the claim's red-then-green (2 failed / 117 at Base with the enabling
  RunFacts properties) plus E1's 2 red at HEAD show the tests discriminate the grouping itself.
- Falsifier experiment (collapse route grouping) — met: E1, 2 red / 117 in `RunComparisonsTests`.
- SPA: `make visual` green and the three grep lines — met: `grep -n 'runs'` finds pages.spec.ts:19,
  interactions.spec.ts:39, scenarios.spec.ts:61-64; the routed fixture changed the shots and 32 baselines were
  re-accepted in their own commit 60ef9a4; I judged the pixels (two opened, 32 by change-stats) though I did not re-run
  `make visual` myself.
- `make check` then `make check-task` green — pending: `make check` GREEN is the claim's (not re-run here by design);
  `check-task` runs after this verdict.

### Observations
- The Runs page count line now reads "N comparisons" and the strip's nav is "Run groups"; both are declared behaviour
  changes in the claim and pinned by the updated tests.
- `RunClassifier.cs` is not in the brief's Touch list but was changed (two helpers `private` to `internal`, methods
  reordered); the change is visibility-only reuse of the existing band/pattern semantics, which the alternative
  (duplicating them in `RunComparisons`) would have been worse.
- `RollupsController.cs:83` does not pass settings to `WeeklyRollups.Calculate`; without route rules no split happens,
  so the digest is identical either way — no behaviour change, worth a look only if the digest ever becomes route-aware.

### Not reviewed
- 30 of the 32 baselines were judged by changed-pixel stats and family against the two opened shots, not opened at full
  size; `make visual`, `make check` and the full client suite were not re-run (271 tests across settings, runs and the
  wire contract are green at HEAD).
- SettingsComponentTests (116) and the full Autonomics.Tests were not re-run in this round; E18-E21 stand for the
  validator unit tests.
## Round 2 — ac34a71e (re-check of round 1)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I re-ran every round 1 escape and the target of each new test in the scratch worktree, mutating one line
at a time and verifying each mutation landed; I expected the three fixes to kill their escapes. 11 escapes now die (the
null-route guard on both suites, the pattern check, the `-${index}` suffix, the 400 route mapping and all five routes.ts
branches) and two more are equivalent on inspection (empty pattern vs null, the slug fallback), but dropping the index
from RunStrip's pill lookup left 73/73 green while every routed pill would then look up an id no section has and scroll
nowhere — the fix's lookup side is the one unproven line.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E61 | removed `errors.Add(path, "Must not be null.")` from ValidateRoute (R1 E21 re-run) | fix: SettingsValidator.cs:283-285 | caught: SettingsValidatorTests 1/37 red (ValidateShouldRejectANullRouteRule) and SettingsComponentTests 1/117 red (PutSettingsShouldRejectBrokenRouteRulesAsync "null" → runClassification.routes[0]); both 8dec4bc pins bite |
| E62 | added `route.NamePattern.Length > 1000 &&` to the route pattern check (R1 E20 re-run) | fix: SettingsValidator.cs:300 | caught: 1/37 red (…BrokenPatternOrAReversedBand asserts the namePattern key of a 1-char pattern, grep-verified mutation); R1's green was a probe artifact, the pin is live |
| E63 | planted `Name` on RunComparisonSessionDto + `Name = r.Name` in the session mapping (R1 E23 export half re-run) | Done-when 2 | equivalent: neither MarkdownReport nor ExportService reads a session name (the only `.Name` in MarkdownReport.cs:578 is the enum-attribute helper), so export output cannot move: ExportComponentTests 14/14 with the plant while the GET half went 2/10 red (plant real); the export pin guards the invariant the brief mandates |
| E64 | dropped `-${index}` from sectionId's routed arm (R1 E59 re-run) | fix: verdicts.ts:26 | caught: 3 red — the new collision test plus both updated id expectations (RunsPage 2, RunGroupView 1) |
| E65 | RunStrip pill lookup `sectionId(group.workoutType, group.route, index)` with the index argument dropped | fix: RunStrip.tsx:20 | escaped: 73/73 green — no test clicks a routed pill; under the mutation each routed pill looks up an id no rendered section has and clicking it scrolls nowhere |
| E66 | dropped `?? matchRoutePath(bare, routeCount)` from splitProblem (R1 E32/E34 re-run) | fix: form.ts:130 | caught: SettingsPage.test 1/64 red — "shows a route 400 on the route input it names" |
| E67 | `rule.namePattern ?? ""` → `rule.namePattern!` (R1 E36) | fix: routes.ts:27 | caught: routes.test 1/4 red (round-trips a stored rule into its draft) |
| E68 | `toRoutes` returns `{ routes }` even with climb errors (R1 E38) | fix: routes.ts:51 | caught: 1/4 red (errors a half-typed climb on its own field and sends nothing) |
| E69 | empty-climb arm returns 0 (R1 E39) | fix: routes.ts:56-57 | caught: 1/4 red (sends blanks as nulls, trims the name and keeps typed climbs) |
| E70 | non-finite climb reports no error (R1 E40) | fix: routes.ts:61-62 | caught: 1/4 red (half-typed climb test) |
| E71 | dropped the `index >= routeCount` bound (R1 E42) | fix: routes.ts:80 | caught: 1/4 red (maps a server error key to the route field it names) |
| E72 | empty pattern kept as `""` instead of null (R1 E37) | fix: routes.ts:47 | equivalent: NameMatches treats null and "" identically (null → true, `Regex.IsMatch(name, "")` → true), the validator compiles "" and the editor round-trips both to "" — no observable difference |
| E73 | slug fallback `|| "route"` → `|| "z"` (R1 E25) | fix: verdicts.ts:35 | equivalent: with `-${index}` appended, two routes that slug alike still get distinct ids (the index is the group's position); the fallback changes id text only, never uniqueness |
| E74 | clean re-runs at ac34a71e | Done-when 4 | caught: RunComparisonsTests 119/119, RollupsTests 41, SettingsValidatorTests 37, SettingsComponentTests 117, RunComparisonsComponentTests 10, ExportComponentTests 14, MarkdownReportTests 25, full vitest 1279/1279; make check green on every check but visual-baselines (34 = the run report does not exist at this sha; the gate found every changed shot, so it is not blind) |
### Findings
1. `RunStrip.tsx:20` — the collision fix's pill side is unproven: dropping the `, index` argument (E65) leaves 73/73
   green while every routed pill then looks up an id no rendered section has (`runs-longZ2-hills-0` against
   `runs-longZ2-hills-2`) and clicking one scrolls nowhere — the same pill-to-section defect class as round 1's finding
   3, on the lookup side; the new collision test renders both `hills` sections but never clicks a pill —
   `cd src/Autonomics/ClientApp && npx vitest run src/runs` with the argument dropped: 73 passed. Smallest fix: in
   "keeps two routes whose slugs collide in separate sections", click the second `hills` pill and assert
   `Element.prototype.scrollIntoView`'s last call context is the `runs-longZ2-hills-3` section (the strip test's
   `scroll.mock.contexts` pattern).
2. The stamp's branch-coverage gate refuses the eleven branch lines round 2 could not turn caught — the rest of round
   1's escapes: `RoutesEditorView.tsx:24` (min-only and max-only band arms — render a min-only and a max-only route and
   assert the summary text), `:60` (help id in aria-describedby — assert the pattern input's accessible description
   carries the help text), `:70` (`step="any"` — assert the attribute), `:76` (error border class — assert the class on
   an errored input), `:78` (help paragraph — assert the help copy renders), `:107` ("unnamed" label — render a blank
   route and assert the row label), `SettingsPage.tsx:132,134-136` (client-side climb errors must block the save and
   render on the input — type "abc" in a climb, assert the field error and that no PUT is sent, the cadence-lock refusal
   pattern; round 1's finding 2 asked for this at the page level and the fix landed it at the `routes.ts` unit level
   instead) and `RunClassifier.cs:104` (zone bounds — a zone-1 and a zone-last case; round 1 filed it `outside` because
   the diff relocated the line verbatim, but the stamp counts it) — smallest fix: one small test each, then a re-run row
   turns them caught (or a round-3 `equivalent` where the mutation truly cannot move behaviour); an Amendment is the
   alternative only for the `RunClassifier.cs:104` line.
### Baselines
No PNG changed since round 1's sha (the three fix commits are code and tests only). Round 1's table carried 29 of the 32
changed shots in grouped wildcard rows, which the one-row-per-shot rule does not read, so the same judgements are
re-listed here (round 1 opened runs-desktop-light and settings-desktop-light at full size; the rest were judged by
change-stats against their families):
| pages.spec.ts/runs-desktop-light.png | five pills (Threshold, Intervals, Long run Z2, Long run Z2 · Midweek hills, Trail), unrouted longZ2 first, routed section with its own verdict/deltas/table, no raw name | right: opened at full size in round 1; matches the fixture split and the Amendment's ordering |
| pages.spec.ts/runs-desktop-dark.png | same routed sections in dark | right: 65k px changed (1.7%), same sections as the light shot, no new structure |
| pages.spec.ts/runs-mobile-light.png | routed sections stacked on mobile | right: 16-18k px (1.2-1.3%), the extra group plus pill row |
| pages.spec.ts/runs-mobile-dark.png | same routed sections on mobile dark | right: 16-18k px (1.2-1.3%), the extra group plus pill row |
| pages.spec.ts/settings-desktop-light.png | "Long-run routes" card, collapsed "Route 1 · Midweek hills" with its pattern and ≥ 100 m band, 44px move/edit/remove buttons, "Add route", privacy copy | right: opened at full size in round 1; the ≥ band arm renders and the card sits between Run classification and HR zones |
| pages.spec.ts/settings-desktop-dark.png | routes card at desktop dark | right: the card's presence, 11-43k px (0.7-1.2%), not a layout shift |
| pages.spec.ts/settings-mobile-light.png | routes card on mobile | right: the card's presence, 11-43k px (0.7-1.2%), not a layout shift |
| pages.spec.ts/settings-mobile-dark.png | routes card on mobile dark | right: same family, the card's presence only |
| pages.spec.ts/dashboard-desktop-light.png | dashboard run counts after the fixture gained 13 routed Wednesday runs | right: 450-490 px (0.04-0.07%), a count-text-sized delta, same family as the opened pages |
| pages.spec.ts/dashboard-desktop-dark.png | same counts at desktop dark | right: 450-490 px, count-text sized |
| pages.spec.ts/dashboard-mobile-light.png | same counts on mobile | right: 450-490 px, count-text sized |
| pages.spec.ts/dashboard-mobile-dark.png | same counts on mobile dark | right: 450-490 px, count-text sized |
| pages.spec.ts/summary-desktop-light.png | summary run aggregates changed by the extra runs | right: 2-5k px (0.19-0.2%), aggregate-text sized |
| pages.spec.ts/summary-desktop-dark.png | same aggregates at desktop dark | right: 2-5k px, aggregate-text sized |
| pages.spec.ts/summary-mobile-light.png | same aggregates on mobile | right: 2-5k px, aggregate-text sized |
| pages.spec.ts/summary-mobile-dark.png | same aggregates on mobile dark | right: 2-5k px, aggregate-text sized |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | dashboard whose background run counts moved | right: 450-490 px, identical deltas across the two scenarios, count-text sized |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | same at desktop dark | right: 450-490 px, count-text sized |
| scenarios.spec.ts/red-day-dashboard-mobile-light.png | same on mobile | right: 450-490 px, count-text sized |
| scenarios.spec.ts/red-day-dashboard-mobile-dark.png | same on mobile dark | right: 450-490 px, count-text sized |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | dashboard whose background run counts moved | right: 450-490 px, count-text sized |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | same at desktop dark | right: 450-490 px, count-text sized |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png | same on mobile | right: 450-490 px, count-text sized |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png | same on mobile dark | right: 450-490 px, count-text sized |
| interactions.spec.ts/garmin-login-desktop-light.png | login overlay on the changed dashboard/runs pages | right: 470-490 px, the same count delta showing through the overlay |
| interactions.spec.ts/garmin-login-mobile-light.png | login overlay on mobile | right: 470-490 px, the same count delta showing through the overlay |
| interactions.spec.ts/strip-day-tags-desktop-light.png | day-tag overlay on the changed pages | right: 470-490 px, the count delta through the overlay |
| interactions.spec.ts/strip-day-tags-mobile-light.png | day-tag overlay on mobile | right: 470-490 px, the count delta through the overlay |
| interactions.spec.ts/sync-details-desktop-light.png | sync-details overlay on the changed pages | right: 470-490 px, the count delta through the overlay |
| interactions.spec.ts/sync-details-mobile-light.png | sync-details overlay on mobile | right: 470-490 px, the count delta through the overlay |
| interactions.spec.ts/activity-run-desktop-light.png | drawer over the changed runs page | right: 15-51k px (1.1-1.3%), the runs content behind the drawer changed |
| interactions.spec.ts/activity-run-mobile-light.png | drawer over the changed runs page on mobile | right: 15-51k px (1.1-1.3%), the runs content behind the drawer changed |
### Outside the change
none new this round; round 1's outside row (`RunClassifier.cs:104` zone bounds, both untested) stands in unchanged code
— finding 2 carries it, because the stamp counts the relocated line.
### Done-when
- D1–D3 answered and followed — met: unchanged since round 1 (the three fix commits touch no settings-model code);
  E61/E62 pin the validator's null and pattern rules that D1's shape depends on.
- longZ2 compared on matched route and band only, no GPS, no raw name leaked — met: R1 E1/E4/E12/E23 plus E63 (planted
  name reddens the GET pins 2/10 and cannot reach the export at all) and E74's green suites.
- RunsController, ExportService, MarkdownReport, WeeklyRollups handle per-route groups — met: R1 E11/E12/E22; re-run
  green this round (RollupsTests 41, MarkdownReportTests 25, ExportComponentTests 14).
- A test that fails on Base and passes after — met: R1 (2 failed / 117 at Base) plus check.py tests-fail-at-base INFO
  (77 new C# tests fail at BASE, 0 waived).
- Falsifier experiment (collapse route grouping) — met: R1 E1 (2 red / 117); `RunComparisons.cs` is untouched in
  6ffbf437..ac34a71e (diff --stat), so the result carries to HEAD.
- SPA: `make visual` green and the three grep lines — met: R1 (visual green, greps hit, 32 baselines re-accepted in
  60ef9a4); this round's visual-baselines check confirms all 34 changed shots since BASE and demands their report lines.
- `make check` then `make check-task` green — pending: at ac34a71e make check is green on every check except
  visual-baselines (34 = the run report, written at end-task after this verdict; the gate itself works, listing every
  changed shot); check-task runs after this verdict.
### Observations
- `src/Autonomics.Tests/Controllers/SettingsValidatorTests.cs` is not literally in the Touch list (which names
  `SettingsValidator.cs` and `SettingsComponentTests.cs`); pinning a scoped validator with its own unit test is the
  repo's own pattern and round 1 accepted it.
- The new tests follow the settings suite's existing conventions (`open`, `read`, `puts` helpers; describe/it naming);
  routes.test.ts sits beside the module it parses.
### Not reviewed
- Round 1's RoutesEditorView display-branch escapes (R1 E45, E50, E51, E53, E54, E57): unchanged code, not re-run; round
  1's judgement (cosmetic or covered by the visual shots, not findings) stands.
- The 29 re-listed baselines were judged by change stats in round 1 (two opened at full size): no PNG changed in the
  three fix commits (diff --stat), so those judgements carry.
- `make check-task`, `make visual` and the report itself: end-task steps after this verdict.

## Round 3 — f4a6ce4e (re-check of round 2)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I re-ran round 2's escapes and every new test's target at f4a6ce4e, mutating one line at a time in the
scratch worktree and verifying each mutation landed; I expected the three fix commits to kill the eleven uncovered
branch lines and the pill lookup. The pill test kills its mutation and eight of the eleven lines are now pinned
(RoutesEditorView 24, 70, 107 and 60's error arm, all four SettingsPage lines, RunClassifier 104's loose direction), but
the error border class (76), the help paragraph (78) and the describedby help arm (60) still stay green under mutation —
the three assertions round 2's finding 2 named are exactly the three left out; the zone test also only pins the loose
direction, the tightening mutations still survive (pre-existing relocated logic, filed outside).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E75 | dropped `, index` from RunStrip's pill lookup (R2 finding 1 re-run) | fix: RunStrip.tsx:20 | caught: RunsPage.test 1/9 red — the routed-pill test's scroll-context assertion fails, the click looks up an id no section has |
| E76 | `RoutesEditorView.tsx:24` `high === ""` to `high === "never"` | fix: RoutesEditorView.tsx:24 | caught: RoutesEditorView.test 1/5 red — the min-only route renders "5– m", `/≥ 5 m/` gone (new summary test bites) |
| E77 | dropped the `${id}-error` arm from describedby | fix: RoutesEditorView.tsx:60 | caught: 2/5 red — the name-error test and the route-error binding test both lose the description |
| E78 | dropped the `${id}-help` arm from describedby (R1 E50 re-run) | fix: RoutesEditorView.tsx:60 | escaped: settings+runs 195/195 green — the pattern input's accessible description silently loses the help text; no test asserts it (finding 3) |
| E79 | `RoutesEditorView.tsx:70` step ternary to undefined | fix: RoutesEditorView.tsx:70 | caught: 1/5 red — the step="any" attribute assertion fails (new summary test bites) |
| E80 | `RoutesEditorView.tsx:76` border ternary made constant (no error border) | fix: RoutesEditorView.tsx:76 | escaped: settings+runs 195/195 green, and no test file anywhere asserts `border-bad` — an errored input renders neutral (finding 1) |
| E81 | `RoutesEditorView.tsx:78` help paragraph gate to `{false && ...}` | fix: RoutesEditorView.tsx:78 | escaped: settings+runs 195/195 green — the pattern's help copy never renders and no test names it (finding 2) |
| E82 | `RoutesEditorView.tsx:107` dropped the unnamed ternary | fix: RoutesEditorView.tsx:107 | caught: 1/5 red — "Route 3 · unnamed" heading missing (new summary test bites) |
| E83 | dropped `"errors" in parsedRoutes` from SettingsPage's submit guard | fix: SettingsPage.tsx:132 | caught: SettingsPageRouteError.test red — with the parse refused the page proceeds to a PUT and shows no field error |
| E84 | dropped the `request.errors` spread from setErrors | fix: SettingsPage.tsx:134 | caught: SettingsPage.test 4/64 red — the four existing client-refusal tests ("sends nothing for an empty throttle field", fractional day count, planned-Z2 and cadence-lock ceilings) lose their rendered errors |
| E85 | dropped the `parsedRules.errors` spread | fix: SettingsPage.tsx:135 | caught: 2/195 red — "sends nothing for a fractional rule zone and says why" and "opens a collapsed rule when its number does not parse" |
| E86 | dropped the `parsedRoutes.errors` spread | fix: SettingsPage.tsx:136 | caught: SettingsPageRouteError.test red — the Min climb input keeps no accessible description |
| E87 | `RunClassifier.cs:104` `zone >= 1` to `zone >= 0` | fix: RunClassifier.cs:104 | caught: RunClassifierTests 1/75 red — the new zone-0 case reaches `zones[-1]` and throws; the new test pins the loose direction |
| E88 | `RunClassifier.cs:104` `zone >= 1` to `zone >= 2` | outside: RunClassifier.cs:104 | escaped: 75/75 green — a zone-1 rule would silently stop matching; no positive zone-1 case exists |
| E89 | `RunClassifier.cs:104` `zone <= zones.Count` to `zone < zones.Count` | outside: RunClassifier.cs:104 | escaped: 75/75 green — a last-zone rule would silently stop matching; the only positive zone test uses zone 4 of 5 |
| E90 | clean re-runs at f4a6ce4e | Done-when 4 | caught: RunClassifierTests 75/75, full vitest 1282/1282 (89 files, the claim's number), baselines byte-identical since 60ef9a4 and no PNG in the three commits (diff --stat) |
### Findings
1. `RoutesEditorView.tsx:76` — the error border class is unpinned: making the ternary constant leaves 195/195 green
   (E80), so an input with a field error would render a neutral border and nothing would notice — the assertion round
   2's finding 2 asked for ("assert the class on an errored input") is the one missing — smallest fix: in "marks a name
   error on the input without a help line" add
   `expect(screen.getByLabelText("Name (route 1)")).toHaveClass("border-bad");`.
2. `RoutesEditorView.tsx:78` — the help paragraph is unpinned: `{false && ...}` leaves 195/195 green (E81), so the
   pattern's help copy could disappear from the editor with no test failing — round 2 asked to "assert the help copy
   renders" — smallest fix: in the summary test (which opens route 1) assert
   `screen.getByText(/empty matches any name/)` is in the document.
3. `RoutesEditorView.tsx:60` — the describedby help arm is unpinned even though the error arm is (E77 caught, E78
   escaped): dropping the help id leaves 195/195 green, so the pattern input's accessible description silently loses its
   help text for screen-reader users — round 2 asked to "assert the pattern input's accessible description carries the
   help text" — smallest fix: in the same test assert the pattern input
   `toHaveAccessibleDescription(/Regex the Garmin activity name/)`.
### Outside the change
- `RunClassifier.cs:104` tightening direction (E88, E89): `zone >= 2` and `zone < zones.Count` each leave
  RunClassifierTests 75/75 green — a zone-1 rule and a last-zone rule would silently stop matching, and no positive
  boundary case exists; the new test's zones `[1, 2, 3]` all sit below `minZoneS: 600`, so it pins the out-of-range
  direction by exception (E87) but not the tight side round 2 asked for ("a zone-1 and a zone-last case"). The logic
  predates this task and was relocated verbatim
  (`git show 27f72a9b:src/Autonomics.Analytics/Projections/RunClassifier.cs` line 76 is the identical line), so it does
  not move the verdict; the implementer files it with `tools/arg.py add --kind fix --fixes none` (a zone-1 and a
  zone-last positive InlineData would close it).
### Done-when
- D1–D3 answered and followed — met: unchanged since round 2; the three commits touch no settings-model code (diff:
  RunClassifierTests.cs, RunsPage.test.tsx, RoutesEditorView.test.tsx, SettingsPageRouteError.test.tsx).
- longZ2 compared on matched route and band only, no GPS, no raw name leaked — met: R1 E1/E4/E12/E23 and R2 E63;
  production code is untouched since ac34a71e, so those results carry.
- RunsController, ExportService, MarkdownReport, WeeklyRollups handle per-route groups — met: R1 E11/E12/E22, re-run
  green at R2 E74 (Rollups 41, MarkdownReport 25, Export 14).
- A test that fails on Base and passes after — met: R1 (2 failed / 117 at Base) plus check.py tests-fail-at-base INFO
  (77 new C# tests fail at BASE, 0 waived).
- Falsifier experiment (collapse route grouping) — met: R1 E1 (2 red / 117); RunComparisons.cs untouched in
  ac34a71e..f4a6ce4.
- SPA: `make visual` green and the three grep lines — met: R1 (visual green, greps hit, 32 baselines in 60ef9a4); this
  round verified `git diff 60ef9a4..f4a6ce4 --stat -- src/Autonomics/ClientApp/visual/baselines` is empty and no PNG
  exists in the three commits, so R2's shot judgements carry unchanged.
- `make check` then `make check-task` green — pending: at f4a6ce4e I re-ran the suites the three commits move
  (RunClassifierTests 75/75, vitest 1282/1282, both matching the claim); `make check` GREEN is the claim's, `check-task`
  runs after this verdict.
### Observations
- The hand-off note mentions removing a "1e999" typing test from SettingsPage.test; the diff does not touch
  SettingsPage.test.tsx (64 tests before and after) — and the arithmetic closes anyway: 1279 (round 2) + 3 new vitest
  tests (2 RoutesEditorView + 1 SettingsPageRouteError) = 1282, the claim's number.
- `SettingsPageRouteError.test.tsx` stubs `toRoutes` at the module boundary, with a comment explaining why (a
  `type="number"` input sanitizes "abc" away, so the page-level refusal is unreachable from typing); routes.ts's own
  branches stay pinned by round 2's routes.test rows, so this layers the proof instead of replacing it — not a test
  seam: no production code changed.
- The new zone test catches the loose bound by exception (`zones[-1]` out of range) rather than by duration comparison;
  a matching-duration variant would pin the positive side too — carried by the outside row.
- RunClassifierTests.cs, RoutesEditorView.test.tsx and SettingsPageRouteError.test.tsx are not literally in the Touch
  list; pinning the change's own tests is the repo's pattern (round 2's SettingsValidatorTests observation covers the
  same shape).
### Not reviewed
- `make check`, `make visual` and the full C# suite were not re-run (by design; production is unchanged since ac34a71e,
  where round 2 ran the component suites); the claim's GREEN carries.
- Round 2's re-listed baseline table was not repeated: no shot changed in the three commits (verified above), so its
  judgements carry.

## Round 4 — ac9de583 (re-check of round 3)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied the three mutations round 3's findings named (the border arm of `RoutesEditorView.tsx:76`,
the help paragraph at `:78`, the help arm of describedby at `:60`) and re-ran the whole round 3 kill set in the scratch
worktree at ac9de583, verifying each mutation landed and restoring after each; I expected the three new assertions to
turn the former escapes red and all ten kill-set mutations to stay red. 13/13 went red on exactly the expected tests
(the border mutation reddens the new `toHaveClass("border-bad")`, the dead help paragraph the new `getByText`, the
dropped help id the new accessible-description regex while the paragraph still renders), the edited file is 5/5 green
at HEAD, and the C# side still builds and pins (RunClassifierTests 1/75 under the zone mutation).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E91 | baseline run of the edited file at ac9de583, no mutation | fix: RoutesEditorView.tsx:76,78,60 | caught: 5/5 green, the claim's number; the three new assertions sit in the two existing error tests |
| E92 | border ternary made constant, `border-bad` removed (R3 E80 re-run) | fix: RoutesEditorView.tsx:76 | caught: 1/5 red — the new `toHaveClass("border-bad")` is the failing assertion; round 3 finding 1 closed |
| E93 | help paragraph gate to `{false && ...}` (R3 E81 re-run) | fix: RoutesEditorView.tsx:78 | caught: 1/5 red — the new help-copy `getByText` fails when the paragraph never renders; round 3 finding 2 closed |
| E94 | dropped the `${id}-help` arm from describedby (R3 E78 re-run) | fix: RoutesEditorView.tsx:60 | caught: 1/5 red — the new accessible-description regex fails even though the help paragraph still renders; round 3 finding 3 closed |
| E95 | dropped `, index` from RunStrip's pill lookup (R3 E75 re-run) | fix: RunStrip.tsx:20 | caught: 1/9 red — the routed-pill scroll-context test |
| E96 | `high === ""` to `high === "never"` (R3 E76 re-run) | fix: RoutesEditorView.tsx:24 | caught: 1/5 red — the min-only band summary |
| E97 | dropped the `${id}-error` arm from describedby (R3 E77 re-run) | fix: RoutesEditorView.tsx:60 | caught: 2/5 red — the name-error and route-error binding tests; the new description assertion still passes under it (description is the help text alone), so the two arms are pinned independently |
| E98 | `step={type === "number" ? "any" : undefined}` to `step={undefined}` (R3 E79 re-run) | fix: RoutesEditorView.tsx:70 | caught: 1/5 red — the `step="any"` attribute assertion |
| E99 | dropped the unnamed ternary from the row heading (R3 E82 re-run) | fix: RoutesEditorView.tsx:107 | caught: 1/5 red — "Route 3 · unnamed" heading missing |
| E100 | dropped `"errors" in parsedRoutes` from the submit guard (R3 E83 re-run) | fix: SettingsPage.tsx:132 | caught: 1/1 red — the route-refusal test proceeds to a PUT with no field error |
| E101 | dropped the `request.errors` spread from setErrors (R3 E84 re-run) | fix: SettingsPage.tsx:134 | caught: 4/64 red — the four client-refusal tests lose their rendered errors |
| E102 | dropped the `parsedRules.errors` spread (R3 E85 re-run) | fix: SettingsPage.tsx:135 | caught: 2/64 red — fractional rule zone and collapsed-rule parse tests |
| E103 | dropped the `parsedRoutes.errors` spread (R3 E86 re-run) | fix: SettingsPage.tsx:136 | caught: 1/1 red — the Min climb input keeps no accessible description |
| E104 | `zone >= 1` to `zone >= 0` (R3 E87 re-run) | fix: RunClassifier.cs:104 | caught: RunClassifierTests 1/75 red (dotnet) — the zone-0 case throws on `zones[-1]` |
| E105 | environment probes: `git diff --stat 60ef9a4..ac9de583 -- '*.png' src/Autonomics/ClientApp/visual` = 0 lines; `git diff --name-only f4a6ce4..ac9de58` = the one test file (3 insertions, no new test cases, no production, no suppression, no gate edit) | Done-when 4, gate: visual-baselines | caught: the commit is test-only, so R1–R3's production results and R2's 32 shot judgements carry; no baseline re-accept mixed in |
### Findings
none
### Outside the change
- `RunClassifier.cs:104` tightening direction (R3 E88/E89): `zone >= 2` and `zone < zones.Count` each leave
  RunClassifierTests 75/75 green — a zone-1 rule and a last-zone rule would silently stop matching, and no positive
  boundary case exists; the new test's zones `[1, 2, 3]` all sit below `minZoneS: 600`, so it pins the out-of-range
  direction by exception (E104) but not the tight side. The logic predates this task and was relocated verbatim
  (`git show 27f72a9b:src/Autonomics.Analytics/Projections/RunClassifier.cs` line 76 is the identical line), so it does
  not move the verdict; the implementer files it with `tools/arg.py add --kind fix --fixes none`.
### Done-when
- D1–D3 answered and followed — met: unchanged since round 2; the commit under review is one test file
  (`git diff --name-only f4a6ce4..ac9de58`).
- longZ2 compared on matched route and band only, no GPS, no raw name leaked — met: R1 E1/E4/E12/E23 and R2 E63;
  production is byte-identical since ac34a71e (E105), so those results carry; E91 5/5 green.
- RunsController, ExportService, MarkdownReport, WeeklyRollups handle per-route groups — met: R1 E11/E12/E22, re-run
  green at R2 E74 (Rollups 41, MarkdownReport 25, Export 14); no production change since.
- A test that fails on Base and passes after — met: R1 (2 failed / 117 at Base) plus check.py tests-fail-at-base INFO
  (77 new C# tests fail at BASE, 0 waived).
- Falsifier experiment (collapse route grouping) — met: R1 E1 (2 red / 117); RunComparisons.cs untouched since.
- SPA: `make visual` green and the three grep lines — met: R1 (visual green, greps hit, 32 baselines in 60ef9a4);
  E105 verifies 0 PNG and 0 `ClientApp/visual` changes since 60ef9a4, so R2's per-shot judgements carry unchanged.
- `make check` then `make check-task` green — pending: the claim's `make check` is GREEN at ac9de583 and its vitest
  1282 stands (R3 E90 ran the full suite at f4a6ce4: 1282/1282; this commit only adds assertions to existing tests,
  and I ran the edited file 5/5); `check-task` runs after this verdict.
### Observations
- The hand-off note says "no production or baseline change since 60ef9a4": no baseline changed since 60ef9a4 (the
  diff stats above show zero), but production did change after 60ef9a4 (ac34a71 and the other fix commits, all
  reviewed in R1–R3); the load-bearing fact — f4a6ce4..ac9de58 is test-only — holds.
- The three assertions landed inside the two existing tests round 3 named rather than as new test cases, which keeps
  the suite count at 1282 and matches the "smallest fix" each finding proposed.
- The `SettingsPage.tsx` probe sites matched round 3's line numbers exactly (guard :132, spreads :134-136).
### Not reviewed
- `make check`, `make visual`, the full vitest suite and the full C# suite were not re-run (by design; production is
  unchanged since ac34a71e where R2 ran the component suites, and the only delta is three assertions in one file, run
  green). R3's outside rows E88/E89 (zone tightening) were not re-run — kept as filed.
- The verdict gate was run with the base the lane itself records (`.git/worktrees/M4.67/arg/base` = a77efe82, the
  fork point of this task's 16 commits): the brief header's 27f72a9b is stale — main moved in between and the diff
  from it carries other tasks' branches, which no falsifier of this task could name.

## Round 5 — 06c57a3d (NEW ROUND after make land)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated the two re-accepted golden fields in the scratch worktree (`"route": null` to
`"route": "bogus"`, `"routes": []` to `"routes": null`) plus an untouched golden as a control (`runSessions` 7 to
8); I expected exactly those three cases red and the other 17 green — they were, each with its first difference on
the mutated line. Then `[JsonIgnore]` on `RunWorkoutGroupDto.Route` and `RunClassificationSettings.Routes` from the
production side: I expected the same two goldens red; exactly those two reddened, the mirror image of the 4f7c072d
red. The class run is 20/20 at HEAD, `make check` is GREEN (33.9 s), and `git diff 4f7c072d..HEAD` is the two
contract fields only, in DTO declaration order.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | golden class run at 06c57a3d, no mutation (scratch worktree, testcontainers up) | Done-when 7, fix: Baselines/Api/api-runs-comparisons.json:8 | caught: 20/20 green (18 theory + 2 facts), the claim's number; every golden matches the live payload, so no other snapshot is stale |
| E2 | `"route": null` to `"route": "bogus"` in api-runs-comparisons.json | fix: Baselines/Api/api-runs-comparisons.json:8 | caught: api-runs-comparisons red, first difference line 8 (expected `"route": "bogus"`, actual `"route": null`) |
| E3 | `"routes": []` to `"routes": null` in api-settings.json | fix: Baselines/Api/api-settings.json:148 | caught: api-settings red, first difference line 148; the 17 other cases stayed green under E2+E3 together |
| E5 | control: `"runSessions": 7` to `8` in the untouched api-summary.json | gate: api goldens | caught: api-summary red — every golden is compared byte for byte, so the class run's green cannot hide a mutation |
| E4 | `[JsonIgnore]` on `RunWorkoutGroupDto.Route` and `RunClassificationSettings.Routes` (production side) | bug class: contract field dropped by serialization | caught: exactly 2 red — the comparisons payload loses the `route` line, settings loses `routes` and its comma; the goldens catch a future drop from either side |
| E6 | `git log a77efe82..HEAD -- src/Autonomics.ComponentTests/Baselines/` and `git diff 4f7c072d..HEAD` | gate: no silent re-accept | caught: 06c57a3d is the only Baselines commit of the task; the diff is 2 JSON files, +3/-1; `route` sits between `workoutType` and `basis`, `routes` after the rules array — the DTO declaration order |
| E7 | `make check` at 06c57a3d in the main checkout | Done-when 7 | caught: `check: GREEN` in 33.9 s; `cs-suppressions` ok — a JSON-only diff adds no suppression and weakens no rule |
| E8 | read the kept red log `.git/arg/red/check-task.red-4f7c072d-20261218T033807077820Z.log` (132 lines) | bug class: the 19 non-golden gate failures | caught: summary-only, no test names; its failure lines are `Hosting failed to start` (03:35:57) and sync-step failures — transient Testcontainers/host flake. The fix diff is baseline-only, so 19 deterministic code failures could not vanish at 06c57a3d (claim: full `make test` 0 failed there; E1 green), and no reproducible code root cause exists |
### Findings
none
### Outside the change
none — round 4's outside row (`RunClassifier.cs:104` zone-tightening direction) stands as filed; this round's
diff is two baseline JSON files.
### Done-when
- D1–D3 answered and followed — met: unchanged since round 2; production is byte-identical since fb5bfc0 (E6:
  `git diff 4f7c072d..HEAD` is two baseline JSONs).
- per-route comparison, no GPS read or stored, no raw Garmin name leaked — met: R1 E1/E4/E12/E23 and R2 E63 carry
  (no production change since); the goldens now pin `route: null` and `routes: []` (E1–E4).
- RunsController, ExportService, MarkdownReport, WeeklyRollups per route — met: R1/R2 re-runs green; no production
  change since.
- A test that fails on Base and passes after — met: R1 (2 failed / 117 at Base) plus the 4f7c072d gate's 2 golden
  failures, now green (E1).
- Falsifier collapse experiment — met: R1 E1 (2 red / 117); `RunComparisons.cs` untouched since.
- SPA `make visual` green and the three greps — met: R1–R2; 0 PNG changes since 60ef9a4 (E6; `make check`
  visual-baselines ok at E7).
- `make check` green — met: E7, `check: GREEN` at 06c57a3d, 33.9 s.
- `make check-task` green — pending: runs after this GO; the 4f7c072d RED it replaces was the 2 stale goldens (E8
  shows the other 19 were environment flake, not code).
### Observations
- The golden dataset configures no route rules, so the api goldens pin the unrouted default shape (`route: null`,
  `routes: []`); the routed shape (`route: "<name>"`) is pinned by `wireContract.json:347,403` and the SPA wire and
  component tests of R1–R4. Complementary, not a gap.
- 21-vs-2: the kept red log names none of the 21; its only failure lines are infrastructure
  (`Hosting failed to start`, sync steps), and a baseline-only fix diff cannot remove 19
  deterministic code failures — the claim's full `make test` at 06c57a3d would still show them.
  No reproducible code root cause exists.
- The claim's "20/20" is 18 theory cases plus the 2 facts (`EveryReadModelRouteShouldHaveASnapshot`,
  `GoldenDatasetShouldCoverEveryCaseTheSnapshotsExistToPinAsync`), matching `Cases`.
- `.git/worktrees/M4.67/arg/base` records 154ac945 ("task(M5.30): done"), the fork point after the lane's rebase
  onto a moved main; round 4 reviewed from the pre-rebase fork a77efe82.
### Not reviewed
- The full `make test` (2279) at 06c57a3d was not re-run — the assignment's bounded re-runs were the golden class
  (E1), `make check` (E7) and the diff (E6); the claim's 0-failed full run stands and E8 closes the 19-failure
  question without a suite run.
- The stamp is run with `--base 154ac945`, the base the lane records: its diff is exactly this task's 18 commits.
  Round 4's base a77efe82 is the pre-rebase fork and now also carries two commits of other tasks (9bfccd2, 154ac94),
  whose added branches (`tools/arg.py` among them) no round of this task could name.