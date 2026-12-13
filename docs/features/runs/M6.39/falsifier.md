# M6.39 — falsifier

## Round 1 — 6899b079 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.39):** NO-GO
**Experiment:** To break the brief's claim that the `[34, 37]` order pins the inner `IsCapped` guard, I dropped
`IsCapped(other, median)` from the inner guard (`StrengthProgression.cs:184`) in my scratch worktree and ran the suite;
I expected exactly `[34, 37]` to go red. It did — but so did the pre-existing
`CalculateShouldNotLetACappedCandidateUnflagANeighbour` (2 failed / 442). I then dropped the outer guard (`:177`): only
`[37, 34]` went red (1 failed / 443), so the outer guard is pinned uniquely by `[37, 34]`. Finally, at Base `02dd4b5`
with the inner guard dropped, `CalculateShouldNotLetACappedCandidateUnflagANeighbour` alone goes red (1 failed / 442):
the inner guard was **already pinned at Base**. The task's premise fails.

### Findings
1. The brief's premise "the inner loop's cap guard is unpinned" is false.
   `CalculateShouldNotLetACappedCandidateUnflagANeighbour` (added `88942b0`, an ancestor of both bases; present
   identically at brief-Base `fa5ba479` and assign-Base `02dd4b5`) already pins the inner guard: with `[20x6, 35, 37]`,
   dropping `IsCapped(other, median)` lets uncapped 35 pair with capped 37 (`|35-37| = 2 <= 0.1*37 = 3.7`) and un-flag
   both. Proof the test predates Base:
   `git log --oneline -S CalculateShouldNotLetACappedCandidateUnflagANeighbour` -> `88942b0`.
   Proof the guard is already pinned at Base: a scratch-worktree `dotnet test` at `02dd4b5` with the inner guard
   dropped reddens that test. This triggers the brief's own "Falsified if ... both guards already pinned" condition, so
   M6.39's `[34, 37]` order adds redundant coverage and the Tests-section prediction "the `[37, 34]` case and the rest
   stay green" is false. Smallest fix: re-scope or close M6.39 — the inner guard needs no new pin; if the intent is only
   to make the M6.37 test self-documenting, rewrite the brief to drop the false "unpinned" premise and the "rest stay
   green" prediction.

### Done-when
- Theory over both orders, one passes-at-base line kept, `dotnet test` green — met: `[Theory]` over
  `[InlineData(37, 34)]` / `[InlineData(34, 37)]` with one widened `// passes-at-base:` line;
  `dotnet test src/Autonomics.Analytics.Tests` -> total 444 / failed 0 / succeeded 444 / skipped 0.
- Each guard mutation red on exactly its order case — NOT met: the inner-guard mutation reddens two tests
  (`[34, 37]` and `CalculateShouldNotLetACappedCandidateUnflagANeighbour`), not exactly its order case, because the
  inner guard was already pinned at Base. (The outer-guard mutation does redden exactly `[37, 34]`.)
- `git diff --stat <Base>..HEAD` lists only the test file (plus workflow files) — met: M6.39 commit `46d5fb7` touches
  only `src/Autonomics.Analytics.Tests/StrengthProgressionTests.cs`; the group `02dd4b5..6899b07` adds only the two T0
  doc files (`docs/features/README.md`, `docs/infra/PUBLIC-EXPORT.md`). `StrengthProgression.cs` is byte-identical
  Base..HEAD.
- `make check` then `make check-task` green — `make check` claimed GREEN (not re-run per skill); `make check-task`
  pending by design (runs after GO/stamp), not a blocker.

### Observations
- The implementation faithfully follows the brief's Design (Theory, two `int` InlineData orders per the amendment, one
  widened passes-at-base line, arrange comment naming what each order proves). The defect is the task's premise and the
  brief's experimental prediction, not the implementer's code.
- The widened passes-at-base reason "it pins both the outer and the inner IsCapped guard, one order killing each" is
  accurate for the theory's own two cases but overstates suite-level novelty: the inner guard was already killed by the
  neighbour test.

### Not reviewed
- `make check` / `make check-task` (check-task runs after GO by design; make check not re-run per skill).
- The T0 doc commits M5.26 (`a445845`) and M3.39 (`6899b07`) content — outside this falsifier's scope (M6.39 only).

## Round 2 — 9f516698 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.39):** GO
**Experiment:** Re-ran both guard mutations fresh at HEAD 9f516698 in my scratch worktree (production code is
byte-identical Base..HEAD, so round 1's measurements should hold; I confirmed rather than relied): dropped
`IsCapped(other, median)` from the inner guard (`StrengthProgression.cs:184`) and ran
`dotnet test src/Autonomics.Analytics.Tests` — exactly
`CalculateShouldSkipACappedCandidateInTheOuterScanBeforeItCanPair(firstKg: 34, secondKg: 37)` and
`CalculateShouldNotLetACappedCandidateUnflagANeighbour` went red (2 failed / 442 succeeded), the restated
item-2 pair; restored, dropped `IsCapped(w, median)` from the outer guard (`:177`) — exactly
`CalculateShouldSkipACappedCandidateInTheOuterScanBeforeItCanPair(firstKg: 37, secondKg: 34)` went red
(1 failed / 443 succeeded). Baseline at HEAD first: 444 / 0 / 444 / 0. I expected the restated outcome;
I got it exactly.

### Findings
1. None. The restated Done-when item 2 matches the measured mutation outcomes exactly; round 1's premise
   defect is resolved by the amendment (the inner guard's Base pinning is now the expected outcome, not a
   falsification condition).

### Done-when
- Theory over both orders, one passes-at-base line kept, `dotnet test` green — met: `[Theory]` with
  `[InlineData(37, 34)]` / `[InlineData(34, 37)]` over `int firstKg, int secondKg` and one widened
  `// passes-at-base:` line (`StrengthProgressionTests.cs:275-279`); my run at HEAD in the worktree:
  total 444 / failed 0 / succeeded 444 / skipped 0, matching the claim.
- Restated mutation outcome (inner: `[34, 37]` AND the neighbour test; outer: exactly `[37, 34]`) — met:
  both mutations re-run fresh at HEAD, outcomes quoted in the Experiment above; the report must quote this
  paragraph whole when written (downstream end-task step, `check.py` enforces the verbatim match).
- `git diff --stat <Base>..HEAD` lists only the test file (plus workflow files) — met: `02dd4b5..HEAD` shows
  `src/Autonomics.Analytics.Tests/StrengthProgressionTests.cs` plus 5 workflow files (README, two briefs,
  registry.yaml, PUBLIC-EXPORT.md); under the brief's literal Base, `git diff --stat fa5ba479..HEAD -- src/`
  shows only the test file; `StrengthProgression.cs` is byte-identical Base..HEAD (empty diff).
- `make check` then `make check-task` green — `make check` re-run by me at HEAD: GREEN (~12 s, every check
  ok); `make check-task` pending by design (runs after this GO/stamp), not a blocker.

### Observations
- The implementer report does not exist yet (`docs/features/runs/M6.39/` holds only `falsifier.md`); same
  stance as round 1 — the report and `make check-task` are the implementer's post-GO steps.
- No images or visual baselines in `02dd4b5..HEAD`; no analyzer suppressions or `tools/check.py`/`check.toml`
  edits in the diff; scope and contracts respected (test-only change).

### Not reviewed
- `make check-task` and the report content (both run/written after this GO by design).
- The M5.26 / M3.39 rows of the fix group — T0 doc tasks with no falsifier, outside this round's scope
  (as round 1).

## Round 3 — 9f516698 (addendum: fix-group member verdicts for M5.26 and M3.39; M6.39 unchanged from round 2)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.39):** GO
**TASK (M5.26):** GO
**TASK (M3.39):** GO
**Experiment:** No new mutation experiment this round: M6.39's GO rests on round 2's, which measured both guard
mutations fresh at this same HEAD (production code byte-identical Base..HEAD), so its verdict and proof stand
unchanged. The two T0 members were verified by inspection, read-only, at HEAD: M5.26 (`a445845`) touches only
`docs/infra/PUBLIC-EXPORT.md`; `grep -n 'LetUsCook' docs/infra/PUBLIC-EXPORT.md` prints nothing, the rewritten
bullet names Traefik with its CRDs and `deploy/site.env` as DEPLOY.md's Prerequisites do, says the TLS secret is
copied (the amendment's wording), and the file still ends with a newline. M3.39 (`6899b07`) touches only
`docs/features/README.md`; `grep -n 'verdict\|wrap' docs/features/README.md` hits the two new section-4 rows at
:107-108, and sections 1, 3 and 4 name every Diagnosis item: red first vs falsifier experiment, land's
draft-report refusal, the OMP falsifier guard, new Python and new C# tests at BASE, RED-run reports in `arg/red/`,
`runs/<ID>/` and the batch log, and the `## Gate reruns` line.

### Findings
1. None. The two member lines close the only gap the group stamp found in round 2 (a group needs a
   `**TASK (<ID>):**` line per member); both T0 commits are in scope, ancestors of HEAD, content verified above.

### Done-when
- M5.26: `grep -n 'LetUsCook' docs/infra/PUBLIC-EXPORT.md` -> no output — met: run at HEAD this round; the bullet
  names Traefik with its CRDs and `deploy/site.env`, consistent with DEPLOY.md's Prerequisites — met: read the
  full `a445845` diff and DEPLOY.md's Prerequisites at HEAD; `make check` green — met: round 2 re-ran it at this
  same HEAD 9f516698, GREEN (both T0 doc files are in HEAD).
- M3.39: `grep -n 'verdict\|wrap' docs/features/README.md` hits both new section-4 rows — met: :107-108, run at
  HEAD this round; sections 1, 3 and 4 name every Diagnosis item — met: read the full `6899b07` diff at HEAD,
  item by item; `make check` green — met: round 2's run at this same HEAD. The amendment's `make check-task` runs
  after the stamp by design (as with M6.39); the README's three-gates row names it.
- M6.39 — unchanged from round 2, where all four Done-when items are met; this round adds nothing to that verdict.

### Observations
- The T0 members need no falsifier by the workflow; these lines exist so the group stamp finds a verdict line for
  every id (precedent: `docs/features/runs/M6.34/falsifier.md` round 1). The report must quote this round's
  Experiment paragraph whole; round 2's Done-when note that pointed at round 2's paragraph is superseded.

### Not reviewed
- `make check-task` (runs after the stamp by design) and the report content (written after this round).