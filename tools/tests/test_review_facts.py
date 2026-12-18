"""Tests for tools/review_facts.py: the facts a review states come from records, not memory (DECISIONS 74)."""
import datetime
import json
import os
import shutil
import tempfile
import unittest

from helpers import ROOT
from helpers import review_facts as facts

UTC = datetime.UTC
START = datetime.datetime(2026, 12, 17, 16, 0, tzinfo=UTC)
END = datetime.datetime(2026, 12, 18, 16, 0, tzinfo=UTC)


class Reply:
    """A fake HTTP reply."""

    def __init__(self, body):
        self.body = body

    def __enter__(self):
        return self

    def __exit__(self, *exc):
        return False

    def read(self):
        return self.body.encode("utf-8")


class ProductionTest(unittest.TestCase):
    """The host is the one the deploy scripts use: site.local.env wins over the example in site.env."""

    def setUp(self):
        self.tree = tempfile.mkdtemp()
        self.addCleanup(shutil.rmtree, self.tree)
        os.makedirs(os.path.join(self.tree, "deploy", "scripts"))
        shutil.copy(os.path.join(ROOT, facts.SITE_SH), os.path.join(self.tree, facts.SITE_SH))
        with open(os.path.join(self.tree, "deploy", "site.env"), "w", encoding="utf-8") as f:
            f.write("%s=(Host(`autonomics.example`))\n" % facts.HOST_RULE)
        self.urls = []

    def opener(self, body='{"commit": "4c1f6e2006aeff45a0a3b2dfe25bca51f991dd2b"}'):
        def open_(url, timeout, context):
            self.urls.append(url)
            return Reply(body)
        return open_

    def test_the_override_host_is_fetched_not_the_example(self):
        with open(os.path.join(self.tree, facts.SITE_LOCAL), "w", encoding="utf-8") as f:
            f.write("%s=(Host(`real.test`) || Host(`other.test`))\n" % facts.HOST_RULE)
        line = facts.production_line(self.tree, "b" * 40, "a" * 40, self.opener(), relation=lambda c: "inside")
        self.assertEqual(self.urls, ["https://real.test/autonomics/api/status"])
        self.assertEqual(line, "production: /api/status commit 4c1f6e20, inside")
        self.assertNotIn("real.test", line)

    def test_without_the_override_nothing_is_fetched(self):
        line = facts.production_line(self.tree, "b" * 40, "a" * 40, self.opener())
        self.assertEqual((line, self.urls), ("production: no site.local.env", []))

    def test_an_unreachable_host_or_no_commit_is_said_so(self):
        with open(os.path.join(self.tree, facts.SITE_LOCAL), "w", encoding="utf-8") as f:
            f.write("%s=(Host(`real.test`))\n" % facts.HOST_RULE)

        def down(url, timeout, context):
            raise OSError("refused")
        self.assertEqual(facts.production_line(self.tree, "b", "a", down), "production: unreachable (OSError)")
        self.assertEqual(facts.production_line(self.tree, "b", "a", self.opener("{}")),
                         "production: /api/status names no commit")


class ModelsTest(unittest.TestCase):
    """Models from the OMP model_change records and Claude Code messages of sessions in the batch window."""

    def write(self, path, records):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as f:
            f.write("\n".join(json.dumps(r) for r in records) + "\n")

    def test_models_per_harness_inside_the_window(self):
        home = tempfile.mkdtemp()
        self.addCleanup(shutil.rmtree, home)
        repo = os.path.join(home, "Code", "Autonomics")
        os.makedirs(repo)
        omp = os.path.join(home, ".omp", "agent", "sessions", "-Code-Autonomics")
        change = {"type": "model_change", "timestamp": "2026-12-17T17:56:46Z", "model": "HOST/vendor/ThinkingCap:Q8_0"}
        self.write(os.path.join(omp, "orch.jsonl"), [change])
        self.write(os.path.join(omp, "orch", "Impl.jsonl"), [change])
        self.write(os.path.join(omp, "old.jsonl"), [dict(change, timestamp="2026-12-15T00:20:54Z", model="H/v/Swift")])
        claude = os.path.join(home, ".claude", "projects", os.path.realpath(repo).replace("/", "-").replace(".", "-"))
        self.write(os.path.join(claude, "s.jsonl"), [{"type": "user", "timestamp": "2026-12-18T01:00:00Z"},
                                                     {"type": "assistant", "message": {"model": "claude-opus-5-5"}}])
        line = facts.models_line(repo, START, END, home)
        self.assertEqual(line, "models (sessions started in the batch window): OMP vendor/ThinkingCap:Q8_0 x2; "
                               "Claude Code claude-opus-5-5 x1")
        self.assertNotIn("HOST", line)

    def test_no_sessions(self):
        self.assertEqual(facts.models_line(tempfile.gettempdir(), START, END, tempfile.mkdtemp()),
                         "models (sessions started in the batch window): none recorded")


class BlockTest(unittest.TestCase):
    """Section 1 is the tool's block, unedited."""

    REVIEW = "# B014 review — M2 — CONTINUE\nreviewed today\n\n## 2. What went right\n- a\n"

    def test_written_block_passes_and_rewriting_replaces_it(self):
        text = facts.write_block(self.REVIEW, "batch B014\ntasks: 3\n")
        self.assertEqual(facts.block_problems(text), [])
        self.assertTrue(text.index("## 1.") < text.index("## 2.") and text.index("reviewed") < text.index("## 1."))
        again = facts.write_block(text, "batch B014\ntasks: 4\n")
        self.assertEqual((again.count("## 1."), "tasks: 4" in again, "tasks: 3" in again), (1, True, False))

    def test_an_edited_or_an_added_fact_is_refused(self):  # B014: model and production written from memory
        text = facts.write_block(self.REVIEW, "batch B014\ntasks: 3\n")
        self.assertIn("edited", facts.block_problems(text.replace("tasks: 3", "tasks: 4"))[0])
        added = text.replace("<!-- batch-facts end", "- Model: the same model as B013\n<!-- batch-facts end")
        self.assertIn("edited", facts.block_problems(added)[0])
        after = text.replace("\n\n## 2.", "\n- No production deploy happened.\n\n## 2.")
        self.assertIn("more than the batch-facts block", facts.block_problems(after)[0])
        self.assertIn("no `## 1.` facts section", facts.block_problems(self.REVIEW)[0])

    def test_check_batch_line(self):
        self.assertEqual(facts.check_batch_line(None, ""), "check-batch: not run")
        self.assertEqual(facts.check_batch_line("4c1f6e2006", "deploy INFO\ncheck: GREEN\nexited 0\n"),
                         "check-batch: pass stamp 4c1f6e20 · log GREEN")

    def test_long_lines_wrap_and_tables_do_not(self):
        lines = facts.wrapped(["milestone exit: " + "word " * 40, "| " + "x" * 130 + " |"])
        self.assertTrue(all(len(line) <= facts.WIDTH for line in lines[:-1]))
        self.assertTrue(lines[1].startswith("  ") and lines[-1].startswith("| "))


if __name__ == "__main__":
    unittest.main()
