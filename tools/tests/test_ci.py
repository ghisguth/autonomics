"""The CI workflow (.github/workflows/ci.yml): builds and tests on push and pull request, publishes nothing."""
import os
import unittest

import yaml

from helpers import ROOT

CI = os.path.join(ROOT, ".github", "workflows", "ci.yml")

# The FIT SDK licence forbids redistribution (THIRD-PARTY-NOTICES.md): CI never builds or ships an image, a
# publish folder, a release or an artifact.
FORBIDDEN_STEP_WORDS = ("secrets", "upload-artifact", "docker", "publish", "release", "push", "gh ")


class CiWorkflowTests(unittest.TestCase):
    """The workflow runs the five make targets on ubuntu-latest with read-only permissions and no secrets."""

    def setUp(self):
        self.assertTrue(os.path.exists(CI), ".github/workflows/ci.yml is missing")
        with open(CI, encoding="utf-8") as handle:
            self.raw = handle.read()
        self.config = yaml.safe_load(self.raw)

    def steps(self):
        job = next(iter(self.config["jobs"].values()))
        return job["steps"]

    def test_runs_on_push_and_pull_request_with_read_only_permissions(self):
        # PyYAML reads the bare `on:` key as True.
        triggers = self.config.get("on", self.config.get(True))
        self.assertEqual({"push": None, "pull_request": None}, triggers)
        self.assertEqual({"contents": "read"}, self.config["permissions"])

    def test_every_job_runs_on_ubuntu_latest(self):
        for name, job in self.config["jobs"].items():
            with self.subTest(job=name):
                self.assertEqual("ubuntu-latest", job["runs-on"])

    def test_no_step_uses_secrets_or_publishes_anything(self):
        for step in self.steps():
            text = " ".join(str(step.get(key, "")) for key in ("uses", "run", "with")).lower()
            for word in FORBIDDEN_STEP_WORDS:
                self.assertNotIn(word, text, f"step {step.get('uses') or step.get('run')!r} holds {word!r}")
        self.assertNotIn("secrets", self.raw.lower())

    def test_toolchains_come_from_the_pinned_files(self):
        withs = [step.get("with") or {} for step in self.steps()]
        dotnet = next(w for w in withs if "global-file" in w)
        self.assertEqual("global.json", dotnet["global-file"])
        self.assertTrue(os.path.exists(os.path.join(ROOT, "global.json")))
        node = next(w for w in withs if "node-version" in w)
        self.assertEqual("22", str(node["node-version"]))
        python = next(w for w in withs if "python-version" in w)
        self.assertEqual("3.12", str(python["python-version"]))

    def test_runs_the_five_make_targets(self):
        runs = [step.get("run", "") for step in self.steps()]
        for target in ("bootstrap", "build", "test", "test-py", "test-client"):
            with self.subTest(target=target):
                self.assertIn(f"make {target}", runs)


if __name__ == "__main__":
    unittest.main()
