# M4.86 — falsifier

## Round 1 — cce601aa (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I mutated every branch the diff adds to `python_test_findings`/`python_test_names` (in
`worktrees/falsify-M4.86`, each restored) and probed the refusal against real unittest; I expected the two
`test_m4_86_…` tests to catch every neuter and every synthetic brief to be judged as unittest judges it; the
mutations were all caught, but two probes escaped: `-k` patterns matching only `helpers.py`/`fitdata.py` names pass
although real unittest exits 5 `NO TESTS RAN`, and a "new test" line exempts any pattern that is a substring of it.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Probe (unmutated): synthetic briefs `-k RepoCase`, `-k helpers`, `-k fitdata`, `-k RepoCas`; real `.venv/bin/python -m unittest discover -s tools/tests -k RepoCase` → `NO TESTS RAN`, exit 5 for all | fix: tools/check.py:700 | escaped: no finding for any — `python_test_names` counts stems and classes of every tracked `tools/tests/*.py`, not only discoverable `test*.py` modules |
| E2 | Delete the dotted-form finding (`if not dead:` + append), run `-k test_m4_86_a_dotted` | fix: tools/check.py:765 | caught: `AssertionError: 0 != 1` at test_review_rules.py:242 |
| E3 | Delete the `-k` finding, run `-k test_m4_86_a_k_pattern` | fix: tools/check.py:789 | caught: `IndexError: list index out of range` at test_review_rules.py:259 |
| E4 | Make the substring match case-insensitive (`pattern.lower() in n.lower()`), run the `-k` test | Done-when 6 | caught: the mis-case `demotests` assertion (test_review_rules.py:261) fails — case-sensitivity is the contract, so the selects-nothing test does NOT still hold; the claim names this reason |
| E5 | `git checkout --detach cab86d24` (new tests over BASE's check.py), run `-k test_m4_86`, back to cce601aa | Done-when 2 | caught: both red — FAIL `0 != 1` and ERROR IndexError |
| E6 | Probe (unmutated): `-k OldTest` plus the line "A new test `ScratchPathTest` replaces OldTest."; plain `-k OldTest` is refused | fix: tools/check.py:789 | escaped: exempted — the marker is same-line substring, not "the same identifier appears … as a new test" |
| E7 | `brief_fact_findings` on M4.86, M4.84, M4.87 (lane tree) and M4.85 (main working tree, uncommitted reword) | Done-when 5 | caught: no findings for any of the four |
| E8 | `.venv/bin/python -m unittest discover -s tools/tests -k test_m4_86` at cce601aa in the scratch worktree | Done-when 1 | caught: `Ran 2 tests … OK`, exit 0 |
| E9 | Synthetic brief: dotted `python -m unittest tools.tests.test_arg` → 1 finding naming `discover -s tools/tests -k <Name>`; `-k LanePathTest` → none; real `-k LanePathTest` → `Ran 1 test … OK` | Done-when 1 | caught: exactly as promised |
| E10 | Print `PY_DEAD.search(paragraph)` for the M4.86 brief's own dotted quotes | Done-when 1 | caught: exempt by "dies" (Diagnosis) and the Failing example's exit-5 phrase — the right reasons |
| E11 | Mutate guards 773 (`except` → `ZeroDivisionError`), 778, 781, 784 (`if` → `if False`), probe: unterminated quote, `-k <Name>`, `-s src/Other -k Foo`, `-k 'test_review*'` | fix: tools/check.py:773 | caught: each misbehaves (ValueError crash, false finding ×3) where the original returns [] |
| E12 | Same for 778 (`IndexError` on dangling `-k`, false finding on `<Name>`) | fix: tools/check.py:778 | caught: as in E11, original [] |
| E13 | Same for 781 and 784 (`-s` elsewhere and glob false findings; `-k 'test_review*'` is [] unmutated) | fix: tools/check.py:781-784 | caught: original [] , mutant false finding |
| E14 | Mutate 769 and 775 (`if` → `if False`), probe `pytest -k Foo`, `make test-py` | fix: tools/check.py:769 | caught: ValueError crash on every case (the brief's own `Searched:` span reaches the `-k` path); original [] |
| E15 | Same as E14 for 775 | fix: tools/check.py:775 | caught: as E14 |
| E16 | Mutate the 761 guard (`"." not in token or placeholder` → `if False`), run both tests | fix: tools/check.py:761 | caught: both red — placeholder tokens flagged (test_review_rules.py:251) and dotless `discover` flagged (test_review_rules.py:259) |
| E17 | Read 763 `if dead is None:` — `PY_DEAD.search` is pure, recomputation idempotent | fix: tools/check.py:763 | equivalent: no observable behaviour change either way |
| E18 | Read 787 `else:` (substring path) — E1/E4/E6 probes all run through it | fix: tools/check.py:787 | caught: E4 mutation of its body goes red; E1 shows the name set it searches is too wide |
### Findings
1. A `-k` that selects nothing still passes when it matches only a non-test module's name: `python_test_names`
   enumerates every tracked `tools/tests/*.py`, so `helpers`/`fitdata` stems and `helpers.py`'s `RepoCase` class
   count, yet real discovery (pattern `test*.py`) never loads them —
   `.venv/bin/python -m unittest discover -s tools/tests -k RepoCase` → `NO TESTS RAN` (exit 5) while
   `brief_fact_findings` on the same brief → `[]` (E1). This is the exact defect class the task exists to refuse
   (Goal: "refuses a brief whose Python test command can't run"); the Done-when's literal "in `tools/tests/*.py`"
   is what the code followed, so fix or Amendment. Smallest fix: `git ls-files -- 'tools/tests/test*.py'` in
   `python_test_names` (tools/check.py:700) plus one assertion that `-k RepoCase` is refused.
2. The new-test marker exempts any pattern that is a substring of a "new test"/"new class" line, not the identifier
   the line presents as new: `-k OldTest` + "A new test `ScratchPathTest` replaces OldTest." → no finding (E6),
   though the brief says "the same identifier appears elsewhere in the brief as a new test". Smallest fix: require
   the pattern to occur inside a backticked span of the marker line at tools/check.py:789.
3. Done-when 3 names the `## Failing example` section of SKILL.md; the rule was added to step 6 and that section
   (`.claude/skills/arg-brief/SKILL.md:74`) is unchanged (`git diff a1b2310f` shows no hunk there). Smallest fix:
   one line in that section (or an Amendment accepting step 6, where the content does live).
4. DECISIONS entry added as 78, but M4.85's open brief claims 78 for its own entry
   (`docs/features/briefs/M4.85.md:46` "gains entry 78") and M4.86's brief says "entry 79 (or the next free number
   after M4.85's 78)". The claim says the orchestrator assigned 78 — unverifiable here; as written the Done-when is
   not met and the two briefs will collide at land. Smallest fix: renumber the entry (and the cites in check.py
   comments and SKILL.md) to 79, or record the orchestrator's reassignment.
### Outside the change
none
### Done-when
- 1. `test_command_findings` reads Python unittest commands — NOT met: mechanism works (E8, E9, E10) but E1
  (helper-only `-k` passes although the command cannot run) and E6 (marker exempts the wrong identifier) leave the
  refusal incomplete.
- 2. `BriefFactsTest` `test_m4_86_…` red at Base, green after, five cases — met: E5 both red at cab86d24; E8 two
  tests ran OK at cce601aa; all five cases present in the two tests.
- 3. SKILL.md "Failing example" section — NOT met: content added to step 6; the named section is untouched (finding
  3).
- 4. DECISIONS entry 79 or next free after M4.85's 78 — NOT met as written: entry is 78, colliding with M4.85's
  cited number (finding 4).
- 5. The four open briefs pass — met: E7, no findings for M4.84/M4.85/M4.86/M4.87.
- 6. Falsifier experiments (delete dotted branch, delete `-k` lookup, case-insensitive) — met: E2, E3, E4 all red;
  the case-insensitive one does not still hold and the claim names why (the `demotests` assertion pins
  case-sensitivity).
- 7. `make check` then `make check-task` green — pending: check-task runs after the GO; `make check` claimed GREEN
  (with the two tests-fail-at-base INFO) and not redone here.
### Observations
The Scope/Contracts hold: the diff touches exactly the four Touch files, `tools/arg.py`, the Makefile and
`DOTNET_TEST` handling are untouched (`dotnet_test_findings` is a pure rename), and `save-brief` gains finding
lines only.
### Not reviewed
`make check` full run and `make check-task` (implementer's steps after the GO); the M4.84/M4.87 brief bodies
beyond the findings run.

## Round 2 — 5fcbc339 (re-check of round 1)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I re-ran round 1's two escapes as probes and as mutations of the new code in
`worktrees/falsify-M4.86`: the helper-module `-k` and the marker ride are both refused now and their new
assertions go red when the fixes are reverted, but mutating every branch of `marks_new_test` and the file glob
showed the class set of `python_test_names` still counts names that can never appear in a test id — a `-k`
selecting nothing passes — and the two-word phrase the M4.85 brief depends on is pinned by no test.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Probe (unmutated): `-k RepoCase`/`fitdata`/`RepoCas`/`helpers` synthetic briefs; real `discover -k RepoCase` → `NO TESTS RAN` exit 5; check refuses all four (round-1 E1 re-run) | Done-when 1 | caught: round-1 escape 1 fixed — helper modules are no ids |
| E2 | Probe: `-k OldTest` + "A new test `ScratchPathTest` replaces OldTest." → refused (round-1 E6 re-run) | Done-when 1 | caught: round-1 escape 2 fixed — the marker exempts only its own identifier |
| E3 | Revert the glob to `tools/tests/*.py` (`check.py:700`), run `-k test_m4_86` | fix: tools/check.py:700 | caught: red (exit 1) — the new `fitdata`/`RepoCase` assertions fail without the fix |
| E4 | Revert the call site to the same-line substring (`check.py:802`), run `-k test_m4_86` | fix: tools/check.py:802 | caught: red (exit 1) — the `OldTest` assertion fails; also the red-at-Base proof for the new assertions |
| E5 | Drop the two-word group `(?:\s+(?:tests?|class(?:es)?))*` (`check.py:604`), run `-k test_m4_86` and probe | fix: tools/check.py:604 | escaped: suite stays green (exit 0) while "A new test class `ScratchPathTest`" becomes a false finding, and M4.85's own brief (`docs/features/briefs/M4.85.md:38`) fails under the mutant |
| E6 | `continue` → `return False` at `check.py:724`, run `-k test_m4_86` | fix: tools/check.py:724 | equivalent: later phrase tails are suffixes of earlier ones, so a pattern absent from the first tail is absent from all — same result either way |
| E7 | Adjacency check → `if True` (`check.py:726`), run `-k test_m4_86` | fix: tools/check.py:726 | caught: red (exit 1) — the `OldTest` assertion fails without adjacency |
| E8 | `check.py:774` and `:778` → `if False` (round-1 E16/E2), run `-k test_m4_86` | fix: tools/check.py:774-778 | caught: both tests red — placeholder, dotless-discover and dying-quote assertions fail |
| E9 | `check.py:782`+`:788` → `if False`, `:786` except → `ZeroDivisionError` (E11/E14/E15); probe the M4.86 brief and an unterminated-quote span | fix: tools/check.py:782 | caught: ValueError crash on the brief's own `Searched:` span and on the quote; original runs clean |
| E10 | Same mutation set, `:786`+`:788` probes | fix: tools/check.py:786-788 | caught: unterminated quote crashes the mutant (except no longer matches); original returns [] |
| E11 | `check.py:791` → `if False` (E12); probe a dangling `-k` | fix: tools/check.py:791 | caught: IndexError where the original returns [] |
| E12 | `check.py:794`+`:797` → `if False` (E13); probe `-s src/Other -k Foo` and `-k 'test_review*'` | fix: tools/check.py:794-797 | caught: one false finding each; original [] |
| E13 | `check.py:801` → `.lower()` match (E4/E18 re-run), run `-k test_m4_86` | fix: tools/check.py:800-802 | caught: red (exit 1) — the mis-case `demotests` assertion fails; case-sensitivity stays pinned |
| E14 | Read `check.py:776` `if dead is None:` (E17 re-run) — `PY_DEAD.search`/`paragraph_at` are pure | fix: tools/check.py:776 | equivalent: recomputation is idempotent either way |
| E15 | Probe (unmutated): `-k Reply`/`GoldenCase`/`ArgCase` pass the check; real `discover -k Reply` and `-k GoldenCase` → `NO TESTS RAN` exit 5 | bug class: tools/check.py:704 | escaped: the class set still counts names no test id holds (see Missed earlier) |
| E16 | `brief_fact_findings` on M4.84/M4.86/M4.87 (lane) and M4.85 (main tree, uncommitted reword); `discover -k test_m4_86` → Ran 2 OK exit 0; `make check` | Done-when 5, Done-when 7 | caught: all four briefs [], the two tests run OK, `check: GREEN` exit 0 |
| E17 | `check.py:719` docstring "True when" → "True while" (the line reads as a branch only for its `when`), run `-k test_m4_86` | fix: tools/check.py:719 | equivalent: prose, no behaviour — suite green either way |
### Findings
1. The class set still counts names that can never appear in a test id: `python_test_names`
   (`tools/check.py:704-708`) takes every `class` in a `test*.py`, but `-k` matches substrings of the full ids
   `module.Class.method`, and a class yields an id only through its own test methods — base classes with no
   methods of their own (`ArgCase`, `GoldenCase`, `LanesCase`, `CtxCase`, `SamplesCase`, `GuardCase`,
   `FalsifierTest` …) and plain helpers (`Reply`, `tools/tests/test_review_facts.py:17`) yield none.
   `-k GoldenCase` and `-k Reply` → `NO TESTS RAN` exit 5 (shown in E15) while `brief_fact_findings` passes
   them: the exact defect class the task exists to refuse, one level down from round 1's file-set finding.
   The brief's literal "matches no `class` … name in `tools/tests/*.py`" is what the code follows (round 1 set
   the precedent: fix or Amendment); the fix's own DECISIONS principle ("helper modules beside the tests are no
   ids, discovery loads `test*.py` only") and the Known traps' test-id model are on the other side.
   Smallest fix: count a class only when it yields ids — a `def test_` in its body or an inherited one (ast, so
   the `RepoCase`-style bases resolve) — or record an Amendment accepting the literal.
2. The two-word phrase consumption (`tools/check.py:604`, `(?:\s+(?:tests?|class(?:es)?))*`) is unpinned and
   load-bearing: removed, the suite stays green while "A new test class `X`" is refused, and M4.85's brief —
   `docs/features/briefs/M4.85.md:38` "A new test class `CommitSubjectHookTest`" — fails `save-brief` under
   the mutant (E5). Smallest fix: one assertion in `test_m4_86_a_k_pattern_that_selects_nothing_is_refused`:
   "A new test class `ScratchPathTest`" → `[]`.
### Missed earlier
Finding 1: `tools/check.py:704-708` is unchanged since round 1 (round 1 E1 probed the file set only).
Command: `.venv/bin/python -m unittest discover -s tools/tests -k GoldenCase` → `NO TESTS RAN` exit 5, while
`check.python_test_findings` on the same `-k` → `[]` (E15). Class `work`, so the CODE verdict is NO-GO.
### Done-when
- 1. `test_command_findings` reads Python unittest commands — NOT met: the file-set and marker fixes hold
  (E1-E4) and every mutated branch behaves (E5-E14), but E15 leaves a `-k` selecting nothing passing.
- 2. `test_m4_86_…` red at Base, green after — met: E8/E13 red, E16 green; the new assertions bite on the
  round-1 mechanism (E3, E4) and round 1's E5 proved the suite red at Base.
- 3. SKILL.md "Failing example" section — met: the template line names the discovery form and
  "run before saving" (`.claude/skills/arg-brief/SKILL.md:75-76`); the paste rule is step 6 of the same skill,
  the spot round 1's smallest fix accepted.
- 4. DECISIONS entry — met: entry 78 records the rule and the M4.81 evidence, with "(M4.85's brief cites entry
  78; the number moved to 79 when M4.86 landed first.)" — the orchestrator's reassignment, round 1's option B.
- 5. The four open briefs pass — met: E16, all four `[]` (M4.85 with its uncommitted reword in the main tree).
- 6. Falsifier experiments — met: round 1's three re-run here and red (E8, E12, E13); the case-insensitive one
  still does not hold and the claim names why.
- 7. `make check` then `make check-task` green — pending: `make check` re-run GREEN exit 0 (E16); check-task
  runs after the GO.
### Observations
M4.85's reword to entry 79 is still uncommitted in the main tree (`git status` shows
`M docs/features/briefs/M4.85.md`); that is M4.85's own commit after this lands. The Scope holds: the diff
since BASE touches exactly the four Touch files, no image added.
### Not reviewed
Round 1's red-at-Base worktree run (E5) not re-run — E3/E4 prove the new assertions red on the round-1
mechanism instead; the M4.84/M4.87 brief bodies beyond the findings run.

## Round 3 — 273bdad1 (re-check of round 2)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I re-ran both round-2 findings as probes and as mutants of the new code in `worktrees/falsify-M4.86`
(each restored): the method-less-class fix holds against real unittest and its `BaseOnly` pin bites when the fix is
reverted, and the two-word phrase the M4.85 brief depends on is now pinned (round 2's mutant, once escaped, goes red);
mutating every branch the rewrite adds to `python_test_names` showed one corner where the code still counts a name no
test id holds — a module-level `def test_`, which discovery does not collect — the same false-accept class as round 2's
finding 1, latent because tools/tests defines none.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Probe (unmutated, lane): real `discover -k GoldenCase`/`-k Reply` → exit 5; check refuses the same `-k` (also `ArgCase`, `LanesCase`) and accepts `FalsifierTest`, `TodoTest`, `BriefFactsTest`, which run tests (round-2 E15 re-run) | Done-when 1 | caught: round-2 finding 1 closed — names no test id holds are refused, names it does are accepted |
| E2 | `checkout --detach bf6a8478` (tests commit, tools pre-fix), run `-k test_m4_86`, back to 273bdad1 | Done-when 2 | caught: `BaseOnly` assertion ERROR (IndexError — `-k BaseOnly` accepted pre-fix); `BrandNewTests` green pre-fix, the pin it claims to be |
| E3 | `check.py:720` → `if True` (every class runs — round-2's defect restored) | fix: tools/check.py:720 | caught: `BaseOnly` assertion red (no finding for `-k BaseOnly`) |
| E4 | Drop the two-word group at `check.py:604` (round-2 E5's mutant) | fix: tools/check.py:604 | caught: `BrandNewTests` assertion red — round 2's unpinned phrase is pinned |
| E5 | `check.py:713` `elif` → `elif False` | fix: tools/check.py:713 | caught: every class id vanishes (probe: `Base`/`Sub`/`AsyncC` refused though discovery runs them) |
| E6 | `check.py:715` `startswith("test_")` → `startswith("")` | fix: tools/check.py:715 | caught: `BaseOnly` assertion red; probe `-k Helper` accepted (a plain method counted as a test) |
| E7 | `check.py:715` drop `ast.AsyncFunctionDef` from the isinstance tuple | fix: tools/check.py:715 | caught: async class ids vanish in the probe; real 3.15.3 runs an `async def test_` (probe: ok), so the original is right |
| E8 | `check.py:711` module-level `def test_` branch → `if False` | fix: tools/check.py:711 | escaped: suite green (tools/tests defines no module-level test function); probe: dropping it refuses `-k test_module_level`, which real discovery also never runs (Ran 3, the function absent) — the original accepts a name no test id holds, the reverse of E3's direction (finding 1) |
| E9 | `check.py:720` `tests` → `False` | fix: tools/check.py:720 | caught: `DemoTests` assertion red (own-test classes lose their ids) |
| E10 | `check.py:720` `any(b in running ...)` → `False` | fix: tools/check.py:720 | caught: probe `-k Sub` refused though discovery runs `Sub`'s inherited test (verified); cross-file bases stay out of the set by design — unreachable, no helper class defines a test (`grep -n "def test_" tools/tests/helpers.py` empty) |
| E11 | Read `check.py:720` `name not in running` — `running.add` is idempotent, the loop is range-bounded | fix: tools/check.py:720 | equivalent: the resolved set is identical either way |
| E12 | `check.py:707` `except SyntaxError` → `except ZeroDivisionError` | fix: tools/check.py:707 | caught: mutant crashes (SyntaxError propagates) on a broken `test*.py`; original skips the file (stem only) |
| E13 | `check.py:739` `if i < 0` → `if False` | fix: tools/check.py:739 | caught: "A new test  ." + `-k Q` exempts Q in the mutant (empty word-char tail); original refuses Q |
| E14 | `check.py:741` adjacency → `if True` (round-1 E6's escape) | fix: tools/check.py:741 | caught: OldTest rides the phrase; the assertion is red — the round-1 fix still pinned |
| E15 | `check.py:789`, `check.py:793`, `check.py:803` → `if False`, one run | fix: tools/check.py:789-793 | caught: dotted test `0 != 1` (793) and `-k` test ValueError (803); 789 alone: placeholder tokens and a dotless `discover` flagged (both assertions red) |
| E16 | `check.py:806` → `if False` | fix: tools/check.py:806 | caught: dangling `-k` crashes the mutant (IndexError); original `[]` |
| E17 | `check.py:809` → `if False` | fix: tools/check.py:809 | caught: clean `-s src/Other -k Foo` gains a false finding; original `[]` |
| E18 | `check.py:812` → `if True` (every pattern through fnmatch) | fix: tools/check.py:812 | caught: probe `-k broken` (matches only inside the stem) gains a false finding; original `[]`; the suite is green (its patterns are all full names) |
| E19 | `check.py:816` → case-insensitive substring (round-1 E4 re-run) | fix: tools/check.py:815-816 | caught: the `demotests` assertion red — case-sensitivity stays pinned (Done-when 6) |
| E20 | `check.py:817` → `if False` | fix: tools/check.py:817 | caught: the selects-nothing assertion red |
| E21 | Read `check.py:734` and `check.py:791` (not mutated) | fix: tools/check.py:734 | equivalent: 734 is docstring prose ("when"); 791 recomputes pure `PY_DEAD.search`/`paragraph_at`, idempotent (rounds 1 E17, 2 E14) |
| E22 | Done-when re-runs at 273bdad1: `discover -s tools/tests -k test_m4_86` (lane); `brief_fact_findings` M4.84/M4.86/M4.87 (lane) + M4.85 (main tree, uncommitted reword); `make check` (lane) | Done-when 1, 2, 5, 7 | caught: `Ran 2 tests … OK` exit 0; all four `[]`; `check: GREEN` exit 0 |
### Findings
1. A module-level `def test_` is counted as a test id although discovery never collects one
   (`tools/check.py:711`): the check accepts `-k <func>` for such a function while the same command exits 5 —
   the false-accept class of round 2's finding 1, one level down (E8). Latent: `git grep -n "^def test_"` is empty
   under `tools/tests/` today, and the brief's literal "no `class` and no `def test_` name" sanctions the
   count; the task's own DECISIONS 78 principle ("a name no test id holds is no match") and the Goal are against it.
   Smallest fix: drop the module-level branch (one line, plus the docstring's "each module-level `def test_`") or
   record an Amendment accepting the literal — and pin the corner either way.
### Done-when
- 1. `test_command_findings` reads Python unittest commands — NOT met: every branch of the rewrite behaves (E3-E12,
  E14-E20) and both round-2 findings are fixed and pinned (E1, E3, E4), but E8 leaves a `-k` selecting nothing
  passing, the exact defect class the task refuses (fix or Amendment).
- 2. `test_m4_86_…` red at Base, green after — met: E2 red at bf6a8478 (and round 1 E5 red at Base); E22 green at
  HEAD; the `BrandNewTests` pin is green before the fix and red under E4, as the claim states.
- 3. SKILL.md "Failing example" section — met: round 2 (unchanged since; no hunk in `5fcbc339..HEAD`).
- 4. DECISIONS entry — met: entry 78 records the rule, and 273bdad1 extends it with the method-less-class rule the
  fix implements (`docs/features/DECISIONS.md:940`).
- 5. The four open briefs pass — met: E22, all four `[]` (M4.85 with its uncommitted reword in the main tree).
- 6. Falsifier experiments — met: round 1's three re-run and red (E14, E15, E19); the case-insensitive one still does
  not hold and the claim names why.
- 7. `make check` then `make check-task` green — pending: `make check` re-run GREEN exit 0 after 273bdad1 (E22);
  check-task runs after the GO.
### Outside the change
none
### Observations
M4.85's reword to entry 79 is still uncommitted in the main tree (round 2's note; M4.85's own commit after this
lands). The Scope holds: `5fcbc339..HEAD` touches `tools/check.py`, `tools/tests/test_review_rules.py` and
`docs/features/DECISIONS.md`, all Touch files; no image added.
### Not reviewed
`check.py:797`/`check.py:801` are unchanged since round 2 (no hunk in `5fcbc339..HEAD`; rounds 1-2 rows stand);
the `make check` INFO lines (GREEN, not inspected); the M4.84/M4.87 brief bodies beyond the findings run.

## Round 4 — 5bf65e4f (re-check of round 3)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I re-added the branch 21ea9dc1 removed and ran the suite in `worktrees/falsify-M4.86` (red, the new
`test_loose` pin bites — round 3's E8 reversed), disabled the surviving ClassDef branch (red), proved the tests
commit red at bff045c8, and probed real 3.15.3 against the check on every corner the fix claims to cover: the fix
holds for module-level functions and nested classes, but a synthetic package showed the fixpoint still counts a
class with test methods that discovery never loads — `-k Fake`/`-k Mixin` accepted, real exits 5 — the same
false-accept class, latent in tools/tests as round 3's was.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Probe (unmutated, temp package, 3.15.3): `-k test_loose` → `NO TESTS RAN` exit 5; `-k Real` → OK | fix: tools/check.py:711 | caught: the fix's premise is real — discovery collects no module-level function, as the claim and the new DECISIONS text say |
| E2 | Re-add the removed module-level branch at `check.py:710` (`FunctionDef` → `names.add(stem + "." + name)`, `elif ClassDef`), run `-k test_m4_86`, restore | fix: tools/check.py:711 | caught: exit 1, the selects-nothing test ERRORs — `-k test_loose` accepted again; the new assertion pins the fix (round 3's E8 in the fixed direction) |
| E3 | `check.py:711` `if` → `if False` (every class id vanishes), run `-k test_m4_86`, restore | fix: tools/check.py:711 | caught: exit 1 — the selects-nothing assertion red; the branch the diff rewrites is mutated |
| E4 | `checkout --detach bff045c8` (tests, tools pre-fix), run `-k test_m4_86`, back to 5bf65e4f | Done-when 2 | caught: ERROR on the selects-nothing test (`-k test_loose` accepted pre-fix) — red-first proven |
| E5 | Probe (unmutated): temp repo with `def test_loose`, `class Mixin`/`Fake(Mixin)` holding test methods, and every top-level class of the lane's `tools/tests/test*.py` (30 of test_arg.py against real discovery; the rest by corrected static scan, cross-file bases resolved) | bug class: tools/check.py:715-723 | escaped: `-k Mixin`, `-k Fake`, `-k test_mix` accepted while real exits 5 (finding 1); the lane is clean today — the only anchorless top-level classes are `FitBuilder` (fitdata.py, not `test*.py`) and `Reply` (no test methods, not running) |
| E6 | Probe: nested `class Outer(unittest.TestCase)` with nested `Inner`, `-k Inner`/`-k Outer`/`-k test_inner`; dotted `-k Sub.test_real` (matches only an inherited method's id) | bug class: tools/check.py:710 | caught: check refuses all three nested patterns and real exits 5 for all — consistent; `Sub.test_real` refused though real runs it — literal-compliant (no bare `class`/`def test_` name matches), the gate stays conservative like its dotnet half |
| E7 | `git diff 273bdad1..HEAD -- tools/check.py` grep for `PY_NEW_TEST`/`marks_new_test` → 0 hunks; diff stat: 3 files, no image | fix: tools/check.py:730-741 | equivalent: no marker code touched — no new exemption rides; rounds 1-3's marker rows (3 E13/E14, 1 E6, 2 E7) stand |
| E8 | Round 3's defect probes re-run inside E5's systematic: `ArgCase`, `GoldenCase`, `LanesCase` | Done-when 1 | caught: check refuses all three, real exits 5 — rounds 2-3's fixes hold at HEAD |
| E9 | Done-when re-runs at 5bf65e4f (lane): `discover -s tools/tests -k test_m4_86`; `brief_fact_findings` M4.84 T1/M4.86 T2/M4.87 T1 (lane) and M4.85 T2 (main, reword committed as 70900e90); `make check` (lane) | Done-when 1, 5, 7 | caught: `Ran 2 tests … OK` exit 0; all four briefs `[]`; `check: GREEN` exit 0 |
| E10 | `git grep "^def test_" -- tools/tests/` → empty; anchorless scan over `tools/tests/*.py` | Done-when 1 | caught: the removed branch was latent as claimed — and no anchorless running class exists in tools/tests today, so finding 1 is latent the same way |
| E11 | Read the docstring rewrite (`check.py:696-699`) and 5bf65e4f's DECISIONS text against E1's measurement | fix: tools/check.py:696-699 | equivalent: prose; "discovery collects no module-level function (3.15.3: `-k` on it exits 5)" matches E1 — but the entry's "a class no test id holds (a base class, a fake: `-k` on it exits 5) … is no match" is what finding 1's code contradicts |
| E12 | Split 1 of a combined mutant (round 3 E15's precedent), each mutation re-applied at current numbering: `check.py:718` `any(b in running ...)` → `False` (round 3 E10), run `-k test_m4_86`, probe `-k Sub` on the temp repo | bug class: tools/check.py:718 | caught: suite red — `DemoTests` assertion FAILs (test_review_rules.py:268); probe refuses `-k Sub` although discovery runs Sub's inherited test (real exit 0) |
| E13 | Read `check.py:732`, `marks_new_test`'s docstring, rewritten earlier in the task | fix: tools/check.py:732 | equivalent: prose, no behaviour either way (rounds 2 E17 and 3 E21, same kind of line) |
| E14 | `check.py:737` `if i < 0` → `if False` (round 3 E13), probe `-k Q` + "A new test class X." | fix: tools/check.py:737 | caught: mutant exempts Q (empty word-char tail at `i = -1`), original refuses Q |
| E15 | `check.py:799` `except ValueError` → `except ZeroDivisionError` (round 2 E9), probe an unterminated-quote span | fix: tools/check.py:799 | caught: mutant crashes ValueError, original returns [] |
| E16 | `check.py:804` → `if False` (round 3 E16), probe a dangling `-k` | fix: tools/check.py:804 | caught: mutant IndexError, original [] |
| E17 | `check.py:807` → `if False` (round 3 E17), probe `-s src/Other -k NoSuchThing` | fix: tools/check.py:807 | caught: mutant false finding, original [] |
| E18 | `check.py:810` → `if True` (round 3 E18), probe `-k test_che`, a substring of the stem `test_check`, no glob | fix: tools/check.py:810 | caught: mutant false finding via fnmatch, original [] through the substring hit |
| E19 | Split 2, after restoring 718/810: `check.py:813-814` substring → case-insensitive (round 3 E19), run `-k test_m4_86`, probe `-k brieffactstest` | fix: tools/check.py:813 | caught: suite red — `demotests` assertion IndexError (test_review_rules.py:266); probe loses the refusal, case-sensitivity stays pinned (Done-when 6) |
Rows E12-E19 ran as combined mutants, split where one mutation masked another: split 1 carried all eight hunks — its
suite red was 718's (DemoTests) and 810's `if True` made 813's `else` unreachable, so 718 and 810 were restored
(split 3 re-probed 810 alone, above); split 2 re-probed 737/799/804/807/813 and the suite. Each misbehaviour above
is attributable to its single line; `git restore` between splits, tree clean.
### Findings
1. The fixpoint still counts a class whose test methods discovery never loads (`tools/check.py:715-723`, unchanged
   since bf6a8478): a non-`TestCase` class with `def test_` methods (or one inheriting such) is running, so
   `python_test_findings` accepts `-k <class>` and `-k <method>` while real 3.15.3 exits 5 — `python_test_findings`
   returns `[]` for `-k Fake` on a repo whose `tools/tests/test_x.py` holds `class Fake:` with `def test_a`, and
   `unittest discover -s tools/tests -k Fake` on it exits 5 (E5). The false-accept class rounds 1-3 each fixed one
   level of, and the DECISIONS 78 text this commit extends ("a class no test id holds (a base class, a fake: `-k`
   on it exits 5) … is no match") is exactly what it contradicts; the code's own docstring ("each class that
   actually runs") with it. Latent: tools/tests holds no such class today (E10), as round 3's was. Smallest fix:
   anchor `running` on a `unittest.TestCase` base — a class runs when its base chain (same file plus helpers)
   reaches `unittest.TestCase`, collecting `def test_` names through that chain so `Real(Mixin, unittest.TestCase)`
   keeps `-k test_mix` — or record an Amendment accepting the brief's literal ("matches no `class` … name") and
   reword DECISIONS 78's fake clause to match.
### Missed earlier
Finding 1: `tools/check.py:715-723` has no hunk in `273bdad1..HEAD` (the diff touches the docstring and the
module-level branch only); rounds 1-3 probed the file set, the marker, the class-runs fix and the module-level
corner but not a class that is not a `TestCase` at all. Class `work`, so the CODE verdict is NO-GO.
### Done-when
- 1. `test_command_findings` reads Python unittest commands — NOT met: every clause the brief names works (dotted
  refused E8/round 3; selects-nothing refused for real selects-nothing names E1/E8/E9; real tests accepted E9;
  module-level and nested corners now right E1/E6) and every branch the diff changes is mutated (E2, E3), but E5
  leaves a `-k` selecting nothing passing, the exact defect class the task refuses (fix or Amendment).
- 2. `test_m4_86_…` red at Base, green after — met: E4 red at bff045c8 (the new assertion), E2 red under the
  restored defect branch, green at HEAD (E9, `Ran 2 … OK`).
- 3. SKILL.md "Failing example" section — met: rounds 2-3; no hunk in `273bdad1..HEAD` touches it (E7).
- 4. DECISIONS entry — met: 5bf65e4f extends entry 78 with the module-level rule and its 3.15.3 evidence, which
  E1 reproduces (exit 5); the entry's fake clause is finding 1's subject, not a numbering defect.
- 5. The four open briefs pass — met: E9, all four `[]` at their real tiers (M4.85 in main with the reword
  committed as 70900e90).
- 6. Falsifier experiments — met: round 3's three (dotted branch, `-k` lookup, case-insensitive) target lines
  `check.py:789-820`, no hunk in `273bdad1..HEAD` (E7); round 3's E15/E19/E20 rows stand, re-probed via E8/E9.
- 7. `make check` then `make check-task` green — pending: `make check` re-run GREEN exit 0 at 5bf65e4f (E9);
  check-task runs after the GO.
### Outside the change
none
### Observations
The Scope holds: `273bdad1..HEAD` touches exactly three Touch files (`tools/check.py`,
`tools/tests/test_review_rules.py`, `docs/features/DECISIONS.md`), no image added, and the diff contains no hunk in
the new-test marker or the dotnet half.
### Not reviewed
The empirical lane probe timed out at 240 s after test_arg.py's first 30 classes; the remainder is covered by the
corrected static scan in E5 (zero anchorless running classes), not by further real runs. The M4.84/M4.87 brief
bodies beyond the findings run.

## Round 5 — d95f459c (first pass, reopened run)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I ran the brief's three required mutations in `worktrees/falsify-M4.86` (each restored) — drop the
`*<p>*` wrapping (5 red), count `_FailedTest` as selected (1 red, the d95f459c pin), detach at 1d2be26a for the
static scan (3 red incl. the non-`TestCase` test) — mutated every branch the loader rewrite adds (all red), and probed
the loader against real 3.15.3 discovery on the corner list the brief names: the loader agrees wherever it judges
(canonical, glob, `-s=`, `--start-directory=`, case, PYTHONPATH poison, broken-import dedup all match), but the
`-s` variants probe escaped: `-s tools/tests/` and a bare `discover -k` pass the check while the real command exits 5.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `discover -s tools/tests -k test_m4_86` and the literal `-k test_m4_8` at d95f459c | Done-when 5 | caught: `Ran 7 tests … OK` exit 0 both |
| E2 | PY_LOADER wrapping off (`[pattern if "*" in pattern else "*%s*" % pattern]` → `[pattern]`, check.py:632), run `-k test_m4_86`, restore | Done-when 2, fix: tools/check.py:632 | caught: 5 red (selects-nothing, Fake, Mixin, module-level, nested) — the claim's table row reproduced |
| E3 | count `_FailedTest` as selected (`sum(1 for t in suite if "_FailedTest" not in t.id())` → `sum(1 for t in suite)`, check.py:639), run, restore | Done-when 3, fix: tools/check.py:639 | caught: 1 red — `loader_a_module_that_fails_to_import`, the d95f459c pin bites |
| E4 | `git checkout --detach 1d2be26a` (tests over the carried static scan), run `-k test_m4_86`, back to d95f459c | Done-when 2 | caught: 3 ERROR — non-`TestCase`, Mixin, import: the brief's "static scan back → non-TestCase test goes red" |
| E5 | at a116121f: `hasattr(check, "python_test_findings")` → False; claim quotes make check "7 new Python tests fail at BASE, 0 waived" | Done-when 4 | caught: red-at-Base by construction — the function under test does not exist at BASE |
| E6 | `timeout=60` → `timeout=0.001` (check.py:739), run, restore | fix: tools/check.py:739-741, check.py:849 | caught: 6 red (every probe-using test; the dotted test stays green — no probe), one error finding, no crash: the timeout and `if error:` paths work |
| E7 | combined: `elif fields[0] == "broken"` → `elif False` (check.py:750) + `not counts.get(pattern)` → `pattern not in counts` (check.py:856), run, restore | fix: tools/check.py:856 | caught: 6 ERROR — a count-0 pattern present in counts passes, so every expect-finding assertion IndexErrors; the elif split below (E10) |
| E8 | probe (unmutated): `os.environ["PYTHONPATH"]="/nonexistent-poison"` around `python_test_findings` on a temp repo | bug class: tools/check.py:736 | caught: good pattern passes, bad one FINDING — the child drops PYTHONPATH, the brief's trap handled |
| E9 | probe (unmutated): `python_test_findings` on a repo with no tools/tests | fix: tools/check.py:742-744 | caught: one finding "`-k` check: unittest's loader failed in tools/tests: ImportError: Start director…", no crash — the returncode branch |
| E10 | `elif fields[0] == "broken"` → `elif False` alone, run, restore | fix: tools/check.py:750 | caught: 1 ERROR — the import test alone; the broken-finding loop and text pinned |
| E11 | flatten recursion off (`yield from flatten(test)` → `yield test`, check.py:615-616), run, restore | fix: tools/check.py:615-616 | caught: 6 FAIL — undiscovered per-module suites crash the child (`TestSuite` has no `.id()`), error finding everywhere |
| E12 | `if keeps:` → `if False` (check.py:847), run, restore | fix: tools/check.py:847 | caught: 6 ERROR — the probe gate is pinned |
| E13 | module_of ternary mutant (`return first`) + probe of the 3.15 errors shape: entries are `str`, first line `Failed to import test module: <name>` | fix: tools/check.py:623-626 | caught: the rsplit arm yields the bare module (the import test's `test_corner.py` pin); the else arm is unreachable on 3.15 and the tuple arm dead (str entries probed) — forcing the whole-line path keeps the suite green with a verbose but still-naming finding: cosmetic, no defect |
| E14 | probe (unmutated): two `-k` patterns over a repo with one broken module | fix: tools/check.py:636 | caught: exactly 1 broken finding + 1 selects-nothing — the `seen` dedup holds |
| E15 | agreement battery (unmutated, temp repo, 10 command variants vs real `unittest discover`): canonical good/bad, glob `-k Demo*`/`-k NoSuch*`, no `-s`, `--start-directory=`, `-s=`, multi-`-k` both orders | Done-when 6 | caught: every judged pattern agrees — glob included (stdlib `_convert_select_pattern`, unittest/main.py:50-53, is the same conditional wrap, verified in 3.15.3 source: `-k Demo*` FINDING, real exit 5); multi-`-k` only over-refuses (`-k Bad -k Good` refused, real exits 0) and never passes an exit-5 command — conservative, round 4 E6's precedent |
| E16 | `-s` variants probe (unmutated): `-s tools/tests/ -k NoSuchThingXyz`; bare `discover -k DemoTests` (no `-s`), each vs real discovery | Done-when 6, fix: tools/check.py:771 | escaped: check passes both while the real commands exit 5 — see finding 1 |
| E17 | carry-over honesty: `git diff lane-old/M4.86-1 54163230 -- <three files>`; `cmd_subject` counts (lane-old 0, a116121f 2, 54163230 2) | Done-when 1 | caught: delta vs the first run is only the 78→79 renumber plus main's M4.85 subject hunks preserved — the merge is honest and complete, the deviation disclosed in the claim |
| E18 | `make check` in the lane tree at d95f459c | Done-when 7 | caught: `check: GREEN` exit 0, lane tree clean after |
| E19 | Read `tools/check.py:617` (`else:` of the flatten `isinstance`): the normal arm — every real test of E1 and E15's counts descends through it; E11 (the `if` arm off) is red | fix: tools/check.py:617 | caught: probe showed the right behaviour — the arm all accepted patterns run through |
| E20 | Read `tools/check.py:748` (`if fields[0] == "count":`): the sole source of `counts` — every accept/refuse decision in E1-E16 reads it; E6, E10, E12 (the parse or the probe starved) are red | fix: tools/check.py:748 | caught: as E19, by the runs that depend on it |
| E21 | Carried-over guard `tools/check.py:760` (`if not PY_DISCOVER.search(line)`, byte-identical to lane-old per E17): a `pytest -k Foo` line is no discover line — round 1 probed exactly this (original `[]`, the mutant crashing); the diff's `make test-py` assertion is green through it | fix: tools/check.py:760 | caught: probe showed the right behaviour |
| E22 | Carried-over guard `tools/check.py:764` (`except ValueError:` on shlex, identical since lane-old): an unterminated-quote line is skipped, not judged — round 1's E11 mutated the same guard (mutant crashes, original `[]`); the placeholder assertion is green through it | fix: tools/check.py:764 | caught: as E21, round 1's mutation of the identical line |
| E23 | Carried-over guard `tools/check.py:766` (`if "-k" not in words:`): the selects-nothing test's `discover -s tools/tests` (no `-k`) assertion is green through it — a `-k`-less line reaching `words.index` would raise (round 1's E11 precedent on the identical guard) | fix: tools/check.py:766 | caught: the no-`-k` assertion pins it |
| E24 | Carried-over guard `tools/check.py:769` (dangling or placeholder `-k`): the `<Name>` placeholder assertion is green through it; round 1's E12 mutated the identical guard (mutant IndexError on a dangling `-k`, original `[]`) | fix: tools/check.py:769 | caught: as E22 |
| E25 | Carried-over `marks_new_test` guards `tools/check.py:788-790` (identical since lane-old): round 3's E13 (`if i < 0` → `if False`: empty tail exempts Q) and E14 (adjacency → `if True`: OldTest rides) both red; the marker assertions are green at E1 | fix: tools/check.py:788-790 | caught: round 3's mutations of the identical lines |
| E26 | Carried-over dotted-branch guards `tools/check.py:839` and `:843` (identical since lane-old): round 1's E16 (placeholder tokens and the dotless `discover` flagged, both assertions red) and E2 (the finding deleted, the dotted test red); the diff's dotted test is green through both | fix: tools/check.py:839-843 | caught: round 1's mutations of the identical lines |
| E27 | Read `tools/check.py:841` (`if dead is None:`): `PY_DEAD.search`/`paragraph_at` are pure, the recomputation idempotent | fix: tools/check.py:841 | equivalent: same result either way (rounds 1 E17, 2 E14, same line) |
| E28 | Read `tools/check.py:728` (`paragraph_at`'s two ternaries, identical since lane-old): the dying-example assertion's "It dies with" sentence sits in the paragraph AFTER the code span — the assertion is green only while the span reaches it; round 1's E10 probed `PY_DEAD` on exactly that span | fix: tools/check.py:728 | caught: the dying-example assertion and round 1's span probe pin it |
| E29 | `tools/check.py:771` `-s` skip → `if False:` (every line judged), probe `-s src/Other -k Foo`, restore | fix: tools/check.py:771 | caught: the mutant gains a false finding where the original returns [] (round 3's E17, the identical line); the original's strictness is finding 1's subject |
| E30 | Read `tools/check.py:851` (`else:` of `if error:`): the only arm that yields findings in a healthy run — every accept/refuse of E1-E16 descends from it; E6 (the error arm) and E12 (no probe) show the arms distinct and both pinned | fix: tools/check.py:851 | caught: as E20, by the runs that depend on it |
Carried-over branches (discover_k_patterns, placeholder, marks_new_test, paragraph_at, the dotted branch, PY_DEAD) are
byte-identical to lane-old/M4.86-1 apart from the renumber (E17): rounds 1-3's mutation rows stand for them
(1 E2/E11-E17, 2 E5-E14, 3 E13-E20); their new behaviour is probed at E15/E16.
### Findings
1. The `-s` variants of a real command under-refuse — the check passes what real discovery exits 5 on:
   (a) `-s tools/tests/ -k NoSuchThingXyz` (trailing slash, the commonest human spelling): the strict
   `words[words.index("-s")+1:…] != ["tools/tests"]` skip (tools/check.py:769) treats it as "aimed elsewhere" and
   judges nothing; (b) a bare `discover -k DemoTests` with no `-s`: the line IS judged, but against `tools/tests`
   while the real command discovers from the repo root, and `tools/tests` is not a package (no `__init__.py`), so
   real discovery finds nothing (E16: check pass, real exit 5 both). This is rounds 1-4's exact defect class (check
   passes, real exits 5), the extraction is carried-over code whose mutation branches rounds 1-3 covered but whose
   spellings none probed, and the DECISIONS 79 text this diff adds says "a `-s` aimed elsewhere is not judged" —
   `tools/tests/` is aimed AT tools/tests. The loader agrees with discovery everywhere it judges (E15); the gap is
   which lines reach it. Smallest fix: judge each line by its own resolved start dir — pass the line's `-s` value
   (normalized, missing → ".") to the loader child instead of the constant "tools/tests" and skip only dirs that do
   not resolve to tools/tests — plus one temp-repo assertion each for (a) refused and (b) refused; or record an
   Amendment accepting canonical-form-only judgement.
### Outside the change
none
### Done-when
- 1. Carry over the first run's three files, no DECISIONS, honest subject — met: E17 (delta vs lane-old is the
  78→79 renumber plus the preserved M4.85 subject hunks; 54163230's subject says it is taken from 5bf65e4f; the
  wholesale-checkout deviation is disclosed in the claim and justified — a wholesale checkout would delete the live
  hook's `cmd_subject`);
- 2. The loader mechanism as specified — met: TestLoader with the stdlib-identical conditional wrap (E15,
  main.py:50-53), `.discover("tools/tests")`, one child per brief, `sys.executable`, cwd=repo, patterns as argv,
  env minus PYTHONPATH (E8), 60 s timeout → one finding (E6); dotted/PY_DEAD/marks_new_test/finding texts carried
  (E17);
- 3. A broken-import module is one finding naming it, never a selected test — met: E3 (the pin bites), E10, E13,
  E14 (one finding over two patterns);
- 4. The five `test_m4_86_loader_…` tests red at Base, green after, first run's two stay — met: E5 (red at BASE by
  construction), E4 (3 red over the static scan), E1 (`Ran 7 … OK`);
- 5. `-k test_m4_8` OK and the four briefs `[]` — met: E1 (`Ran 7 … OK` exit 0) and the four-brief run at HEAD
  (M4.84 `[]`, M4.85 `[]`, M4.86 `[]`, M4.87 `[]`);
- 6. Falsifier experiments and agreement by construction — NOT met: the brief's three mutations ran and went red as
  required (E2, E3, E4) and every added branch is mutated (E6-E12), but E16 escapes — a `-k` selecting nothing
  passes on the `-s` spellings (finding 1);
- 7. `make check` then `make check-task` green — pending: `make check` re-run GREEN exit 0 at d95f459c (E18);
  check-task runs after the GO.
### Observations
Multi-`-k` on one line only over-refuses — the conservative direction round 4 accepted for a conservative gate.
`make check` in the scratch worktree itself fails (exit 2, "unscoped … 'M3'") — a detached-HEAD context artifact
of `arg.py` task
resolution, not a code failure: the lane tree is GREEN. The claim's other two hunk-undo rows (dotted branch
off, marks_new_test never true) target carried-over code and were not re-run; rounds 1-3's rows pin them.
### Not reviewed
The claim's full-suite log (make check covers it); the M4.84/M4.87 brief bodies beyond the findings run.

## Round 6 — 2a3953c0 (re-check of round 5)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran round 5's two `-s` escapes as probes and as mutants of the new code in
`worktrees/falsify-M4.86` (each restored): the trailing slash is now judged against `tools/tests` and the bare
`discover` against `.` — both refuse what real 3.15.3 exits 5 on and accept what it runs — and the three required
mutations at HEAD (drop the wrap, 6 red; count `_FailedTest`, 1 red; static scan back at 1d2be26a, 3 red) plus every
branch the start-dir fix adds (all red) hold. A 16-variant `-s` battery against real discovery left only two classes
of disagreement: over-refusals of long-form spellings (conservative, the direction rounds 4-5 accepted) and two
pathological spellings (`..` paths, a doubled `-s`) where d95f459c passed them identically.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Probe (unmutated, temp repo): `-s tools/tests/ -k NoSuchThingXyz` → real exit 5, check refuses; `-s tools/tests/ -k Real` → real OK exit 0, check `[]` (round-5 E16 re-run) | Done-when 6 | caught: round-5 finding 1(a) closed — the trailing slash is judged against `tools/tests`, the finding text and verdict agree with real |
| E2 | Probe: bare `discover -k Real` and `-k NoSuchThingXyz` → real exit 5 both (tools/tests is no package from `.`), check refuses both (round-5 E16 re-run) | Done-when 6 | caught: finding 1(b) closed — the bare line is judged against `.` and refuses |
| E3 | Probe: one brief with a slash line and a bare line for the same pattern — mixed `Real` → exactly 1 finding (the bare line); duplicate `Fake` slash lines → 2 findings | fix: tools/check.py:780 | caught: pairs are judged by their own line's dir — the zip at 630-631, the flatten at 739, the parse at 750 and the lookup at 863 wired end to end |
| E4 | `not given` → `False` at check.py:777, probe a trailing dangling `-s`, restore | fix: tools/check.py:776-777 | caught: mutant crashes IndexError; original `[]` (real exit 2 — a dangling `-s` names no real command, round 5 E24's shape) |
| E5 | Probe: `-s=tools/tests`, `--start-directory=tools/tests`, `--start-directory tools/tests`, `-stools/tests`, each `-k Real` | bug class: tools/check.py:775 | caught: check refuses all four (judged against `.`) while real exits 0 — over-refusal, the conservative direction rounds 4-5 accepted for this gate (4 E6, 5's multi-`-k` note); a regression vs d95f459c, which judged these against `tools/tests`; it never passes an exit-5 command, the Goal's one direction |
| E6 | Probe: `-s ./tools/tests -k Real` → real 0, check `[]`; `-s tools/tests/../tools/tests -k Real` → real exit 1 ("not importable"), check `[]` | fix: tools/check.py:777 | caught: `./` judged against `tools/tests`, accepted as real runs it; the `..` path resolves to `tools/tests` under normpath — round 5's own smallest fix said "normalized" — and the `-k` verdict is true for the resolved dir; d95f459c passed it too (via the skip), so not a regression; real's refusal is the command's own pathology |
| E7 | Probe: `-s tools/tests -s src/Other -k Real` → real exit 1 (argparse last wins), check `[]` | fix: tools/check.py:776 | caught: the line carries a `-s` aimed elsewhere, so DECISIONS 79's not-judged rule abstains — the outcome d95f459c gave as well (first-wins judged and accepted); a self-contradictory line, contrived |
| E8 | Probe: `-s tools/tests/ -k Real*` → real exit 5 (fnmatch matches the whole id), check refuses | bug class: tools/check.py:633 | caught: the glob wrap semantics of round 5 E15 hold under a slash start |
| E9 | Probe: `PYTHONPATH=/nonexistent-poison` around `python_test_findings`, good pattern | bug class: tools/check.py:737-740 | caught: 0 findings — the brief's trap still handled after the argv-pairing change |
| E10 | Wrapping off at check.py:633 (`[pattern]`), run `-k test_m4_86`, restore | Done-when 6, fix: tools/check.py:633 | caught: 6 red (round 5 E2's 5 plus the new start-dir test) |
| E11 | Count `_FailedTest` as selected (check.py:640 filter off), run the import test, restore | Done-when 3, fix: tools/check.py:640 | caught: 1 red — `loader_a_module_that_fails_to_import`, the d95f459c pin bites |
| E12 | Static scan back: detach at 1d2be26a (tests over the carried scan), run `-k test_m4_86`, back to 2a3953c0 | Done-when 6 | caught: 3 ERROR — non-`TestCase`, Mixin, import (round 5 E4 reproduced at the new HEAD) |
| E13 | New test over pre-fix tools: detach at 8469f15b, run it, back | Done-when 4 | caught: IndexError on the trailing-slash assertion — the red-before-fix the claim states, and the same assertion E14 below turns red at HEAD |
| E14 | `os.path.normpath(given[0])` → `given[0]` at check.py:777, run the new test, restore | fix: tools/check.py:776-777 | caught: new test IndexError — the slash assertion; the normalisation is load-bearing |
| E15 | Default `start = "."` → `"tools/tests"` at check.py:774, run the new test, restore | fix: tools/check.py:774-775 | caught: new test IndexError at test_review_rules.py:367 — the bare assertion; the bare-vs-`-s` split is load-bearing |
| E16 | `counts.get((pattern, start))` → `counts.get(pattern)` at check.py:863, run the new test, restore | fix: tools/check.py:862-863 | caught: FAIL — the tuple-key lookup is pinned; with it, the whole pair plumbing (630-631, 640, 739, 750) is exercised by every accept/refuse in E1-E9 |
| E17 | Probe: `discover -k Real -s tools/tests/` (reversed order) → real 0, check `[]`; `--start-directory=src/Other -k Real` → real exit 1, check refuses | bug class: tools/check.py:775 | caught: index-based extraction is order-independent as real argparse is; the long form aimed elsewhere is refused where d95f459c passed it — the fix tightens that corner too |
| E18 | Read the DECISIONS 79 reword (2a3953c0) and the `discover_k_patterns` docstring against E1/E2's measurements | fix: tools/check.py:757-760 | equivalent: prose; "`-s tools/tests/` is tools/tests; a bare `discover` starts at `.`" matches the battery exactly |
| E19 | Done-when runs at 2a3953c0: `discover -s tools/tests -k test_m4_86` (scratch worktree); `brief_fact_findings` M4.84 T1/M4.85 T2/M4.86 T2/M4.87 T1; `make check` (lane tree) | Done-when 5, 7 | caught: `Ran 8 tests … OK` exit 0; all four briefs `[]`; `check: GREEN` exit 0, lane tree clean after |
| E20 | Read `tools/check.py:637` (`if module not in seen:` — broken-module dedup, unchanged since d95f459c): round 5 E14 probed the identical line unmutated — two `-k` over one broken module → exactly one broken finding | fix: tools/check.py:637 | caught: round 5 E14's probe showed the right behaviour |
| E21 | Read `tools/check.py:749-751` (parse of the child's stdout; only 750's key changed): round 5 E10 mutated the identical `elif` (`elif False` → the import test alone ERRORed); round 5 E20 read the `count` arm — the sole source of `counts` | fix: tools/check.py:749-751 | caught: round 5 E10's mutation of the identical line |
| E22 | Read `tools/check.py:763-767` (carried guards, identical since lane-old per round 5 E17): a non-discover line is skipped (round 5 E21, then 760); `except ValueError` skips an unterminated quote — round 1 E11 mutated the identical guard (mutant crashes, original `[]`) | fix: tools/check.py:763-767 | caught: round 1 E11's mutation of the identical line |
| E23 | Read `tools/check.py:769-772` (carried guards): a `-k`-less line is skipped, the selects-nothing test asserts it (round 5 E23, then 766); dangling or placeholder `-k` skipped — round 1 E12 mutated the identical guard (mutant IndexError on a dangling `-k`, original `[]`; round 5 E24) | fix: tools/check.py:769-772 | caught: round 1 E12's mutation of the identical line |
| E24 | Read `tools/check.py:795-797` (`marks_new_test`'s empty-tail and adjacency guards, unchanged): round 3 E13 (`if i < 0` → `if False`: an empty tail exempts Q) and round 3 E14 (adjacency → `if True`: OldTest rides) mutated the identical lines; the marker assertions are green at E19 | fix: tools/check.py:795-797 | caught: round 3 E13/E14's mutations of the identical lines |
| E25 | Read `tools/check.py:846-850` (dotted-branch guards, identical since lane-old): round 1 E16 mutated the token guard (placeholder and dotless-discover assertions red); `if dead is None:` recomputes pure `PY_DEAD.search`, equivalent (round 5 E27); `if not dead:` — round 1 E2 deleted the finding → dotted test red | fix: tools/check.py:846-850 | caught: round 1 E16/E2's mutations of the identical lines |
| E26 | Read `tools/check.py:854-858` (`if keeps`, `if error`, `else`): round 5 E12 (`if keeps:` → `if False` → 6 ERRORs), round 5 E6 (timeout → one error finding, no crash), round 5 E30 (the `else:` read — every healthy-run finding descends from it) | fix: tools/check.py:854-858 | caught: round 5 E12/E6's mutations of the identical lines |
### Findings
none
### Outside the change
none
### Done-when
- 1. Carry over the first run's three files, honest subject — met: round 5 E17; `d95f459c..2a3953c0` touches only
  `tools/check.py`, `tools/tests/test_review_rules.py` and `docs/features/DECISIONS.md`, all Touch files, no image;
- 2. The loader mechanism as specified — met: round 5 E15 (wrap, env, timeout) re-probed here (E9, E10) with the
  per-line start dir replacing the constant — the brief's `.discover("tools/tests")` is now the `-s tools/tests`
  line's resolved start, the Goal's "can't disagree" over the literal;
- 3. A broken-import module is one finding naming it, never selected — met: E11 (the pin bites at HEAD);
- 4. The `test_m4_86_loader_…` tests red at Base, green after, first run's two stay — met: E13 (the new test red at
  8469f15b, pre-fix tools), E12 (3 red over the static scan), E19 (`Ran 8 … OK` at HEAD); round 5 E5 (red at BASE);
- 5. `-k test_m4_8` OK and the four briefs `[]` — met: E19 (the literal `-k test_m4_8` matches all 8, `Ran 8 … OK`
  exit 0; M4.84/M4.85/M4.86/M4.87 all `[]`);
- 6. Falsifier experiments and agreement by construction — met: the three required mutations ran and went red
  (E10, E11, E12), every branch the fix adds is mutated (E4, E14, E15, E16) or probed (E1-E3, E8, E17), round 5's
  finding 1 fails in the right way (E1, E2); the only surviving disagreements are over-refusals of long-form
  spellings (E5, conservative per rounds 4-5 precedent) and two pathological spellings where d95f459c was identical
  (E6, E7);
- 7. `make check` then `make check-task` green — pending: `make check` re-run GREEN exit 0 at 2a3953c0 (E19);
  check-task runs after the GO.
### Observations
The finding text of a bare `discover` line still says the selection is over `tools/tests` although that line was
judged from `.` — the finding texts are carried as the brief mandates ("stay as in the first run"), so this is
wording, not behaviour. The long-form and attached `-s` spellings the gate now refuses are unaffected by the
SKILL.md template's `-s` form.
### Not reviewed
The claim's full-suite log (`make check` covers it); round 5's carry-over-honesty row (E17 there) not re-run — no
hunk in `d95f459c..2a3953c0` reverts it; the M4.84/M4.87 brief bodies beyond the findings run.
