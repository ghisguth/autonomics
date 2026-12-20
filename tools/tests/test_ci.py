"""The CI workflow (.github/workflows/ci.yml) and gitleaks config: read-only checks, publishes nothing."""

import os
import re
import tomllib
import unittest

import yaml

from helpers import ROOT

CI = os.path.join(ROOT, ".github", "workflows", "ci.yml")
GITLEAKS = os.path.join(ROOT, ".gitleaks.toml")
PUBLIC_EXPORT_DOC = os.path.join(ROOT, "docs", "infra", "PUBLIC-EXPORT.md")
M538_BRIEF_PATH_REGEX = r"^docs/features/briefs/M5\.38\.md$"

# The FIT SDK licence forbids redistribution (THIRD-PARTY-NOTICES.md): CI never builds or ships an image, a
# publish folder, a release or an artifact.
FORBIDDEN_STEP_WORDS = ("secrets", "upload-artifact", "docker", "publish", "release", "push", "gh ")

# Latest upstream major tags running on Node.js 24 (verified 2026-12-19/20 against GitHub releases and action.yml).
EXPECTED_ACTION_REFS = {
    "actions/checkout": "actions/checkout@v7",
    "actions/setup-dotnet": "actions/setup-dotnet@v6",
    "actions/setup-node": "actions/setup-node@v7",
    "actions/setup-python": "actions/setup-python@v7",
}


class CiWorkflowTests(unittest.TestCase):
    """The workflow runs build/test, visual and gitleaks on ubuntu-latest with read-only permissions and no secrets."""

    def setUp(self):
        self.assertTrue(os.path.exists(CI), ".github/workflows/ci.yml is missing")
        with open(CI, encoding="utf-8") as handle:
            self.raw = handle.read()
        self.config = yaml.safe_load(self.raw)

    def steps(self, job_name="build-and-test"):
        return self.config["jobs"][job_name]["steps"]

    def test_runs_on_push_pull_request_and_workflow_dispatch_with_read_only_permissions(self):
        # PyYAML reads the bare `on:` key as True.
        triggers = self.config.get("on", self.config.get(True))
        self.assertEqual({"push": None, "pull_request": None, "workflow_dispatch": None}, triggers)
        self.assertEqual({"contents": "read"}, self.config["permissions"])

    def test_every_job_runs_on_ubuntu_latest(self):
        for name, job in self.config["jobs"].items():
            with self.subTest(job=name):
                self.assertEqual("ubuntu-latest", job["runs-on"])

    def test_actions_use_node24_major_versions(self):
        seen = dict.fromkeys(EXPECTED_ACTION_REFS, 0)
        for job_name, job in self.config["jobs"].items():
            for step in job["steps"]:
                uses = step.get("uses")
                if not uses:
                    continue
                action = uses.split("@", 1)[0]
                if action not in EXPECTED_ACTION_REFS:
                    continue
                seen[action] += 1
                with self.subTest(job=job_name, action=action):
                    self.assertEqual(EXPECTED_ACTION_REFS[action], uses)
        for action, count in seen.items():
            with self.subTest(action=action):
                self.assertGreater(count, 0, f"expected at least one step using {action}")

    def test_no_step_uses_secrets_or_publishes_anything(self):
        for job_name, job in self.config["jobs"].items():
            for step in job["steps"]:
                text = " ".join(str(step.get(key, "")) for key in ("uses", "run", "with")).lower()
                for word in FORBIDDEN_STEP_WORDS:
                    with self.subTest(job=job_name, word=word):
                        self.assertNotIn(word, text, f"step {step.get('uses') or step.get('run')!r} holds {word!r}")
        self.assertNotIn("secrets", self.raw.lower())

    def test_toolchains_use_pinned_versions_without_global_file(self):
        withs = [step.get("with") or {} for step in self.steps()]
        for entry in withs:
            self.assertNotIn("global-file", entry)
        dotnet = next(w for w in withs if "dotnet-version" in w)
        self.assertEqual("11.0.x", str(dotnet["dotnet-version"]))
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

    def test_lint_job_runs_the_five_checks_unpiped_with_pinned_toolchains(self):
        self.assertIn("lint", self.config["jobs"])
        self.assertEqual("ubuntu-latest", self.config["jobs"]["lint"]["runs-on"])
        steps = self.steps("lint")
        withs = [step.get("with") or {} for step in steps]
        for entry in withs:
            self.assertNotIn("global-file", entry)
        dotnet = next(w for w in withs if "dotnet-version" in w)
        self.assertEqual("11.0.x", str(dotnet["dotnet-version"]))
        node = next(w for w in withs if "node-version" in w)
        self.assertEqual("22", str(node["node-version"]))
        python = next(w for w in withs if "python-version" in w)
        self.assertEqual("3.12", str(python["python-version"]))
        runs = [step.get("run", "") for step in steps]
        for run in runs:
            self.assertNotIn("|", run, f"lint step is piped: {run!r}")
        for step in steps:
            text = " ".join(str(step.get(key, "")) for key in ("uses", "run", "with")).lower()
            for word in FORBIDDEN_STEP_WORDS:
                with self.subTest(word=word):
                    self.assertNotIn(word, text, f"step {step.get('uses') or step.get('run')!r} holds {word!r}")
        self.assertIn("make bootstrap", runs)
        bootstrap_idx = runs.index("make bootstrap")
        expected = [
            ("dotnet format Autonomics.slnx --verify-no-changes", None),
            (".venv/bin/ruff check .", None),
            ("npm run lint", "src/Autonomics/ClientApp"),
            ("npm run ispretty", "src/Autonomics/ClientApp"),
            ("npm run typecheck", "src/Autonomics/ClientApp"),
        ]
        for cmd, workdir in expected:
            with self.subTest(cmd=cmd):
                matching = [i for i, step in enumerate(steps) if step.get("run") == cmd]
                self.assertEqual(1, len(matching), f"expected exactly one step running {cmd!r}")
                idx = matching[0]
                self.assertGreater(idx, bootstrap_idx, f"{cmd!r} must run after make bootstrap")
                self.assertEqual(workdir, steps[idx].get("working-directory"))

    def test_visual_job_runs_make_visual_without_uploads(self):
        steps = self.steps("visual")
        runs = [step.get("run", "") for step in steps]
        self.assertIn("make visual", runs)
        self.assertIn("npm ci", runs)

    def test_gitleaks_job_scans_full_history_without_artifact_upload(self):
        steps = self.steps("gitleaks")
        checkout = next(step for step in steps if step.get("uses") == EXPECTED_ACTION_REFS["actions/checkout"])
        self.assertEqual(0, checkout["with"]["fetch-depth"])
        scan = next(step for step in steps if step.get("uses") == "gitleaks/gitleaks-action@v3")
        env = scan["env"]
        self.assertEqual("false", str(env["GITLEAKS_ENABLE_UPLOAD_ARTIFACT"]))
        self.assertEqual("false", str(env["GITLEAKS_ENABLE_COMMENTS"]))
        self.assertEqual("${{ github.token }}", env["GITHUB_TOKEN"])
        version = str(env.get("GITLEAKS_VERSION", ""))
        self.assertRegex(version, r"^\d+\.\d+\.\d+$")
        with open(PUBLIC_EXPORT_DOC, encoding="utf-8") as handle:
            doc = handle.read()
        self.assertRegex(doc, rf"gitleaks `{re.escape(version)}`")

    def test_gitleaks_config_extends_defaults_with_and_allowlists(self):
        self.assertTrue(os.path.exists(GITLEAKS), ".gitleaks.toml is missing")
        with open(GITLEAKS, "rb") as handle:
            config = tomllib.load(handle)
        self.assertTrue(config["extend"]["useDefault"])
        allowlists = config["allowlists"]
        self.assertGreaterEqual(len(allowlists), 5)
        path_only_entries = []
        for entry in allowlists:
            with self.subTest(description=entry.get("description")):
                self.assertEqual("AND", entry.get("condition"))
                self.assertEqual(["generic-api-key"], entry.get("targetRules"))
                paths = entry.get("paths")
                self.assertTrue(paths)
                if paths == [M538_BRIEF_PATH_REGEX]:
                    path_only_entries.append(entry)
                    self.assertNotIn("regexTarget", entry)
                    self.assertNotIn("regexes", entry)
                    continue
                self.assertEqual("secret", entry.get("regexTarget"))
                regexes = entry.get("regexes")
                self.assertTrue(regexes)
                for pattern in regexes:
                    self.assertTrue(pattern.startswith("^") and pattern.endswith("$"), pattern)
        self.assertEqual(1, len(path_only_entries))


if __name__ == "__main__":
    unittest.main()
