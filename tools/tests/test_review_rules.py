"""The B013 review rules (DECISIONS.md #64): brief facts, falsifier rounds, branch and baseline coverage, target-size
claims and test seams. Each fixture is the cited B013 case, cut down."""
import os
import re
import subprocess
import sys
import unittest

from helpers import RepoCase, check

STARTED = "2026-12-17T09:00-08:00"  # after REVIEW_RULES_FROM
ROW = {"id": "M1.2", "kind": "fix", "tier": "T1", "startedAt": STARTED}

CLEAN_ROUND = """## Round 1 — abc12345 (first pass)
**CODE:** n/a (T1)
**TASK:** GO
**Experiment:** I put the old branch back; I expected the probe test red; it went red.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `Runner.cs:4` back to FailCall | fix: Runner.cs:4 | caught: the probe test red |
| E2 | `Runner.cs:8` stop branch dropped | bug class: Runner.cs:8 | caught: the stop test red |

### Findings
none

### Done-when
- the probe counts toward the outage rule — met: E1 red, restored green.
- `make check-task` green — pending: the implementer's gate after this GO.

### Observations
- The comment above the probe says "sleep" where the step is named `sleep-probe`.
"""


def rules(text, started=STARTED):
    """round_rule_problems through verdict_problems for one T1 fix task started at this time."""
    return check.verdict_problems(text, "T1", ["M1.2"], [dict(ROW, startedAt=started)])


class RoundRulesTest(unittest.TestCase):
    def test_a_clean_round_passes(self):  # passes-at-base: a clean round passed before the rules too
        self.assertEqual(rules(CLEAN_ROUND), [])

    def test_m6_54_the_green_in_flight_test_written_as_an_observation(self):
        # M6.54 round 1: "E1 left it green while the sibling caught the same mutation" sat under Observations.
        text = CLEAN_ROUND + ("1. The in-flight test's assertion can pass before React commits the rejection (E1 left "
                              "it green while the sibling caught the same mutation).\n")
        problems = rules(text)
        self.assertTrue(problems)
        self.assertTrue(all("an Observation says" in p for p in problems), problems)

    def test_m6_70_untested_branches_and_an_empty_filter(self):
        # M6.70/M6.71 round 1: the stop paths "implemented but untested" as an Observation; a filter that ran no test
        # counted as caught; a Done-when "vacuously met".
        text = CLEAN_ROUND.replace("caught: the stop test red", "caught: exit 8 \"No tests ran\"") + (
            "2. The session-stop probe paths are implemented but untested.\n")
        text = text.replace("— met: E1 red, restored green.", "— met: no test file exists, so the item is vacuous.")
        problems = " | ".join(rules(text))
        self.assertIn("E2 is `caught` by a run that tested nothing", problems)
        self.assertIn("an Observation says `untested`", problems)
        self.assertIn("Done-when line met vacuous", problems)

    def test_m6_52_a_qualified_caught_and_a_reinterpreted_done_when(self):
        # M6.52 round 2: "caught (under the documented interpretation)" and "met under the documented interpretation".
        text = CLEAN_ROUND.replace("| caught: the probe test red |",
                                   "| caught (under the documented interpretation): shell files outside Touch |")
        text = text.replace("— met: E1 red, restored green.", "— met under the documented interpretation: two left.")
        problems = " | ".join(rules(text))
        self.assertIn("E1's result must open with", problems)
        self.assertIn("a Done-when line is not `— met:`", problems)

    def test_pending_is_only_for_what_runs_after_the_go(self):
        text = CLEAN_ROUND.replace("— met: E1 red, restored green.", "— pending: I will look later.")
        self.assertIn("`pending:` is only for", rules(text)[0])

    def test_a_no_go_round_may_leave_done_when_unmet(self):  # passes-at-base: a NO-GO round is untouched
        text = CLEAN_ROUND.replace("**TASK:** GO", "**TASK:** NO-GO").replace(
            "— met: E1 red, restored green.", "— NOT met: the stop branch is unpinned.")
        self.assertEqual(rules(text), ["round 1: TASK is NO-GO"])

    def test_tasks_started_before_the_rule_keep_the_old_checks(self):  # passes-at-base: old tasks keep the old rules
        text = CLEAN_ROUND + "1. E1 left it green.\n"
        self.assertEqual(rules(text, started="2026-12-16T09:23-08:00"), [])


RUNNER_BASE = "class Runner\n{\n\tvoid Probe()\n\t{\n\t}\n}\n"
RUNNER = """class Runner
{
	void Probe(Failure failed)
	{
		if (IsOutage(failed))
		{
			_outages++;
		}

		if (_session.Stopped is { } stopped)
		{
			_state.Stop = stopped;
		}
		else if (_outages >= _maxOutages)
		{
			_state.Stop = failed;
		}
	}
}
"""


class CoverageTest(RepoCase):
    def setUp(self):
        """A base with the old runner; HEAD adds the M6.71 probe block (branches at 5, 10 and 14)."""
        super().setUp()
        self.write("src/App/Runner.cs", RUNNER_BASE)
        self.write("src/App.Tests/RunnerTests.cs", "class RunnerTests { }\n")
        self.base = self.commit("api: runner")
        self.write("src/App/Runner.cs", RUNNER)
        self.write("src/App.Tests/RunnerTests.cs", "class RunnerTests { void T() { if (true) { } } }\n")
        self.commit("api: probe")

    def problems(self, rows):
        """coverage_problems for a round whose Experiments table holds these rows."""
        table = "".join("| E%d | %s | %s | %s |\n" % (n, change, target, result)
                        for n, (change, target, result) in enumerate(rows, 1))
        head = "### Experiments\n| # | a | b | c |\n| :-- | :-- | :-- | :-- |\n"
        text = CLEAN_ROUND.split("### Experiments")[0] + head + table
        return check.coverage_problems(self.repo, self.base, text, [ROW])

    def test_m6_71_one_wide_row_leaves_every_branch_unmutated(self):
        # M6.70 round 1 E1 named SyncRunner.cs:382-400 for one swapped call; the stop block was never mutated.
        problems = self.problems([("probe branch back to FailCall", "fix: src/App/Runner.cs:3-19", "caught: red")])
        self.assertEqual([p.split("`")[1] for p in problems],
                         ["src/App/Runner.cs:5", "src/App/Runner.cs:10", "src/App/Runner.cs:14"])

    def test_a_narrow_row_per_branch_passes_and_equivalent_counts(self):
        rows = [("outage guard removed", "fix: Runner.cs:5", "caught: red"),
                ("stop branch dropped", "bug class: Runner.cs:10-12", "caught: red"),
                ("limit off by one", "fix: Runner.cs:14", "equivalent: the count is checked once")]
        self.assertEqual(self.problems(rows), [])

    def test_an_escaped_row_does_not_cover_its_branch(self):
        rows = [("outage guard removed", "fix: Runner.cs:5", "caught: red"),
                ("stop branch dropped", "fix: Runner.cs:10", "escaped: green"),
                ("limit", "fix: Runner.cs:14", "caught: red")]
        self.assertEqual(len(self.problems(rows)), 1)

    def test_rows_of_tasks_started_before_the_rule_are_not_judged(self):
        self.assertEqual(check.coverage_problems(self.repo, self.base, CLEAN_ROUND,
                                                 [dict(ROW, startedAt="2026-12-16T09:23-08:00")]), [])


class BaselineJudgementTest(RepoCase):
    PNG = check.BASELINES + "pages.spec.ts/settings-desktop-dark.png"

    def setUp(self):
        """A changed baseline since base (M6.60's settings shot)."""
        super().setUp()
        self.write(self.PNG, "old")
        self.base = self.commit("tests: baseline")
        self.write(self.PNG, "new")
        self.commit("tests: accept visual baselines for the label column")

    def problems(self, baselines):
        """coverage_problems for a round with this Baselines section (no branch lines in the change)."""
        return check.coverage_problems(self.repo, self.base, CLEAN_ROUND + baselines, [ROW])

    def test_m6_60_a_changed_shot_nobody_judged(self):
        # M6.60: the round opened the PNG but never judged it against the defect; two fields sat 50 px above their rows.
        self.assertIn("no round's `### Baselines` table judges it", self.problems("")[0])

    def test_a_right_judgement_passes_and_a_wrong_one_refuses(self):
        row = "### Baselines\n| shot | what the defect looks like here | judgement |\n| :-- | :-- | :-- |\n" \
              "| `pages.spec.ts/settings-desktop-dark.png` | each label beside its field | %s |\n"
        self.assertEqual(self.problems(row % "right: General and HRV labels level with their inputs"), [])
        self.assertIn("not `right:`", self.problems(row % "wrong: two fields 50 px above their rows")[0])


class BriefFactsTest(RepoCase):
    def setUp(self):
        """A repo with one API file, one test project and the ClientApp helper M6.86 missed."""
        super().setUp()
        self.write("src/Autonomics/Controllers/HypothesesController.cs", "namespace A;\nclass H\n{\n}\n")
        self.write("src/Autonomics.Tests/Controllers/HypothesesControllerTests.cs",
                   "namespace Autonomics.Tests.Controllers;\n\npublic sealed class HypothesesControllerTests\n{\n"
                   "\t[Fact]\n\tpublic async Task MapShouldCopyTheFitAsync()\n\t{\n\t}\n}\n")
        self.write(check.CLIENT + "/src/format/number.ts", "export function plural(n: number) {}\n")
        self.commit("api: base")

    def facts(self, body, tier="T1"):
        """brief_fact_findings of a brief with this body."""
        return check.brief_fact_findings(self.repo, "# M1.2: t\n\n" + body, tier)

    GOOD = ("## Diagnosis\n- `src/Autonomics/Controllers/HypothesesController.cs:3` maps the fit.\n\n"
            "## Scope\nTouch: `src/Autonomics/Controllers/HypothesesController.cs`.\n"
            "Searched: `git grep -n plural -- src/Autonomics/ClientApp/src` (reuse `number.ts`).\n")

    def test_a_brief_whose_facts_hold_passes(self):
        self.assertEqual(self.facts(self.GOOD), [])

    def test_m6_75_paths_that_do_not_exist_and_a_line_past_the_end(self):
        body = self.GOOD.replace("src/Autonomics/Controllers/HypothesesController.cs:3",
                                 "src/Autonomics.Api/Controllers/HypothesesController.cs:88")
        self.assertIn("`src/Autonomics.Api/Controllers/HypothesesController.cs` does not exist", self.facts(body)[0])
        body = self.GOOD.replace("HypothesesController.cs:3", "HypothesesController.cs:88")
        self.assertIn("past the end of the file (4 lines)", self.facts(body)[0])
        body = self.GOOD + "\nA new file: `src/Autonomics/Hypotheses/Mapper.cs` (new).\n"
        self.assertEqual(self.facts(body), [])

    def test_m6_75_a_filter_that_selects_no_test(self):
        # `*Hypothesis*` misses HypothesesControllerTests: "Hypotheses" holds no "Hypothesis".
        cmd = "\n`dotnet test --project src/Autonomics.Tests --filter-class '%s'`\n"
        self.assertIn("selects no test in src/Autonomics.Tests", self.facts(self.GOOD + cmd % "*Hypothesis*")[0])
        self.assertEqual(self.facts(self.GOOD + cmd % "*Hypotheses*"), [])
        method = "\n`dotnet test --project src/Autonomics.Tests --filter-method '*MapShould*'`\n"
        self.assertEqual(self.facts(self.GOOD + method), [])
        vstest = "\n`dotnet test --project src/Autonomics.Tests --filter X`\n"
        self.assertIn("VSTest", self.facts(self.GOOD + vstest)[0])

    def test_m6_77_a_diagnosis_that_restates_the_notes(self):
        body = self.GOOD.replace("- `src/Autonomics/Controllers/HypothesesController.cs:3` maps the fit.",
                                 "- the review says the settings save reprocesses twice.")
        self.assertIn("the Diagnosis cites no `path:line`", self.facts(body)[0])
        self.assertEqual(self.facts(body, tier="T0"), [])

    def test_m6_86_a_search_on_record_names_every_hit(self):
        self.assertIn("no `Searched:` line", self.facts(self.GOOD.split("Searched:")[0])[0])
        unnamed = self.GOOD.replace(" (reuse `number.ts`)", "")
        self.assertIn("finds src/Autonomics/ClientApp/src/format/number.ts, which the brief never names",
                      self.facts(unnamed)[0])
        self.assertIn("not a plain git grep", self.facts(self.GOOD.replace("git grep -n", "git grep -O -n"))[0])

    def test_m6_83_a_target_size_met_with_no_measurement(self):
        claim = ("\nThe 44 px rule governs standalone controls. The row height (`h-5` cells) and arrow navigation are "
                 "how the rule is met.\n")
        self.assertIn("a target-size claim with no measurement", self.facts(self.GOOD + claim)[0])
        measured = claim.replace("rule is met.", "rule is met (`ThrottleStripView.test.tsx` reads the boundingBox).")
        self.assertEqual(self.facts(self.GOOD + measured), [])
        self.assertEqual(self.facts(self.GOOD + "\nThe `h-5` cells are 20 px, below the 44 px rule.\n"), [])

    def test_m4_86_a_dotted_module_command_is_refused_with_the_runnable_form(self):
        # M4.81's failing example `python -m unittest tools.tests.test_arg` died on ModuleNotFoundError before it
        # tested anything: only discovery imports `helpers` from tools/tests/.
        body = self.GOOD + "\n`.venv/bin/python -m unittest tools.tests.test_arg`\n"
        found = self.facts(body)
        self.assertEqual(len(found), 1)
        self.assertIn("discover -s tools/tests -k <Name>", found[0])
        # A quote the paragraph says dies is a negative example, not a command to run (DECISIONS 79).
        dying = self.GOOD + "\nThe M4.81 brief's example was `python -m unittest tools.tests.test_arg`. " \
                "It dies with `ModuleNotFoundError: No module named 'helpers'`.\n"
        self.assertEqual(self.facts(dying), [])
        # Placeholders are not commands: `<module>` and an ellipsis name no real module.
        placeholder = self.GOOD + "\n`python -m unittest tools.tests.<module>` and `python -m unittest " \
                "tools.tests...`\n"
        self.assertEqual(self.facts(placeholder), [])

    def test_m4_86_a_k_pattern_that_selects_nothing_is_refused(self):
        self.write("tools/tests/test_demo.py",
                   "import unittest\n\n\ndef test_loose():\n    pass\n\n\n"
                   "class DemoTests(unittest.TestCase):\n"
                   "    def test_alpha(self):\n        pass\n\n\n"
                   "class BaseOnly:\n    def helper(self):\n        pass\n")
        # The real tools/tests carries non-test modules beside the tests, as this one does.
        self.write("tools/tests/fitdata.py", "class FitData:\n    pass\n")
        self.write("tools/tests/helpers.py", "class RepoCase:\n    pass\n")
        self.commit("tests: base")
        run = "\n`.venv/bin/python -m unittest discover -s tools/tests -k %s`\n"
        self.assertIn("selects no test", self.facts(self.GOOD + run % "NoSuchThingXyz")[0])
        # `-k` is case-sensitive, so a mis-cased pattern selects nothing too.
        self.assertIn("selects no test", self.facts(self.GOOD + run % "demotests")[0])
        # A class, a method, a module: each is a match; discovery without `-k` runs everything.
        self.assertEqual(self.facts(self.GOOD + run % "DemoTests"), [])
        self.assertEqual(self.facts(self.GOOD + run % "test_alpha"), [])
        self.assertEqual(self.facts(self.GOOD + run % "test_demo"), [])
        self.assertEqual(self.facts(self.GOOD + "\n`.venv/bin/python -m unittest discover -s tools/tests`\n"), [])
        # A pattern the brief creates as a new test or new class is exempt; any other pattern is not.
        self.assertEqual(self.facts(self.GOOD + run % "ScratchPathTest" + "\nA new class `ScratchPathTest`.\n"), [])
        self.assertEqual(self.facts(self.GOOD + run % "NoSuchThingXyz" + "\nA new test `NoSuchThingXyz`.\n"), [])
        self.assertIn("selects no test", self.facts(self.GOOD + run % "NoSuchThingXyz"
                                                    + "\nThe `ScratchPathTest` class covers it.\n")[0])
        # Non-test modules are no test ids: discovery loads test*.py, so a helper module or its class never matches.
        self.assertIn("selects no test", self.facts(self.GOOD + run % "fitdata")[0])
        self.assertIn("selects no test", self.facts(self.GOOD + run % "RepoCase")[0])
        # The marker exempts the identifier it calls new, not any pattern riding the same line.
        self.assertIn("selects no test", self.facts(self.GOOD + run % "OldTest"
                                                    + "\nA new test `ScratchPathTest` replaces OldTest.\n")[0])
        # A class no test id holds runs nothing either: `-k BaseOnly` would exit 5 in real unittest.
        self.assertIn("selects no test", self.facts(self.GOOD + run % "BaseOnly")[0])
        # Discovery never collects a module-level test function, so `-k test_loose` exits 5 too (3.15.3 probed).
        self.assertIn("selects no test", self.facts(self.GOOD + run % "test_loose")[0])
        # The marker phrase may be two words: "A new test class X" (M4.85's brief) calls X new.
        self.assertEqual(self.facts(self.GOOD + run % "BrandNewTests"
                                    + "\nA new test class `BrandNewTests` covers it.\n"), [])
        # `make test-py` is a command, not a `-k`, and the good brief still passes clean.
        self.assertEqual(self.facts(self.GOOD + "\n`make test-py`\n"), [])
        self.assertEqual(self.facts(self.GOOD), [])

    def real_k_selects(self, pattern):
        """True when `unittest discover -s tools/tests -k <pattern>` really runs a collected test in this repo."""
        env = {k: v for k, v in os.environ.items() if k != "PYTHONPATH"}
        proc = subprocess.run([sys.executable, "-m", "unittest", "discover", "-s", "tools/tests", "-k", pattern],
                              cwd=self.repo, env=env, capture_output=True, text=True, check=False)
        ran = re.search(r"^Ran (\d+) test", proc.stderr, re.MULTILINE)
        return bool(ran) and int(ran.group(1)) > 0 and "_FailedTest" not in proc.stderr

    def k_facts(self, pattern):
        """brief_fact_findings of a good brief whose body runs `discover -s tools/tests -k <pattern>` here."""
        return self.facts(self.GOOD + "\n`.venv/bin/python -m unittest discover -s tools/tests -k %s`\n" % pattern)

    def test_m4_86_loader_a_class_that_is_not_a_testcase_is_no_match(self):
        # Round 4's escape: a plain class with `test_` methods looks running to a source scan, but discovery
        # loads only TestCase subclasses, so `-k Fake` exits 5 in real unittest.
        self.write("tools/tests/test_corner.py",
                   "import unittest\n\n\nclass Fake:\n    def test_a(self):\n        pass\n\n\n"
                   "class Real(unittest.TestCase):\n    def test_real(self):\n        pass\n")
        self.commit("tests: corners")
        self.assertFalse(self.real_k_selects("Fake"))
        self.assertIn("selects no test", self.k_facts("Fake")[0])
        self.assertTrue(self.real_k_selects("Real"))
        self.assertEqual(self.k_facts("Real"), [])

    def test_m4_86_loader_a_mixin_base_is_no_match_but_its_inherited_test_is(self):
        # Rounds 2-3: the mixin itself is no test id, but `Real(Mixin, TestCase)` runs its `test_mix`.
        self.write("tools/tests/test_corner.py",
                   "import unittest\n\n\nclass Mixin:\n    def test_mix(self):\n        pass\n\n\n"
                   "class Real(Mixin, unittest.TestCase):\n    pass\n")
        self.commit("tests: corners")
        self.assertFalse(self.real_k_selects("Mixin"))
        self.assertIn("selects no test", self.k_facts("Mixin")[0])
        self.assertTrue(self.real_k_selects("test_mix"))
        self.assertEqual(self.k_facts("test_mix"), [])

    def test_m4_86_loader_a_module_level_test_function_is_no_match(self):
        # Round 3's corner: discovery never collects a module-level function, `-k` on it exits 5.
        self.write("tools/tests/test_corner.py",
                   "import unittest\n\n\ndef test_loose():\n    pass\n\n\n"
                   "class Real(unittest.TestCase):\n    def test_real(self):\n        pass\n")
        self.commit("tests: corners")
        self.assertFalse(self.real_k_selects("test_loose"))
        self.assertIn("selects no test", self.k_facts("test_loose")[0])
        self.assertTrue(self.real_k_selects("Real"))
        self.assertEqual(self.k_facts("Real"), [])

    def test_m4_86_loader_a_nested_class_is_no_match(self):
        # Round 4 E6: discovery loads only top-level classes, so `-k Inner` and `-k test_inner` exit 5.
        self.write("tools/tests/test_corner.py",
                   "import unittest\n\n\nclass Outer(unittest.TestCase):\n    def test_outer(self):\n        pass\n"
                   "\n    class Inner(unittest.TestCase):\n        def test_inner(self):\n            pass\n")
        self.commit("tests: corners")
        self.assertFalse(self.real_k_selects("Inner"))
        self.assertIn("selects no test", self.k_facts("Inner")[0])
        self.assertFalse(self.real_k_selects("test_inner"))
        self.assertIn("selects no test", self.k_facts("test_inner")[0])
        self.assertTrue(self.real_k_selects("Outer"))
        self.assertEqual(self.k_facts("Outer"), [])

    def test_m4_86_loader_a_start_dir_variant_is_judged_by_its_own_dir(self):
        # Round 5's escape: a trailing slash is still tools/tests and must be judged there, while a bare
        # `discover -k` starts at "." where tools/tests is no package, so it selects nothing.
        self.write("tools/tests/test_corner.py",
                   "import unittest\n\n\nclass Real(unittest.TestCase):\n    def test_real(self):\n        pass\n")
        self.commit("tests: start dirs")
        slash = "\n`.venv/bin/python -m unittest discover -s tools/tests/ -k %s`\n"
        bare = "\n`.venv/bin/python -m unittest discover -k %s`\n"
        self.assertIn("selects no test", self.facts(self.GOOD + slash % "Fake")[0])
        self.assertEqual(self.facts(self.GOOD + slash % "Real"), [])
        self.assertIn("selects no test", self.facts(self.GOOD + bare % "Real")[0])

    def test_m4_86_loader_a_module_that_fails_to_import_is_named(self):
        # A `_FailedTest` is no selected test: a broken module cannot make `-k` look satisfied, and the
        # brief gets one finding naming it.
        self.write("tools/tests/test_corner.py", "import no_such_module_m486\n")
        self.write("tools/tests/test_real.py",
                   "import unittest\n\n\nclass Real(unittest.TestCase):\n    def test_real(self):\n        pass\n")
        self.commit("tests: corners")
        env = {k: v for k, v in os.environ.items() if k != "PYTHONPATH"}
        proc = subprocess.run([sys.executable, "-m", "unittest", "discover", "-s", "tools/tests"],
                              cwd=self.repo, env=env, capture_output=True, text=True, check=False)
        self.assertNotEqual(proc.returncode, 0)
        self.assertIn("no_such_module_m486", proc.stderr)
        found = self.k_facts("Real")
        self.assertIn("test_corner.py", found[0])
        self.assertIn("import", found[0])
        # `-k test_corner` matches only the _FailedTest's id: it selects no test on top of the import finding.
        self.assertFalse(self.real_k_selects("test_corner"))
        self.assertIn("selects no test", " ".join(self.k_facts("test_corner")))


class TestSeamTest(RepoCase):
    def ctx(self):
        """A Ctx over the working tree against the base commit."""
        return check.Ctx(self.repo, self.base)

    def test_m6_68_an_internal_wait_only_tests_call(self):
        # M6.68: SyncService.WaitForBackfillAsync and its signal counters exist for the component tests alone.
        self.write("src/App/Sync/SyncService.cs", "internal sealed class SyncService\n{\n"
                   "\t// a waiter of WaitForBackfillAsync completes when both counts pass.\n"
                   "\tinternal async Task WaitForBackfillAsync(int chunks, int pauses, CancellationToken ct)\n"
                   "\t{\n\t}\n"
                   "\tinternal int Planned(int days) => days;\n}\n")
        self.write("src/App/Sync/Planner.cs", "class Planner { int X(SyncService s) => s.Planned(3); }\n")
        self.write("src/App.ComponentTests/SyncTests.cs", "class T { async Task A(SyncService s) { await "
                   "s.WaitForBackfillAsync(0, 1, default); s.Planned(1); } }\n")
        found = check.check_test_seams(self.ctx())
        self.assertEqual([(f[2], f[3]) for f in found], [("src/App/Sync/SyncService.cs", 4)])
        self.assertIn("WaitForBackfillAsync is used by tests only", found[0][4])

    def test_an_spa_export_only_a_test_imports(self):
        self.write(check.CLIENT + "/src/strip/days.ts", "export function daysLabel(n: number) {}\n"
                   "export const used = 1;\n")
        self.write(check.CLIENT + "/src/strip/Strip.tsx", "import { used } from './days';\n")
        self.write(check.CLIENT + "/src/strip/days.test.ts", "import { daysLabel, used } from './days';\n")
        self.write(check.CLIENT + "/src/strip/testFixtures.ts", "export const greenDay = {};\n")
        self.write(check.CLIENT + "/src/strip/Other.test.tsx", "import { greenDay } from './testFixtures';\n")
        found = check.check_test_seams(self.ctx())
        self.assertEqual([f[4].split()[0] for f in found], ["daysLabel"])

    def test_public_members_and_types_are_not_judged(self):
        self.write("src/App/Controllers/AController.cs", "public sealed class AController\n{\n"
                   "\tpublic IActionResult Get() => Ok();\n}\ninternal sealed record Only(int X);\n")
        self.write("src/App.Tests/ATests.cs", "class T { void A(AController c) { c.Get(); new Only(1); } }\n")
        self.assertEqual(check.check_test_seams(self.ctx()), [])


if __name__ == "__main__":
    unittest.main()
