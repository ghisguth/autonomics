# M6.13 — falsifier

## Round 1 — 3b67d63d (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I neutered the fix line (`RulesDiffer(...) && false` at the `PutAsync` call site); I expected the
rules-change reprojection and integrity-500 tests to go red; they did (`failed: 2, succeeded: 90`). I flipped
`RulesDiffer` to always-true; I expected the unchanged-rules test to catch a wrong reprocess via the amendment's
fake-time advance; it did (`failed: 1, succeeded: 91`). I removed the zone range bound (always open-ended); I expected
a zone test to pin the bound; none did (`failed: 0, succeeded: 92`) — finding 1. I narrowed the widened guard back;
the new unit test went red (`failed: 1, succeeded: 220`), clean unit run `221/221`. At BASE `4262588` with the HEAD
test file the C# red proof reproduced exactly: `failed: 4, succeeded: 88`, the four named tests, passes-at-base green.

### Findings
1. The amendment's zone bound (reprocess `to` the day before the next profile's `validFrom`) is implemented
   (`ReprocessWrittenProfileAsync` passes `next?.AddDays(-1)`) but no test pins the `to` side: mutating it to
   always open-ended keeps the class green —
   `dotnet test src/Autonomics.ComponentTests -- --filter-class SettingsComponentTests` -> `failed: 0, succeeded: 92`
   in the falsify worktree. Both zone tests use a single profile, so the bound never engages.
   The hunk is output-equivalent (zone assignment is per activity date; only `projected_at` and work volume
   differ), is not a Done-when item, and the code is correct by inspection — a proof gap, not a NO-GO.
   Smallest fix if wanted: a test with two profiles and one activity past the newer `validFrom`, asserting that
   activity's `projected_at` is unchanged after editing the older profile.
2. (claim precision, not a code defect) The claim's vitest red-at-Base output "18 failed | 59 passed" does not
   reproduce with the final test files at BASE source: `npx vitest run src/settings` (BASE source, HEAD tests,
   node_modules linked) gives `Test Files 3 failed | 5 passed (8)`, `Tests 49 failed | 28 passed (77)`. Every test
   the claim names is among the failures (HrZonesSectionView reds wholesale — the BASE component cannot render the
   HEAD props shape; the named SettingsPage/SettingsFormView tests fail on the new behaviour), so the Done-when
   substance ("red proofs fail at Base, each new test named") holds; the claim's count is stale or from an
   intermediate staging.

### Done-when
- Five new ComponentTests pass; nine migrated and every other test on the path stay green — met:
  `dotnet test src/Autonomics.ComponentTests -- --filter-class SettingsComponentTests` at HEAD in the falsify
  worktree -> `failed: 0, succeeded: 92` (reproduced; green in isolation, consistent with the disclosed
  connection-ceiling behaviour on full-suite runs).
- Red proofs fail at Base, each new test named with its red reason; passes-at-base line — met: worktree at BASE
  `4262588` + HEAD `SettingsComponentTests.cs` -> `failed: 4, succeeded: 88`, exactly
  `PutSettingsShouldReprojectActivitiesWhenTheRulesChangeAsync`,
  `PostHrZonesShouldReprojectActivitiesFromTheWrittenDateAsync`,
  `PutHrZonesShouldReprojectActivitiesWithTheNewFloorsAsync`,
  `PutSettingsShouldKeepTheSettingsAndAnswer500WhenTheReprocessFailsAsync`; the unchanged-rules test is green at
  Base and carries the `// passes-at-base:` line. SPA red reproduced in substance (all named tests red at Base;
  see finding 2 for the count).
- `npx vitest run src/settings` green; `make test-client` green — met:
  `Test Files 8 passed (8), Tests 77 passed (77)`;
  `make test-client` -> `Test Files 74 passed (74), Tests 1005 passed (1005)` (both reproduced in the main tree).
- `make visual`: expected baseline changes none — met with a documented deviation: four settings baselines
  changed, each opened old-vs-new (`git show 4262588:<path>` vs working tree): the only difference is the
  "Apply to activities" card description (desktop `2257->2277` px, mobile `3949->4000` px — the added wrapped
  lines; System status only shifts down by that height), no other layout change, no identifiers, accepted in a
  separate commit (`5be5042`), all four covered by the claim's Visual baselines lines. The brief's "none"
  contradicts its own Design 7 text change plus `expectShot`'s `fullPage: true`
  (`src/Autonomics/ClientApp/visual/support/test.ts:60`); `make visual` itself was not re-run by me.
- `make check` then `make check-task` green; `git status` clean — partially: `make check` reported GREEN by the
  claim (not re-run, per the falsifier rule); `git status --porcelain` empty (verified); `make check-task` NOT
  run — deferred by the implementer pending Main's decision on the Postgres test-container connection ceiling
  (the 16 new Postgres cases push full-suite runs past `max_connections`; disclosed, claimed reproduced 3x, every
  class green in isolation). The implementer must run `make check-task` green before `make end-task`; if the
  ceiling fails the full suite, this item is unmet until the `PostgresFixture` decision lands.
- Amendment items: normalised comparison against stored rules — met (code compares `previous` vs `stored` from
  `ReplaceAsync`'s `ToDto(row)` jsonb round-trip); fake-time advance in the unchanged test — met (mutation M2
  proves it fails on a wrong reprocess); zone range bounded to profile coverage — met in code (bound untested,
  finding 1); 2026-02-01 comment — met (test reads "between 2000-01-01 and the seed activity's date
  (2026-11-22)").

### Observations
- Three files sit outside the brief's Touch list, all disclosed and forced: `ActivitiesComponentTests.cs` (its
  old-behaviour test pinned the pre-change contract; Done-when requires the suite green),
  `EndpointInventoryComponentTests.cs` and the new `SettingsControllerTests.cs` (proofs for in-scope
  `SettingsController` hunks — the OpenAPI 500 declaration and the half-registered-graph guard, the latter
  untestable through DI). Accepted as necessary test work, not scope creep.
- The brief listed nine in-memory migrations; eleven were made — `:521` and `:562` also contain a successful
  in-memory write that now reprocesses, so staying in-memory would have made them red. Forced and disclosed.
- The repo's analyzers are warnings-as-errors (IDE0059/IDE0051/IDE0060/IDE0005 fired on naive mutations), which
  is why the neuter experiments had to keep every symbol used. Context for future rounds, not a defect.
- The old prompt text "Run rules apply after a reprocess" survives only in historical briefs/reports under
  `docs/features/`, never in `src/` or tests (grepped), as the trap requires.
- `ReprocessRequest.To` is genuinely honoured by `ActivityProjection.ReprocessAsync` (range filter and range
  delete), so the zone bound is real work, not a no-op.

### Not reviewed
- `make check` and `make check-task` were not run by me (the former per the falsifier rule, the latter deferred
  to the implementer after this verdict); `make visual` was not re-run — baselines were verified pair-by-pair by
  opening the images instead.
- The full ComponentTests suite (the connection-ceiling cascade) was not run; I rely on the claim's isolated-class
  runs and my own single-class runs.
- The exact decomposition of the 49-vs-18 vitest red discrepancy (which SettingsPage tests fail wholesale vs
  behaviourally at Base) was not fully diagnosed; the substance (named tests red at Base) is verified.
- `ReprocessComponentTests`/`SyncComponentTests` untouched-green is taken from the claim and `make check`; I did
  not run those classes.

## Round 2 — 9b339a88 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I loosened the zone bound the new test pins, three ways, in the falsify worktree at 9b339a88.
(1) `DateOnly.MaxValue` — the claim's mutation: the new test went red, but at the status assertion, not the
claimed one: `ActivityProjection.ProjectAsync` overflows `AddDays` at MaxValue and the PUT answers 500.
(2) `new DateOnly(2027, 6, 1)` (effectively open but valid): red at the newer activity's `projected_at`
assertion — `2026-12-09T10:00:00.0000000Z` expected, `12:00:00Z` actual after the fake-time advance
(SettingsComponentTests.cs:777) — the bound is pinned exactly as round 1's finding 1 required. (3)
`stored.ValidFrom` (single-day range, older activity excluded): red at the older activity's `projected_at`
`ShouldNotBe` (line 775) — the change side is live too. Restored after each; `git status --porcelain` empty.
Full ComponentTests at HEAD: `total: 536, failed: 0, succeeded: 536` (31.7 s); Autonomics.Tests: `221/221`.

### Findings
1. None. Round 1's finding 1 is fixed: the zone-edit range bound is now pinned by a test that fails when the
   bound is loosened in a way that reaches the newer activity, and the new test's own premise (second activity
   dated 2026-12-04, under the 2026-06-01 profile) holds — `resources/samples/garmin/activities/90000000011_meta.json`.

### Done-when
- New test pins the zone-edit reprocess range — met: green at HEAD in the falsify worktree
  (`dotnet test … -- --filter-method "*PutHrZonesShouldReprojectOnlyTheDatesTheEditedProfileCovers*"` ->
  `failed: 0, succeeded: 1`); red under mutations (2) and (3) above.
- Full ComponentTests suite green — the round-1 deferred blocker (connection ceiling) — met:
  `dotnet test src/Autonomics.ComponentTests/Autonomics.ComponentTests.csproj` at 9b339a88 in the falsify
  worktree -> `total: 536, failed: 0, succeeded: 536, skipped: 0`. The joined `-cmax_connections=300` form is
  proven accepted: an unrecognized parameter FATALs the container and would fail every test, not one.
- Unit suite — met: `dotnet test src/Autonomics.Tests/Autonomics.Tests.csproj` -> `221/221`.
- Client items (`npx vitest run src/settings` 77/77, `make test-client` 1005/1005, `make visual` baselines) —
  met, carried from round 1: `git diff 3b67d63..9b339a8 --stat` touches only `SettingsComponentTests.cs` (+33)
  and `PostgresFixture.cs` (+2/-1); no client or baseline file changed since round 1 verified them.
- `make check` GREEN, `git status` clean — `make check` not re-run per the falsifier rule (claim reports GREEN);
  the main tree's only untracked path is the run dir itself (`?? docs/features/runs/M6.13/`), which
  `make end-task` commits with the report, as every other run dir is committed.

### Observations
- Claim precision on mutation (1): the claimed failure mode ("the newer activity then reprojects and the
  projected_at assertion fails") does not reproduce with `DateOnly.MaxValue` — the overflow 500s the PUT first.
  It reproduces with any valid far-future bound (2) . The test goes red either way, so the pin is real;
  informational only.
- Boundary granularity: `next` (no `AddDays(-1)`) would keep the new test green — the bound dates (2026-06-01
  vs activity 2026-12-04) are far apart. An activity dated exactly 2026-06-01 would distinguish them; the
  difference is output-equivalent (that activity belongs to the newer profile either way; only `projected_at`
  and work volume would move). Same class as round 1's finding 1 at its finest granularity — informational.
- Round 1's finding 2 (vitest red count) is resolved: the implementer traced the 49-failed blow-up to
  duplicated React under a symlinked `node_modules`, consistent with what round 1 observed; the valid red
  proof (main-checkout run at Base, all named tests among the failures) was verified in round 1.
- A stale `undo-M6.13` worktree sits under `/tmp/autonomics/Autonomics/worktrees/` at 3b67d63 — not mine,
  left untouched.

### Not reviewed
- `make check`, `make check-task`, `make visual`, vitest and `make test-client` were not re-run (falsifier
  rule; no client change since round 1).
- The spaced-variant container FATAL (`"-c max_connections=300"`) was not reproduced; the joined form is
  proven by the green suite.
- The full-suite connection peak itself (99/100 at BASE) was not re-measured; the ceiling's effect is proven
  by the green parallel run, not by counting backends.