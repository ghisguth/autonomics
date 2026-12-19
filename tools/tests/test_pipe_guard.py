"""Tests for tools/pipe_guard.py: a verdict command is never piped (DECISIONS 71). Red proof per rule."""
import io
import json
import os
import subprocess
import unittest
from unittest import mock

from helpers import TOOLS
from helpers import pipe_guard as guard


class BlocksTest(unittest.TestCase):
    """The shapes B013 and B014 ran, and their variants."""

    def assert_blocked(self, command, name):
        reason = guard.decide(command)
        self.assertIsNotNone(reason, command)
        self.assertIn("`%s` is piped" % name, reason)
        self.assertIn("2>&1; echo \"exit $?\"", reason)

    def test_the_b014_shapes(self):
        self.assert_blocked("dotnet test --project src/Autonomics.Analytics.Tests 2>&1 | tail -5", "dotnet test")
        self.assert_blocked("make land ID=M6.92 2>&1 | tail -6", "make land")
        self.assert_blocked("cd /tmp/x && make check 2>&1 | tail -20", "make check")
        self.assert_blocked(".venv/bin/python -m unittest discover tools/tests 2>&1 | tail -3", "python -m unittest")
        self.assert_blocked("dotnet format Autonomics.slnx --verify-no-changes | head", "dotnet format "
                                                                                        "--verify-no-changes")

    def test_wrappers_tee_and_other_verdicts(self):
        self.assert_blocked("timeout 600 make check-task 2>&1 | tee log", "make check-task")
        self.assert_blocked("CI=1 npx vitest run src/x.test.tsx | tail", "vitest")
        self.assert_blocked("npm run test -- --run | grep FAIL", "npm test")
        self.assert_blocked(".venv/bin/python tools/check.py verdict --task M4.62 | tail", "tools/check.py")
        self.assert_blocked("make e2e |& tail", "make e2e")

    def test_inside_bash_c(self):
        self.assert_blocked("bash -c 'make check | tail -3'", "make check")

    def test_pipefail_set_later_does_not_count(self):
        self.assert_blocked("make check | tail; set -o pipefail", "make check")


class AllowsTest(unittest.TestCase):
    """Unpiped verdicts, pipefail, and pipes of other commands."""

    def assert_allowed(self, command):
        self.assertIsNone(guard.decide(command), command)

    def test_unpiped_and_redirected(self):  # passes-at-base: no guard existed, so everything passed
        self.assert_allowed('make check-task >"$R/check-task.log" 2>&1; echo "exit $?"')
        self.assert_allowed("dotnet test src/X.Tests && grep -c Passed log")
        self.assert_allowed("make check-task > log 2>&1 || tail -30 log")

    def test_pipefail_first(self):
        self.assert_allowed("set -o pipefail; dotnet test 2>&1 | tail -5")
        self.assert_allowed("set -euo pipefail && make check | tail")

    def test_other_pipes_and_a_verdict_last(self):
        self.assert_allowed("git log --oneline | head -5")
        self.assert_allowed("grep -c Passed log | cat")
        self.assert_allowed("echo hi | make check")
        self.assert_allowed("make status-short | head")
        self.assert_allowed("cat <<'EOF'\nmake check | tail\nEOF")

    def test_what_it_cannot_parse_is_allowed(self):
        self.assert_allowed("echo 'unterminated | make check")
        self.assert_allowed(None)


class MainTest(unittest.TestCase):
    """The stdin/exit-code contracts of the OMP extension and the Claude Code hook."""

    def run_main(self, payload, argv):
        out, err = io.StringIO(), io.StringIO()
        with mock.patch("sys.stdin", io.StringIO(payload)), mock.patch("sys.stdout", out), \
                mock.patch("sys.stderr", err):
            code = guard.main(argv)
        return code, out.getvalue(), err.getvalue()

    def test_omp_blocks_with_exit_1_on_stdout(self):
        code, out, err = self.run_main(json.dumps({"tool": "bash", "cwd": "/x",
                                                   "input": {"command": "make check | tail"}}), [])
        self.assertEqual((code, "pipe-guard:" in out, err), (1, True, ""))

    def test_claude_blocks_with_exit_2_on_stderr(self):
        code, out, err = self.run_main(json.dumps({"tool_name": "Bash",
                                                   "tool_input": {"command": "dotnet test | tail -5"}}),
                                       ["--hook", "claude"])
        self.assertEqual((code, out, "pipe-guard:" in err), (2, "", True))

    def test_other_tools_and_bad_input_pass(self):
        self.assertEqual(self.run_main(json.dumps({"tool_name": "Edit", "tool_input": {}}), ["--hook", "claude"])[0],
                         0)
        self.assertEqual(self.run_main("not json", ["--hook", "claude"])[0], 0)
        self.assertEqual(self.run_main(json.dumps({"tool": "read", "input": {}}), [])[0], 0)

    def test_the_settings_hook_runs_from_any_directory(self):
        settings_path = os.path.join(os.path.dirname(TOOLS), ".claude", "settings.json")
        with open(settings_path, encoding="utf-8") as handle:
            settings = json.load(handle)
        hooks = [h["command"] for entry in settings["hooks"]["PreToolUse"] for h in entry["hooks"]]
        command = next(h for h in hooks if "pipe_guard.py" in h)
        self.assertIn('"$CLAUDE_PROJECT_DIR"/tools/pipe_guard.py', command)
        env = dict(os.environ, CLAUDE_PROJECT_DIR=os.path.dirname(TOOLS))
        payload = json.dumps({"tool_name": "Bash", "tool_input": {"command": "make check | tail"}})
        proc = subprocess.run(["bash", "-c", command], input=payload, capture_output=True, text=True, env=env,
                              cwd="/", check=False)
        self.assertEqual((proc.returncode, "pipe-guard:" in proc.stderr), (2, True))
        bare = dict(env, PATH="/nonexistent")
        proc = subprocess.run(["/bin/bash", "-c", command], input=payload, capture_output=True, text=True, env=bare,
                              cwd="/", check=False)
        self.assertEqual(proc.returncode, 0)  # no python3: fail open


if __name__ == "__main__":
    unittest.main()
