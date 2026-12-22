"""Tests for tools/arg.py: the registry commands, each refusal (red proof) next to the path that works."""
import contextlib
import io
import json
import os
import re
import shutil
import stat
import subprocess
import sys
import tempfile
import unittest
from unittest import mock

import yaml

from helpers import GIT_ENV, ROOT, TOOLS, RepoCase, arg, check, normalise_registry_diff, sh

HEADER = "# Autonomics registry.\n# A comment block that survives every save.\n\n"
REGISTRY = {
    "caps": {"lanes": 1, "batchTasks": 4, "groupMax": 2, "workNoGo": 2, "testsNoGo": 3, "openFixes": 3,
             "bundleItems": 3},
    "milestones": [{"id": "M0", "name": "Foundation", "exit": "seeded", "status": "open"},
                   {"id": "M1", "name": "Analytics", "exit": "dashboard", "status": "planned"},
                   {"id": "M4", "name": "Backlog", "exit": "-", "status": "planned"}],
    "batches": [],
    "tasks": [
        {"id": "M0.1", "milestone": "M0", "title": "bootstrap", "tier": "T2", "kind": "bootstrap", "status": "done",
         "depends_on": []},
        {"id": "M0.2", "milestone": "M0", "title": "schema", "tier": "T2", "kind": "feature", "status": "ready",
         "depends_on": ["M0.1"]},
        {"id": "M0.3", "milestone": "M0", "title": "seeder", "tier": "T2", "kind": "feature", "status": "ready",
         "depends_on": ["M0.2"]},
        {"id": "M0.4", "milestone": "M0", "title": "typo", "tier": "T0", "kind": "fix", "status": "ready",
         "depends_on": []},
        {"id": "M0.5", "milestone": "M0", "title": "wrap", "tier": "T1", "kind": "fix", "status": "ready",
         "depends_on": []},
        {"id": "M4.1", "milestone": "M4", "title": "idea", "tier": "T2", "kind": "feature", "status": "backlog",
         "depends_on": []},
    ],
}
EXPERIMENTS = ("\n### Experiments\n| # | change | target | result |\n| :-- | :-- | :-- | :-- |\n"
               "| E1 | undid the mapping | Done-when 1 | caught: SchemaTest red |\n"
               "| E2 | the cancelled path | bug class: the other catch | caught: its test red |\n")
GO_T2 = ("# M0.2 — falsifier\n\n## Round 1 — abc (first pass)\n**CODE:** GO\n**Class:** -\n**TASK:** GO\n"
         "**Experiment:** I deleted the new column mapping; I expected the schema test to fail; it failed.\n"
         + EXPERIMENTS)
QUOTE = "I deleted the new column mapping; I expected the schema test to fail; it failed."


class ArgCase(RepoCase):
    """A repository with a registry committed."""

    def setUp(self):
        super().setUp()
        home = tempfile.TemporaryDirectory()  # batch-facts reads session logs under ~: none in a test
        self.addCleanup(home.cleanup)
        env = mock.patch.dict(os.environ, {"COLUMNS": "80", "HOME": home.name})  # tests never read the real terminal
        env.start()
        self.addCleanup(env.stop)
        self.addCleanup(check.configure_colors, False)  # --color always turns the shared codes on
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(REGISTRY, sort_keys=False))
        self.write("Makefile", "check:\n\t@true\n")
        self.commit("docs: registry")

    def assert_golden(self, name, text):
        """The text equals tools/tests/golden/<name>; a mismatch is saved in the temp dir, with the cp to accept it."""
        with open(os.path.join(GOLDEN_DIR, name), encoding="utf-8") as f:
            want = f.read()
        if want != text:
            actual = os.path.join(tempfile.gettempdir(), "arg-golden-" + name)
            with open(actual, "w", encoding="utf-8") as f:
                f.write(text)
            self.fail("%s differs; if the change is intended: cp %s %s\n%s" %
                      (name, actual, os.path.join(GOLDEN_DIR, name), text))

    def run_arg(self, *argv, cwd=None):
        """(exit code, stdout, stderr) of arg.py in the repository (or in cwd)."""
        out, err = io.StringIO(), io.StringIO()
        with contextlib.chdir(cwd or self.repo), contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = arg.main(list(argv))
        return code, out.getvalue(), err.getvalue()

    def ok(self, *argv, cwd=None):
        """stdout of a command that must succeed."""
        code, out, err = self.run_arg(*argv, cwd=cwd)
        self.assertEqual(code, 0, out + err)
        return out

    def refused(self, *argv, cwd=None):
        """stderr of a command that must be refused (exit 1)."""
        code, out, err = self.run_arg(*argv, cwd=cwd)
        self.assertEqual(code, 1, out + err)
        return err

    def planned(self):
        """Task ids in the order `order` lists them."""
        return re.findall(r"lane \d+  \S+ +(M\d+\.\d+)", self.ok("--no-color", "order"))

    def reg(self):
        """The registry as it is on disk."""
        return yaml.safe_load(self.read(check.REGISTRY))

    def row(self, task_id):
        """One task row on disk."""
        return next(t for t in self.reg()["tasks"] if t["id"] == task_id)

    def subject(self):
        """HEAD's subject."""
        return sh(self.repo, "log", "-1", "--format=%s").strip()

    def open_batch(self, ids):
        """Open a batch and give each task a committed brief."""
        self.ok("batch-start", "--ids", ids)
        for task_id in ids.split(","):
            self.save_brief(task_id, "# %s\nbrief\n" % task_id)

    def saved_review(self, verdict, proposal, title="M0 Foundation", extra="", batch="B001", must=True):
        """Write a review as arg-review does (facts block, proposal, lane pairs line), save it (must: and assert the
        save succeeded); returns its path."""
        path = "docs/features/batches/%s.review.md" % batch
        ids = [i.strip() for i in proposal.split(",") if i.strip()]
        line = arg.lane_pairs(self.repo, self.reg(), ids)[0]
        self.write(path, "# %s review — %s — %s\nreviewed today\n\n## 6. Proposed next batch\nproposal: [%s]\n%s\n%s" %
                   (batch, title, verdict, proposal, line, extra))
        self.ok("batch-facts", batch, "--write", path)
        if must:
            self.ok("save-review", batch, path)
        else:
            self.run_arg("save-review", batch, path)
        return path

    def save_brief(self, task_id, text):
        """Write a task's brief and commit it with save-brief (a Diagnosis citation and a Searched: line are added
        when the text has none: save-brief requires both)."""
        self.write("docs/features/briefs/%s.md" % task_id, text + ("" if "Searched:" in text else BRIEF_FACTS))
        self.ok("save-brief", task_id)


BRIEF_FACTS = ("\n## Diagnosis\n- `docs/features/registry.yaml:1` opens the registry.\n\n"
               "Searched: `git grep -n no-such-helper-anywhere`\n")


class LintTest(ArgCase):
    def test_clean_registry_passes(self):
        self.assertIn("registry: ok", self.ok("check"))

    def mutate_and_lint(self, change):
        """Apply change(reg) on disk and return the problems check prints."""
        reg = self.reg()
        change(reg)
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        code, out, _ = self.run_arg("check")
        self.assertEqual(code, 1)
        return out

    def test_each_rule_has_a_red_proof(self):
        cases = [
            (lambda r: r["tasks"].append(dict(r["tasks"][1])), "listed twice"),
            (lambda r: r["tasks"][1].update(id="M1.9"), "id must be"),
            (lambda r: r["tasks"][1].update(status="doing"), "status 'doing'"),
            (lambda r: r["tasks"][1].update(depends_on=["M9.9"]), "does not exist"),
            (lambda r: r["tasks"][1].update(depends_on=["M0.3"]), "dependency cycle"),
            (lambda r: r["caps"].pop("groupMax"), "caps.groupMax"),
            (lambda r: r["tasks"][2].update(status="done"), "without docs/features/reports/M0.3.md"),
            (lambda r: r["tasks"][1].update(status="in-progress"), "without docs/features/briefs/M0.2.md"),
            (lambda r: r["tasks"][1].update(batch="B007"), "names batch B007"),
            (lambda r: r["batches"].append({"id": "B001", "status": "closed", "tasks": []}), "without a verdict"),
        ]
        for change, expected in cases:
            self.assertIn(expected, self.mutate_and_lint(change), expected)
            self.write(check.REGISTRY, HEADER + yaml.safe_dump(REGISTRY, sort_keys=False))

    def test_caps_lanes_is_required_and_in_progress_does_not_stand_in_for_it(self):
        self.assertIn("problem: caps.lanes is missing", self.mutate_and_lint(lambda r: r["caps"].pop("lanes")))
        self.assertIn("problem: caps.lanes is missing",
                      self.mutate_and_lint(lambda r: r["caps"].update(inProgress=1)))


class ReadCommandsTest(ArgCase):
    def test_status_order_and_show(self):
        self.assertIn("[~] M0  Foundation", self.ok("status"))
        short = self.ok("status-short")
        self.assertIn("M0.2", short)
        self.assertNotIn("M4.1", short)  # the POOL shows counts only in the short form
        order = self.planned()
        self.assertLess(order.index("M0.2"), order.index("M0.3"))
        self.assertNotIn("M4.1", order)  # a planned milestone's task waits until it is pulled into a batch
        self.assertIn("brief file: docs/features/briefs/M0.2.md (missing)", self.ok("show", "M0.2"))
        self.assertIn("no task M9.1", self.refused("show", "M9.1"))

    def pool_text(self, status):
        """The POOL block of `status --no-color` when the one M4 row has the given status."""
        reg = self.reg()
        next(t for t in reg["tasks"] if t["id"] == "M4.1")["status"] = status
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        out = self.ok("--no-color", "status")
        return " ".join(out[out.index("POOL") - 4:].split())

    def test_pool_settled_when_every_row_is_done_or_cancelled(self):
        for status in ("done", "cancelled"):
            text = self.pool_text(status)
            self.assertIn("[x] POOL M4", text)
            self.assertIn("empty: every row done or cancelled; a batch review proposes new rows, the user approves",
                          text)
            self.assertNotIn("NOT scheduled", text)

    def test_pool_settled_keeps_the_old_output_with_a_backlog_row(self):
        self.assertIn("[x] POOL M4", self.pool_text("done"))  # the contrast: a settled pool is drawn differently
        text = self.pool_text("backlog")
        self.assertIn("[ ] POOL M4", text)
        self.assertIn("NOT scheduled: a batch review proposes a row, the user approves", text)

    def test_pool_with_no_rows_is_not_drawn_as_settled(self):
        reg = self.reg()
        reg["tasks"] = [t for t in reg["tasks"] if t.get("milestone") != "M4"]
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        out = " ".join(self.ok("--no-color", "status").split())
        self.assertIn("[ ] POOL M4", out)
        self.assertIn("empty: no rows yet; a batch review proposes a row, the user approves", out)
        self.assertNotIn("[x] POOL", out)

    def test_long_exit_conditions_are_wrapped(self):
        reg = self.reg()
        reg["milestones"][0]["exit"] = "every word of a long exit condition " * 8
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        for command in ("status", "next"):
            self.assertLessEqual(max(len(line) for line in self.ok(command).splitlines()), 80, command)

    def test_next_names_a_started_group_by_its_ids(self):
        self.open_batch("M0.4,M0.5")
        self.ok("start", "M0.4,M0.5")
        out = self.ok("next")
        self.assertIn("NEXT    M0.4,M0.5  [T1 fix]  typo / wrap", out)
        self.assertIn("/arg-implement M0.4,M0.5", out)

    def test_next_without_a_batch_suggests_one(self):
        out = self.ok("next")
        self.assertIn("NO OPEN BATCH", out)
        self.assertIn("make start-batch IDS=M0.2", out)

    def test_next_walks_the_task_runbook(self):
        self.open_batch("M0.2")
        out = self.ok("next")
        self.assertRegex(out, r"1\. BRIEF +\[x\]")
        self.assertIn("make start-task ID=M0.2", out)
        self.assertIn("<- YOU ARE HERE", out.split("2. START")[1].splitlines()[0])


class ColorAndWidthTest(ArgCase):
    def test_parse_color_choice_strips_the_flags_wherever_they_are(self):
        cases = [(["status"], "auto", ["status"]), (["--color", "status"], "always", ["status"]),
                 (["status", "--color", "never"], "never", ["status"]),
                 (["--color=NEVER", "status"], "never", ["status"]),
                 (["--no-color", "show", "M0.2"], "never", ["show", "M0.2"]),
                 (["--color", "always", "--no-color", "order"], "never", ["order"])]
        for argv, choice, rest in cases:
            self.assertEqual(arg.parse_color_choice(argv), (choice, rest), argv)

    def test_color_choice_decides_whatever_the_environment_says(self):
        with mock.patch.dict(os.environ, {"NO_COLOR": "1"}):
            self.assertIn("\x1b[", self.ok("--color", "always", "status"))
            self.assertIn("\x1b[", self.ok("status", "--color=always"))
            self.assertNotIn("\x1b[", self.ok("status"))  # auto: NO_COLOR, and not a terminal either
        self.assertNotIn("\x1b[", self.ok("--no-color", "status"))
        self.assertNotIn("\x1b[", self.ok("--color=never", "status"))
        self.assertNotIn("\x1b[", self.ok("status"))  # auto, and the output is not a terminal

    def test_the_palette_has_the_f428_codes(self):
        check.configure_colors(True)
        self.assertEqual((check.Clr.BYIT, check.Clr.BYEL, check.Clr.HBLU), ("\033[1;3;33m", "\033[1;33m", "\033[94m"))
        check.configure_colors(False)
        self.assertEqual((check.Clr.BYIT, check.Clr.BYEL, check.Clr.HBLU), ("", "", ""))

    def test_terminal_width_asks_columns_then_the_terminal_then_the_default(self):
        self.assertEqual(arg.terminal_width(), 80)
        with mock.patch.dict(os.environ, {"COLUMNS": "nope"}), mock.patch("builtins.open", side_effect=OSError), \
                mock.patch.object(arg.shutil, "get_terminal_size", return_value=os.terminal_size((91, 24))):
            self.assertEqual(arg.terminal_width(), 91)
        with mock.patch.dict(os.environ, {"COLUMNS": ""}), mock.patch("builtins.open", side_effect=OSError), \
                mock.patch.object(arg.shutil, "get_terminal_size", side_effect=ValueError):
            self.assertEqual(arg.terminal_width(), 120)

    def test_columns_beats_the_controlling_terminal(self):
        with mock.patch("builtins.open", mock.mock_open()), \
                mock.patch.object(arg.os, "get_terminal_size", return_value=os.terminal_size((200, 24))):
            self.assertEqual(arg.terminal_width(), 80)  # COLUMNS=80 from setUp
            with mock.patch.dict(os.environ, {"COLUMNS": ""}):
                self.assertEqual(arg.terminal_width(), 200)

    def test_status_rows_follow_the_terminal_width(self):
        reg = self.reg()
        reg["tasks"][1]["title"] = "a title that goes on " * 8
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        for columns in ("80", "100"):
            with mock.patch.dict(os.environ, {"COLUMNS": columns}):
                lines = self.ok("status").splitlines()
                self.assertLessEqual(max(len(line) for line in lines), int(columns), columns)

    def test_help_names_the_color_options(self):
        with self.assertRaises(SystemExit), contextlib.redirect_stdout(io.StringIO()) as out:
            arg.main(["--help"])
        self.assertIn("--color", out.getvalue())
        self.assertIn("--no-color", out.getvalue())


GOLDEN_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "golden")
LONG_NOTES = ("Decided with the user on 2026-12-08: show the brief of every task before its row; keep the exit "
              "conditions in the registry, never in the console. " * 3).strip()
GOLDEN = {
    "caps": {"lanes": 1, "batchTasks": 8, "groupMax": 2, "workNoGo": 3, "testsNoGo": 4, "openFixes": 10,
             "bundleItems": 6},
    "milestones": [{"id": "M0", "name": "Foundation", "exit": "seeded and served", "status": "open"},
                   {"id": "M1", "name": "Analytics", "exit": "dashboard", "status": "planned"},
                   {"id": "M4", "name": "Backlog", "exit": "-", "status": "planned"}],
    "batches": [{"id": "B001", "milestone": "M0", "status": "open", "base": "50e700cd1234567890", "openedAt":
                 "2026-12-08T09:00+01:00", "tasks": ["M0.1", "M0.2", "M0.3", "M0.4", "M0.5", "M1.1"]}],
    "tasks": [
        {"id": "M0.1", "milestone": "M0", "title": "Schema for daily rows", "tier": "T2", "kind": "feature",
         "status": "done", "depends_on": [], "brief": "docs/features/briefs/M0.1.md", "startedAt":
         "2026-12-08T09:10+01:00", "doneAt": "2026-12-08T10:40+01:00"},
        {"id": "M0.2", "milestone": "M0", "title": "Seeder: import the archive into Postgres with before and after "
         "tables, see docs/PROJECT.md and tools/arg.py (F-12)", "tier": "T2", "kind": "feature", "status":
         "in-progress", "depends_on": ["M0.1"], "brief": "docs/features/briefs/M0.2.md", "startedAt":
         "2026-12-08T11:00+01:00", "rejections": {"work": 2, "tests": 1}, "notes": LONG_NOTES},
        {"id": "M0.3", "milestone": "M0", "title": "Blob store", "tier": "T2", "kind": "feature", "status": "ready",
         "depends_on": ["M0.2"]},
        {"id": "M0.4", "milestone": "M0", "title": "Typo in the README", "tier": "T1", "kind": "fix",
         "status": "ready", "depends_on": ["M0.2", "M0.3"]},
        {"id": "M0.5", "milestone": "M0", "title": "Restore check on the server", "tier": "T0", "kind": "docs",
         "status": "blocked", "depends_on": [], "notes": "waiting for the user's go-ahead"},
        {"id": "M1.1", "milestone": "M1", "title": "Weekly rollup", "tier": "T2", "kind": "feature",
         "status": "ready", "depends_on": ["M0.3"]},
        {"id": "M4.1", "milestone": "M4", "title": "Sleep stages", "tier": "T2", "kind": "feature",
         "status": "backlog", "depends_on": []},
        {"id": "M4.2", "milestone": "M4", "title": "A very long idea for the pool that is cut to one line "
         "with an ellipsis instead of being wrapped over several lines", "tier": "T2", "kind": "feature",
         "status": "backlog", "depends_on": []},
    ],
}
FALSIFIER = ("# M0.1 — falsifier\n\n## Round 1 — abc (first pass)\n**CODE:** NO-GO\n**TASK:** NO-GO\n\n"
             "## Round 2 — def (re-check)\n**CODE:** GO\n**TASK:** GO\n**Experiment:** undid the mapping.\n"
             + EXPERIMENTS)


class GoldenCase(ArgCase):
    """A registry with every kind of row, a batch in flight and files on disk; output is compared with goldens."""

    def setUp(self):
        super().setUp()
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(GOLDEN, sort_keys=False))
        self.write("docs/features/briefs/M0.1.md", "brief\n")
        self.write("docs/features/briefs/M0.2.md", "brief\n")
        self.write("docs/features/runs/M0.1/falsifier.md", FALSIFIER)
        self.commit("docs: golden registry")


class TodoTest(GoldenCase):
    """arg.py todo: the orchestrator's TODO panel is one OMP init call rebuilt from the open batch."""

    def todo(self, *argv):
        return json.loads(self.ok("todo", *argv))

    def status_rows(self):
        """(status, id) of the open batch's rows as status-short lists them."""
        out = self.ok("--no-color", "status-short")
        block = out.split("\n\n[~] M")[0]
        return re.findall(r"^ {6}(\S+) +(M\d+\.\d+) ", block, re.M)

    def test_the_call_has_the_shape_the_omp_todo_tool_takes(self):
        call = self.todo()
        self.assertEqual(sorted(call), ["list", "op"])
        self.assertEqual(call["op"], "init")
        for phase in call["list"]:
            self.assertEqual(sorted(phase), ["items", "phase"])
            self.assertIsInstance(phase["phase"], str)
            self.assertTrue(phase["items"])
            for item in phase["items"]:
                self.assertIsInstance(item, str)
                self.assertNotIn("\n", item)
                self.assertLessEqual(len(item), len("M0.2 ") + arg.TODO_TITLE)

    def test_every_open_row_of_status_short_is_one_item_in_batch_order(self):
        phases = {p["phase"].rsplit(" · ", 1)[1]: [i.split()[0] for i in p["items"]] for p in self.todo()["list"]}
        rows = self.status_rows()
        self.assertEqual(phases["in progress"], [i for s, i in rows if s == "in-progress"])
        self.assertEqual(phases["ready"], [i for s, i in rows if s == "ready"])
        self.assertEqual(phases["blocked, questions for you"], [i for s, i in rows if s == "blocked"])
        self.assertEqual(self.todo()["list"][-1]["items"], list(arg.TODO_CLOSE))
        self.assertEqual(list(phases), ["in progress", "ready", "blocked, questions for you", "close"])

    def test_the_phase_names_carry_the_settled_count_of_status_short(self):
        settled = re.search(r"(\d+/\d+) settled", self.ok("--no-color", "status-short")).group(1)
        self.assertEqual(self.todo()["list"][0]["phase"], "B001 %s settled · in progress" % settled)

    def test_a_registry_change_is_in_the_next_call(self):
        self.ok("block", "M0.3", "--why", "a question")
        phases = {p["phase"].rsplit(" · ", 1)[1]: [i.split()[0] for i in p["items"]] for p in self.todo()["list"]}
        self.assertEqual(phases["blocked, questions for you"], ["M0.3", "M0.5"])
        self.assertNotIn("M0.3", phases["ready"])
        self.assertIn("B001 3/6 settled", self.todo()["list"][0]["phase"])

    def test_an_empty_phase_is_left_out(self):
        self.ok("unblock", "M0.5", "--why", "answered")
        self.assertNotIn("blocked", " ".join(p["phase"] for p in self.todo()["list"]))

    def test_no_open_batch_clears_the_list(self):
        reg = self.reg()
        for batch in reg["batches"]:
            batch["status"] = "closed"
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.assertEqual(self.todo(), {"op": "rm"})

    def test_plain_lists_the_same_items_with_the_first_in_progress(self):
        items = [i for p in self.todo()["list"] for i in p["items"]]
        lines = [line.split("\t") for line in self.ok("todo", "--plain").splitlines()]
        self.assertEqual([line[2] for line in lines], items)
        self.assertEqual([line[0] for line in lines], ["in_progress"] + ["pending"] * (len(items) - 1))


class StatusGoldenTest(GoldenCase):
    def test_status_plain(self):
        self.assert_golden("status.txt", self.ok("status"))

    def test_status_colored(self):
        self.assert_golden("status.color.txt", self.ok("--color", "always", "status"))

    def test_status_short_plain(self):
        self.assert_golden("status-short.txt", self.ok("status-short"))

    def test_status_short_colored(self):
        self.assert_golden("status-short.color.txt", self.ok("--color", "always", "status-short"))

    def test_no_line_is_wider_than_the_terminal_and_a_long_title_hangs_at_27(self):
        for command in ("status", "status-short"):
            lines = self.ok("--no-color", command).splitlines()
            self.assertLessEqual(max(len(line) for line in lines), 80, command)
        lines = self.ok("--no-color", "status").splitlines()
        first = next(n for n, line in enumerate(lines) if "Seeder: import" in line)
        self.assertEqual(lines[first].index("Seeder"), 27)
        for line in lines[first + 1:first + 3]:
            self.assertRegex(line, r"^ {27}\S")
        self.assertNotIn("\x1b[", "\n".join(lines))

    def test_an_id_without_a_brief_is_italic_and_one_with_a_brief_is_not(self):
        out = self.ok("--color", "always", "status")
        self.assertIn("\x1b[1;3;33mM0.3   \x1b[0m", out)
        self.assertIn("\x1b[1;33mM0.2   \x1b[0m", out)
        self.assertNotIn("\x1b[1;3;33mM0.2", out)
        self.write("docs/features/briefs/M0.3.md", "brief\n")
        self.assertIn("\x1b[1;33mM0.3   \x1b[0m", self.ok("--color", "always", "status"))
        self.assertIn("M0.3   ", self.ok("--no-color", "status"))

    def test_unmet_dependencies_and_rejections_end_the_row(self):
        out = self.ok("--no-color", "status")
        self.assertIn("[after M0.2, M0.3]", out)
        self.assertIn("rejected x2", out)  # the work NO-GOs; the tests ones stay off the row
        self.assertNotIn("rejected x1", out)
        self.assertNotIn("[after M0.1]", out)  # M0.1 is done: it holds nothing back

    def test_marks_summaries_and_the_pool(self):
        out = self.ok("--no-color", "status-short")
        self.assertIn("[~] M0  Foundation\n      ready x2 · in-progress x1 · done x1 · blocked x1", out)
        self.assertIn("[ ] M1  Analytics", out)
        self.assertIn("[ ] POOL M4  Backlog", out)
        self.assertIn("      backlog x2", out)
        self.assertIn("M4.2", self.ok("--no-color", "status"))
        self.assertIn("…", self.ok("--no-color", "status"))  # a pool row is cut with an ellipsis

    def test_a_finished_task_never_shows_after_even_with_an_open_dependency(self):
        reg = self.reg()
        reg["tasks"][0]["depends_on"] = ["M0.3"]  # M0.1 is done, M0.3 is not
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        row = next(line for line in self.ok("--no-color", "status").splitlines() if "M0.1 " in line)
        self.assertNotIn("[after", row)

    def test_the_batch_block_has_a_scorecard_from_the_registry_and_the_falsifier_file(self):
        out = self.ok("--no-color", "status")
        self.assertIn("[~] B001  milestone M0", out)
        self.assertIn("tasks done            1/6", out)
        self.assertIn("max 2  mean 2.0", out)
        self.assertIn("falsifier NO-GOs      2", out)  # CODE and TASK of round 1
        self.assertIn("M0.1=1.5", out)

    def test_a_long_wall_clock_line_wraps_under_its_label(self):
        reg = self.reg()
        for n in range(10, 22):
            reg["tasks"].append({"id": "M0.%d" % n, "milestone": "M0", "title": "t", "tier": "T0", "kind": "fix",
                                 "status": "done", "depends_on": [], "startedAt": "2026-12-08T09:00+01:00",
                                 "doneAt": "2026-12-08T09:30+01:00"})
            reg["batches"][0]["tasks"].append("M0.%d" % n)
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        lines = self.ok("--no-color", "status").splitlines()
        self.assertLessEqual(max(len(line) for line in lines), 80)
        at = next(n for n, line in enumerate(lines) if "wall clock" in line)
        self.assertRegex(lines[at + 1], r"^ {24}M0\.\d+=")


WRITE_COMMANDS = [
    ["check"], ["add", "--milestone", "M0", "--title", "new thing", "--tier", "T1", "--kind", "fix", "--fixes", "none",
     "--notes", "n"],
    ["add", "--milestone", "M9", "--title", "x", "--tier", "T1", "--kind", "fix"],
    ["add", "--milestone", "M4", "--title", "pool", "--tier", "T2", "--kind", "feature", "--backlog"],
    ["promote", "M4.1"], ["promote", "M0.2"], ["retier", "M0.4", "T1"], ["reject", "M0.5", "--class", "work"],
    ["reject", "M0.5", "--class", "tests"], ["block", "M0.5", "--why", "stuck"], ["unblock", "M0.5", "--why", "ok"],
    ["note", "M0.5", "hello"], ["depends", "M0.5", "--add", "M0.4"], ["cancel", "M0.7", "--why", "dup"],
    ["fail", "M9.9", "--why", "x"], ["batch-start", "--ids", "M0.2,M0.4"], ["batch-add", "M0.3"],
    ["batch-add", "M4.2", "--next"], ["batch-remove", "M4.2"], ["start", "M0.4"], ["start", "M0.2"], ["end", "M0.4"],
    ["batch-facts", "B001"], ["check"], ["save-brief", "M0.3"], ["show", "M0.2"]]


class WriteCommandsGoldenTest(ArgCase):
    """check and every write command print the same bytes as before the console port (golden made at BASE)."""

    def normalized(self, text):
        """The text without shas and dates (they differ per run)."""
        return re.sub(r"\b[0-9a-f]{7,40}\b", "SHA", re.sub(r"\d{4}-\d\d-\d\d(T[\d:.+-]+)?", "TS", text))

    def test_check_and_write_commands_are_byte_identical_to_base(self):  # passes-at-base: the golden is BASE's output
        reg = self.reg()
        reg["tasks"] += [
            {"id": "M0.6", "milestone": "M0", "title": "blocked one", "tier": "T1", "kind": "fix", "status": "blocked",
             "depends_on": [], "notes": "x" * 500},
            {"id": "M0.7", "milestone": "M0", "title": "dup", "tier": "T1", "kind": "fix", "status": "ready",
             "depends_on": []},
            {"id": "M4.2", "milestone": "M4", "title": "idea2", "tier": "T1", "kind": "fix", "status": "backlog",
             "depends_on": []}]
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.commit("docs: more rows")
        blocks = []
        for argv in WRITE_COMMANDS:
            code, out, err = self.run_arg(*argv)
            blocks.append("$ %s -> %s\n%s--err--\n%s" % (" ".join(argv), code, out, err))
        text = self.normalized("".join(blocks))
        self.assert_golden("write-commands.txt", text)


class NextGoldenTest(GoldenCase):
    def test_next_plain(self):
        self.assert_golden("next.txt", self.ok("next"))

    def test_next_colored(self):
        self.assert_golden("next.color.txt", self.ok("--color", "always", "next"))

    def test_next_asks_the_architect_for_a_missing_brief(self):
        reg = self.reg()
        reg["tasks"][1].update(status="done", doneAt="2026-12-08T12:00+01:00")
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        self.assert_golden("next-brief.txt", self.ok("next"))

    def test_the_runbook_marks_the_stage_you_are_at_and_names_the_three_lanes(self):
        out = self.ok("next")
        self.assertRegex(out, r"1\. BRIEF +\[x\]\n +docs/features/briefs/M0\.2\.md")
        self.assertRegex(out, r"2\. START +\[x\]\n +M0\.2 is in-progress +since 2026-12-08T11:00\+01:00")
        self.assertRegex(out, r"3\. IMPLEMENT +\[ \] <- YOU ARE HERE")
        self.assertEqual(out.count("<- YOU ARE HERE"), 1)
        for line in ("Sonnet bypass -> /arg-implement M0.2", "agy -> /arg-implement M0.2",
                     "omp -> /skill:arg-implement M0.2"):
            self.assertIn(line, out)
        self.assertIn("lane A (Claude Code)", out)
        self.assertIn("lane B (Antigravity)", out)
        self.assertIn("omp (Oh My Pi)", out)

    def test_a_brief_on_disk_but_not_registered_says_start_records_it(self):
        out = self.ok("next")
        self.assertNotIn("not yet registered", out)
        reg = self.reg()
        del reg["tasks"][1]["brief"]
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        self.assertIn("(on disk, not yet registered — `start` records it)", self.ok("next"))

    def test_a_fix_groups_notes_carry_the_task_id(self):
        reg = self.reg()
        reg["tasks"][1]["status"] = "done"
        reg["tasks"][3].update(status="in-progress", group="M0.4,M0.5", notes="first note")
        reg["tasks"][4].update(status="in-progress", group="M0.4,M0.5", notes="second note")
        reg["batches"][0]["tasks"] = ["M0.4", "M0.5"]
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        out = self.ok("--no-color", "next")
        self.assertIn("notes   M0.4: first note", out)
        self.assertIn("        M0.5: second note", out)

    def test_long_notes_are_cut_with_the_pointer_to_show(self):
        out = self.ok("next")
        self.assertIn("…\n        (`make show ID=M0.2` for the rest)", out)
        reg = self.reg()
        reg["tasks"][1]["notes"] = "short note"
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        out = self.ok("next")
        self.assertIn("notes   short note", out)
        self.assertNotIn("make show", out)

    def test_no_line_is_wider_than_the_terminal(self):
        for command in ("next",):
            self.assertLessEqual(max(len(line) for line in self.ok("--no-color", command).splitlines()), 80)

    def test_a_task_not_started_shows_the_start_command(self):
        reg = self.reg()
        reg["tasks"][1]["status"] = "done"
        reg["tasks"][2]["brief"] = "docs/features/briefs/M0.3.md"
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        self.write("docs/features/briefs/M0.3.md", "brief\n")
        out = self.ok("next")
        self.assertIn("YOU: make start-task ID=M0.3", out)
        self.assertIn("first ready task of B001 in run order", out)
        self.assertNotIn("(on disk, not yet registered", out)


class OrderTest(ArgCase):
    def set_tasks(self, **depends):
        """Give tasks the dependencies {M0_3: [...]} and write the registry."""
        reg = self.reg()
        for key, deps in depends.items():
            self.row_of(reg, key.replace("_", ".")).update(depends_on=deps)
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))

    @staticmethod
    def row_of(reg, task_id):
        """A task row of a loaded registry."""
        return next(t for t in reg["tasks"] if t["id"] == task_id)

    def test_the_task_that_unblocks_most_goes_first_then_registry_order(self):
        self.set_tasks(M0_3=["M0.2", "M0.5"], M0_4=["M0.5"])
        self.assertEqual(self.planned(), ["M0.5", "M0.2", "M0.3", "M0.4"])  # M0.5 unblocks two, M0.2 only one
        self.set_tasks(M0_3=["M0.2"], M0_4=[])
        self.assertEqual(self.planned(), ["M0.2", "M0.3", "M0.4", "M0.5"])  # M0.2 unblocks one: first; the rest by row

    def test_the_batch_run_order_beats_weight_and_tasks_outside_the_batch_come_after(self):
        self.set_tasks(M0_3=["M0.4"])
        self.ok("batch-start", "--ids", "M0.5,M0.4")
        self.assertEqual(self.planned(), ["M0.5", "M0.4", "M0.2", "M0.3"])  # M0.4 unblocks two, M0.5 runs first

    def test_order_agrees_with_next_on_the_first_batch_task(self):
        self.set_tasks(M0_3=["M0.4"])
        self.open_batch("M0.5,M0.4")
        self.assertEqual(self.planned()[0], "M0.5")
        self.assertIn("NEXT    M0.5", self.ok("next"))

    def test_a_running_task_fills_step_one(self):
        self.open_batch("M0.4,M0.2")
        self.ok("start", "M0.4")
        self.assertEqual(self.planned()[0], "M0.4")

    def test_a_row_shows_step_lane_kind_state_and_what_it_waits_on(self):
        out = self.ok("--no-color", "order")
        self.assertIn("Autonomics order — 1 lane(s) over milestone M0", out)
        self.assertIn("lane 1 = this checkout", out)
        self.assertRegex(out, r"1\. lane 1  - +M0\.2 +feature +schema +ready")
        self.assertRegex(out, r"lane 1  - +M0\.3 +feature +seeder +waits  after M0\.2")
        self.assertIn("A step is a slot, not a duration", out)
        self.assertIn("tools/resource-lock.sh", out)

    def test_a_dependency_that_will_never_finish_leaves_a_stuck_row(self):
        self.ok("batch-start", "--ids", "M0.2")
        self.ok("fail", "M0.2", "--why", "gave up")
        out = self.ok("--no-color", "order")
        self.assertIn("stuck  M0.3  waits on M0.2 (failed, M0) — nothing open will finish it", out)
        self.assertNotIn("lane 1  M0.3", out)

    def test_a_cancelled_dependency_is_not_stuck_and_a_blocked_task_says_why(self):
        self.ok("batch-start", "--ids", "M0.2")
        self.ok("cancel", "M0.2", "--why", "superseded")
        self.ok("block", "M0.4", "--why", "waiting for the user")
        with mock.patch.dict(os.environ, {"COLUMNS": "140"}):
            out = self.ok("--no-color", "order")
        self.assertNotIn("stuck", out)
        self.assertRegex(out, r"M0\.3 +feature +seeder +ready")
        self.assertIn("blocked: ", out)
        self.assertIn("waiting for the user", out)

    def test_a_blocked_task_with_an_open_dependency_waits_instead_of_saying_blocked(self):
        reg = self.reg()
        self.row_of(reg, "M0.4")["status"] = "blocked"
        self.row_of(reg, "M0.4")["depends_on"] = ["M0.3"]
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        out = self.ok("--no-color", "order")
        self.assertRegex(out, r"M0\.4 +fix +typo +waits")
        self.assertNotIn("blocked:", out)

    def test_a_long_after_list_is_cut_instead_of_overflowing(self):
        reg = self.reg()
        for n in range(10, 15):
            reg["tasks"].append({"id": "M0.%d" % n, "milestone": "M0", "title": "t", "tier": "T0", "kind": "fix",
                                 "status": "ready", "depends_on": []})
        self.row_of(reg, "M0.5")["depends_on"] = ["M0.%d" % n for n in range(10, 15)] + ["M0.2", "M0.3"]
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        lines = self.ok("--no-color", "order").splitlines()
        self.assertLessEqual(max(len(line) for line in lines), 80)
        self.assertTrue(any("after M0.10" in line and "…" in line for line in lines))

    def test_nothing_open_says_so(self):
        reg = self.reg()
        for task in reg["tasks"]:
            task["status"] = "done"
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        self.assertIn("nothing left to run in the open milestone", self.ok("order"))

    def test_a_long_title_is_cut_with_an_ellipsis_to_fit_the_terminal(self):
        reg = self.reg()
        self.row_of(reg, "M0.3")["title"] = "a title that never ends " * 6
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        lines = self.ok("--no-color", "order").splitlines()
        self.assertLessEqual(max(len(line) for line in lines), 80)
        self.assertTrue(any("…" in line for line in lines))


class RunOrderTest(ArgCase):
    """make order, make next and make start-task read one run order: the open batch's batch.tasks."""

    def setUp(self):
        super().setUp()
        reg = self.reg()
        reg["caps"]["groupMax"] = 4
        reg["tasks"] += [{"id": "M0.%d" % n, "milestone": "M0", "title": "fix %d" % n, "tier": "T1", "kind": "fix",
                          "status": "ready", "depends_on": []} for n in (6, 7)]
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.commit("docs: more fix rows")

    def next_ids(self):
        """The ids make next names."""
        return re.search(r"NEXT +(\S+)", self.ok("--no-color", "next")).group(1)

    def test_batch_add_next_runs_first_in_order(self):  # passes-at-base: 42108b7 sorts by batch.tasks first
        self.ok("batch-start", "--ids", "M0.4,M0.5")
        self.ok("batch-add", "M0.2", "--next")
        self.assertEqual(self.planned()[0], "M0.2")

    def test_next_and_step_one_agree_when_weight_rows_and_a_blocked_head_disagree(self):
        self.ok("batch-start", "--ids", "M0.4,M0.5,M0.2")
        self.ok("block", "M0.4", "--why", "a question")  # first in batch.tasks, no dependencies, cannot run
        self.assertEqual(self.next_ids(), "M0.5")
        self.assertEqual(self.planned()[0], "M0.5")  # M0.2 unblocks more and is an older row: neither wins

    def test_a_backlog_task_first_in_the_batch_is_step_one(self):  # passes-at-base: 42108b7 sorts by batch.tasks
        self.open_batch("M4.1,M0.4")
        self.assertEqual(self.planned()[0], "M4.1")
        self.assertEqual(self.next_ids(), "M4.1")

    def test_fix_tasks_adjacent_in_order_but_not_in_the_batch_are_no_group(self):
        self.ok("batch-start", "--ids", "M0.4,M0.2,M0.5")
        self.ok("block", "M0.2", "--why", "a question")
        out = self.ok("--no-color", "order")
        self.assertEqual(self.planned()[:2], ["M0.4", "M0.5"])
        self.assertNotIn("group", out)
        self.assertIn("consecutive", self.refused("start", "M0.4,M0.5"))

    def test_consecutive_fix_tasks_of_the_batch_are_one_group_that_start_task_takes(self):
        self.open_batch("M0.5,M0.6,M0.7,M0.2")
        out = self.ok("--no-color", "order")
        self.assertEqual(out.count("group"), 1, out)
        self.assertRegex(out, r"group: make start-task ID=M0\.5,M0\.6,M0\.7\n +1\. lane 1  b1 +M0\.5")
        reg = self.reg()
        batch = reg["batches"][0]
        self.assertEqual(arg.group_problems(reg, batch, [self.row(i) for i in ("M0.5", "M0.6", "M0.7")]), [])
        self.ok("start", "M0.5,M0.6,M0.7")

    def test_a_group_never_outgrows_the_cap_or_takes_a_dependent(self):
        self.ok("batch-start", "--ids", "M0.5,M0.6,M0.7,M0.4")
        self.ok("depends", "M0.7", "--add", "M0.6")
        out = self.ok("--no-color", "order")
        self.assertIn("group: make start-task ID=M0.5,M0.6\n", out)
        self.assertIn("group: make start-task ID=M0.7,M0.4\n", out)
        self.ok("depends", "M0.7", "--remove", "M0.6")
        self.ok("cap", "groupMax", "3")
        out = self.ok("--no-color", "order")
        self.assertIn("group: make start-task ID=M0.5,M0.6,M0.7\n", out)
        self.assertEqual(out.count("group"), 1, out)

    def test_each_row_shows_its_batch_position_or_a_dash(self):
        self.ok("batch-start", "--ids", "M0.4,M0.2")
        out = self.ok("--no-color", "order")
        self.assertRegex(out, r"1\. lane 1  b1 +M0\.4 ")
        self.assertRegex(out, r"lane 1  b2 +M0\.2 ")
        self.assertRegex(out, r"lane 1  - +M0\.5 ")

    def test_batch_move_reorders_in_one_commit_without_an_added_section(self):
        self.ok("batch-start", "--ids", "M0.4,M0.5,M0.2")
        plan, before = self.read("docs/features/batches/B001.md"), self.head()
        self.ok("batch-move", "M0.2", "--next")
        self.assertEqual(self.reg()["batches"][0]["tasks"], ["M0.2", "M0.4", "M0.5"])
        self.assertEqual(self.subject(), "batch(B001): moved M0.2 to run next")
        self.assertEqual(sh(self.repo, "rev-parse", "HEAD~1").strip(), before)
        self.assertEqual(self.read("docs/features/batches/B001.md"), plan)
        self.assertEqual(self.planned()[0], "M0.2")
        self.ok("batch-move", "M0.5", "--before", "M0.4")
        self.assertEqual(self.reg()["batches"][0]["tasks"], ["M0.2", "M0.5", "M0.4"])
        self.assertEqual(self.subject(), "batch(B001): moved M0.5 before M0.4")
        self.assertIn("registry: ok", self.ok("check"))

    def test_batch_move_refusals(self):
        self.assertIn("no batch is open", self.refused("batch-move", "M0.2", "--next"))
        self.ok("batch-start", "--ids", "M0.4,M0.5,M0.2")
        self.ok("cancel", "M0.5", "--why", "x")
        err = self.refused("batch-move", "M0.3,M0.5", "--next")
        self.assertIn("M0.3 is not in B001", err)
        self.assertIn("M0.5 is cancelled", err)
        self.assertIn("M0.6 is not in B001", self.refused("batch-move", "M0.4", "--before", "M0.6"))
        self.assertIn("already", self.refused("batch-move", "M0.4", "--next"))
        self.assertIn("M0.4 is moved", self.refused("batch-move", "M0.4", "--before", "M0.4"))
        with self.assertRaises(SystemExit), contextlib.redirect_stderr(io.StringIO()):
            self.run_arg("batch-move", "M0.4")  # --next or --before is required


class OrderGoldenTest(GoldenCase):
    def test_order_plain(self):
        self.assert_golden("order.txt", self.ok("order"))

    def test_order_colored(self):
        self.assert_golden("order.color.txt", self.ok("--color", "always", "order"))

    def test_no_line_is_wider_than_the_terminal(self):
        self.assertLessEqual(max(len(line) for line in self.ok("--no-color", "order").splitlines()), 80)


class ViewTest(ArgCase):
    def setUp(self):
        super().setUp()
        self.write("docs/features/briefs/M0.2.md", "# M0.2 brief\nthe brief text\n")
        self.write("docs/features/reports/M0.1.md", "# M0.1 report\nthe report text\n")

    def test_cat_prints_the_brief_or_report_of_a_task_a_conventional_name_or_a_path(self):
        for argv in (("brief", "M0.2"), ("brief", "docs/features/briefs/M0.2.md"), ("brief", "M0.2.md")):
            self.assertEqual(self.ok(*argv, "--cat"), "# M0.2 brief\nthe brief text\n", argv)
        self.assertEqual(self.ok("report", "--no-mdcat", "M0.1"), "# M0.1 report\nthe report text\n")

    def test_a_registered_path_wins_over_the_conventional_one(self):
        reg = self.reg()
        reg["tasks"][1]["brief"] = "docs/other/brief.md"
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        self.write("docs/other/brief.md", "registered\n")
        self.assertEqual(self.ok("brief", "M0.2", "--cat"), "registered\n")

    def test_a_missing_file_or_task_is_refused(self):
        self.assertIn("brief not found for task M0.3 (status: ready)", self.refused("brief", "M0.3", "--cat"))
        self.assertIn("report not found for task M0.2", self.refused("report", "M0.2", "--cat"))
        self.assertIn("brief not found for M9.9", self.refused("brief", "M9.9", "--cat"))
        self.assertIn("refused:", self.refused("report", "nothing.md", "--cat"))

    def test_mdcat_gets_the_theme_full_width_and_no_stdin_unless_a_terminal(self):
        calls, real_run = [], arg.subprocess.run

        def fake_run(command, **kwargs):
            """Record the mdcat call; git (which the tool also runs through subprocess) is the real one."""
            if command[0] != "/opt/mdcat":
                return real_run(command, **kwargs)
            calls.append((command, kwargs))
            return mock.Mock(returncode=0)
        with mock.patch.object(arg.shutil, "which", return_value="/opt/mdcat"), \
                mock.patch.object(arg, "detect_terminal_theme", return_value="light"), \
                mock.patch("sys.stdin", io.StringIO()), mock.patch.object(arg.subprocess, "run", side_effect=fake_run):
            code, out, _ = self.run_arg("brief", "M0.2")
        self.assertEqual((code, out), (0, ""))
        command, kwargs = calls[0]
        self.assertEqual(command, ["/opt/mdcat", "--theme", "light", "--full-width", "docs/features/briefs/M0.2.md"])
        self.assertEqual((kwargs["cwd"], kwargs["stdin"]), (self.repo, arg.subprocess.DEVNULL))

    def test_without_mdcat_the_file_is_printed_as_text(self):
        with mock.patch.object(arg.shutil, "which", return_value=None):
            self.assertEqual(self.ok("brief", "M0.2"), "# M0.2 brief\nthe brief text\n")

    def test_the_theme_follows_the_macos_appearance(self):
        for stdout, theme in (("Dark\n", "dark"), ("", "light")):
            with mock.patch.object(arg.sys, "platform", "darwin"), \
                    mock.patch.object(arg.subprocess, "run", return_value=mock.Mock(stdout=stdout)):
                self.assertEqual(arg.detect_terminal_theme(), theme)
        with mock.patch.object(arg.sys, "platform", "linux"):
            self.assertEqual(arg.detect_terminal_theme(), "dark")


class SimpleWritesTest(ArgCase):
    def test_add_commits_a_new_row(self):
        out = self.ok("add", "--milestone", "M0", "--title", "x", "--tier", "T1", "--kind", "fix", "--depends", "M0.2",
                      "--fixes", "none")
        self.assertEqual(out.splitlines()[-1], "M0.6")
        self.assertEqual(self.row("M0.6")["status"], "ready")
        self.assertEqual(self.subject(), "task(M0.6): added")
        self.assertTrue(self.read(check.REGISTRY).startswith(HEADER))
        self.assertEqual(sh(self.repo, "status", "--porcelain"), "")

    def test_add_to_the_backlog_and_refusals(self):
        self.ok("add", "--milestone", "M4", "--title", "y", "--tier", "T2", "--kind", "feature")
        self.assertEqual(self.row("M4.2")["status"], "backlog")
        self.assertIn("no milestone M7", self.refused("add", "--milestone", "M7", "--title", "z", "--tier", "T1",
                                                      "--kind", "fix"))
        self.assertIn("not the open batch", self.refused("add", "--milestone", "M0", "--title", "z", "--tier", "T1",
                                                         "--kind", "fix", "--batch", "B001",
                                                         "--fixes", "none"))

    def test_add_into_the_open_batch(self):
        self.ok("batch-start", "--ids", "M0.2")
        self.ok("add", "--milestone", "M0", "--title", "fix it", "--tier", "T1", "--kind", "fix", "--batch", "B001",
                "--fixes", "none")
        self.assertEqual(self.reg()["batches"][0]["tasks"], ["M0.2", "M0.6"])
        self.assertEqual(self.row("M0.6")["batch"], "B001")
        # M3.37: B008.md listed 14 of its 22 tasks, the rows added with --batch missing.
        self.assertIn("## Added %s\n- M0.6 T1 fix: fix it\n" % arg.now()[:10],
                      self.read("docs/features/batches/B001.md"))
        self.assertEqual(sh(self.repo, "status", "--porcelain"), "")

    def test_promote_retier_and_settle(self):
        self.ok("promote", "M4.1")
        self.assertEqual(self.row("M4.1")["status"], "ready")
        self.assertIn("not backlog", self.refused("promote", "M4.1"))
        self.ok("retier", "M0.5", "T2")
        self.assertIn("only ever raised", self.refused("retier", "M0.5", "T1"))
        self.ok("block", "M0.3", "--why", "which chart library?")
        self.assertEqual(self.row("M0.3")["status"], "blocked")
        self.assertIn("which chart library?", self.row("M0.3")["notes"])
        self.ok("cancel", "M0.4", "--why", "not needed")
        self.assertIn("already cancelled", self.refused("fail", "M0.4", "--why", "x"))

    def test_reject_stops_at_the_cap(self):
        self.ok("reject", "M0.2", "--class", "work")
        code, out, _ = self.run_arg("reject", "M0.2", "--class", "work")
        self.assertEqual(code, 1)
        self.assertIn("CAP: 2 work NO-GOs", out)
        self.assertEqual(self.row("M0.2")["rejections"], {"work": 2})


class StartTest(ArgCase):
    def test_refusals(self):
        self.assertIn("no batch is open", self.refused("start", "M0.2"))
        self.ok("batch-start", "--ids", "M0.2,M0.3,M0.4,M0.5")
        err = self.refused("start", "M0.3")
        self.assertIn("M0.3 has no brief", err)
        self.assertIn("depends on M0.2", err)
        self.assertIn("is not in the open batch", self.refused("start", "M4.1"))
        self.write("docs/features/briefs/M0.4.md", "brief\n")
        self.ok("block", "M0.4", "--why", "a question for the user")
        self.assertIn("M0.4 is blocked, not ready", self.refused("start", "M0.4"))
        self.write("docs/features/briefs/M0.2.md", "brief\n")
        self.write("src/x.cs", "class X {}\n")
        self.assertIn("uncommitted work outside docs/features/", self.refused("start", "M0.2"))

    def test_every_reason_is_listed_at_once(self):
        err = self.refused("start", "M0.3")
        self.assertIn("no batch is open", err)
        self.assertIn("M0.3 has no brief", err)
        self.assertIn("depends on M0.2", err)

    def test_group_rules(self):
        self.ok("batch-start", "--ids", "M0.4,M0.2,M0.5")
        for task_id in ("M0.2", "M0.4", "M0.5"):
            self.write("docs/features/briefs/%s.md" % task_id, "brief\n")
        err = self.refused("start", "M0.4,M0.5")
        self.assertIn("consecutive", err)
        err = self.refused("start", "M0.4,M0.2")
        self.assertIn("only T0/T1 tasks form a group", err)

    def test_start_commits_records_base_and_clears_markers(self):
        self.open_batch("M0.2")
        check.write_arg(self.repo, "falsifier-go", "deadbeef")
        out = self.ok("start", "M0.2")
        self.assertEqual(self.subject(), "task(M0.2): started")
        self.assertEqual(check.read_arg(self.repo, "base"), self.head())
        # start-task enables the commit-msg hook idempotently, in every checkout and lane (DECISIONS 78)
        self.assertEqual(sh(self.repo, "config", "--get", "core.hooksPath").strip(), "tools/hooks")
        self.assertIsNone(check.read_arg(self.repo, "falsifier-go"))
        self.assertIn("R=docs/features/runs/M0.2", out)
        self.assertTrue(os.path.isdir(os.path.join(self.repo, "docs/features/runs/M0.2")))
        self.assertEqual(self.row("M0.2")["status"], "in-progress")
        self.assertEqual(sh(self.repo, "show", "--name-only", "--format=", "HEAD").split(), [check.REGISTRY])
        self.assertIn("in progress already", self.refused("start", "M0.2"))  # and it is no longer ready

    def test_refuses_an_uncommitted_or_unlinted_brief(self):
        self.ok("batch-start", "--ids", "M0.2")
        brief = "docs/features/briefs/M0.2.md"
        self.write(brief, "# M0.2\nbrief\n" + BRIEF_FACTS)
        head = self.head()
        err = self.refused("start", "M0.2")
        self.assertIn("M0.2: the brief is not committed: tools/arg.py save-brief M0.2", err)
        self.ok("save-brief", "M0.2")
        self.write(brief, "# M0.2\nbrief edited\n")
        self.assertIn("the brief is not committed", self.refused("start", "M0.2"))
        sh(self.repo, "checkout", "--", brief)
        self.write(brief, "# M0.2\n" + "x" * 121 + "\n")
        sh(self.repo, "add", brief)
        sh(self.repo, "commit", "-m", "docs: a wide brief")
        head = self.head()
        err = self.refused("start", "M0.2")
        self.assertIn("%s:2:" % brief, err)
        self.assertNotIn("not committed", err)
        self.assertEqual(self.head(), head)
        self.assertEqual(sh(self.repo, "status", "--porcelain").strip(), "")
        self.assertEqual(self.row("M0.2")["status"], "ready")

    def test_a_group_starts_as_one_unit(self):
        self.open_batch("M0.4,M0.5")
        self.ok("start", "M0.4,M0.5")
        self.assertEqual(self.subject(), "task(M0.4,M0.5): started")
        self.assertEqual({self.row("M0.4")["group"], self.row("M0.5")["group"]}, {"M0.4,M0.5"})
        self.assertIn("registry: ok", self.ok("check"))


LANE_CYCLE_DIFF = (" -29 +29 @@ tasks:\n-  status: ready\n+  status: done\n@@ -31,0 +32,6 @@ tasks:\n"
                   "+  startedAt: TS\n+  brief: docs/features/briefs/M0.2.md\n+  doneAt: TS\n"
                   "+  report: docs/features/reports/M0.2.md\n+  commits: [SHA]\n+  falsifierGoSha: SHA\n")
# made by the inProgress-era arg.py: at lanes: 1 a start -> end cycle writes the same rows


class NormaliseRegistryDiffTest(unittest.TestCase):
    def test_a_yaml_quoted_sha_folds_into_sha(self):  # passes-at-base: test-only fix; the helper is in tools/tests
        diff = "+  commits: ['1234e567']\n+  falsifierGoSha: '12345678'\n+  doneAt: 2026-01-02T03:04:05+00:00\n"
        self.assertEqual(normalise_registry_diff(diff), "+  commits: [SHA]\n+  falsifierGoSha: SHA\n+  doneAt: TS\n")


def red_report(*failed):
    """A check.py Report whose checks in failed hold one FAIL each (for a kept RED gate run)."""
    report = check.Report(out=io.StringIO())
    report.register(list(failed))
    for name in failed:
        report.counts[name]["FAIL"] = 1
    return report


class EndTest(ArgCase):
    def started(self):
        """M0.2 started, its work committed, falsifier GO stamped, check-task green, the report written."""
        self.open_batch("M0.2")
        self.ok("start", "M0.2")
        self.write("src/schema.sql", "create table t ();\n")
        work = self.commit("db: schema", "src/schema.sql")
        self.write("docs/features/runs/M0.2/falsifier.md", GO_T2)
        self.write("docs/features/runs/M0.2/check-task.log", "noise\n")
        check.write_arg(self.repo, "falsifier-go", work)
        check.write_arg(self.repo, "check-task.pass", work)
        self.write("docs/features/reports/M0.2.md", '# M0.2: schema — GO\nCommit(s): %s db: schema (HEAD %s)\n'
                                                    '> **Experiment:** *"%s"*\n' % (work[:8], work[:8], QUOTE))
        return work

    def test_end_marks_done_and_commits_the_workflow_files(self):
        work = self.started()
        self.ok("end", "M0.2")
        row = self.row("M0.2")
        self.assertEqual((row["status"], row["falsifierGoSha"], row["commits"]), ("done", work[:8], [work[:8]]))
        self.assertEqual(self.subject(), "task(M0.2): done")
        committed = sh(self.repo, "show", "--name-only", "--format=", "HEAD").split()
        self.assertEqual(sorted(committed), [check.REGISTRY, "docs/features/reports/M0.2.md",
                                             "docs/features/runs/M0.2/falsifier.md"])
        self.assertIn("registry: ok", self.ok("check"))

    def test_end_refuses_an_unchanged_rerun_until_the_report_names_a_row_and_keeps_the_red_log(self):
        # B010: M6.7's check-task failed 21 tests, an identical rerun went green, and the RED output was gone.
        work = self.started()
        name = os.path.basename(check.keep_red_run(self.repo, "task", check.read_arg(self.repo, "base"),
                                                   red_report("tests-cs"), "tests-cs FAIL 21\n"))
        err = self.refused("end", "M0.2")
        self.assertIn("%s went RED (tests-cs) at %s, which then went GREEN with no change" % (name, work[:8]), err)
        report = self.read("docs/features/reports/M0.2.md")
        self.write("docs/features/reports/M0.2.md", report + "## Gate reruns\n- %s: env: laptop slept\n" % name)
        self.assertIn("went RED", self.refused("end", "M0.2"))  # env: is not enough for a test check
        self.write("docs/features/reports/M0.2.md",
                   report + "## Gate reruns\n- %s: the host-start flake, M0.3\n" % name)
        self.ok("end", "M0.2")
        self.assertTrue(os.path.isfile(os.path.join(self.repo, "docs/features/runs/M0.2", name)))
        self.assertEqual(check.red_runs(self.repo, "check-task", work), [])
        self.assertNotIn(name, sh(self.repo, "show", "--name-only", "--format=", "HEAD"))

    def scratch(self, *names):
        """WORK_ROOT moved to a temporary folder, a detached worktree per name in its worktrees/; returns that."""
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        root = mock.patch.object(check, "WORK_ROOT", os.path.realpath(work.name))
        root.start()
        self.addCleanup(root.stop)
        folder = os.path.join(check.WORK_ROOT, os.path.basename(self.repo), "worktrees")
        for name in names:
            sh(self.repo, "worktree", "add", "-q", "--detach", os.path.join(folder, name), "HEAD")
        return folder

    def worktree_names(self):
        """Basenames of the repository's linked worktrees."""
        listed = sh(self.repo, "worktree", "list", "--porcelain").splitlines()
        return sorted(os.path.basename(line[9:]) for line in listed[1:] if line.startswith("worktree "))

    def test_end_removes_scratch_worktrees_no_task_needs(self):
        self.started()
        reg = self.reg()
        reg["tasks"][2]["status"] = "blocked"  # M0.3
        reg["tasks"][4]["status"] = "in-progress"  # M0.5
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.commit("docs: M0.3 blocked, M0.5 in progress")
        head = self.head()
        check.write_arg(self.repo, "check-task.pass", head)
        self.write("docs/features/reports/M0.2.md", '# M0.2: schema — GO\nCommit(s): %s (HEAD %s)\n'
                                                    '> **Experiment:** *"%s"*\n' % (head[:8], head[:8], QUOTE))
        self.scratch("falsify-M0.2", "undo-M0.2", "falsify-M0.1", "falsify-M0.1-r2", "falsify-M9.9",
                     "falsify-M0.3", "undo-M0.5,M0.4", "old-look")
        out = self.ok("end", "M0.2")
        self.assertEqual(self.worktree_names(), ["falsify-M0.3", "old-look", "undo-M0.5,M0.4"])
        self.assertEqual(out.count("removed scratch worktree "), 5)
        self.assertEqual(self.row("M0.2")["status"], "done")

    def test_end_refuses_when_a_scratch_worktree_cannot_be_removed(self):
        self.started()
        folder = self.scratch("falsify-M0.1")
        os.chmod(folder, 0o555)
        self.addCleanup(os.chmod, folder, 0o755)
        self.assertIn("scratch worktrees could not be removed", self.refused("end", "M0.2"))
        self.assertEqual(self.row("M0.2")["status"], "in-progress")

    def test_end_refuses_without_the_task_gate(self):
        self.started()
        check.remove_arg(self.repo, "check-task.pass")
        self.assertIn("no check-task.pass", self.refused("end", "M0.2"))
        self.assertEqual(self.row("M0.2")["status"], "in-progress")

    def test_end_refuses_personal_data_in_the_report(self):
        work = self.started()
        self.write("docs/features/reports/M0.2.md", '# M0.2 — GO\n%s by alice' % work[:8] + "@" + "corp.com\n"
                   '> **Experiment:** *"%s"*\n' % QUOTE)
        self.assertIn("e-mail address", self.refused("end", "M0.2"))

    def test_end_refuses_an_image_with_exif_in_the_run_folder(self):
        self.started()
        self.write("docs/features/runs/M0.2/falsifier.md", GO_T2 + "\nI opened shot.png: metrics only.\n")
        exif = b"\0\0\0\4eXIfMM\0*\0\0\0\0"
        with open(os.path.join(self.repo, "docs/features/runs/M0.2/shot.png"), "wb") as f:
            f.write(check.PNG_SIGNATURE + exif)
        self.assertIn("Exif", self.refused("end", "M0.2"))

    def test_end_refuses_a_task_not_started(self):
        self.assertIn("is ready, not in-progress", self.refused("end", "M0.3"))

    def test_a_start_end_cycle_at_one_lane_changes_the_registry_as_before(self):
        self.write("docs/features/briefs/M0.4.md", "# M0.4\nbrief\n")
        self.started()
        before = sh(self.repo, "rev-parse", "HEAD~2").strip()  # task(M0.2): brief (save-brief)
        self.assertIn("in progress already: M0.2 (cap 1)", self.refused("start", "M0.4"))
        self.ok("end", "M0.2")
        diff = sh(self.repo, "diff", "-U0", before, "HEAD", "--", check.REGISTRY).split("@@", 1)[1]
        self.assertEqual(normalise_registry_diff(diff), LANE_CYCLE_DIFF)
        subjects = sh(self.repo, "log", "--format=%s", "%s..HEAD" % before).splitlines()
        self.assertEqual(subjects, ["task(M0.2): done", "db: schema", "task(M0.2): started"])
        self.assertIn("registry: ok", self.ok("check"))


class BatchTest(ArgCase):
    def test_batch_start_refusals(self):
        self.assertIn("no review proposal", self.refused("batch-start"))
        self.assertIn("over the batch cap", self.refused("batch-start", "--ids", "M0.2,M0.3,M0.4,M0.5,M4.1"))
        self.assertIn("only ready or backlog", self.refused("batch-start", "--ids", "M0.1"))
        self.ok("batch-start", "--ids", "M0.2")
        self.assertIn("still open", self.refused("batch-start", "--ids", "M0.3"))

    def test_batch_start_writes_the_plan_and_promotes_backlog(self):
        out = self.ok("batch-start", "--ids", "M0.2,M4.1")
        self.assertIn("promoted M4.1", out)
        batch = self.reg()["batches"][0]
        self.assertEqual((batch["id"], batch["milestone"], batch["status"]), ("B001", "M0", "open"))
        self.assertEqual(self.subject(), "batch(B001): opened")
        self.assertIn("| 2 | M4.1 | T2 | feature | idea | ready |", self.read("docs/features/batches/B001.md"))
        self.assertEqual(check.read_arg(self.repo, "batch-base"), self.head())

    def review(self, verdict, proposal):
        """Write the B001 review file."""
        path = "docs/features/batches/B001.review.md"
        self.write(path, "# B001 review — M0 Foundation — %s\nreviewed today\n\n## 6. Proposed next batch\n"
                         "proposal: [%s]\n" % (verdict, proposal))
        return path

    def test_batch_end_closes_the_milestone_and_the_proposal_feeds_the_next_batch(self):
        self.ok("batch-start", "--ids", "M0.4")
        self.ok("cancel", "M0.4", "--why", "duplicate")
        path = self.saved_review("MILESTONE-DONE", "M0.3, M0.5")
        self.assertIn("no check-batch.pass", self.refused("batch-end", "--review", path))
        check.write_arg(self.repo, "check-batch.pass", self.head())
        self.ok("batch-end", "--review", path)
        reg = self.reg()
        self.assertEqual((reg["batches"][0]["verdict"], reg["batches"][0]["proposal"]),
                         ("MILESTONE-DONE", ["M0.3", "M0.5"]))
        self.assertEqual([m["status"] for m in reg["milestones"]], ["done", "open", "planned"])
        self.assertEqual(self.subject(), "batch(B001): closed (MILESTONE-DONE)")
        self.assertIn("make start-batch", self.ok("next"))
        self.ok("batch-start")
        self.assertEqual(self.reg()["batches"][1]["tasks"], ["M0.3", "M0.5"])

    def test_batch_end_accepts_env_for_an_unchanged_deploy_rerun_and_keeps_the_log_beside_the_batch(self):
        self.ok("batch-start", "--ids", "M0.4")
        self.ok("cancel", "M0.4", "--why", "duplicate")
        base = check.read_arg(self.repo, "batch-base")  # as check-batch resolves it, the marker, not the registry base
        name = os.path.basename(check.keep_red_run(self.repo, "batch", base, red_report("deploy"), "rollout\n"))
        check.write_arg(self.repo, "check-batch.pass", self.head())
        path = self.saved_review("CONTINUE", "M0.3")
        self.assertIn("or env: <cause>", self.refused("batch-end", "--review", path))
        self.write(path, self.read(path) + "\n## Gate reruns\n- %s: env: Docker Desktop restarted\n" % name)
        self.ok("save-review", "B001", path)
        self.ok("batch-end", "--review", path)
        self.assertTrue(os.path.isfile(os.path.join(self.repo, "docs/features/batches", "B001-" + name)))

    def test_batch_end_finds_a_red_rerun_stamped_at_the_batch_base_marker(self):
        # M4.90: check-batch resolves the batch base through the arg/batch-base marker (the open commit); the registry
        # base is its parent, so red_runs at the registry base matched nothing and DECISIONS 59 never fired on B020.
        self.ok("batch-start", "--ids", "M0.4")
        self.ok("cancel", "M0.4", "--why", "duplicate")
        check.keep_red_run(self.repo, "batch", check.read_arg(self.repo, "batch-base"), red_report("deploy"),
                           "rollout\n")
        check.write_arg(self.repo, "check-batch.pass", self.head())
        path = self.saved_review("CONTINUE", "M0.3")
        self.assertIn("or env: <cause>", self.refused("batch-end", "--review", path))

    def test_batch_end_refusals(self):
        self.ok("batch-start", "--ids", "M0.2")
        check.write_arg(self.repo, "check-batch.pass", self.head())
        self.assertIn("M0.2 is ready", self.refused("batch-end", "--review", self.review("CONTINUE", "")))
        self.assertIn("no title line", self.refused("batch-end", "--review", self.review("MAYBE", "")))

    def test_batch_facts(self):
        self.ok("batch-start", "--ids", "M0.2")
        self.write("docs/features/runs/M0.2/falsifier.md", GO_T2.replace("**CODE:** GO", "**CODE:** NO-GO"))
        out = self.ok("batch-facts", "B001")
        self.assertIn("| M0.2 | T2 | ready | 1 | 1 | 0/0 |", out)
        self.assertIn("milestone tasks still open: M0.2", out)

    def test_batch_facts_counts_a_fix_group_per_member_and_its_clock_once(self):
        # B010: M6.29 (a group's first id) showed the group's round, M6.11 none, and the review summed the group's
        # wall clock four times (8.1 h).
        self.ok("batch-start", "--ids", "M0.3,M0.4,M0.5")
        reg = self.reg()
        for row in reg["tasks"]:
            if row["id"] in ("M0.3", "M0.4", "M0.5"):
                row.update({"status": "done", "group": "M0.3,M0.4", "startedAt": "2026-12-12T20:00-08:00",
                            "doneAt": "2026-12-12T21:00-08:00"})
        five = next(r for r in reg["tasks"] if r["id"] == "M0.5")
        five.pop("group")
        five.update({"startedAt": "2026-12-12T22:00-08:00", "doneAt": "2026-12-12T22:30-08:00"})
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.write("docs/features/runs/M0.3/falsifier.md", "# M0.3 — falsifier\n\n## Round 1 — abcdef12 (first pass)\n"
                   "**CODE:** n/a (T1)\n**TASK (M0.3):** GO\n**TASK (M0.4):** NO-GO\n\n"
                   "## Round 2 — bcdef123 (re-check of round 1)\n**CODE:** n/a (T1)\n**TASK (M0.4):** GO\n")
        out = self.ok("batch-facts", "B001")
        self.assertIn("| M0.3 | T2 | done | 1 | 0 | 0/0 |", out)
        self.assertIn("| M0.4 | T0 | done | 2 | 1 | 0/0 |", out)
        self.assertIn("units done: 2 (a fix group counts once) · wall clock 1.5 h summed over units", out)
        self.assertIn("M0.3+M0.4=1.0", self.ok("--no-color", "status"))


class FixesTest(ArgCase):
    """A defect found in a task of the open batch is fixed in that batch (DECISIONS.md #60)."""

    def add_fix(self, fixes, *more):
        """stdout of add --kind fix --fixes <fixes>."""
        return self.ok("add", "--milestone", "M0", "--title", "defect in %s" % fixes, "--tier", "T1", "--kind", "fix",
                       "--fixes", fixes, *more)

    def close(self, proposal=""):
        """(exit code, stderr) of batch-end over a fresh check-batch.pass and a CONTINUE review."""
        check.write_arg(self.repo, "check-batch.pass", self.head())
        path = "docs/features/batches/B001.review.md"
        if not os.path.exists(os.path.join(self.repo, path)):
            self.saved_review("CONTINUE", proposal, must=False)
        code, _, err = self.run_arg("batch-end", "--review", path)
        return code, err

    def test_a_fix_row_must_say_whose_defect_it_is(self):
        err = self.refused("add", "--milestone", "M0", "--title", "x", "--tier", "T1", "--kind", "fix")
        self.assertIn("--fixes <ID>", err)
        self.assertIn("no task M0.9", self.refused("add", "--milestone", "M0", "--title", "x", "--tier", "T1",
                                                   "--kind", "fix", "--fixes", "M0.9"))
        self.add_fix("none")
        self.assertEqual((self.row("M0.6")["fixes"], self.row("M0.6")["status"]), ("none", "ready"))
        self.ok("add", "--milestone", "M0", "--title", "doc", "--tier", "T0", "--kind", "docs")  # only fixes must say

    def test_a_defect_in_a_batch_task_joins_the_batch_over_the_cap_and_holds_it_open(self):
        # B010/B011: the review proposed its findings for the next batch and make end-batch closed over them.
        self.ok("batch-start", "--ids", "M0.2,M0.3,M4.1,M0.4")  # the cap is 4
        for task_id in ("M0.2", "M0.3", "M4.1", "M0.4"):
            self.ok("cancel", task_id, "--why", "x")
        self.add_fix("M0.2")
        self.assertEqual(self.reg()["batches"][0]["tasks"][-1], "M0.6")
        self.assertEqual((self.row("M0.6")["batch"], self.row("M0.6")["status"]), ("B001", "ready"))
        self.assertIn("- M0.6 T1 fix: defect in M0.2", self.read("docs/features/batches/B001.md"))
        self.ok("batch-remove", "M0.6")  # moved out by hand: the batch still waits on it
        code, err = self.close()
        self.assertEqual(code, 1)
        self.assertIn("M0.6 fixes M0.2 of B001 and is ready", err)
        self.ok("batch-add", "M0.6")
        self.ok("cancel", "M0.6", "--why", "user: not a defect")
        self.assertEqual(self.close()[0], 0)

    def test_a_defect_in_a_task_outside_the_batch_does_not_join(self):
        self.ok("batch-start", "--ids", "M0.2")
        self.add_fix("M0.3")
        self.assertNotIn("batch", self.row("M0.6"))
        self.ok("cancel", "M0.2", "--why", "x")
        self.assertEqual(self.close()[0], 0)

    def test_a_fix_of_a_fix_waits_on_the_users_word(self):
        # The chain bound: a defect in M0.5 (itself a fix) is not filed into the batch on its own.
        self.ok("batch-start", "--ids", "M0.2,M0.5")
        out = self.add_fix("M0.5")
        self.assertIn("M0.6 is blocked: M0.5 is itself a fix", out)
        row = self.row("M0.6")
        self.assertEqual(row["status"], "blocked")
        self.assertNotIn("batch", row)
        self.assertIn("Only on the user's word", row["notes"])
        self.assertIn("--user-word", self.refused("add", "--milestone", "M0", "--title", "y", "--tier", "T1", "--kind",
                                                 "fix", "--fixes", "M0.5", "--batch", "B001"))
        self.ok("cancel", "M0.2", "--why", "x")
        self.ok("cancel", "M0.5", "--why", "x")
        self.assertEqual(self.close()[0], 0)  # the blocked question does not hold the batch

    def test_a_fix_of_a_fix_joins_with_the_users_word_and_then_holds_the_batch(self):
        self.ok("batch-start", "--ids", "M0.2")
        self.add_fix("M0.2")  # M0.6, a fix of a batch task: joins
        self.add_fix("M0.6", "--user-word", "yes, fix it in this batch")
        row = self.row("M0.7")
        self.assertEqual((row["status"], row["batch"]), ("ready", "B001"))
        self.assertIn("on the user's word: yes, fix it in this batch", row["notes"])
        for task_id in ("M0.2", "M0.6"):
            self.ok("cancel", task_id, "--why", "x")
        code, err = self.close()
        self.assertEqual(code, 1)
        self.assertIn("M0.7 fixes M0.6 of B001 and is ready", err)

    def test_the_proposal_never_names_a_task_of_the_closing_batch(self):
        self.ok("batch-start", "--ids", "M0.2")
        self.ok("cancel", "M0.2", "--why", "x")
        code, err = self.close("M0.2, M0.3")
        self.assertEqual(code, 1)
        self.assertIn("the proposal names M0.2, a task of B001", err)

    def test_check_names_a_fixes_link_to_no_task(self):
        reg = self.reg()
        reg["tasks"][4]["fixes"] = "M0.9"
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        code, out, _ = self.run_arg("check")
        self.assertEqual(code, 1)
        self.assertIn("task M0.5 fixes M0.9, which does not exist", out)


class BundleTest(ArgCase):
    """B013: one row per review item made 92 rows. Fix rows not started are capped per batch, further items fold into
    a ready row, and a folded item needs its own Done-when line before start-task and end-task (DECISIONS.md #66).
    The fixture's caps: openFixes 3, bundleItems 3."""

    def add_fix(self, fixes, title="defect"):
        """The id add --kind fix --fixes <fixes> printed."""
        return self.ok("add", "--milestone", "M0", "--title", title, "--tier", "T1", "--kind", "fix",
                       "--fixes", fixes).split()[-1]

    def fold(self, task_id, title, *more):
        """(exit code, stdout, stderr) of fold."""
        return self.run_arg("fold", task_id, "--title", title, "--fixes", "none", *more)

    def test_fold_records_numbered_items_and_raises_the_tier(self):
        code, out, _ = self.fold("M0.5", "second  item", "--tier", "T2", "--notes", "a.cs:3")
        self.assertEqual(code, 0)
        self.assertTrue(out.endswith("M0.5 item 2\n"), out)  # no brief yet: no reminder
        row = self.row("M0.5")
        self.assertEqual([(i["n"], i["title"], i["fixes"], i["notes"]) for i in row["items"]],
                         [(2, "second item", "none", "a.cs:3")])
        self.assertEqual(row["tier"], "T2")
        self.assertIn("item 2] second item (fixes none)", row["notes"])
        self.assertEqual(self.subject(), "task(M0.5): item 2 folded")
        self.assertIn("registry: ok", self.ok("check"))

    def test_fold_refusals(self):
        self.assertIn("a feature task", self.fold("M0.2", "x")[2])
        self.assertIn("only ever raised", self.fold("M0.5", "x", "--tier", "T0")[2])
        self.assertEqual(self.fold("M0.5", "two")[0], 0)
        self.assertEqual(self.fold("M0.5", "three")[0], 0)
        self.assertIn("holds 3 items (caps.bundleItems 3)", self.fold("M0.5", "four")[2])
        self.open_batch("M0.4")
        self.ok("start", "M0.4")
        self.assertIn("M0.4 is in-progress: only a ready row", self.fold("M0.4", "late")[2])

    def test_an_item_fixing_a_fix_of_the_batch_needs_the_users_word(self):
        self.ok("batch-start", "--ids", "M0.4,M0.5")
        code, _, err = self.run_arg("fold", "M0.4", "--title", "x", "--fixes", "M0.5")
        self.assertEqual(code, 1)
        self.assertIn("M0.5 is itself a fix", err)
        self.ok("fold", "M0.4", "--title", "x", "--fixes", "M0.5", "--user-word", "yes, here")
        self.assertEqual(self.row("M0.4")["items"][0]["userWord"], "yes, here")

    def test_the_open_batch_holds_at_most_open_fixes_rows_not_started(self):
        self.open_batch("M0.2,M0.4,M0.5")
        self.add_fix("M0.2")  # M0.6: the third fix row not started
        err = self.refused("add", "--milestone", "M0", "--title", "y", "--tier", "T1", "--kind", "fix",
                           "--fixes", "M0.2")
        self.assertIn("B001 already holds 3 fix rows not started (caps.openFixes 3): M0.4, M0.5, M0.6", err)
        self.assertIn("tools/arg.py fold", err)
        outside = self.add_fix("none")  # outside the batch: no cap
        self.ok("cancel", "M0.2", "--why", "x")  # room under batchTasks 4, so only openFixes refuses
        self.assertIn("caps.openFixes", self.refused("batch-add", outside))
        self.ok("start", "M0.4")  # a started row no longer counts
        self.ok("batch-add", outside)
        self.ok("add", "--milestone", "M0", "--title", "doc", "--tier", "T0", "--kind", "docs", "--batch", "B001")

    def test_a_brief_written_before_the_fold_stops_start_until_it_covers_the_item(self):
        self.open_batch("M0.4")  # the brief is committed first, as in a lane slot or by the architect
        code, out, _ = self.fold("M0.4", "the late item")
        self.assertIn("does not cover item 2 yet", out)
        err = self.refused("start", "M0.4")
        self.assertIn("M0.4: the brief's ## Done when has no line tagged [item 2]", err)
        self.assertIn("the late item", err)
        self.assertIn("[item 2] MISSING", self.ok("show", "M0.4"))
        self.save_brief("M0.4", "# M0.4\nbrief\n\n## Goal\n- [item 2] is named here only\n")
        self.assertIn("[item 2]", self.refused("start", "M0.4"))  # outside Done when it does not count
        self.save_brief("M0.4", "# M0.4\n\n## Done when\n- [item 2] the late item: `make test` green\n")
        self.assertIn("[item 2] covered", self.ok("show", "M0.4"))
        self.ok("start", "M0.4")

    def test_end_refuses_a_brief_that_dropped_an_item_after_start(self):
        self.fold("M0.4", "item")
        self.open_batch("M0.4")
        self.save_brief("M0.4", "# M0.4\n\n## Done when\n- [item 2] item\n")
        self.ok("start", "M0.4")
        self.write("docs/features/briefs/M0.4.md", "# M0.4\n\n## Done when\n- the row's own item\n")
        self.assertIn("no line tagged [item 2]", self.refused("end", "M0.4"))

    def test_check_names_misnumbered_items_and_unknown_owners(self):
        reg = self.reg()
        reg["tasks"][4]["items"] = [{"n": 3, "title": "x", "fixes": "M0.9"}]
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        code, out, _ = self.run_arg("check")
        self.assertEqual(code, 1)
        self.assertIn("task M0.5: items are numbered 2, 3, ... in order", out)
        self.assertIn("task M0.5 item 3 fixes M0.9, which does not exist", out)
        del reg["caps"]["openFixes"]
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.assertIn("caps.openFixes is missing", self.run_arg("check")[1])


class StatusOpenTest(ArgCase):
    """status --open leaves out done and cancelled rows whole: `grep -v done` left their wrapped lines behind."""

    def test_open_drops_settled_rows_with_their_wrapped_lines(self):
        reg = self.reg()
        reg["tasks"][0]["title"] = "bootstrap " + "orphanword " * 12
        reg["tasks"][2]["status"] = "cancelled"
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        full = self.ok("--no-color", "status")
        self.assertIn("orphanword", full)
        self.assertGreater(len([line for line in full.splitlines() if "orphanword" in line]), 1)  # it wraps
        for command in ("status", "status-short"):
            out = self.ok("--no-color", command, "--open")
            self.assertNotIn("orphanword", out, command)
            self.assertNotIn("M0.1", out, command)
            self.assertNotIn("M0.3", out, command)
            self.assertIn("M0.2", out, command)
        self.assertIn("done x1", self.ok("--no-color", "status-short", "--open"))  # summaries still count them


class NextBatchEndTest(ArgCase):
    def test_settled_batch_points_at_check_batch_then_review(self):
        self.ok("batch-start", "--ids", "M0.4")
        self.ok("cancel", "M0.4", "--why", "x")
        out = self.ok("next")
        self.assertIn("every task is settled", out)
        self.assertIn("make check-batch", out)
        check.write_arg(self.repo, "check-batch.pass", self.head())
        self.assertIn("/arg-review B001", self.ok("next"))


if __name__ == "__main__":
    unittest.main()


class WorkflowCommandsTest(ArgCase):
    def test_a_cancelled_dependency_no_longer_holds_a_task_back(self):
        self.ok("batch-start", "--ids", "M0.3")
        self.save_brief("M0.3", "brief\n")
        self.assertIn("depends on M0.2", self.refused("start", "M0.3"))
        self.ok("cancel", "M0.2", "--why", "superseded")
        self.ok("start", "M0.3")

    def test_next_skips_a_task_whose_dependency_is_open(self):
        self.open_batch("M0.3,M0.2")
        self.assertIn("NEXT    M0.2", self.ok("next"))

    def test_batch_add_orders_by_dependency_and_promotes_backlog(self):
        self.ok("batch-start", "--ids", "M0.4")
        out = self.ok("batch-add", "M0.3,M4.1,M0.2")
        self.assertIn("promoted M4.1", out)
        self.assertEqual(self.reg()["batches"][0]["tasks"], ["M0.4", "M0.2", "M0.3", "M4.1"])
        self.assertEqual({self.row(i)["batch"] for i in ("M0.2", "M0.3", "M4.1")}, {"B001"})
        self.assertEqual(self.subject(), "batch(B001): added M0.2, M0.3, M4.1")
        self.assertIn("## Added", self.read("docs/features/batches/B001.md"))
        self.assertIn("registry: ok", self.ok("check"))

    def test_batch_add_next_goes_before_the_first_task_not_started(self):
        self.ok("batch-start", "--ids", "M0.4,M0.5")
        self.ok("cancel", "M0.4", "--why", "x")
        self.ok("batch-add", "M0.2", "--next")
        self.assertEqual(self.reg()["batches"][0]["tasks"], ["M0.4", "M0.2", "M0.5"])

    def test_batch_add_refusals_and_a_cap_that_counts_open_work_only(self):
        self.assertIn("no batch is open", self.refused("batch-add", "M0.2"))
        self.ok("batch-start", "--ids", "M0.2,M0.3,M0.4,M0.5")
        self.assertIn("already in B001", self.refused("batch-add", "M0.2"))
        self.assertIn("only ready or backlog", self.refused("batch-add", "M0.1"))
        self.assertIn("over the batch cap 4", self.refused("batch-add", "M4.1"))
        self.ok("cancel", "M0.5", "--why", "x")
        self.ok("batch-add", "M4.1")

    def test_batch_remove(self):
        self.open_batch("M0.4,M0.5")
        self.ok("start", "M0.4")
        self.assertIn("only a task that has not started", self.refused("batch-remove", "M0.4"))
        self.ok("batch-remove", "M0.5")
        self.assertEqual(self.reg()["batches"][0]["tasks"], ["M0.4"])
        self.assertNotIn("batch", self.row("M0.5"))
        self.assertIn("registry: ok", self.ok("check"))

    def test_unblock_note_and_depends(self):
        self.assertIn("not blocked", self.refused("unblock", "M0.3", "--why", "x"))
        self.ok("block", "M0.3", "--why", "a question")
        self.ok("unblock", "M0.3", "--why", "answered in the brief")
        self.assertEqual(self.row("M0.3")["status"], "ready")
        self.ok("note", "M0.3", "FitIndex exports overlap")
        self.assertIn("FitIndex exports overlap", self.row("M0.3")["notes"])
        self.ok("depends", "M0.3", "--add", "M0.4", "--remove", "M0.2")
        self.assertEqual(self.row("M0.3")["depends_on"], ["M0.4"])
        self.assertIn("dependency cycle", self.refused("depends", "M0.4", "--add", "M0.3"))
        self.assertIn("no task M9.9", self.refused("depends", "M0.3", "--add", "M9.9"))
        self.assertEqual(self.subject(), "task(M0.3): dependencies changed")

    def test_retitle_keeps_the_old_title_in_a_note_and_commits_only_the_registry(self):
        self.write("src/x.cs", "class X {}\n")  # someone else's work in the tree stays out of the commit
        self.ok("retitle", "M0.3", "--title", "  seeder with FitIndex  ", "--why", "scope grew")
        row = self.row("M0.3")
        self.assertEqual(row["title"], "seeder with FitIndex")
        self.assertRegex(row["notes"], r"^\[\d{4}-\d\d-\d\d retitle\] was 'seeder': scope grew$")
        self.assertEqual(self.subject(), "task(M0.3): retitled")
        self.assertEqual(sh(self.repo, "show", "--name-only", "--format=", "HEAD").split(), [check.REGISTRY])
        self.assertEqual(sh(self.repo, "log", "--format=%s", "HEAD~1..HEAD").splitlines(), ["task(M0.3): retitled"])
        self.assertTrue(self.read(check.REGISTRY).startswith(HEADER))

    def test_retitle_refusals(self):
        self.ok("cancel", "M0.4", "--why", "not needed")
        head = sh(self.repo, "rev-parse", "HEAD")
        self.assertIn("no task M9.9", self.refused("retitle", "M9.9", "--title", "x", "--why", "y"))
        self.assertIn("empty", self.refused("retitle", "M0.3", "--title", "", "--why", "y"))
        self.assertIn("empty", self.refused("retitle", "M0.3", "--title", " \t ", "--why", "y"))
        self.assertIn("empty", self.refused("retitle", "M0.3", "--title", "x", "--why", "  "))
        self.assertIn("already titled", self.refused("retitle", "M0.3", "--title", "seeder", "--why", "y"))
        self.assertIn("M0.1 is done", self.refused("retitle", "M0.1", "--title", "x", "--why", "y"))
        self.assertIn("M0.4 is cancelled", self.refused("retitle", "M0.4", "--title", "x", "--why", "y"))
        self.assertEqual(sh(self.repo, "rev-parse", "HEAD"), head)
        self.assertEqual(self.row("M0.3")["title"], "seeder")
        self.assertEqual(sh(self.repo, "status", "--porcelain"), "")

    def test_infra_tasks_can_join_a_fix_group(self):
        reg = self.reg()
        reg["tasks"][4]["kind"] = "infra"  # M0.5, T1
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        self.commit("docs: kinds")
        self.open_batch("M0.4,M0.5")
        self.ok("start", "M0.4,M0.5")


class MilestoneSequenceTest(ArgCase):
    def test_only_one_milestone_runs_at_a_time(self):
        reg = self.reg()
        reg["milestones"][1]["status"] = "open"
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        code, out, _ = self.run_arg("check")
        self.assertEqual(code, 1)
        self.assertIn("2 milestones are open", out)

    def test_planned_before_done_is_out_of_order(self):
        reg = self.reg()
        reg["milestones"][0]["status"], reg["milestones"][1]["status"] = "planned", "done"
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        self.assertIn("in the order done", self.run_arg("check")[1])

    def test_a_batch_pulls_from_a_planned_milestone_and_order_shows_it(self):
        self.ok("batch-start", "--ids", "M0.2")
        self.ok("batch-add", "M4.1")
        self.assertIn("M4.1", self.planned())
        self.assertEqual(self.reg()["batches"][0]["milestone"], "M0")


class MilestoneExitTest(ArgCase):
    def test_exit_changes_only_that_milestone_and_keeps_the_old_text_in_a_note(self):
        before = self.reg()
        self.write("src/x.cs", "class X {}\n")  # someone else's work in the tree stays out of the commit
        self.ok("milestone-exit", "M1", "--text", "  new exit  ", "--why", "scope moved")
        after = self.reg()
        row = next(m for m in after["milestones"] if m["id"] == "M1")
        self.assertEqual(row["exit"], "new exit")
        self.assertRegex(row["notes"], r"^\[\d{4}-\d\d-\d\d exit\] was 'dashboard': scope moved$")
        for reg in (before, after):
            next(m for m in reg["milestones"] if m["id"] == "M1").pop("exit")
        next(m for m in after["milestones"] if m["id"] == "M1").pop("notes")
        self.assertEqual(after, before)
        self.assertEqual(self.subject(), "task(M1): exit changed")
        self.assertEqual(sh(self.repo, "show", "--name-only", "--format=", "HEAD").split(), [check.REGISTRY])
        self.assertTrue(self.read(check.REGISTRY).startswith(HEADER))
        self.assertIn("registry: ok", self.ok("check"))

    def test_exit_refusals(self):
        reg = self.reg()
        reg["milestones"][0]["status"] = "done"
        self.write(check.REGISTRY, yaml.safe_dump(reg, sort_keys=False))
        self.commit("docs: a done milestone")
        head = sh(self.repo, "rev-parse", "HEAD")
        self.assertIn("no milestone M9", self.refused("milestone-exit", "M9", "--text", "x", "--why", "y"))
        self.assertIn("empty", self.refused("milestone-exit", "M1", "--text", "", "--why", "y"))
        self.assertIn("empty", self.refused("milestone-exit", "M1", "--text", " \t ", "--why", "y"))
        self.assertIn("empty", self.refused("milestone-exit", "M1", "--text", "x", "--why", "  "))
        self.assertIn("already", self.refused("milestone-exit", "M1", "--text", "dashboard", "--why", "y"))
        self.assertIn("M0 is done", self.refused("milestone-exit", "M0", "--text", "x", "--why", "y"))
        self.assertEqual(sh(self.repo, "rev-parse", "HEAD"), head)
        self.assertEqual(sh(self.repo, "status", "--porcelain"), "")


class MilestoneAddTest(ArgCase):
    def ids(self):
        """Milestone ids in registry order, as on disk."""
        return [m["id"] for m in self.reg()["milestones"]]

    def test_add_puts_a_planned_milestone_before_the_pool_and_commits_only_the_registry(self):
        before = self.reg()
        self.write("src/x.cs", "class X {}\n")  # someone else's work in the tree stays out of the commit
        self.ok("milestone-add", "M5", "--name", "  Open-source readiness  ", "--exit", " public repo ready ")
        after = self.reg()
        self.assertEqual(self.ids(), ["M0", "M1", "M5", "M4"])
        want = {"id": "M5", "name": "Open-source readiness", "exit": "public repo ready", "status": "planned"}
        self.assertEqual(after["milestones"][2], want)
        after["milestones"].pop(2)
        self.assertEqual(after, before)
        self.assertEqual(self.subject(), "task(M5): milestone added")
        self.assertRegex(self.subject(), check.SUBJECT)
        self.assertEqual(sh(self.repo, "show", "--name-only", "--format=", "HEAD").split(), [check.REGISTRY])
        self.assertTrue(self.read(check.REGISTRY).startswith(HEADER))
        self.assertIn("registry: ok", self.ok("check"))

    def test_why_goes_to_a_dated_note(self):
        self.ok("milestone-add", "M5", "--name", "OSS", "--exit", "ready", "--why", " user asked ")
        row = next(m for m in self.reg()["milestones"] if m["id"] == "M5")
        self.assertEqual(list(row), ["id", "name", "exit", "status", "notes"])
        self.assertRegex(row["notes"], r"^\[\d{4}-\d\d-\d\d added\] user asked$")

    def test_without_a_pool_it_goes_last(self):
        reg = self.reg()
        reg["milestones"] = [m for m in reg["milestones"] if m["id"] != "M4"]
        reg["tasks"] = [t for t in reg["tasks"] if t["milestone"] != "M4"]
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.commit("docs: no pool")
        self.ok("milestone-add", "M2", "--name", "Sync", "--exit", "synced")
        self.assertEqual(self.ids(), ["M0", "M1", "M2"])
        self.assertIn("registry: ok", self.ok("check"))

    def test_a_pool_that_is_no_longer_planned_keeps_the_new_milestone_after_it(self):
        reg = self.reg()
        reg["milestones"][0]["status"], reg["milestones"][1]["status"], reg["milestones"][2]["status"] = \
            "done", "done", "open"
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.commit("docs: the pool is open")
        self.ok("milestone-add", "M5", "--name", "OSS", "--exit", "ready")
        self.assertEqual(self.ids(), ["M0", "M1", "M4", "M5"])
        self.assertIn("registry: ok", self.ok("check"))

    def test_add_takes_tasks_for_the_new_milestone_and_the_lint_stays_clean(self):
        self.ok("milestone-add", "M5", "--name", "OSS", "--exit", "ready")
        self.ok("add", "--milestone", "M5", "--title", "license file", "--tier", "T0", "--kind", "docs")
        self.ok("add", "--milestone", "M5", "--title", "scrub history", "--tier", "T1", "--kind", "process")
        self.assertEqual(self.row("M5.1")["status"], "ready")
        self.assertEqual(self.row("M5.2")["milestone"], "M5")
        self.assertEqual(self.subject(), "task(M5.2): added")
        self.assertIn("registry: ok", self.ok("check"))

    def test_the_new_milestone_opens_after_the_last_v1_one_not_the_pool(self):
        reg = self.reg()
        reg["milestones"][0]["status"], reg["milestones"][1]["status"] = "done", "open"
        reg["tasks"].append({"id": "M1.1", "milestone": "M1", "title": "view", "tier": "T1", "kind": "fix",
                             "status": "ready", "depends_on": []})
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.commit("docs: M1 is the last v1 milestone")
        self.ok("milestone-add", "M5", "--name", "OSS", "--exit", "ready")
        self.ok("batch-start", "--ids", "M1.1")
        self.ok("cancel", "M1.1", "--why", "duplicate")
        check.write_arg(self.repo, "check-batch.pass", self.head())
        path = self.saved_review("MILESTONE-DONE", "", title="M1 Analytics")
        self.assertIn("M1 done; M5 is open now", self.ok("batch-end", "--review", path))
        self.assertEqual([(m["id"], m["status"]) for m in self.reg()["milestones"]],
                         [("M0", "done"), ("M1", "done"), ("M5", "open"), ("M4", "planned")])
        self.assertIn("registry: ok", self.ok("check"))

    def test_add_refusals(self):
        head = sh(self.repo, "rev-parse", "HEAD")
        self.assertIn("M1 is already", self.refused("milestone-add", "M1", "--name", "x", "--exit", "y"))
        self.assertIn("M4 is already", self.refused("milestone-add", "M4", "--name", "x", "--exit", "y"))
        for bad in ("5", "m5", "M", "M5a", "M5.1", " M5", "M5\n"):
            self.assertIn("not M<n>", self.refused("milestone-add", bad, "--name", "x", "--exit", "y"), bad)
        self.assertIn("name", self.refused("milestone-add", "M5", "--name", "", "--exit", "y"))
        self.assertIn("name", self.refused("milestone-add", "M5", "--name", " \t ", "--exit", "y"))
        self.assertIn("exit", self.refused("milestone-add", "M5", "--name", "x", "--exit", ""))
        self.assertIn("exit", self.refused("milestone-add", "M5", "--name", "x", "--exit", "  "))
        self.assertIn("reason", self.refused("milestone-add", "M5", "--name", "x", "--exit", "y", "--why", " "))
        self.assertEqual(sh(self.repo, "rev-parse", "HEAD"), head)
        self.assertEqual(sh(self.repo, "status", "--porcelain"), "")
        self.assertEqual(self.ids(), ["M0", "M1", "M4"])


class SaveBriefTest(ArgCase):
    def test_save_brief_commits_only_the_brief_and_is_idempotent(self):
        self.assertIn("does not exist", self.refused("save-brief", "M0.2"))
        self.open_batch("M0.2")  # writes the brief, untracked
        self.write("src/x.cs", "class X {}\n")  # someone else's work in the tree stays out of the commit
        self.ok("save-brief", "M0.2")
        self.assertEqual(self.subject(), "task(M0.2): brief")
        self.assertEqual(sh(self.repo, "show", "--name-only", "--format=", "HEAD").split(),
                         ["docs/features/briefs/M0.2.md"])
        self.assertIn("already committed", self.ok("save-brief", "M0.2"))
        os.remove(os.path.join(self.repo, "src/x.cs"))
        self.ok("start", "M0.2")  # a committed brief still starts

    def test_save_brief_and_start_refuse_a_touch_line_the_lane_check_cannot_read(self):
        # M4.34: a bare file name on Touch: never matches a changed path, so lanes and make land were blind to it.
        self.write("src/App/Auth/GarminResponse.cs", "class R {}\n")
        sh(self.repo, "add", "src/App/Auth/GarminResponse.cs")
        sh(self.repo, "commit", "-q", "-m", "api: response")
        self.ok("batch-start", "--ids", "M0.2")
        brief = "# M0.2\n\n## Scope\nTouch: `GarminResponse.cs`.\nDo not touch: nothing.\n" + BRIEF_FACTS
        self.write("docs/features/briefs/M0.2.md", brief)
        err = self.refused("save-brief", "M0.2")
        self.assertIn("did you mean `src/App/Auth/GarminResponse.cs`?", err)
        self.assertIn("??", sh(self.repo, "status", "--porcelain", "--", "docs/features/briefs/M0.2.md"))
        sh(self.repo, "add", "docs/features/briefs/M0.2.md")  # committed by hand, past save-brief
        sh(self.repo, "commit", "-q", "-m", "task(M0.2): brief")
        self.assertIn("M0.2: `GarminResponse.cs` is not a path from the repo root", self.refused("start", "M0.2"))
        self.write("docs/features/briefs/M0.2.md", brief.replace("`GarminResponse.cs`",
                                                                 "`src/App/Auth/GarminResponse.cs`"))
        self.ok("save-brief", "M0.2")
        self.ok("start", "M0.2")

    def test_save_brief_and_start_refuse_a_commit_area_make_check_refuses(self):
        # M3.41: B011's M6.23 (summary:), M4.40 (export:) and M6.21 (client:) planned subjects make check rejects.
        self.ok("batch-start", "--ids", "M0.2")
        brief = ("# M0.2\n\n## Commit plan\n- `summary`: add the strip — one commit.\n"
                 "  green under `make check`: yes.\n"
                 "export: a section\n\n## Amendment\nclient: not a plan line\n" + BRIEF_FACTS)
        self.write("docs/features/briefs/M0.2.md", brief)
        err = self.refused("save-brief", "M0.2")
        self.assertIn("the area `summary`", err)
        self.assertIn("the area `export`", err)
        self.assertNotIn("`client`", err)
        self.assertNotIn("`green under", err)
        sh(self.repo, "add", "docs/features/briefs/M0.2.md")  # committed by hand, past save-brief
        sh(self.repo, "commit", "-q", "-m", "task(M0.2): brief")
        self.assertIn("M0.2: the Commit plan names the area `summary`", self.refused("start", "M0.2"))
        self.write("docs/features/briefs/M0.2.md", brief.replace("`summary`", "`spa`").replace("export:", "api:"))
        self.ok("save-brief", "M0.2")
        self.ok("start", "M0.2")

    def test_save_brief_refuses_personal_data(self):
        self.write("docs/features/briefs/M0.2.md", "# M0.2\nask alice" + "@" + "corp.com\n")
        self.assertIn("e-mail address", self.refused("save-brief", "M0.2"))

    def test_a_refused_save_brief_says_it_did_not_commit_and_counts_the_wide_lines_first(self):
        # 2026-12-13: the OMP orchestrator went on to the next brief after a refusal and M3.34 sat uncommitted; the
        # B010 review's 31 wide lines showed as 5 in a trimmed display.
        wide = " ".join(["word"] * 30)  # 149 characters
        self.write("docs/features/briefs/M0.2.md", "# M0.2\n%s\n%s\n" % (wide, wide))
        first = self.refused("save-brief", "M0.2").splitlines()[0]
        self.assertIn("docs/features/briefs/M0.2.md is NOT committed", first)
        self.assertIn("run tools/arg.py save-brief M0.2 again before the next brief or task", first)
        self.assertIn("(2 problems; 2 over 120 columns: .venv/bin/python tools/check.py wrap "
                      "docs/features/briefs/M0.2.md splits them)", first)


class LaneTest(ArgCase):
    """arg.py run in a linked worktree reads and commits in the main worktree, every write under one registry lock."""

    def setUp(self):
        super().setUp()
        self.wt = self.add_worktree()

    def test_read_and_write_commands_in_a_lane_land_in_main(self):
        lane_head = sh(self.wt, "rev-parse", "HEAD")
        out = self.ok("add", "--milestone", "M0", "--title", "from a lane", "--tier", "T1", "--kind", "fix",
                      "--fixes", "none", cwd=self.wt)
        self.assertEqual(out.splitlines()[-1], "M0.6")
        self.assertEqual(self.subject(), "task(M0.6): added")
        self.assertIn("title: from a lane", self.ok("show", "M0.6", cwd=self.wt))
        self.write("docs/features/briefs/M0.6.md", "# M0.6\nbrief\n" + BRIEF_FACTS)
        self.ok("save-brief", "M0.6", cwd=self.wt)
        self.assertEqual(self.subject(), "task(M0.6): brief")
        for ident in ("M0.6", "docs/features/briefs/M0.6.md"):
            self.assertEqual(self.ok("brief", ident, "--cat", cwd=self.wt), "# M0.6\nbrief\n" + BRIEF_FACTS)
        self.assertIn("registry: ok", self.ok("check", cwd=self.wt))
        self.assertEqual(sh(self.wt, "rev-parse", "HEAD"), lane_head)
        self.assertEqual(sh(self.wt, "status", "--porcelain"), "")

    def test_parallel_rejects_from_main_and_a_lane_all_count(self):
        reg = self.reg()
        reg["caps"]["workNoGo"] = 99
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.commit("docs: a high cap")
        env = dict(os.environ, **GIT_ENV)
        command = [sys.executable, os.path.join(TOOLS, "arg.py"), "reject", "M0.2", "--class", "work"]
        procs = [subprocess.Popen(command, cwd=where, env=env, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                  text=True) for where in (self.repo, self.wt) * 3]
        results = [(p.communicate(), p.returncode) for p in procs]
        self.assertEqual([code for _, code in results], [0] * 6, results)
        self.assertEqual(self.row("M0.2")["rejections"], {"work": 6})
        subjects = sh(self.repo, "log", "--format=%s").splitlines()
        self.assertEqual(subjects.count("task(M0.2): falsifier NO-GO (work)"), 6)

    def test_a_reader_never_sees_a_half_written_registry(self):
        seen, real_open = [], open

        def spy_open(path, mode="r", *args, **kwargs):
            """open() for arg.py: every write is split in two, and the registry is read between the halves."""
            handle = real_open(path, mode, *args, **kwargs)
            if "w" in mode:
                write = handle.write

                def halves(text):
                    write(text[:len(text) // 2])
                    handle.flush()
                    seen.append(check.load_registry(self.repo))
                    return write(text[len(text) // 2:])
                handle.write = halves
            return handle
        before = self.reg()
        with mock.patch("arg.open", spy_open, create=True):
            self.ok("note", "M0.2", "written while someone reads")
        self.assertEqual(len(seen), 1)
        self.assertEqual(seen[0], before)
        self.assertIn("written while someone reads", self.row("M0.2")["notes"])


GO_T1 = ("# falsifier\n\n## Round 1 — abc (first pass)\n**TASK:** GO\n"
         "**Experiment:** I deleted the new column mapping; I expected the schema test to fail; it failed.\n"
         + EXPERIMENTS)


class LanesCase(ArgCase):
    """caps.lanes 2, lane worktrees under a temporary WORK_ROOT, a main .venv and node_modules to link."""

    def setUp(self):
        super().setUp()
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)  # after tearDown removed the repository; a lane is a plain directory then
        self.work = os.path.realpath(work.name)
        root = mock.patch.object(check, "WORK_ROOT", self.work)
        root.start()
        self.addCleanup(root.stop)
        reg = self.reg()
        reg["caps"]["lanes"] = 2
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.write(".gitignore", ".venv/\nnode_modules/\n")
        self.write(".venv/bin/python", "#!/bin/sh\n")
        self.write("src/Autonomics/ClientApp/node_modules/pkg/index.js", "export {};\n")
        self.commit("workflow: two lanes")

    def brief(self, task_id, *paths):
        """Write a brief whose Scope touches the paths."""
        touch = ", ".join("`%s`" % p for p in paths)
        self.save_brief(task_id, "# %s\n\n## Scope\nTouch: %s.\n" % (task_id, touch))

    def lane(self, unit):
        """The lane worktree of a unit."""
        return os.path.join(self.work, os.path.basename(self.repo), "lanes", unit)

    def lane_commit(self, unit, path, text, message="tools: lane work"):
        """Write and commit a file in a lane; returns the sha."""
        full = os.path.join(self.lane(unit), path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, "w", encoding="utf-8") as f:
            f.write(text)
        sh(self.lane(unit), "add", path)
        sh(self.lane(unit), "commit", "-q", "-m", message)
        return sh(self.lane(unit), "rev-parse", "HEAD").strip()

    def stamped(self, unit, path="src/a/one.cs", text="class One {}\n"):
        """A lane commit with the falsifier stamp at it; returns the sha."""
        sha = self.lane_commit(unit, path, text)
        check.write_arg(self.lane(unit), "falsifier-go", sha)
        return sha

    def started(self, ids="M0.2,M0.5", scopes=(("src/a/",), ("src/b/",))):
        """A batch of the ids, each briefed with its scope and started in its lane."""
        self.ok("batch-start", "--ids", ids)
        for task_id, scope in zip(ids.split(","), scopes, strict=True):
            self.brief(task_id, *scope)
        return [self.ok("start", task_id) for task_id in ids.split(",")]

    def draft_reports(self, ids):
        """Each unit's draft report in main, as the lane's implementer writes it before READY-TO-LAND."""
        for task_id in ids.split(","):
            path = "docs/features/reports/%s.md" % task_id
            if not os.path.exists(os.path.join(self.repo, path)):
                self.write(path, "# %s: draft — GO\n" % task_id)

    def land(self, ids, reports=True):
        """(exit code, stdout, stderr) of arg.py land, with the draft reports written first unless reports is False."""
        if reports:
            self.draft_reports(ids)
        return self.run_arg("land", ids)

    def refused(self, *argv, cwd=None):
        """As ArgCase.refused; a land gets its draft reports first, so it is refused for its own reason."""
        if argv[0] == "land":
            self.draft_reports(argv[1])
        return super().refused(*argv, cwd=cwd)

    def lanes_log(self, unit):
        """The lanes.log of a unit's run dir."""
        return self.read("docs/features/runs/%s/lanes.log" % unit)


class LanePathTest(unittest.TestCase):
    """M4.81: a lane path built through a differently-cased alias carries the real on-disk casing (APFS is
    case-insensitive but case-preserving), so .editorconfig resolves inside the lane."""

    def test_lane_dir_returns_the_on_disk_casing(self):
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        root = os.path.realpath(work.name)
        os.mkdir(os.path.join(root, "Checkout"))
        alias = os.path.join(root, "checkout")
        if not os.path.isdir(alias):
            self.skipTest("the temp filesystem is case-sensitive; this regression needs case-preserving APFS")
        os.makedirs(os.path.join(root, "Checkout", "lanes"))
        with (mock.patch.object(check, "WORK_ROOT", root),
              mock.patch.object(check, "workflow_root", return_value=alias)):
            lane = arg.lane_dir("repo", "M0.2")
        self.assertEqual(lane, os.path.join(root, "Checkout", "lanes", "M0.2"))
        self.assertNotEqual(lane, os.path.join(alias, "lanes", "M0.2"))


class ScratchPathTest(unittest.TestCase):
    """M4.84: the falsifier's scratch worktree paths carry the real on-disk casing (APFS is case-insensitive but
    case-preserving), as lane paths have since M4.81, so dotnet in a scratch worktree loads .editorconfig."""

    def setUp(self):
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        self.root = os.path.realpath(work.name)
        os.mkdir(os.path.join(self.root, "Checkout"))
        self.alias = os.path.join(self.root, "checkout")
        if not os.path.isdir(self.alias):
            self.skipTest("the temp filesystem is case-sensitive; this regression needs case-preserving APFS")
        os.makedirs(os.path.join(self.root, "Checkout", "worktrees", "falsify-M0.2"))
        work_root = mock.patch.object(check, "WORK_ROOT", self.root)
        work_root.start()
        self.addCleanup(work_root.stop)
        workflow = mock.patch.object(check, "workflow_root", return_value=self.alias)
        workflow.start()
        self.addCleanup(workflow.stop)

    def test_scratch_dir_returns_the_on_disk_casing(self):
        scratch = arg.scratch_dir("repo", "M0.2")
        self.assertEqual(scratch, os.path.join(self.root, "Checkout", "worktrees", "falsify-M0.2"))
        self.assertNotEqual(scratch, os.path.join(self.alias, "worktrees", "falsify-M0.2"))

    def test_scratch_worktrees_lists_a_real_cased_worktree_exactly_once(self):
        """Git lists the worktree under the real casing while the folder is reached through the alias: both sides
        must compare in the real casing, so the worktree is found once, not lost or duplicated (M4.84)."""
        real = os.path.join(self.root, "Checkout", "worktrees", "falsify-M0.2")
        listed = mock.Mock(stdout="worktree %s\n" % real)
        with mock.patch.object(check, "git", return_value=listed):
            found = arg.scratch_worktrees("repo")
        self.assertEqual([real], found)


class LaneStartTest(LanesCase):
    def test_start_makes_a_lane_worktree_and_leaves_mains_markers_alone(self):
        check.write_arg(self.repo, "base", self.base)
        check.write_arg(self.repo, "falsifier-go", self.base)
        out = self.started("M0.2", (("src/a/",),))[0]
        head = self.head()
        self.assertEqual(self.subject(), "task(M0.2): started")
        lane = self.lane("M0.2")
        self.assertIn("LANE=%s\n" % lane, out)
        self.assertIn("R=%s\n" % os.path.join(self.repo, "docs/features/runs/M0.2"), out)
        self.assertTrue(os.path.isdir(os.path.join(self.repo, "docs/features/runs/M0.2")))
        self.assertEqual(sh(lane, "rev-parse", "--abbrev-ref", "HEAD").strip(), "lane/M0.2")
        self.assertEqual(sh(lane, "rev-parse", "HEAD").strip(), head)
        self.assertEqual(check.read_arg(lane, "base"), head)
        self.assertEqual((check.read_arg(self.repo, "base"), check.read_arg(self.repo, "falsifier-go")),
                         (self.base, self.base))
        for rel in (".venv", "src/Autonomics/ClientApp/node_modules"):
            self.assertEqual(os.readlink(os.path.join(lane, rel)), os.path.join(self.repo, rel))
        self.assertEqual(check.dirty_paths(lane), [])
        self.assertEqual(check.dirty_paths(self.repo), [])

    def test_an_untracked_brief_is_refused_and_makes_no_lane(self):
        self.ok("batch-start", "--ids", "M0.2")
        self.write("docs/features/briefs/M0.2.md", "# M0.2\n\n## Scope\nTouch: `src/a/`.\n")
        head = self.head()
        self.assertIn("M0.2: the brief is not committed", self.refused("start", "M0.2"))
        self.assertEqual(self.head(), head)
        self.assertNotIn(self.lane("M0.2"), sh(self.repo, "worktree", "list"))
        self.assertFalse(os.path.exists(self.lane("M0.2")))
        self.assertEqual(self.row("M0.2")["status"], "ready")

    def test_hard_overlap_implicit_shared_and_soft_docs(self):
        self.ok("batch-start", "--ids", "M0.2,M0.4,M0.5")
        self.brief("M0.2", "src/a/", "docs/architecture/API.md")
        self.ok("start", "M0.2")
        self.brief("M0.5", "src/a/x.cs:12-20")
        self.assertIn("M0.5 overlaps M0.2", self.refused("start", "M0.5"))
        self.write("docs/architecture/API.md", "# API\n")
        self.commit("docs: api")
        self.brief("M0.5", "src/b/", "API.md §2")
        out = self.ok("start", "M0.5")
        self.assertIn("info: M0.5 and M0.2 both touch docs/architecture/API.md", out)
        self.assertEqual(self.row("M0.5")["status"], "in-progress")

    def test_a_shared_file_clashes_only_when_both_name_it_and_wire_mirrors_are_a_note(self):
        # DECISIONS.md #67: B014's M5.30 (Makefile) was refused beside every feature row, and every feature row beside
        # every other because each names types.ts and wireContract.json; the DTO .cs files carry the real overlap.
        self.ok("batch-start", "--ids", "M0.2,M0.4,M0.5")
        self.brief("M0.2", "src/a/", "api/types.ts", "wireContract.json",
                   "src/Autonomics/ClientApp/src/api/wireContract.test.ts")
        self.ok("start", "M0.2")
        self.brief("M0.5", "src/b/", "Makefile")
        self.ok("start", "M0.5")
        self.ok("cap", "lanes", "3")
        self.brief("M0.4", "src/c/", "Makefile")
        self.assertIn("M0.4 overlaps M0.5, in progress: Makefile", self.refused("start", "M0.4"))
        self.brief("M0.4", "src/c/", "src/Autonomics/ClientApp/src/api/types.ts", "wireContract.json")
        out = self.ok("start", "M0.4")
        self.assertIn("info: M0.4 and M0.2 both touch", out)
        self.assertIn("both touch wireContract.json (docs/architecture, wire-contract mirrors", out)
        self.assertEqual(self.row("M0.4")["status"], "in-progress")

    def test_one_dto_named_by_both_still_clashes_beside_the_mirrors(self):
        self.ok("batch-start", "--ids", "M0.2,M0.5")
        self.brief("M0.2", "src/Autonomics.Models/OneDto.cs", "src/Autonomics/ClientApp/src/api/types.ts")
        self.ok("start", "M0.2")
        self.brief("M0.5", "src/Autonomics.Models/OneDto.cs", "src/Autonomics/ClientApp/src/api/types.ts")
        refusal = self.refused("start", "M0.5")
        self.assertIn("M0.5 overlaps M0.2, in progress: src/Autonomics.Models/OneDto.cs", refusal)
        self.assertNotIn("types.ts", refusal)

    def test_a_whole_visual_folder_is_a_note_beside_other_visual_tokens(self):
        # DECISIONS.md #68: B014's M4.67 named visual/ and refused M4.60 and M4.66, which clashed with it only there.
        visual = "src/Autonomics/ClientApp/visual/"
        self.ok("batch-start", "--ids", "M0.2,M0.4,M0.5")
        self.brief("M0.2", "src/a/", visual)
        self.ok("start", "M0.2")
        self.brief("M0.5", "src/b/", visual)
        out = self.ok("start", "M0.5")
        self.assertIn("info: M0.5 and M0.2 both touch %s (docs/architecture, wire-contract mirrors and the visual "
                      "harness: allowed)" % visual, out)
        self.ok("cap", "lanes", "3")
        self.brief("M0.4", "src/c/", visual + "fixtures/a.ts", visual + "baselines/")
        self.assertIn("info: M0.4 and M0.2 both touch", self.ok("start", "M0.4"))

    # passes-at-base: keeps a precise visual file a hard clash under #68's soft folder rule
    def test_one_visual_file_named_by_both_still_clashes(self):
        fixture = "src/Autonomics/ClientApp/visual/fixtures/a.ts"
        self.ok("batch-start", "--ids", "M0.2,M0.5")
        self.brief("M0.2", "src/a/", fixture)
        self.ok("start", "M0.2")
        self.brief("M0.5", "src/b/", fixture)
        self.assertIn("M0.5 overlaps M0.2, in progress: %s" % fixture, self.refused("start", "M0.5"))

    def test_force_starts_beside_a_shared_file_or_a_path_overlap_and_records_the_reason(self):
        self.ok("batch-start", "--ids", "M0.2,M0.4,M0.5")
        self.brief("M0.2", "src/a/", "Makefile")
        self.ok("start", "M0.2")
        self.brief("M0.5", "src/b/", "Makefile")
        self.assertIn("--force", self.refused("start", "M0.5"))
        reason = "the restore scripts cannot wait for the other Makefile recipe; user's word"
        out = self.ok("start", "M0.5", "--force", reason)
        self.assertIn("forced: M0.5 starts beside M0.2 despite Makefile", out)
        self.assertIn(reason, out)
        self.assertIn("LANE=%s\n" % self.lane("M0.5"), out)
        row = self.row("M0.5")
        self.assertEqual(row["status"], "in-progress")
        self.assertIn("forced] beside M0.2 despite ", row["notes"])
        self.assertIn(reason, row["notes"])
        self.assertEqual(self.subject(), "task(M0.5): started")
        self.assertIn("forced start beside M0.2", self.lanes_log("M0.5"))
        self.assertNotIn("forced", self.row("M0.2").get("notes") or "")
        self.brief("M0.4", "src/a/x.cs", "Makefile")
        self.assertIn("needs a reason", self.refused("start", "M0.4", "--force", "  "))
        self.ok("cap", "lanes", "3")
        out = self.ok("start", "M0.4", "--force", "a path overlap, on the user's word")
        self.assertIn("forced: M0.4 starts beside M0.2 despite src/a/x.cs ~ src/a/", out)
        self.assertIn("forced: M0.4 starts beside M0.5 despite", out)
        self.assertEqual(self.row("M0.4")["status"], "in-progress")

    def test_force_keeps_the_non_clash_refusals(self):
        self.ok("batch-start", "--ids", "M0.2,M0.4,M0.5")
        self.brief("M0.2", "src/a/")
        self.assertIn("nothing to force", self.refused("start", "M0.2", "--force", "a reason"))
        self.ok("start", "M0.2")
        self.brief("M0.5", "src/a/", "package.json")
        self.assertIn("symlinked", self.refused("start", "M0.5", "--force", "a reason"))
        self.write("docs/features/briefs/M0.5.md", "# M0.5\nno scope section\n")
        self.assertIn("names no file", self.refused("start", "M0.5", "--force", "a reason"))
        self.brief("M0.5", "src/a/")
        self.brief("M0.4", "src/a/")
        self.ok("start", "M0.5", "--force", "a reason")
        self.assertIn("(cap 2)", self.refused("start", "M0.4", "--force", "a reason"))
        self.assertEqual(self.row("M0.4")["status"], "ready")

    def test_empty_scope_and_manifests_refuse(self):
        self.ok("batch-start", "--ids", "M0.2,M0.5")
        self.write("docs/features/briefs/M0.2.md", "# M0.2\nno scope section\n")
        self.assertIn("names no file", self.refused("start", "M0.2"))
        for manifest in ("package.json", "src/Autonomics/ClientApp/package-lock.json", "pyproject.toml"):
            self.brief("M0.2", "src/a/", manifest)
            self.assertIn("symlinked", self.refused("start", "M0.2"))
        self.brief("M0.2", "src/a/")
        self.ok("start", "M0.2")

    def test_one_lane_still_refuses_a_second_task_and_makes_no_worktree(self):
        self.ok("cap", "lanes", "1")
        self.ok("batch-start", "--ids", "M0.2,M0.5")
        self.brief("M0.2", "src/a/")
        self.brief("M0.5", "src/a/")
        out = self.ok("start", "M0.2")
        self.assertIn("in progress already: M0.2 (cap 1)", self.refused("start", "M0.5"))
        self.assertIn("caps.lanes 1", self.refused("start", "M0.5", "--force", "a reason"))
        self.assertIn("R=docs/features/runs/M0.2\n", out)
        self.assertNotIn("LANE=", out)
        self.assertFalse(os.path.exists(self.lane("M0.2")))
        self.assertEqual(check.read_arg(self.repo, "base"), self.head())


class LandTest(LanesCase):
    def test_a_clean_land_restamps_and_fast_forwards_main(self):
        self.started()
        self.stamped("M0.2")
        self.write("src/c/other.cs", "class Other {}\n")
        main_head = self.commit("tools: disjoint work on main", "src/c/other.cs")
        check.write_arg(self.repo, "check-task.pass", main_head)
        code, out, err = self.land("M0.2")
        self.assertEqual(code, 0, out + err)
        lane = self.lane("M0.2")
        new_head = sh(lane, "rev-parse", "HEAD").strip()
        self.assertEqual(self.head(), new_head)
        self.assertEqual(sh(self.repo, "rev-parse", "HEAD~1").strip(), main_head)
        self.assertEqual(check.read_arg(self.repo, "landing"), "M0.2")
        self.assertEqual(check.read_arg(self.repo, "base"), main_head)
        self.assertEqual(check.read_arg(self.repo, "falsifier-go"), new_head)
        self.assertEqual((check.read_arg(lane, "base"), check.read_arg(lane, "falsifier-go")), (main_head, new_head))
        self.assertIsNone(check.read_arg(self.repo, "check-task.pass"))
        self.assertIn("landed", self.lanes_log("M0.2"))

    def test_a_unit_without_its_draft_reports_does_not_land_t0_included(self):
        # M3.36: T0 lane implementers handed back after make check with no report; the orchestrator wrote them.
        self.started("M0.4", (("src/d/",),))
        self.lane_commit("M0.4", "src/d/doc.cs", "class D {}\n")
        before = self.head()
        code, out, err = self.land("M0.4", reports=False)
        self.assertEqual(code, 1, out + err)
        self.assertIn("no draft report in main for M0.4 (docs/features/reports/M0.4.md)", err)
        self.assertEqual(self.head(), before)
        self.assertEqual(self.land("M0.4")[0], 0)

    def test_a_t0_lands_without_a_stamp(self):
        self.started("M0.4", (("src/d/",),))
        self.lane_commit("M0.4", "src/d/doc.cs", "class D {}\n")
        self.assertEqual(self.land("M0.4")[0], 0)
        self.assertEqual(self.head(), sh(self.lane("M0.4"), "rev-parse", "HEAD").strip())

    def test_main_code_inside_the_scope_needs_a_new_round(self):
        self.started()
        self.stamped("M0.2")
        self.write("src/a/two.cs", "class Two {}\n")
        main_head = self.commit("tools: main work inside the scope", "src/a/two.cs")
        code, out, err = self.land("M0.2")
        self.assertEqual(code, 3, out + err)
        self.assertIn("NEW ROUND: ", out)
        self.assertIn("src/a/two.cs", out)
        self.assertEqual(self.head(), main_head)
        self.assertIsNone(check.read_arg(self.repo, "landing"))
        self.assertIsNone(check.read_arg(self.lane("M0.2"), "falsifier-go"))
        self.assertEqual(check.read_arg(self.lane("M0.2"), "base"), main_head)
        self.assertIn("NEW ROUND", self.lanes_log("M0.2"))
        check.write_arg(self.lane("M0.2"), "falsifier-go", sh(self.lane("M0.2"), "rev-parse", "HEAD").strip())
        self.assertEqual(self.land("M0.2")[0], 0)  # the next round's stamp lands

    def test_main_touching_an_implicit_shared_file_needs_a_new_round(self):
        self.started()
        self.stamped("M0.2")
        self.write("Makefile", "check:\n\t@false\n")
        self.commit("build: makefile", "Makefile")
        code, out, _ = self.land("M0.2")
        self.assertEqual(code, 3)
        self.assertIn("Makefile", out)

    def test_two_lanes_on_the_wire_mirrors_start_and_the_second_land_is_a_new_round(self):
        # DECISIONS.md #67: the mirrors are a note at start, but still shared at land.
        types = "src/Autonomics/ClientApp/src/api/types.ts"
        visual = mock.patch.object(check, "check_visual", return_value=[])
        visual.start()
        self.addCleanup(visual.stop)
        middle = "".join("export type M%d = {};\n" % n for n in range(8))
        self.write(types, "export type A = {};\n" + middle + "export type Z = {};\n")
        self.commit("spa: types", types)
        self.started(scopes=(("src/a/", types), ("src/b/", types)))
        self.stamped("M0.2", types, "export type A = { a: number };\n" + middle + "export type Z = {};\n")
        self.assertEqual(self.land("M0.2")[0], 0)
        check.remove_arg(self.repo, "landing")
        self.stamped("M0.5", types, "export type A = {};\n" + middle + "export type Z = { z: number };\n")
        code, out, err = self.land("M0.5")
        self.assertEqual(code, 3, out + err)
        self.assertIn("NEW ROUND: ", out)
        self.assertIn(types, out)

    # passes-at-base: keeps make land's NEW ROUND for main's visual code; #68 changes only the start prediction
    def test_main_changing_a_visual_fixture_is_a_new_round_for_a_lane_naming_the_folder(self):
        # DECISIONS.md #68: the visual folder is a note at start, but still inside the Scope at land.
        visual = mock.patch.object(check, "check_visual", return_value=[])
        visual.start()
        self.addCleanup(visual.stop)
        self.started(scopes=(("src/a/",), ("src/b/", "src/Autonomics/ClientApp/visual/")))
        self.stamped("M0.5", "src/b/one.cs")
        fixture = "src/Autonomics/ClientApp/visual/fixtures/a.ts"
        self.write(fixture, "export const a = 1;\n")
        self.commit("spa: a visual fixture", fixture)
        code, out, err = self.land("M0.5")
        self.assertEqual(code, 3, out + err)
        self.assertIn("NEW ROUND: ", out)
        self.assertIn(fixture, out)

    def test_a_zero_commit_lane_lands_unless_main_clashes_with_its_scope(self):
        self.started()
        lane = self.lane("M0.5")
        check.write_arg(lane, "falsifier-go", sh(lane, "rev-parse", "HEAD").strip())
        self.write("src/c/other.cs", "class Other {}\n")
        main_head = self.commit("tools: disjoint work on main", "src/c/other.cs")
        code, out, err = self.land("M0.5")
        self.assertEqual(code, 0, out + err)
        self.assertEqual(self.head(), main_head)
        self.assertEqual(check.read_arg(self.repo, "landing"), "M0.5")
        self.assertEqual(check.read_arg(self.repo, "base"), main_head)
        self.assertEqual(check.read_arg(self.repo, "falsifier-go"), main_head)
        check.remove_arg(self.repo, "landing")
        lane2 = self.lane("M0.2")
        check.write_arg(lane2, "falsifier-go", sh(lane2, "rev-parse", "HEAD").strip())
        self.write("src/a/two.cs", "class Two {}\n")
        self.commit("tools: main work inside zero-commit scope", "src/a/two.cs")
        code, out, _ = self.land("M0.2")
        self.assertEqual(code, 3)
        self.assertIn("src/a/two.cs", out)
        check.write_arg(lane2, "falsifier-go", sh(lane2, "rev-parse", "HEAD").strip())
        self.write("Makefile", "check:\n\t@false\n")
        self.commit("build: makefile", "Makefile")
        code, out, _ = self.land("M0.2")
        self.assertEqual(code, 3)
        self.assertIn("Makefile", out)

    def forced_overlap_landed_first(self):
        """M0.2 and M0.5 both on src/a/ (M0.5 forced); M0.2 landed and its landing released."""
        self.ok("batch-start", "--ids", "M0.2,M0.5")
        self.brief("M0.2", "src/a/")
        self.brief("M0.5", "src/a/")
        self.ok("start", "M0.2")
        self.ok("start", "M0.5", "--force", "the user's word")
        self.stamped("M0.2")
        self.assertEqual(self.land("M0.2")[0], 0)
        check.remove_arg(self.repo, "landing")

    def test_a_forced_overlap_lands_second_only_after_a_new_round(self):
        self.forced_overlap_landed_first()
        self.stamped("M0.5", "src/a/two.cs", "class Two {}\n")
        code, out, _ = self.land("M0.5")
        self.assertEqual(code, 3)
        self.assertIn("src/a/one.cs", out)

    def test_a_forced_overlap_that_conflicts_stops_the_lane(self):
        self.forced_overlap_landed_first()
        self.stamped("M0.5", "src/a/one.cs", "class Other {}\n")
        code, out, err = self.land("M0.5")
        self.assertEqual(code, 1, out + err)

    def test_a_changed_or_empty_patch_id_needs_a_new_round(self):
        self.started()
        self.lane_commit("M0.2", "src/shared.cs", "class Shared {}\n")
        self.stamped("M0.2")
        self.write("src/shared.cs", "class Shared {}\n")
        self.commit("tools: the same shared file on main", "src/shared.cs")
        code, out, _ = self.land("M0.2")
        self.assertEqual(code, 3)
        self.assertIn("patch-id", out)
        self.stamped("M0.5", "src/b/one.cs", "class B {}\n")
        self.write("src/b/one.cs", "class B {}\n")
        self.commit("tools: the whole lane change on main", "src/b/one.cs")
        code, out, _ = self.land("M0.5")
        self.assertEqual(code, 3)
        self.assertIn("patch-id", out)

    def test_a_conflicting_rebase_is_aborted_and_refused(self):
        self.started()
        lane_head = self.stamped("M0.2", "src/a/one.cs", "class One { int A; }\n")
        self.write("src/a/one.cs", "class One { int B; }\n")
        main_head = self.commit("tools: conflicting work", "src/a/one.cs")
        err = self.refused("land", "M0.2")
        self.assertIn("does not rebase cleanly", err)
        self.assertEqual(sh(self.lane("M0.2"), "rev-parse", "HEAD").strip(), lane_head)
        self.assertEqual(sh(self.lane("M0.2"), "status", "--porcelain"), "")
        self.assertEqual(self.head(), main_head)
        self.assertIsNone(check.read_arg(self.repo, "landing"))
        self.assertIn("rebase", self.lanes_log("M0.2"))

    def test_refusals_inert_paths_stamp_dirty_trees_and_the_landing_mutex(self):
        self.started()
        self.assertIn("falsifier-go", self.refused("land", "M0.2"))
        self.stamped("M0.2")
        check.write_arg(self.repo, "landing", "M0.5")
        self.assertIn("M0.5 holds the landing", self.refused("land", "M0.2"))
        self.assertIn("M0.5", self.lanes_log("M0.2"))
        check.remove_arg(self.repo, "landing")
        self.write("src/x.cs", "class X {}\n")
        self.assertIn("uncommitted", self.refused("land", "M0.2"))
        os.remove(os.path.join(self.repo, "src/x.cs"))
        sha = self.lane_commit("M0.2", "docs/features/runs/M0.2/notes.md", "# notes\n")
        check.write_arg(self.lane("M0.2"), "falsifier-go", sha)
        self.assertIn("docs/features/runs/M0.2/notes.md", self.refused("land", "M0.2"))
        self.assertIn("not in-progress", self.refused("land", "M0.3"))
        sh(self.repo, "checkout", "-q", "-b", "side")
        self.assertIn("not on branch main", self.refused("land", "M0.5"))


SPA = "src/Autonomics/ClientApp/src/"
SHOT = check.BASELINES + "runs-mobile-light.png"


class SpaLanesTest(LanesCase):
    """Two SPA lanes share visual/baselines/ (M3.21): they start together and land settles the baselines."""

    def setUp(self):
        super().setUp()
        visual = mock.patch.object(check, "check_visual", return_value=[])
        self.visual = visual.start()
        self.addCleanup(visual.stop)

    def spa_lanes(self):
        """M0.2 and M0.5 started on disjoint SPA files, both naming the baselines directory."""
        notes = self.started(scopes=((SPA + "a.tsx", check.BASELINES), (SPA + "b.tsx", check.BASELINES)))
        self.assertIn("the visual harness: allowed", notes[1])

    def spa_work(self, unit, source, shot_text):
        """A lane commit of one SPA source and the shared shot, stamped."""
        self.lane_commit(unit, source, "export const x = 1;\n")
        return self.stamped(unit, SHOT, shot_text)

    def test_two_spa_lanes_start_together(self):
        self.spa_lanes()
        self.assertTrue(os.path.isdir(self.lane("M0.5")))

    def test_the_same_shot_in_both_lanes_takes_mains_and_asks_a_new_round(self):
        self.spa_lanes()
        self.spa_work("M0.2", SPA + "a.tsx", "png from M0.2\n")
        self.assertEqual(self.land("M0.2")[0], 0)
        check.remove_arg(self.repo, "landing")
        self.spa_work("M0.5", SPA + "b.tsx", "png from M0.5\n")
        code, out, err = self.land("M0.5")
        self.assertEqual(code, 3, out + err)
        self.assertIn("baseline conflict on runs-mobile-light.png", out)
        lane = self.lane("M0.5")
        self.assertEqual(sh(lane, "status", "--porcelain"), "")
        self.assertEqual(sh(lane, "show", "HEAD:" + SHOT), "png from M0.2\n")
        self.assertEqual(sh(lane, "merge-base", "HEAD", "main").strip(), self.head())
        self.assertTrue(os.path.isfile(os.path.join(lane, SPA + "b.tsx")))
        self.assertEqual(check.read_arg(lane, "base"), self.head())

    def test_a_source_conflict_beside_a_shot_conflict_still_stops_the_lane(self):
        self.spa_lanes()
        self.spa_work("M0.2", SPA + "a.tsx", "png from M0.2\n")
        self.assertEqual(self.land("M0.2")[0], 0)
        check.remove_arg(self.repo, "landing")
        self.lane_commit("M0.5", SPA + "a.tsx", "export const y = 2;\n")
        lane_head = self.stamped("M0.5", SHOT, "png from M0.5\n")
        err = self.refused("land", "M0.5")
        self.assertIn("relane M0.5", err)
        self.assertEqual(sh(self.lane("M0.5"), "rev-parse", "HEAD").strip(), lane_head)

    def test_make_visual_runs_in_the_lane_only_when_both_sides_changed_the_spa(self):
        self.spa_lanes()
        self.spa_work("M0.2", SPA + "a.tsx", "png from M0.2\n")
        self.assertEqual(self.land("M0.2")[0], 0)
        self.visual.assert_not_called()  # main brought nothing since the lane's base
        check.remove_arg(self.repo, "landing")
        self.visual.return_value = [check.fail("visual", "", 0, "make visual exited 1: the SPA differs"),
                                    check.fail("visual", "", 0, "1) [mobile-light] > runs.spec.ts > runs")]
        self.stamped("M0.5", SPA + "b.tsx", "export const b = 1;\n")
        code, out, err = self.land("M0.5")
        self.assertEqual(code, 3, out + err)
        self.assertIn("make visual red after the rebase", out)
        self.assertIn("runs.spec.ts", out)
        self.assertEqual(self.visual.call_args.args[0], self.lane("M0.5"))

    def test_docker_down_refuses_the_land(self):
        self.spa_lanes()
        self.spa_work("M0.2", SPA + "a.tsx", "png from M0.2\n")
        self.assertEqual(self.land("M0.2")[0], 0)
        check.remove_arg(self.repo, "landing")
        self.visual.return_value = [check.fail("visual", "", 0, "docker is not running: start Rancher Desktop")]
        self.stamped("M0.5", SPA + "b.tsx", "export const b = 1;\n")
        self.assertIn("docker is not running", self.refused("land", "M0.5"))

    def test_main_changing_only_other_code_skips_make_visual(self):
        self.spa_lanes()
        self.write("src/c/other.cs", "class Other {}\n")
        self.commit("tools: disjoint work on main", "src/c/other.cs")
        self.stamped("M0.5", SPA + "b.tsx", "export const b = 1;\n")
        self.assertEqual(self.land("M0.5")[0], 0)
        self.visual.assert_not_called()


class RelaneTest(LanesCase):
    def test_a_workflow_file_added_and_removed_in_the_lane_lands(self):
        # M3.23: one commit added its report, a later one removed it; the net diff carries no workflow file.
        self.started()
        self.lane_commit("M0.2", "docs/features/reports/M0.2.md", "# M0.2\n")
        sh(self.lane("M0.2"), "rm", "-q", "docs/features/reports/M0.2.md")
        sh(self.lane("M0.2"), "commit", "-q", "-m", "docs: the report is written in main")
        self.stamped("M0.2")
        code, out, err = self.land("M0.2")
        self.assertEqual(code, 0, out + err)

    def test_relane_keeps_the_old_branch_and_starts_fresh_from_main(self):
        self.started()
        old_head = self.stamped("M0.2", "src/a/one.cs", "class One { int A; }\n")
        self.write("src/a/one.cs", "class One { int B; }\n")
        main_head = self.commit("tools: conflicting work", "src/a/one.cs")
        self.assertIn("relane M0.2", self.refused("land", "M0.2"))
        out = self.ok("relane", "M0.2", "--why", "rebase conflict on src/a/one.cs")
        self.assertEqual(sh(self.repo, "rev-parse", "lane-old/M0.2-1").strip(), old_head)
        self.assertIn(old_head[:7], out)
        lane = self.lane("M0.2")
        self.assertEqual(sh(lane, "rev-parse", "HEAD").strip(), self.head())
        self.assertEqual(sh(lane, "rev-parse", "--abbrev-ref", "HEAD").strip(), "lane/M0.2")
        self.assertEqual(check.read_arg(lane, "base"), self.head())
        self.assertIsNone(check.read_arg(lane, "falsifier-go"))
        self.assertEqual(sh(self.repo, "log", "-1", "--format=%s").strip(), "task(M0.2): relaned")
        self.assertEqual(sh(self.repo, "rev-parse", "HEAD~1").strip(), main_head)
        task = self.row("M0.2")
        self.assertEqual(task["status"], "in-progress")
        self.assertIn("lane-old/M0.2-1", task["notes"])
        self.assertIn("relaned", self.lanes_log("M0.2"))
        fresh = sh(lane, "rev-parse", "HEAD").strip()
        self.ok("relane", "M0.2", "--why", "again")
        self.assertEqual(sh(self.repo, "rev-parse", "lane-old/M0.2-2").strip(), fresh)

    def test_relane_refuses_blocked_ready_landed_dirty_and_blank(self):
        self.started()
        self.assertIn("--why is blank", self.refused("relane", "M0.2", "--why", " "))
        self.assertIn("not in-progress", self.refused("relane", "M0.3", "--why", "x"))
        self.write(os.path.join(self.lane("M0.5"), "src/b/x.cs"), "class X {}\n")
        self.assertIn("uncommitted", self.refused("relane", "M0.5", "--why", "x"))
        self.ok("block", "M0.5", "--why", "a question")
        self.assertIn("unblock it first", self.refused("relane", "M0.5", "--why", "x"))
        self.stamped("M0.2")
        self.assertEqual(self.land("M0.2")[0], 0)
        self.assertIn("has landed", self.refused("relane", "M0.2", "--why", "x"))


class ReopenTest(LanesCase):
    def failed(self):
        """M0.2 started in its lane, rejected once, then failed; returns the lane branch tip."""
        self.started()
        tip = self.stamped("M0.2")
        self.ok("reject", "M0.2", "--class", "work")
        self.ok("fail", "M0.2", "--why", "cap hit")
        return tip

    def test_a_failed_task_goes_back_to_ready_with_fresh_caps_and_a_note(self):
        self.failed()
        out = self.ok("reopen", "M0.2", "--why", "the brief was fixed")
        self.assertEqual(sh(self.repo, "log", "-1", "--format=%s").strip(), "task(M0.2): reopened")
        task = self.row("M0.2")
        self.assertEqual(task["status"], "ready")
        self.assertFalse(task.get("rejections"))
        self.assertEqual(task["archivedRejections"], {"work": 1})  # M4.90: the old NO-GO rounds stay reconciled
        self.assertIn("reopened] the brief was fixed; rejections were {'work': 1}", task["notes"])
        self.assertIn("cap hit", task["notes"])
        self.assertIn("lane-old/M0.2-1", out)
        self.assertNotIn("rejected x", self.ok("--no-color", "status"))  # the archive never shows in the status cell
        self.assertIn("M0.2: 1 work NO-GOs (cap 2)", self.ok("reject", "M0.2", "--class", "work"))

    def test_the_old_lane_branch_is_renamed_and_a_new_lane_starts(self):
        tip = self.failed()
        self.ok("reopen", "M0.2", "--why", "again")
        self.assertEqual(sh(self.repo, "rev-parse", "lane-old/M0.2-1").strip(), tip)
        self.assertNotEqual(sh(self.repo, "branch", "--list", "lane/M0.2").strip(), "lane/M0.2")
        self.ok("start", "M0.2")
        self.assertEqual(sh(self.lane("M0.2"), "rev-parse", "--abbrev-ref", "HEAD").strip(), "lane/M0.2")

    def test_only_a_failed_task_with_a_reason_and_no_lane_directory(self):
        self.assertIn("is ready, not failed", self.refused("reopen", "M0.3", "--why", "x"))
        self.started()
        self.assertIn("not failed", self.refused("reopen", "M0.2", "--why", "x"))
        self.ok("fail", "M0.2", "--why", "stuck")
        self.assertIn("--why is empty", self.refused("reopen", "M0.2", "--why", " "))
        os.makedirs(self.lane("M0.2"))
        self.assertIn("remove", self.refused("reopen", "M0.2", "--why", "x"))
        self.assertEqual(self.row("M0.2")["status"], "failed")


class LaneSettleTest(LanesCase):
    def ended(self):
        """M0.2 landed, check-task green on main, report written; returns the landed head."""
        self.started()
        self.stamped("M0.2")
        self.assertEqual(self.land("M0.2")[0], 0)
        head = self.head()
        self.write("docs/features/runs/M0.2/falsifier.md", GO_T2)
        check.write_arg(self.repo, "check-task.pass", head)
        self.write("docs/features/reports/M0.2.md", '# M0.2: schema — GO\nCommit(s): %s (HEAD %s)\n'
                                                    '> **Experiment:** *"%s"*\n' % (head[:8], head[:8], QUOTE))
        return head

    def test_end_refuses_an_unlanded_lane(self):
        self.started()
        self.stamped("M0.2")
        check.write_arg(self.repo, "check-task.pass", self.head())
        self.assertIn("has not landed", self.refused("end", "M0.2"))

    def test_end_removes_the_lane_and_its_merged_branch_and_keeps_mains_shared_dirs(self):
        head = self.ended()
        self.ok("end", "M0.2")
        self.assertEqual(self.row("M0.2")["commits"], [head[:8]])
        self.assertFalse(os.path.exists(self.lane("M0.2")))
        self.assertEqual(sh(self.repo, "branch", "--list", "lane/M0.2"), "")
        self.assertIsNone(check.read_arg(self.repo, "landing"))
        self.assertTrue(os.path.isfile(os.path.join(self.repo, ".venv/bin/python")))
        self.assertTrue(os.path.isfile(os.path.join(self.repo, "src/Autonomics/ClientApp/node_modules/pkg/index.js")))
        self.assertNotIn(self.lane("M0.2"), sh(self.repo, "worktree", "list"))

    def test_commits_are_the_lanes_own_when_main_moved_before_and_during_the_landing(self):  # DECISIONS 73
        self.started()
        self.write("tools/before.py", "x = 1\n")
        before = self.commit("tools: main moved before the land", "tools/before.py")
        mine = self.stamped("M0.2")
        self.assertEqual(self.land("M0.2")[0], 0)
        landed = self.head()
        self.write("tools/during.py", "y = 2\n")
        during = self.commit("tools: an architect commit while M0.2 holds the landing", "tools/during.py")
        self.write("docs/features/runs/M0.2/falsifier.md", GO_T2)
        check.write_arg(self.repo, "check-task.pass", self.head())
        self.write("docs/features/reports/M0.2.md", '# M0.2: schema — GO\nCommit(s): %s (HEAD %s)\n'
                                                    '> **Experiment:** *"%s"*\n' % (landed[:8], self.head()[:8], QUOTE))
        err = self.refused("end", "M0.2")
        self.assertIn("%s tools: an architect commit" % during[:8], err)
        self.assertNotIn(before[:8], err)
        self.ok("aside", during[:8], "--why", "arg-process")
        self.ok("end", "M0.2")
        self.assertEqual(self.row("M0.2")["commits"], [landed[:8]])
        self.assertNotEqual(landed, mine)  # rebased onto main's commit

    def test_block_keeps_the_lane_and_a_restart_resumes_it(self):
        self.started()
        sha = self.stamped("M0.2")
        base = check.read_arg(self.lane("M0.2"), "base")
        check.write_arg(self.repo, "landing", "M0.2")
        self.ok("block", "M0.2", "--why", "a question")
        self.assertIsNone(check.read_arg(self.repo, "landing"))
        self.assertTrue(os.path.isdir(self.lane("M0.2")))
        self.ok("unblock", "M0.2", "--why", "answered")
        out = self.ok("start", "M0.2")
        self.assertIn("LANE=%s\n" % self.lane("M0.2"), out)
        self.assertEqual(check.read_arg(self.lane("M0.2"), "base"), base)
        self.assertEqual(sh(self.lane("M0.2"), "rev-parse", "HEAD").strip(), sha)

    def test_fail_and_cancel_remove_the_lane_but_keep_its_branch(self):
        self.started()
        self.stamped("M0.2")
        check.write_arg(self.repo, "landing", "M0.2")
        out = self.ok("fail", "M0.2", "--why", "it does not work")
        self.assertIn("git branch -D lane/M0.2", out)
        self.assertIsNone(check.read_arg(self.repo, "landing"))
        self.assertFalse(os.path.exists(self.lane("M0.2")))
        self.assertTrue(sh(self.repo, "branch", "--list", "lane/M0.2").strip())
        self.assertTrue(os.path.isfile(os.path.join(self.repo, ".venv/bin/python")))
        check.write_arg(self.repo, "landing", "M0.5")
        out = self.ok("cancel", "M0.5", "--why", "not needed")
        self.assertIsNone(check.read_arg(self.repo, "landing"))
        self.assertIn("lane/M0.5", out)
        reg = self.reg()
        reg["tasks"][4]["status"] = "ready"
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.commit("docs: M0.5 ready again")
        self.assertIn("git branch -D lane/M0.5", self.refused("start", "M0.5"))


class CapTest(ArgCase):
    def test_cap_commits_the_registry_and_task_commits_skip_it(self):
        start = self.head()
        out = self.ok("cap", "lanes", "2")
        self.assertIn("workflow: caps.lanes 1 -> 2", out)
        self.assertEqual(self.subject(), "workflow: caps.lanes 1 -> 2")
        self.assertEqual(self.reg()["caps"]["lanes"], 2)
        self.assertEqual(sh(self.repo, "show", "--name-only", "--format=", "HEAD").split(), [check.REGISTRY])
        self.ok("cap", "batchTasks", "6")
        self.assertIn("workflow: caps.lanes 2 -> 3", self.ok("cap", "lanes", "3"))
        self.assertEqual(self.reg()["caps"]["lanes"], 3)
        self.write("src/x.cs", "class X {}\n")
        work = self.commit("workflow: a process task's own commit", "src/x.cs")
        self.assertEqual(arg.task_commits(self.repo, start), [work[:8]])

    def test_cap_refusals(self):
        self.assertIn("1 to 3", self.refused("cap", "lanes", "4"))
        self.assertIn("at least 1", self.refused("cap", "groupMax", "0"))
        self.assertIn("already 1", self.refused("cap", "lanes", "1"))
        with self.assertRaises(SystemExit) as raised, contextlib.redirect_stderr(io.StringIO()):
            arg.main(["cap", "nope", "1"])
        self.assertEqual(raised.exception.code, 2)
        self.ok("cap", "lanes", "2")
        reg = self.reg()
        reg["tasks"][1].update(status="in-progress")
        reg["tasks"][4].update(status="in-progress")
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        self.commit("docs: two running")
        self.assertIn("in progress", self.refused("cap", "lanes", "1"))

    def test_lint_takes_three_lanes_and_refuses_more(self):
        reg = self.reg()
        reg["caps"]["lanes"] = 3
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        code, out, _ = self.run_arg("check")
        self.assertEqual((code, out.count("caps.lanes")), (0, 0), out)
        reg["caps"]["lanes"] = 4
        self.write(check.REGISTRY, HEADER + yaml.safe_dump(reg, sort_keys=False))
        code, out, _ = self.run_arg("check")
        self.assertEqual(code, 1)
        self.assertIn("caps.lanes is 4: 1 to 3", out)


class ThreeLaneTest(LanesCase):
    """caps.lanes 3: three lane worktrees at once, every pair of scopes disjoint."""

    def setUp(self):
        super().setUp()
        self.ok("cap", "lanes", "3")

    def steps(self):
        """(step, lane, id) rows of make order; a lane row under a step carries the step number above it."""
        rows, step = [], None
        for number, lane, tid in re.findall(r"^ *(\d+)?\.? +lane (\d)  \S+ +(M\d\.\d)",
                                            self.ok("--no-color", "order"), re.MULTILINE):
            step = number or step
            rows.append((step, lane, tid))
        return rows

    def test_order_fills_three_lanes_with_disjoint_scopes(self):
        self.ok("batch-start", "--ids", "M0.2,M0.4,M0.5")
        self.brief("M0.2", "src/a/")
        self.brief("M0.4", "src/c/")
        self.brief("M0.5", "src/b/")
        self.assertEqual(self.steps()[:3], [("1", "1", "M0.2"), ("1", "2", "M0.4"), ("1", "3", "M0.5")])

    def test_order_keeps_an_overlap_out_of_the_step_even_with_a_free_lane(self):
        self.ok("batch-start", "--ids", "M0.2,M0.4,M0.5")
        self.brief("M0.2", "src/a/")
        self.brief("M0.4", "src/a/x.cs")
        self.brief("M0.5", "src/b/")
        rows = self.steps()
        self.assertEqual([tid for step, _, tid in rows if step == "1"], ["M0.2", "M0.5"])
        self.assertIn("M0.4", [tid for step, _, tid in rows if step == "2"])

    def test_three_lanes_start_and_a_fourth_unit_is_refused(self):
        out = self.started("M0.2,M0.4,M0.5", (("src/a/",), ("src/c/",), ("src/b/",)))
        for unit, printed in zip(("M0.2", "M0.4", "M0.5"), out, strict=True):
            self.assertIn("LANE=%s" % self.lane(unit), printed)
            self.assertTrue(os.path.isdir(self.lane(unit)))
        self.assertEqual(sorted(arg.in_progress_units(self.reg())), ["M0.2", "M0.4", "M0.5"])
        self.assertIn("3 units are in progress", self.refused("cap", "lanes", "2"))


class LaneReadTest(LanesCase):
    def test_order_pairs_tasks_whose_scopes_do_not_overlap(self):
        self.ok("batch-start", "--ids", "M0.2,M0.4,M0.5")
        self.brief("M0.2", "src/a/")
        self.brief("M0.4", "src/a/x.cs")
        self.brief("M0.5", "src/b/")
        out = self.ok("--no-color", "order")
        self.assertIn(os.path.join(self.work, os.path.basename(self.repo), "lanes"), out)
        steps = re.findall(r"^ *(\d+)?\.? +lane (\d)  \S+ +(M\d\.\d)", out, re.MULTILINE)
        self.assertEqual([(lane, tid) for _, lane, tid in steps][:2], [("1", "M0.2"), ("2", "M0.5")])

    def test_next_shows_lane_rows_and_the_land_stage(self):
        self.started()
        out = self.ok("--no-color", "next")
        self.assertIn("LAND", out)
        self.assertIn("make land ID=M0.2", out)
        self.assertIn(self.lane("M0.2"), out)
        self.assertIn(self.lane("M0.5"), out)
        self.stamped("M0.2")
        self.assertRegex(self.ok("--no-color", "next"), r"lane 1 +M0\.2 +LAND")


class ScratchTest(LanesCase):
    """arg.py scratch (DECISIONS 72): the falsifier's worktree with main's .venv and node_modules linked in."""

    def scratch_path(self, unit):
        """The falsify-<unit> worktree."""
        return os.path.join(self.work, os.path.basename(self.repo), "worktrees", "falsify-" + unit)

    def test_scratch_makes_the_worktree_at_mains_head_with_the_links(self):
        out = self.ok("scratch", "M0.2")
        where = self.scratch_path("M0.2")
        self.assertIn("W=%s\n" % where, out)
        self.assertEqual(sh(where, "rev-parse", "HEAD").strip(), self.head())
        for rel in (".venv", "src/Autonomics/ClientApp/node_modules"):
            self.assertEqual(os.readlink(os.path.join(where, rel)), os.path.join(self.repo, rel))
        self.assertEqual(check.dirty_paths(where), [])

    def test_scratch_follows_the_lane_and_moves_to_another_sha(self):
        self.started("M0.2", (("src/a/",),))
        first = self.lane_commit("M0.2", "src/a/one.cs", "class One {}\n")
        self.ok("scratch", "M0.2")
        self.assertEqual(sh(self.scratch_path("M0.2"), "rev-parse", "HEAD").strip(), first)
        self.ok("scratch", "M0.2", "--at", self.base)
        self.assertEqual(sh(self.scratch_path("M0.2"), "rev-parse", "HEAD").strip(), self.base)
        self.assertIn("is not a commit", self.refused("scratch", "M0.2", "--at", "nosuchsha"))

    def test_scratch_replaces_a_poisoned_link_and_keeps_a_mutation(self):  # B014 FalsM459
        self.ok("scratch", "M0.2")
        where = self.scratch_path("M0.2")
        link = os.path.join(where, "src/Autonomics/ClientApp/node_modules")
        os.unlink(link)
        os.symlink("/nonexistent/node_modules", link)
        self.ok("scratch", "M0.2")
        self.assertEqual(os.readlink(link), os.path.join(self.repo, "src/Autonomics/ClientApp/node_modules"))
        with open(os.path.join(where, ".gitignore"), "a", encoding="utf-8") as f:
            f.write("mutated\n")
        self.assertIn("uncommitted mutations: .gitignore", self.refused("scratch", "M0.2", "--at", self.base))


class AsideTest(ArgCase):
    """A commit on main while a unit is in progress that is not the unit's (DECISIONS 73): B014's 9bfccd2, an architect
    tools commit, was recorded in M5.30's commits and its branches judged by M5.30's falsifier."""

    def started(self):
        """M0.2 started with Scope src/x/, its work committed, GO stamped, check-task green, the report written; then
        a foreign tools commit lands on main (the 9bfccd2 shape). Returns (work sha, foreign sha)."""
        self.write("src/x/a.py", "def a(v):\n    return v\n")
        self.commit("tools: a starts", "src/x/a.py")
        self.ok("batch-start", "--ids", "M0.2")
        self.save_brief("M0.2", "# M0.2\n\n## Scope\nTouch: `src/x/`.\n")
        self.ok("start", "M0.2")
        self.write("src/x/a.py", "def a(v):\n    return v + 1\n")
        work = self.commit("tools: a", "src/x/a.py")
        self.write("tools/arg.py", "def scope(t):\n    if t:\n        return 1\n    return 0\n")
        foreign = self.commit("tools: a whole visual/ folder token is a note at lane start", "tools/arg.py")
        self.write("docs/features/reports/M0.1.md", "# M0.1\n")
        self.commit("docs: an inert workflow file only", "docs/features/reports/M0.1.md")
        self.write("docs/features/runs/M0.2/falsifier.md", GO_T2)
        check.write_arg(self.repo, "falsifier-go", self.head())
        check.write_arg(self.repo, "check-task.pass", self.head())
        self.write("docs/features/reports/M0.2.md", '# M0.2: a — GO\nCommit(s): %s (HEAD %s)\n'
                                                    '> **Experiment:** *"%s"*\n' % (work[:8], self.head()[:8], QUOTE))
        return work, foreign

    def test_end_refuses_an_unmarked_commit_outside_the_scope_and_names_both_fixes(self):
        work, foreign = self.started()
        err = self.refused("end", "M0.2")
        self.assertIn("%s tools: a whole visual/ folder token" % foreign[:8], err)
        self.assertIn("tools/arg.py aside %s --why" % foreign[:8], err)
        self.assertIn("tools/arg.py aside --own %s --why" % foreign[:8], err)
        self.assertNotIn(work[:8] + " ", err)
        self.assertNotIn("inert workflow", err)
        self.assertNotIn("task(M0.2)", err)
        self.assertEqual(self.row("M0.2")["status"], "in-progress")
        found = check.check_unscoped(check.Ctx(self.repo, check.read_arg(self.repo, "base")))
        self.assertEqual([(f[0], f[1]) for f in found], [("unscoped", "INFO")])
        self.assertIn(foreign[:8], found[0][4])

    def test_a_milestone_commit_since_base_is_no_task_and_stops_nothing(self):
        _, foreign = self.started()
        base = check.read_arg(self.repo, "base")
        self.ok("milestone-add", "M5", "--name", "OSS", "--exit", "ready")
        self.assertIn("task(M5): milestone added", [s for _, s in check.commits_since(self.repo, base)])
        self.assertEqual([sha for sha, _ in check.unscoped_commits(self.repo, ["M0.2"], base)], [foreign])
        found = check.check_unscoped(check.Ctx(self.repo, base))
        self.assertEqual([(f[0], f[1]) for f in found], [("unscoped", "INFO")])
        self.assertIn(foreign[:8], found[0][4])

    def test_aside_leaves_the_commit_out_of_the_commits_and_the_coverage(self):
        work, foreign = self.started()
        base = check.read_arg(self.repo, "base")
        self.assertIn("tools/arg.py", check.branch_lines(self.repo, base))
        self.ok("aside", foreign[:8], "--why", "architect: arg-process commit")
        self.assertNotIn("tools/arg.py", check.branch_lines(self.repo, base))
        self.ok("end", "M0.2")
        commits = self.row("M0.2")["commits"]
        self.assertEqual((work[:8] in commits, foreign[:8] in commits), (True, False))

    def test_aside_own_keeps_the_commit_as_the_units_and_its_branches_for_the_falsifier(self):
        work, foreign = self.started()
        self.ok("aside", "--own", foreign[:8], "--why", "the unit needed the helper")
        self.assertIn("no experiment row mutates `tools/arg.py:2`", self.refused("end", "M0.2"))
        self.assertEqual(arg.task_commits(self.repo, check.read_arg(self.repo, "base"))[:2], [work[:8], foreign[:8]])

    def test_aside_refuses_what_is_not_a_commit_or_has_no_reason(self):
        self.assertIn("is not a commit", self.refused("aside", "nosuchsha", "--why", "x"))
        self.assertIn("--why is blank", self.refused("aside", "HEAD", "--why", "  "))


class SaveReviewTest(ArgCase):
    """The reviewer commits the review (DECISIONS 76) and its lane pairs line is the tool's (DECISIONS 75)."""

    PATH = "docs/features/batches/B001.review.md"

    def closable(self):
        """B001 opened over M0.4, M0.4 cancelled, check-batch passed."""
        self.ok("batch-start", "--ids", "M0.4")
        self.ok("cancel", "M0.4", "--why", "duplicate")
        check.write_arg(self.repo, "check-batch.pass", self.head())

    def written(self, proposal="M0.3", line=None):
        """A review on disk, not saved."""
        line = line or arg.lane_pairs(self.repo, self.reg(), arg.split_list(proposal))[0]
        self.write(self.PATH, "# B001 review — M0 Foundation — CONTINUE\nreviewed today\n\n## 6. Proposed next "
                              "batch\nproposal: [%s]\n%s\n" % (proposal, line))
        self.ok("batch-facts", "B001", "--write", self.PATH)

    def test_end_batch_refuses_an_untracked_review_and_closes_after_save_review_with_a_clean_tree(self):
        self.closable()
        self.written()
        self.assertIn("is untracked: the reviewer commits it with make save-review",
                      self.refused("batch-end", "--review", self.PATH))
        self.ok("save-review", "B001", self.PATH)
        self.assertEqual(self.subject(), "batch(B001): review")
        self.assertEqual(sh(self.repo, "show", "--name-only", "--format=", "HEAD").split(), [self.PATH])
        self.ok("batch-end", "--review", self.PATH)
        self.assertEqual(sh(self.repo, "show", "--name-only", "--format=", "HEAD").split(), [check.REGISTRY])
        self.assertEqual(sh(self.repo, "status", "--porcelain"), "")

    def test_a_rejected_review_is_saved_again_as_a_new_commit(self):
        self.closable()
        self.written()
        self.ok("save-review", "B001", self.PATH)
        first = self.head()
        self.assertIn("nothing to save", self.refused("save-review", "B001", self.PATH))
        self.write(self.PATH, self.read(self.PATH) + "\n## 7. After the owner's rejection\n- reworded\n")
        self.assertIn("is changed", self.refused("batch-end", "--review", self.PATH))
        self.ok("save-review", "B001", self.PATH)
        self.assertEqual(sh(self.repo, "rev-parse", "HEAD~1").strip(), first)
        self.ok("batch-end", "--review", self.PATH)

    def test_save_review_refuses_what_end_batch_refuses(self):
        self.closable()
        self.written(line="lane pairs: 9 free of 9 (0 without a brief Scope)")
        err = self.refused("save-review", "B001", self.PATH)
        self.assertIn("`lane pairs:` line is `lane pairs: 9 free of 9", err)
        self.written()
        self.write(self.PATH, self.read(self.PATH).replace("tasks: ", "tasks (from memory): "))
        self.assertIn("edited after batch-facts", self.refused("save-review", "B001", self.PATH))


class LanePairsTest(ArgCase):
    """make order TASKS=… (DECISIONS 75): B014's rows shared SettingsValidator, so two implementers ran together
    14.7% of the batch."""

    def scoped(self, task_id, path):
        """A brief whose Scope touches one path under src/."""
        self.save_brief(task_id, "# %s\n\n## Scope\nTouch: `%s`.\n" % (task_id, path))

    def test_rows_sharing_a_file_have_no_free_pair_and_disjoint_rows_have_one(self):
        self.write("src/Settings/SettingsValidator.cs", "class V {}\n")
        self.write("src/Runs/RunClassifier.cs", "class R {}\n")
        self.commit("api: files the briefs name", "src/Settings/SettingsValidator.cs", "src/Runs/RunClassifier.cs")
        self.scoped("M0.3", "src/Settings/SettingsValidator.cs")
        self.scoped("M0.5", "src/Settings/SettingsValidator.cs")
        self.scoped("M4.1", "src/Runs/RunClassifier.cs")
        out = self.ok("order", "--tasks", "M0.3,M0.5")
        self.assertIn("lane pairs: 0 free of 1 (0 without a brief Scope)", out)
        self.assertIn("M0.3 M0.5: clash on src/Settings/SettingsValidator.cs", out)
        self.assertIn("lane pairs: 1 free of 1 (0 without a brief Scope)", self.ok("order", "--tasks", "M0.3,M4.1"))
        self.assertIn("lane pairs: 0 free of 1 (1 without a brief Scope)", self.ok("order", "--tasks", "M0.3,M0.4"))
        self.assertIn("lane forecast, lane pairs: 0 free of 1", self.ok("batch-start", "--ids", "M0.3,M0.5"))


class MissingRegistryTest(RepoCase):
    """M5.31: workflow commands and make targets work when docs/features/ and registry.yaml are absent."""

    def setUp(self):
        super().setUp()
        home = tempfile.TemporaryDirectory()
        self.addCleanup(home.cleanup)
        env = mock.patch.dict(os.environ, {"COLUMNS": "80", "HOME": home.name})
        env.start()
        self.addCleanup(env.stop)
        self.addCleanup(check.configure_colors, False)

    def invoke(self, *argv, cwd=None):
        """(exit code, stdout, stderr) of arg.py in self.repo (or cwd) with no registry written."""
        out, err = io.StringIO(), io.StringIO()
        with contextlib.chdir(cwd or self.repo), contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = arg.main(list(argv))
        return code, out.getvalue(), err.getvalue()

    def test_read_commands_report_empty_without_registry(self):
        for cmd in ("status", "status-short", "next", "order"):
            code, out, err = self.invoke("--no-color", cmd)
            self.assertEqual(code, 0, (cmd, out, err))
            self.assertNotIn("Traceback", out + err)
            self.assertIn("registry is empty", out, cmd)
        code, out, err = self.invoke("check")
        self.assertEqual(code, 0, out + err)
        self.assertIn("registry: empty", out)
        code, out, err = self.invoke("todo")
        self.assertEqual(code, 0, out + err)
        self.assertEqual(json.loads(out), {"op": "rm"})
        code, out, err = self.invoke("todo", "--plain")
        self.assertEqual(code, 0, out + err)
        self.assertEqual(out, "")

    def test_make_targets_run_without_traceback_on_missing_registry(self):
        shutil.copy2(os.path.join(ROOT, "Makefile"), os.path.join(self.repo, "Makefile"))
        os.makedirs(os.path.join(self.repo, "deploy"), exist_ok=True)
        shutil.copy2(os.path.join(ROOT, "deploy", "site.env"), os.path.join(self.repo, "deploy", "site.env"))
        shutil.copytree(TOOLS, os.path.join(self.repo, "tools"), ignore=shutil.ignore_patterns("__pycache__", "*.pyc"))
        os.symlink(os.path.join(ROOT, ".venv"), os.path.join(self.repo, ".venv"))
        self.commit("chore: copy workflow files")
        env = dict(os.environ, **GIT_ENV)
        for target in ("status", "status-short", "next", "order"):
            proc = subprocess.run(["make", "-s", target], cwd=self.repo, env=env, capture_output=True, text=True)
            self.assertEqual(proc.returncode, 0, (target, proc.stdout, proc.stderr))
            self.assertNotIn("Traceback", proc.stdout + proc.stderr)
            self.assertIn("registry is empty", proc.stdout, target)
        for args, needle in ((["start-batch"], "refused:"), (["start-task", "ID=M0.1"], "refused:"),
                             (["start-task"], "error:")):
            proc = subprocess.run(["make", "-s", *args], cwd=self.repo, env=env, capture_output=True, text=True)
            self.assertNotEqual(proc.returncode, 0, args)
            self.assertNotIn("Traceback", proc.stdout + proc.stderr)
            self.assertIn(needle, proc.stderr, args)

    def test_refused_commands_match_empty_registry_without_traceback(self):
        cases = (
            (("show", "M0.1"), "no task M0.1 in the registry"),
            (("order", "--tasks", "M0.1"), "no task M0.1 in the registry"),
            (("start", "M0.1"), "no task M0.1 in the registry"),
            (("batch-start",), "no ids given"),
            (("batch-start", "--ids", "M0.1"), "no task M0.1 in the registry"),
        )
        for argv, needle in cases:
            code, out, err = self.invoke(*argv)
            self.assertEqual(code, 1, (argv, out, err))
            self.assertNotIn("Traceback", out + err)
            self.assertIn("refused:", err, argv)
            self.assertIn(needle, err, argv)

    def test_add_creates_registry_and_dirs_on_first_use(self):
        features_dir = os.path.join(self.repo, "docs", "features")
        reg_path = os.path.join(self.repo, check.REGISTRY)
        self.assertFalse(os.path.exists(features_dir))
        code, out, err = self.invoke("add", "--milestone", "M0", "--title", "First", "--tier", "T1", "--kind",
                                     "feature")
        self.assertEqual(code, 0, out + err)
        self.assertEqual(out.splitlines()[-1], "M0.1")
        self.assertEqual(stat.S_IMODE(os.stat(reg_path).st_mode), 0o644)
        text = self.read(check.REGISTRY)
        self.assertTrue(text.startswith(arg.EMPTY_HEADER))
        data = yaml.safe_load(text)
        self.assertEqual(data["caps"], arg.DEFAULT_CAPS)
        self.assertEqual(set(arg.CAPS), set(data["caps"]))
        self.assertEqual(data["milestones"], [{"id": "M0", "name": "M0", "exit": "-", "status": "open"}])
        self.assertEqual(data["batches"], [])
        self.assertEqual(data["tasks"][0]["id"], "M0.1")
        self.assertEqual(data["tasks"][0]["status"], "ready")
        self.assertEqual(sh(self.repo, "log", "-1", "--format=%s").strip(), "task(M0.1): added")
        code, out, err = self.invoke("check")
        self.assertEqual(code, 0, out + err)
        self.assertIn("registry: ok", out)
        code, out, err = self.invoke("add", "--milestone", "M0", "--title", "Second", "--tier", "T1", "--kind",
                                     "feature")
        self.assertEqual(code, 0, out + err)
        self.assertEqual(out.splitlines()[-1], "M0.2")
        with tempfile.TemporaryDirectory() as other_tmp:
            other = os.path.realpath(other_tmp)
            sh(other, "init", "-q")
            sh(other, "config", "user.name", "Test")
            sh(other, "config", "user.email", "dev@example.com")
            sh(other, "config", "commit.gpgsign", "false")
            sh(other, "commit", "-q", "--allow-empty", "-m", "chore: root")
            code, out, err = self.invoke("add", "--milestone", "M4", "--title", "Idea", "--tier", "T2", "--kind",
                                         "feature", cwd=other)
            self.assertEqual(code, 0, out + err)
            self.assertEqual(out.splitlines()[-1], "M4.1")
            with open(os.path.join(other, check.REGISTRY), encoding="utf-8") as f:
                m4_data = yaml.safe_load(f)
            self.assertEqual(m4_data["milestones"], [{"id": "M4", "name": "M4", "exit": "-", "status": "planned"}])
            self.assertEqual(m4_data["tasks"][0]["status"], "backlog")
            code, out, err = self.invoke("check", cwd=other)
            self.assertEqual(code, 0, out + err)

    def test_add_refuses_invalid_input_without_creating_registry(self):
        cases = (
            (("add", "--milestone", "BAD", "--title", "X", "--tier", "T1", "--kind", "feature"),
             "milestone id 'BAD' is not M<n>"),
            (("add", "--milestone", "M0", "--title", "X", "--tier", "T1", "--kind", "fix"), "whose defect"),
            (("add", "--milestone", "M0", "--title", "X", "--tier", "T1", "--kind", "feature", "--depends", "M0.9"),
             "no task M0.9"),
            (("add", "--milestone", "M0", "--title", "X", "--tier", "T1", "--kind", "feature", "--batch", "B001"),
             "not the open batch"),
        )
        for argv, needle in cases:
            code, out, err = self.invoke(*argv)
            self.assertEqual(code, 1, (argv, out, err))
            self.assertIn(needle, err, argv)
            self.assertFalse(os.path.exists(os.path.join(self.repo, check.REGISTRY)))

    # passes-at-base: guards existing refusal when an empty registry.yaml file already exists
    def test_existing_empty_registry_behaviour_unchanged(self):
        self.write(check.REGISTRY, yaml.safe_dump({"milestones": [], "tasks": [], "batches": [], "caps": {}}))
        self.commit("docs: empty registry")
        code, out, err = self.invoke("add", "--milestone", "M0", "--title", "First", "--tier", "T1", "--kind",
                                     "feature")
        self.assertEqual(code, 1, out + err)
        self.assertIn("no milestone M0", err)

    # passes-at-base: guards default load() refusal for commands not listed to tolerate missing registry
    def test_unlisted_commands_still_refuse_missing_registry(self):
        for argv in (("brief", "M0.1"), ("end", "M0.1"), ("cap", "lanes", "1")):
            code, out, err = self.invoke(*argv)
            self.assertEqual(code, 1, (argv, out, err))
            self.assertIn("%s does not exist yet" % check.REGISTRY, err, argv)

    # passes-at-base: guards save() mode preservation when overwriting an existing registry.yaml
    def test_save_preserves_existing_file_mode(self):
        reg_path = os.path.join(self.repo, check.REGISTRY)
        self.write(check.REGISTRY, yaml.safe_dump({
            "caps": {"lanes": 1, "batchTasks": 40, "groupMax": 4, "workNoGo": 3, "testsNoGo": 4, "openFixes": 10,
                     "bundleItems": 6},
            "milestones": [{"id": "M0", "name": "M0", "exit": "-", "status": "open"}],
            "batches": [],
            "tasks": [],
        }))
        os.chmod(reg_path, 0o640)
        self.commit("docs: 0640 registry")
        code, out, err = self.invoke("add", "--milestone", "M0", "--title", "First", "--tier", "T1", "--kind",
                                     "feature")
        self.assertEqual(code, 0, out + err)
        self.assertEqual(stat.S_IMODE(os.stat(reg_path).st_mode), 0o640)

    # passes-at-base: guards save() stopping header collection at the first YAML key
    def test_save_stops_header_scan_at_first_body_line(self):
        body = yaml.safe_dump({
            "caps": {"lanes": 1, "batchTasks": 40, "groupMax": 4, "workNoGo": 3, "testsNoGo": 4, "openFixes": 10,
                     "bundleItems": 6},
            "milestones": [{"id": "M0", "name": "M0", "exit": "-", "status": "open"}],
            "batches": [],
            "tasks": [],
        }, sort_keys=False)
        self.write(check.REGISTRY, "# header\n\n" + body.replace("milestones:", "# body comment\nmilestones:", 1))
        self.commit("docs: registry with body comment")
        code, out, err = self.invoke("add", "--milestone", "M0", "--title", "First", "--tier", "T1", "--kind",
                                     "feature")
        self.assertEqual(code, 0, out + err)
        saved = self.read(check.REGISTRY)
        self.assertTrue(saved.startswith("# header\n\ncaps:"), saved)
        self.assertNotIn("# body comment", saved)
