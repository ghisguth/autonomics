# M4.62 — falsifier

## Round 1 — 67f64ecf (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** I mutated the advisor in my scratch worktree
(`/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.62`, from HEAD 67f64ecf): neutering the `< 0.80m * topWeight`
warm-up filter turned `CalculateShouldExcludeWarmupSetsAndSuggestOneIncrementOnAddLoad` red (1 failed / 61 succeeded of
62); swapping the addLoad and hold conditions turned 7 of 62 red (warm-up, bodyweight, tooLight, case-insensitive,
cardio/noise among them); `TooLightOverReps` 2→1 turned the tooLight test red (the 13-rep set on an 8–12 range flips to
`tooLight`), pinning Decision D2 Option A at +2. At the controller, `sessions.LastOrDefault(...)`→`FirstOrDefault(...)`
stayed 11/11 green and replacing the `catch (FitDecodeException) { sets = null; }` with a rethrow also stayed 11/11
green: no test seeds two FIT-carrying sessions for one exercise, and the unreadable-zip test corrupts the blob *sha* (so
`GetFitZipAsync` returns null before `Extract` runs) instead of the bytes. A planted control — garbage zip bytes under a
matching sha with the catch rethrowing — made `GetStrengthShouldDegradeToNullAdviceWhenTheFitZipIsUnreadableAsync` fail
with 500 where it asserts 200, so the branch is load-bearing and untested. The code itself is right on every probe
(verdicts, suggestions 42+2.5=44.5 and 68.5+2×2.5=73.5, warm-up count, bodyweight nulls); the proof is missing on two
paths, so class `tests`.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Neutered the warm-up filter (`(f.WeightKg >= WarmupShare * top) \|\| true` at `StrengthProgression.cs:187`) and ran `StrengthProgressionTests` | Done-when warm-up rule; fix: StrengthProgression.cs:187 | caught: `CalculateShouldExcludeWarmupSetsAndSuggestOneIncrementOnAddLoad` red, 1 failed / 61 succeeded |
| E2 | Swapped the `AddLoad` and `Hold` branches of the verdict ternary (`StrengthProgression.cs:188-192`) | fix: StrengthProgression.cs:188-192 | caught: 7 failed / 55 succeeded, incl. warm-up, bodyweight, tooLight, case-insensitive, cardio/noise tests, all on `advice.Verdict` |
| E3 | `TooLightOverReps` 2→1 (`StrengthProgression.cs:39`) | Done-when 3 (D2 Option A: +2, not +1); fix: StrengthProgression.cs:39 | caught: `CalculateShouldSayTooLightWhenEveryWorkingSetIsTwoRepsOverTheTopAndSuggestTwoIncrements` red, 1 failed / 61 succeeded |
| E4 | `sessions.LastOrDefault(...)`→`sessions.FirstOrDefault(...)` in `LatestFitSetsAsync` (`StrengthController.cs:77`) and ran `StrengthComponentTests` | Done-when 4 (latest performed session per exercise); fix: StrengthController.cs:77 | escaped: 11 passed / 0 failed; no test seeds two FIT sessions for one configured exercise, so a stale-session advice would ship |
| E5 | `catch (FitDecodeException) { sets = null; }`→`{ throw; }` (`StrengthController.cs:94-97`) and ran `StrengthComponentTests`; then planted a control: `blob.ZipBytes = "definitely not a zip"` under the matching sha | fix: StrengthController.cs:94-97 (catch) | escaped: 11 passed / 0 failed with the rethrow (the unreadable test corrupts the sha, hitting the `zip is null` path); control: same plant with the rethrow made the degrade test red with `HttpStatusCode.InternalServerError` where it asserts 200, proving the branch load-bearing and untested |

### Findings
1. The unreadable-FIT-zip (decode-failure) half of the graceful-degradation clause has no test: the catch at
   `src/Autonomics/Controllers/StrengthController.cs:94-97` can rethrow with the whole strength component suite green,
   and a garbage zip under a matching sha then answers 500 — exactly what the brief forbids ("never 500 on
   `GET /api/strength`"). — `dotnet test src/Autonomics.ComponentTests --filter-class "*StrengthComponentTests*"` stays
   green with the catch rethrowing; the planted control (garbage bytes, matching sha) turns it red. — smallest fix: in
   `StrengthComponentTests`, plant non-zip bytes under the correct sha (keep or add a test beside
   `GetStrengthShouldDegradeToNullAdviceWhenTheFitZipIsUnreadableAsync`) and assert 200 + `advice` null.
2. The controller's latest-session zip selection (`src/Autonomics/Controllers/StrengthController.cs:77`,
   `LastOrDefault`) is unpinned: `FirstOrDefault` keeps 11/11 green, so advice from an older session would ship
   unnoticed. — same command with `LastOrDefault`→`FirstOrDefault`. — smallest fix: one component test with two sessions
   whose FIT carries the configured exercise, asserting `advice.sessionActivityId` is the later activity.

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/strength-desktop-light.png | Advice column between Δ kg and the session dates: Add load (green) / Hold (muted) / Too light (caution) as tinted text, notes listing the working sets read, warm-ups ignored and the suggested weight (42+2.5=44.5; 68.5+2×2.5=73.5); unconfigured rows "—"; hint line linking Settings | right: labels sit with their rows, no solid fills, Hold carries no suggestion or RIR sentence, no identifiers |
| pages.spec.ts/strength-desktop-dark.png | Same advice column on the dark theme | right: tones adapt, column aligned, note text legible |
| pages.spec.ts/strength-mobile-light.png | Advice column at 375 px with the matrix scrolled to it | right: note fully readable, hint line above, no overflow into the columns |
| pages.spec.ts/strength-mobile-dark.png | Same on dark mobile | right: as light mobile |
| pages.spec.ts/settings-desktop-light.png | New Strength progression card between Long-run routes and Heart rate zones: two rows (Goblet Squat 8/12/2.5, Pull Up 6/10 empty increment), labels above fields, Add exercise button, RIR sentence in the description | right: values match the /strength fixtures, fields labelled, no stray state |
| pages.spec.ts/settings-desktop-dark.png | Same section, dark theme | right: inputs and borders legible |
| interactions.spec.ts/activity-strength-desktop-light.png | Settings hint line above the opened activity drawer on /strength | right: hint present and not covered by the drawer; drawer contract unchanged |
| interactions.spec.ts/activity-strength-mobile-light.png | Same hint line behind the mobile drawer | right: as desktop |

### Outside the change
none

### Done-when
- Decisions D1–D2 followed — met: Amendment D1 Option A (StrengthEditorView on /settings, /strength read-only with hint,
  seen in shots) and D2 Option A (E3 pins +2).
- Settings storage & validation — met: migration `20261217010000_settings_strength.sql` read; `SettingsDto.Strength`
  present; `dotnet test src/Autonomics.Tests --filter-class "*SettingsValidatorTests*"` → 56 passed re-run at HEAD;
  `SettingsController.cs` not in the diff, so saving cannot reprocess.
- Warm-up rule & advisor logic — met: `dotnet test src/Autonomics.Analytics.Tests` → 656 passed re-run; E1–E3 show the
  warm-up, verdict and +2 boundaries are pinned; exactly-80%-of-top sets stay working (`>=`), matching "below 80%" (read
  at `StrengthProgression.cs:187`).
- On-read FIT decoding in API — NOT met: code is right but E4/E5 escaped — latest-session selection and the
  decode-failure degrade path have no test (Findings 1–2).
- SPA & wire contract — met: `SettingsPage.tsx` rebuilds `strength` from drafts on every save and invalidates
  `["strength"]` on success (read); `SettingsPage.test.tsx` asserts both preservation cases and invalidation;
  `dotnet test src/Autonomics.ComponentTests --filter-class "*SettingsComponentTests*"` → 135 passed re-run; SPA vitest
  not re-run within budget (Not reviewed).
- Red-first tests — met: the claim's red-before lines plus E1–E3 confirm the named tests are the ones that fail on
  broken advice code.
- Falsifier experiment (scratch worktree only) — met: E1 and E2 above, run in
  `/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.62`, `<tree>` untouched.
- Visual — met: all 8 changed baselines judged right (table); `make visual` green-after-accept per claim, not re-run.
- `make check` then `make check-task` green — pending: main's gates after the fixes and `make land`.

### Observations
- The two `// passes-at-base:` null-advice guards and the validator accept-test are honest markers: they guard the new
  field's null contract, which cannot fail before the feature exists; the seven advice-computing tests carry the
  red-first proof.
- Claim's "Found, not fixed" notes (stale `docs/infra/DATA.md` key list, stale 49-test premise, e9f7122 not building
  alone) match what I saw and are out of scope here.
- The advice note wraps to a tall column on desktop; cosmetic, not a defect.

### Not reviewed
- ClientApp vitest suite (1308 per claim) not re-run; only the C# side of the SPA contract was re-run.
- Old (`BASE`) versions of the 8 baselines not opened side by side; new pixels judged against the diff's intended
  content.
- `ApiGoldenSnapshotTests` (20 per claim) and `make check` not re-run; mutations of `Matches` (case) and the `Source`
  loop direction not run as rows (non-keyword branches; their behaviour is pinned by
  `CalculateShouldMatchTheConfiguredNameCaseInsensitively` and
  `CalculateShouldReadTheLatestSessionThatCarriesTheExercise`, seen green in E1–E3 runs).

## Round 2 — e203f0b7 (re-check of round 1)
**CODE:** GO
**Class:** ->
**TASK:** GO
**Experiment:** I re-applied both round-1 escapes in the scratch worktree
(`/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.62`, from HEAD e203f0b7, since removed):
`LastOrDefault`→`FirstOrDefault` at `StrengthController.cs:77` turned the new
`GetStrengthShouldReadAdviceFromTheLatestFitSessionCarryingTheExerciseAsync` the only red (1 failed / 12 succeeded);
`catch (FitDecodeException) { sets = null; }`→`{ throw; }` at `:94-96` turned the new
`GetStrengthShouldDegradeToNullAdviceWhenTheFitZipBytesAreNotAZipAsync` the only red with
`StatusCode should be OK but was InternalServerError` at `StrengthComponentTests.cs:270` and a logged
`FitDecodeException: The zip or its FIT file is corrupt` (garbage bytes pass `GetFitZipAsync`'s sha-column check and
reach `FitReader.Read`, so the decode catch is the line under test, not the null-zip path). Unmutated the class is 13/13
green and `StrengthProgressionTests` 62/62 (round-1 E1–E3 pins intact). Both findings resolved; the fix commit is
tests-only (+55 lines, one file, no production or PNG change).

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E6 | `sessions.LastOrDefault(...)`→`FirstOrDefault(...)` (`StrengthController.cs:77`), ran `StrengthComponentTests` (13/13 green unmutated first) | Done-when 4 (latest performed session); fix: StrengthController.cs:77 (round-1 E4 escape) | caught: `GetStrengthShouldReadAdviceFromTheLatestFitSessionCarryingTheExerciseAsync` red, 1 failed / 12 succeeded, the only failure |
| E7 | `catch (FitDecodeException) { sets = null; }`→`{ throw; }` (`StrengthController.cs:94-96`), ran `StrengthComponentTests` | Done-when 4 (never 500 on unreadable zip); fix: StrengthController.cs:94-96 (round-1 E5 escape) | caught: `GetStrengthShouldDegradeToNullAdviceWhenTheFitZipBytesAreNotAZipAsync` red with 500 vs 200 and `FitDecodeException ... corrupt` logged; 1 failed / 12 succeeded |

### Findings
none

### Outside the change
none

### Done-when
- Decisions D1–D2 followed — met: unchanged since round 1 (D1 Option A editor on /settings, D2 Option A +2 pinned by
  E3).
- Settings storage & validation — met: unchanged since round 1 (migration, DTO, 56 validator tests; fix commit touches
  no production code).
- Warm-up rule & advisor logic — met: `StrengthProgressionTests` 62/62 re-run at e203f0b7 in the scratch worktree; E1–E3
  pins intact.
- On-read FIT decoding in API — met: E6/E7 above pin latest-session selection and the decode-failure degrade to
  `advice: null` with 200; the missing-zip half was already pinned by
  `GetStrengthShouldDegradeToNullAdviceWhenTheFitZipIsUnreadableAsync` (round 1 E5 control); round 1 had left this NOT
  met.
- SPA & wire contract — met: unchanged since round 1; the fix commit touches no SPA or contract file.
- Red-first tests — met: the latest-session test is red at Base (no `advice` key then); the not-a-zip test carries an
  honest `passes-at-base:` marker (round 1 Observations pattern) and E7 proves it load-bearing after the change.
- Falsifier experiment (scratch worktree only) — met: E6/E7 run in
  `/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.62` from e203f0b7; `<tree>` untouched, worktree removed
  after.
- Visual — met: no PNG changed since round 1 (`git diff --stat 67f64ec..e203f0b7 -- '*.png'` empty); the 8 baselines
  keep their round-1 `right` judgements.
- `make check` then `make check-task` green — pending: main's gates after this round.

### Observations
- `GetFitZipAsync` (`ActivityStore.cs:71-80`) matches the blob's stored `Sha256` column against the requested sha
  without re-hashing the returned bytes, which is why the not-a-zip test reaches the decode catch; integrity is checked
  at write time, and a corrupt blob still degrades to null advice, so this is consistent, not a defect.
- The two new tests each open their own database via `postgres.CreateDatabaseAsync()`, so they cannot perturb the
  existing 11; confirmed by the 13/13 baseline run.

### Not reviewed
- ClientApp vitest, `ApiGoldenSnapshotTests`, `make check` — unchanged exclusions from round 1; the fix commit touches
  none of them.
- Dedup-by-`ActivityId` (two configured exercises resolving to one activity) not mutated: pinned structurally by the
  `wanted` dictionary keyed on `ActivityId`, and decoding the same sha twice is behaviourally identical.
- Stamp debt at the 20-min/40-call cap: `tools/check.py verdict --task M4.62 --base 78e578ec` still FAILs on branch
  coverage — 51 branch lines the feature adds since BASE lack a mutation row (rounds 1–2 name only
  `StrengthProgression.cs:39,187,188-192` and `StrengthController.cs:77,94-97`). Remaining, to mutate or justify in a
  round 3 (spans at most 6 lines): `StrengthProgression.cs` 58,153,167,172-173,194,196,208; `StrengthController.cs`
  60,68,78,91,99,101; `SettingsValidator.cs` 150,156,160,165,170,174,180; `SettingsPage.tsx` 107,129,148,153;
  `StrengthEditorView.tsx` 17,24,34,38,40,42,47,60,62,79; `settings/form.ts` 153; `settings/strength.ts`
  22,51,63,73,79,89,94,107,113; `StrengthRoutineView.tsx` 150,152,156,158,162,170.

## Round 3 — e203f0b7 (stamp-coverage round)
**CODE:** GO
**Class:** ->
**TASK:** GO          (unchanged HEAD e203f0b7; rounds 1–2 verdicts re-affirmed, not re-litigated)
**Experiment:** I scripted one mutation per remaining branch site in the scratch worktree
(`/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.62`, from e203f0b7, removed after): one line substitution
per site, the narrowest test scope (`StrengthProgressionTests`, `SettingsValidatorTests`, `StrengthComponentTests`,
`vitest run strength.test.ts`, `vitest run StrengthRoutineView.test.tsx`), `git restore` between sites. 33 of the 36
run sites went red exactly as the branch predicts; 3 equivalents verified green for a stated reason. The 15
SettingsPage/StrengthEditorView/form.ts sites could not run: `SettingsPage.test.tsx` fails with a `TypeError` (a null
`useEffect` inside `QueryClientProvider`) even UNMUTATED in any /tmp worktree root (it passes at the main checkout's
root; `RoutesEditorView.test.tsx`, which renders React without react-query, passes in the worktree), and symlinked or
cloned node_modules, a cleared `.vite` cache, `preserveSymlinks`, optimizer-off and react-query-external configs all
left it failing — listed under Not reviewed.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E8 | `Exercises.Count: > 0`→`> 9` on the advice gate (`StrengthProgression.cs:58`), ran StrengthProgressionTests | fix: StrengthProgression.cs:58 | caught: 7 failed / 55 succeeded — the advice suite, advice empty whenever settings exist |
| E9 | `Source(sessions, fitSets, key)`→`Source(sessions, fitSets, key + "x")` (`StrengthProgression.cs:153`) | fix: StrengthProgression.cs:153 | caught: 7 failed / 55 succeeded — no exercise key ever resolves, advice empty |
| E10 | `if (!fitSets.TryGetValue(...))` + `\|\| true` so every session is skipped (`StrengthProgression.cs:167`) | fix: StrengthProgression.cs:167 | caught: 7 failed / 55 succeeded — Source always null, advice empty |
| E11 | `Matches(f.Exercise, key)`→`!Matches(...)` in the Source filter (`StrengthProgression.cs:172`) | fix: StrengthProgression.cs:172 | caught: 7 failed / 55 succeeded — only non-matching sets count, no advice; note: dropping `ActivityDetail.IsWorking` instead stayed 62/62 green (the fixtures carry no warm-up-category sets) |
| E12 | `matching.Count > 0`→`>= 0` (`StrengthProgression.cs:173`) | fix: StrengthProgression.cs:173 | caught: 1 failed / 61 succeeded — a session whose FIT lacks the exercise is read, advice from empty matching |
| E13 | suggestion gate `verdict is not Hold`→`is not TooLight` (`StrengthProgression.cs:194`) | fix: StrengthProgression.cs:194 | caught: 2 failed / 60 succeeded — too-light loses its suggestion, hold gains one |
| E14 | `2 * increment`→`increment` in the too-light suggestion (`StrengthProgression.cs:196`) | fix: StrengthProgression.cs:196 | caught: 1 failed / 61 succeeded — the +2-increments test (73.5 vs 70.5) |
| E15 | `WorkingSets = [.. working.Select`→`matching.Select` (`StrengthProgression.cs:208`) | fix: StrengthProgression.cs:208 | caught: 1 failed / 61 succeeded — warm-up sets ship in the note's working sets |
| E16 | `if (exercise is null)`→`... \|\| i >= 99` (`SettingsValidator.cs:150`), ran SettingsValidatorTests | fix: SettingsValidator.cs:150 | equivalent: the added disjunct never fires (no fixture has 99 exercises); 56/56 green. A caught mutation was not reachable: inverting the check left the suite green or the compiler refused it under warnings-as-errors |
| E17 | `IsNullOrWhiteSpace`→`!IsNullOrWhiteSpace` (`SettingsValidator.cs:156`) | fix: SettingsValidator.cs:156 | caught: 10 failed / 46 succeeded — every valid name errors "Must not be empty" |
| E18 | `!seen.Add(...)`→`seen.Add(...)` (`SettingsValidator.cs:160`) | fix: SettingsValidator.cs:160 | caught: 10 failed / 46 succeeded — first occurrence errors as duplicate, true duplicates pass |
| E19 | minReps bound `or > MaxStrengthReps`→`or > int.MaxValue` (`SettingsValidator.cs:165`) | fix: SettingsValidator.cs:165 | caught: 1 failed / 55 succeeded — the above-range minReps test loses its error |
| E20 | maxReps bound `or > MaxStrengthReps`→`or > int.MaxValue` (`SettingsValidator.cs:170`) | fix: SettingsValidator.cs:170 | caught: 1 failed / 55 succeeded — the above-range maxReps test loses its error |
| E21 | `MinReps > MaxReps`→`<` (`SettingsValidator.cs:174`) | fix: SettingsValidator.cs:174 | caught: 6 failed / 50 succeeded — every valid row now errors "Must not be above maxReps" |
| E22 | increment `is not (> 0 and <= Max)`→`is (> 0 and <= Max)` (`SettingsValidator.cs:180`) | fix: SettingsValidator.cs:180 | caught: 4 failed / 52 succeeded — valid increments error, 0/NaN/negative pass |
| E23 | `await _settings.GetAsync(...)`→`... is SettingsDto s ? s : null` (`StrengthController.cs:60`), ran StrengthComponentTests | fix: StrengthController.cs:60 | equivalent: value-identical rewrite, 13/13 green; the ternary's null branch needs `_settings` null with `_store` set — no composition exists (both come from the DB connection, the 503 guard precedes) and none builds it |
| E24 | `strength is not { Exercises.Count: > 0 }`→`strength is null` (`StrengthController.cs:68`) | fix: StrengthController.cs:68 | equivalent: with no configured exercises `wanted` stays empty and `decoded` null, so the method returned null anyway; 13/13 green — the guard is a short-circuit |
| E25 | `if (latest is { FitSha256: { } sha })` + `&& sha.Length > 100` (`StrengthController.cs:78`) | fix: StrengthController.cs:78 | caught: 2 failed / 11 succeeded — wanted never fills, fitSets null, advice gone |
| E26 | `zip is null ? null : Extract(zip)`→`zip is null ? Extract(zip!) : null` (`StrengthController.cs:91`) | fix: StrengthController.cs:91 | caught: 3 failed / 10 succeeded — missing zip now NREs (500) and readable zips decode to null |
| E27 | `decoded ??= [];`→`decoded ??= null!;` (`StrengthController.cs:101`, guard line 99) | fix: StrengthController.cs:99-101 | caught: 2 failed / 11 succeeded — first stored activity NREs the response instead of degrading |
| E28 | `value === null ? "" : String(value)`→`!==` (`strength.ts:22`), ran strength.test.ts | fix: strength.ts:22 | caught: "maps the loaded exercises to text drafts, an empty increment as an empty input" red, 1 failed / 3 passed |
| E29 | `errors.length > 0`→`> 99` (`strength.ts:51`) | fix: strength.ts:51 | caught: "refuses a blank name, a fractional rep count and a non-number increment" red, 1 failed / 3 passed |
| E30 | parseName `trimmed === ""`→`!==` (`strength.ts:63`) | fix: strength.ts:63 | caught: 2 red (parses-back and refuses-blank) — valid names error, blank passes |
| E31 | parseWhole `trimmed === ""`→`!==` (`strength.ts:73`) | fix: strength.ts:73 | caught: 2 red — required reps error on every value, blank passes |
| E32 | `!Number.isInteger`→`Number.isInteger` (`strength.ts:79`) | fix: strength.ts:79 | caught: 2 red — whole numbers rejected, fractions accepted |
| E33 | parseIncrement `trimmed === ""`→`!==` (`strength.ts:89`) | fix: strength.ts:89 | caught: 2 red — a typed increment is cleared, blank becomes 0 |
| E34 | `!Number.isFinite`→`Number.isFinite` (`strength.ts:94`) | fix: strength.ts:94 | caught: 2 red — finite increments error, "abc" passes as NaN |
| E35 | `match === null`→`=== undefined` (`strength.ts:107`) | fix: strength.ts:107 | caught: "keys the input ids and the server error paths per row and field" red — a non-matching key throws on `match[1]` |
| E36 | `index >= exerciseCount`→`>` (`strength.ts:113`) | fix: strength.ts:113 | caught: the ids/paths test red — an out-of-range row index resolves to a field id |
| E37 | `set.weightKg === null ?`→`!==` (`StrengthRoutineView.tsx:150`), ran StrengthRoutineView.test.tsx | fix: StrengthRoutineView.tsx:150 | caught: 3 red — add-load, hold and bodyweight notes all render the wrong set text |
| E38 | `warmupSetsIgnored > 0`→`> 99` (`StrengthRoutineView.tsx:152`) | fix: StrengthRoutineView.tsx:152 | caught: the add-load note loses "1 warm-up set ignored", 1 failed / 26 passed |
| E39 | `suggestedWeightKg !== null`→`===` (`StrengthRoutineView.tsx:156`) | fix: StrengthRoutineView.tsx:156 | caught: 3 red — the suggestion shows only when there is none |
| E40 | `verdict !== "hold" && every(...null)`→`=== "hold" && ...` (`StrengthRoutineView.tsx:158`) | fix: StrengthRoutineView.tsx:158 | caught: "offers the bodyweight copy instead of a suggestion on a too-light verdict" red, 1 failed / 26 passed |
| E41 | `verdict !== "hold"`→`===` (`StrengthRoutineView.tsx:162`) | fix: StrengthRoutineView.tsx:162 | caught: 3 red — the RIR sentence moves onto hold and off the other verdicts |
| E42 | `if (advice === null)`→`!==` (`StrengthRoutineView.tsx:170`) | fix: StrengthRoutineView.tsx:170 | caught: every rendering test red — the dashed cell body runs on a null advice and crashes |

### Findings
none

### Outside the change
none

### Done-when
- Decisions D1–D2 followed — met: unchanged since round 1 (D1 Option A editor on /settings, D2 Option A +2 pinned by
  E3).
- Settings storage & validation — met: unchanged since round 1 (migration, DTO, 56 validator tests); E16–E22 mutate
  every added validator branch, six of seven red, the null-element guard's equivalent shown dead.
- Warm-up rule & advisor logic — met: `StrengthProgressionTests` 62/62 at e203f0b7; E8–E15 mutate every added
  advisor branch, all red.
- On-read FIT decoding in API — met: E6/E7 (round 2) plus E23–E27: the latest-session and decode-degrade paths stay
  pinned, and the settings guard, latest-sha pattern, zip-null ternary and decoded-dictionary insert are each
  mutated or justified.
- SPA & wire contract — met: unchanged since round 1 for the C# side; E28–E36 pin the strength draft/parse/path
  helpers and E37–E42 the advice note; the SettingsPage/StrengthEditorView/form.ts render side is under Not reviewed
  (environment, not code — see there).
- Red-first tests — met: the claim's red-before lines plus E1–E3, E8–E15, E28–E42 confirm the named tests are the
  ones that fail on broken code.
- Falsifier experiment (scratch worktree only) — met: E8–E42 run in
  `/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.62` from e203f0b7; `<tree>` untouched, worktree removed
  after.
- Visual — met: no PNG changed since round 1 (`git diff --stat 67f64ec..e203f0b7 -- '*.png'` empty); the 8 baselines
  keep their round-1 `right` judgements.
- `make check` then `make check-task` green — pending: main's gates after this round.

### Observations
none

### Not reviewed
- The 15 render-side sites: `SettingsPage.tsx` 107,129,148,153 · `StrengthEditorView.tsx`
  17,24,34,38,40,42,47,60,62,79 · `form.ts` 153. Blocker, verified before writing this:
  `npx vitest run src/settings/SettingsPage.test.tsx` fails with
  `TypeError: Cannot read properties of null (reading 'useEffect')` at
  `@tanstack/react-query/src/QueryClientProvider.tsx:72` with NO mutation applied, in any worktree under /tmp (tried:
  node_modules symlink, per-package links, an APFS-cloned real directory; cleared
  `node_modules/.vite`/`.vite-temp`; `resolve.preserveSymlinks`; `optimizeDeps.noDiscovery` + optimizer web off;
  `server.deps.external` for react-query). The same file passes at the main checkout's root
  (`-t "throttle setting"` → 1 passed there), and `RoutesEditorView.test.tsx` (React, no react-query) passes in the
  worktree — two React copies only when react-query's source is inlined from a /tmp root. Mutations were planted and
  reverted for these 15 sites but every run was void, so no row claims them. `strength.test.ts` and
  `StrengthRoutineView.test.tsx` runs in the same worktree produced the discriminating reds in E28–E42, so the
  breakage is specific to the react-query render path. A round 4 can close these 15 once vitest runs from a /tmp
  root (or from a checkout whose node_modules is not shared with main).
- Everything else round 1–2 left out (ClientApp full suite, `ApiGoldenSnapshotTests`, `make check`) stays out; the
  round ran only the narrowest scope per site.

## Round 4 — e203f0b7 (re-check of round 3)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** I ran the 15 render-side sites round 3 could not, in the scratch worktree
(`/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.62` from e203f0b7): the round-3 `null.useEffect` crash was the
shared node_modules root — APFS-cloning main's with `cp -Rc` made SettingsPage.test.tsx 71/71 green unmutated (84/84
with SettingsFormView.test.tsx), so every mutation ran for real. I expected each added branch's mutation to go red; 9
did exactly as the branch predicts, 1 is prose the scanner's `when` alternative flags (equivalent), and 5 survive: the
client-side strength-error wiring (`SettingsPage.tsx:148,153` — no test clicks Add exercise, so `toStrengthExercises`
never errors in a render), the `step` disjunct (`:34`), the error/`tabular-nums` classes (`:40`) and the empty-state
copy (`:79`). The code is right on every probe; five added branches ship unpinned — class `tests`.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E43 | `strengthDraft ?? toStrengthDrafts(loaded.strength.exercises)` → `?? []` (`SettingsPage.tsx:107`), ran SettingsPage.test.tsx | fix: SettingsPage.tsx:107 | caught: all 3 strength tests red — `Unable to find a label with the text of: Exercise (1)`, the loaded ranges never render |
| E44 | dropped `&& strengthPristine(strengthExercises, loaded.strength.exercises)` from the pristine chain (`SettingsPage.tsx:129`) | fix: SettingsPage.tsx:129 | caught: 2 red — after a strength-only edit `pristine` stays true and Save never appears (`Unable to find an accessible element … "Save"`) |
| E45 | dropped `|| "errors" in parsedStrength` from the submit guard (`SettingsPage.tsx:148`) | fix: SettingsPage.tsx:148 | escaped: 71/71 green — no test clicks Add exercise, so the blank-name row it creates (an error per strength.test.ts's refuses-a-blank-name) never reaches the guard in a render |
| E46 | dropped the parsedStrength spread from the setErrors merge (`SettingsPage.tsx:153`) | fix: SettingsPage.tsx:153 | escaped: 71/71 green — same untested path: nothing produces a client-side strength error for the spread to surface |
| E47 | `(at === index ? … : draft)` → `(at !== index ? …)` in `update` (`StrengthEditorView.tsx:17`) | fix: StrengthEditorView.tsx:17 | caught: 2 red — typing into Max reps (1) no longer updates that row; the PUT keeps 12 and the 400 flow loses the edited value |
| E48 | flipped the error ternary in `describedBy` so an errored field drops its error id (`StrengthEditorView.tsx:24`) | fix: StrengthEditorView.tsx:24 | caught: the strength-400 test red — `Expected element to have accessible description` |
| E49 | `name !== "minReps"` → `name === "minReps"` in the step condition (`StrengthEditorView.tsx:34`) | fix: StrengthEditorView.tsx:34 | escaped: 71/71 green — minReps flips to step "any" and no test asserts step on a strength input, though SettingsPage.test.tsx:130-141 asserts step on throttle fields |
| E50 | `describedBy === "" ? undefined : describedBy` → `!==` (`StrengthEditorView.tsx:38`) | fix: StrengthEditorView.tsx:38 | caught: the strength-400 test red — the error field's describedby becomes undefined |
| E51 | flipped the border ternary, then the tabular-nums ternary (`StrengthEditorView.tsx:40`), one run each | fix: StrengthEditorView.tsx:40 | escaped: 71/71 green twice — error inputs lose border-bad and number inputs lose tabular-nums with no assertion; RoutesEditorView.test.tsx:61 pins border-bad for route inputs, the convention is not extended here |
| E52 | `extra?.help !== undefined &&` → `===` around the help paragraph (`StrengthEditorView.tsx:42`) | fix: StrengthEditorView.tsx:42 | caught: 3 red — `TypeError: Cannot read properties of undefined (reading 'help')` on every help-less field; what the suite observes is the deref — no test reads the help copy |
| E53 | rephrased `add load when` → `add load whenever` in the card description (`StrengthEditorView.tsx:60`) | fix: StrengthEditorView.tsx:60 | equivalent: the scanner's `\bwhen\s` alternative matches the English word in prose, not a branch — rephrasing keeps 71/71 green and changes no behaviour |
| E54 | `exercises.length > 0 &&` → `<= 0` around the list (`StrengthEditorView.tsx:62`) | fix: StrengthEditorView.tsx:62 | caught: 3 red — `Unable to find … Exercise (1)`, the rows never render |
| E55 | `exercises.length === 0 &&` → `!== 0` on the empty-state paragraph (`StrengthEditorView.tsx:79`), ran both suites | fix: StrengthEditorView.tsx:79 | escaped: 84/84 green — the copy renders beside a populated list and vanishes on the empty fixture, and no test reads it either way |
| E56 | dropped `?? matchStrengthPath(bare, strengthCount)` from the 400-key chain (`form.ts:153`) | fix: form.ts:153 | caught: the strength-400 test red — `strength.exercises[0].maxReps` falls into `others`, the named input loses its description |
| E57 | `error !== undefined &&` → `===` around the error paragraph (`StrengthEditorView.tsx:47`) | fix: StrengthEditorView.tsx:47 | caught: the strength-400 test red — the error paragraph never renders, so the describedby dangles |

### Findings
1. The client-side strength-error path is unpinned: `SettingsPage.tsx:148`'s `|| "errors" in parsedStrength` disjunct
   and `:153`'s spread both survive removal with 71/71 green (E45, E46), because no test clicks Add exercise — the
   blank-name row it creates is an error (`strength.test.ts` refuses-a-blank-name) but never reaches the guard in a
   render. — `npx vitest run src/settings/SettingsPage.test.tsx` with either line mutated stays green. — smallest fix:
   one test in `SettingsPage.test.tsx`: click Add exercise, click Save, assert the new row's Exercise input shows the
   blank-name error and no PUT fires (pins both lines).
2. `StrengthEditorView.tsx:34`'s step disjunct is unpinned (E49): minReps flips to step "any" with 71/71 green. —
   smallest fix: assert `toHaveAttribute("step", "1")` on Max reps (1) and `"any"` on Increment kg in the strength
   describe, as SettingsPage.test.tsx:130-141 already does for throttle fields.
3. `StrengthEditorView.tsx:40`'s classes are unpinned (E51): error inputs lose border-bad and number inputs lose
   tabular-nums, both green. — smallest fix: `toHaveClass("border-bad")` on Max reps (1) in the strength-400 test,
   mirroring RoutesEditorView.test.tsx:61.
4. `StrengthEditorView.tsx:79`'s empty-state copy is unpinned (E55): it renders beside a populated list and disappears
   on the empty fixture, 84/84 green. — smallest fix: assert the "No exercise has a rep range yet" text in
   SettingsFormView.test.tsx (its fixture has `strength: []`) and its absence in the strength describe.

### Outside the change
none

### Done-when
- Decisions D1–D2 followed — met: unchanged since round 1 (D1 Option A editor on /settings, D2 Option A +2 pinned by
  E3).
- Settings storage & validation — met: unchanged since round 1 (migration, DTO, 56 validator tests, E16–E22).
- Warm-up rule & advisor logic — met: unchanged since round 1 (E1–E3, E8–E15).
- On-read FIT decoding in API — met: unchanged since round 2 (E6, E7) and round 3 (E23–E27).
- SPA & wire contract — met: the PUT-body, 400-mapping and invalidation halves stay pinned (SettingsPage.test.tsx
  1228/1242/1254; E56 pins the strength 400 key mapping); round 1's read holds.
- Red-first tests — NOT met: 9 of the 15 render-side branches are pinned by real reds (E43, E44, E47, E48, E50, E52,
  E54, E56, E57) and 1 is prose (E53), but 5 added branches ship with no failing test: `SettingsPage.tsx:148,153` and
  `StrengthEditorView.tsx:34,40,79` (Findings 1–4).
- Falsifier experiment (scratch worktree only) — met: E43–E57 ran in
  `/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.62` from e203f0b7; `<tree>` untouched, worktree removed
  after.
- Visual — met: no PNG changed since round 1; the 8 baselines keep their round-1 `right` judgements.
- `make check` then `make check-task` green — pending: main's gates after the fixes and `make land`.

### Observations
none

### Not reviewed
- ClientApp suites beyond SettingsPage.test.tsx / SettingsFormView.test.tsx, Playwright visuals,
  `ApiGoldenSnapshotTests` and `make check` — unchanged exclusions from rounds 1–3; round 4 mutated render-side lines
  only.
- `SettingsPageRouteError.test.tsx`: renders the page-error state, which none of the 15 lines sit in.

## Round 5 — 504ad1ed (re-check of round 4)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran round 4's five escapes against the tests-only fix (`e203f0b7..504ad1ed`, +23 lines across
`SettingsPage.test.tsx` and `SettingsFormView.test.tsx`) in a fresh scratch worktree from 504ad1ed with node_modules
APFS-cloned from main's; the unmutated control is 86/86 green and every mutated run reddened exactly its named test
(1 failed, 71 or 13 skipped — never "no tests ran"). I expected all five sites to go red; all seven mutation runs
did: the two `:34` disjuncts and the two `:40` ternaries each flip a different new assertion, and `:79`'s flip
reddens both the SettingsFormView presence test and the save test's absence assertion. Round 4's class-`tests`
NO-GO resolves — every branch this task added is pinned by a real red.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E58 | dropped `|| "errors" in parsedStrength` from the submit guard (`SettingsPage.tsx:148`), ran the new blank-row test | fix: SettingsPage.tsx:148 | caught: `refuses a blank exercise row…` red — submit runs past the guard and the blank-row state is lost, `Unable to find a label with the text of: Exercise (2)` |
| E59 | dropped the parsedStrength spread from the setErrors merge (`SettingsPage.tsx:153`), same test | fix: SettingsPage.tsx:153 | caught: same test red — `Expected element to have accessible description` with nothing received, the blank row shows no Required |
| E60 | flipped `name !== "minReps"` to `name === "minReps"` in the step condition (`StrengthEditorView.tsx:34`), ran `saves the edited rep ranges…` | fix: StrengthEditorView.tsx:34 | caught: the save test red — `toHaveAttribute("step", "any")` receives `step="1"` on Increment kg (1) |
| E61 | flipped `name !== "maxReps"` to `name === "maxReps"` (`StrengthEditorView.tsx:34`), same test | fix: StrengthEditorView.tsx:34 | caught: the save test red — `toHaveAttribute("step", "1")` receives `step="any"` on Max reps (1), line 1233 |
| E62 | flipped the tabular-nums ternary (`StrengthEditorView.tsx:40`), ran the save test | fix: StrengthEditorView.tsx:40 | caught: the save test red — `toHaveClass("tabular-nums")` fails on Max reps (1), line 1235 |
| E63 | flipped the border ternary (`StrengthEditorView.tsx:40`), ran `shows a strength 400…` | fix: StrengthEditorView.tsx:40 | caught: the 400 test red — `toHaveClass("border-bad")` fails on the errored Max reps (1), line 1270 |
| E64 | `exercises.length === 0 &&` to `!== 0` (`StrengthEditorView.tsx:79`), ran both catchers | fix: StrengthEditorView.tsx:79 | caught: twice — `hints at the rep-range absence…` red (`Unable to find an element with the text: /No exercise has a rep range yet/`) and the save test's `not.toBeInTheDocument()` red |

### Findings
none

### Outside the change
none

### Done-when
- Decisions D1–D2 followed — met: unchanged since round 1 (D1 Option A editor on /settings, D2 Option A +2 pinned by
  E3).
- Settings storage & validation — met: unchanged since round 1 (migration, DTO, 56 validator tests, E16–E22).
- Warm-up rule & advisor logic — met: unchanged since round 1 (E1–E3, E8–E15).
- On-read FIT decoding in API — met: unchanged since round 2 (E6, E7) and round 3 (E23–E27).
- SPA & wire contract — met: unchanged since round 4 (PUT-body, 400-mapping and invalidation halves pinned, E56).
- Red-first tests — met: all five round-4 escapes redden their pinning test (E58–E64); the fix commit is tests-only
  (+23, the two settings test files) and adds no production branch, so every branch the task added is now pinned.
- Falsifier experiment (scratch worktree only) — met: E58–E64 ran in
  `/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.62` from 504ad1ed; `<tree>` untouched, worktree removed
  after.
- Visual — met: no PNG changed since round 1; the 8 baselines keep their round-1 `right` judgements.
- `make check` then `make check-task` green — pending: main's gates after this round and `make land`.

### Observations
none

### Not reviewed
- ClientApp suites beyond SettingsPage.test.tsx / SettingsFormView.test.tsx, Playwright visuals,
  `ApiGoldenSnapshotTests` and `make check` — unchanged exclusions from rounds 1–4; round 5 re-ran the five round-4
  escape mutations only.
- `SettingsPageRouteError.test.tsx`: renders the page-error state, which none of the pinned lines sit in.
