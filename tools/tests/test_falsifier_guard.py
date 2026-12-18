"""Tests for tools/falsifier_guard.py: what an Oh My Pi falsifier may change (DECISIONS 45). Red proof per rule."""
import io
import json
import os
import shutil
import tempfile
import unittest
from unittest import mock

from helpers import TOOLS, RepoCase
from helpers import falsifier_guard as guard

ROOT = os.path.realpath("/tmp/autonomics")
WT = "/tmp/autonomics/Autonomics/worktrees/falsify-M6.31"
WT_REAL = ROOT + "/Autonomics/worktrees/falsify-M6.31"
LANE = "/tmp/autonomics/Autonomics/lanes/M6.31"
VIEW = "src/Autonomics/ClientApp/src/strength/StrengthRoutineView.tsx"
SHA = "817487ecd4ffe056fce752eff52c73023fb1ab00"


class GuardCase(RepoCase):
    """A main worktree at self.repo; decide() wrapped for bash, edit and write."""

    def bash(self, command, cwd=None):
        """The guard's answer for a bash call."""
        return guard.decide("bash", {"command": command}, cwd or self.repo)

    def write_to(self, path, cwd=None):
        """The guard's answer for a write call."""
        return guard.decide("write", {"path": path, "content": "x"}, cwd or self.repo)

    def assert_blocked(self, reason):
        """The call is blocked with a reason."""
        self.assertIsInstance(reason, str)
        self.assertTrue(reason)

    def assert_allowed(self, reason):
        """The call is allowed."""
        self.assertIsNone(reason)


class BlocksTest(GuardCase):
    """Calls that change the main checkout or a lane, or that the guard cannot place."""

    def test_the_two_m6_31_commands_in_main(self):
        self.assert_blocked(self.bash("cd %s && git restore --source=%s -- %s && git status --porcelain && sed -n "
                                     "'20,28p' %s" % (self.repo, SHA, VIEW, VIEW)))
        self.assert_blocked(self.bash("cd %s && git checkout HEAD -- %s && git status --porcelain && git diff --stat"
                                     % (self.repo, VIEW)))

    def test_the_same_commands_in_a_lane(self):
        self.assert_blocked(self.bash("git restore --source=%s -- %s" % (SHA, VIEW), cwd=LANE))
        self.assert_blocked(self.bash("cd %s && git checkout HEAD -- %s" % (LANE, VIEW)))

    def test_git_dash_c_main(self):
        self.assert_blocked(self.bash("git -C %s restore x" % self.repo, cwd=WT))

    def test_edit_in_main_and_in_a_lane(self):
        self.assert_blocked(guard.decide("edit", {"input": "@@:open %s\n@@:find\na\n@@:rep\nb\n" % VIEW}, self.repo))
        self.assert_blocked(self.write_to(LANE + "/src/a.cs"))

    def test_edit_with_no_path(self):
        self.assert_blocked(guard.decide("edit", {"input": "@@:find\na\n@@:rep\nb\n"}, WT))
        self.assert_blocked(guard.decide("write", {"content": "x"}, WT))

    def test_indirect_git(self):
        self.assert_blocked(self.bash('bash -c "git checkout -- x"'))
        self.assert_blocked(self.bash("eval git restore x"))
        self.assert_blocked(self.bash("echo x | xargs git restore"))
        self.assert_blocked(self.bash("echo $(git -C %s restore x)" % self.repo, cwd=WT))
        self.assert_blocked(self.bash("echo 'git restore x' | bash"))
        self.assert_blocked(self.bash("env GIT_DIR=/x git -C %s reset" % WT))
        self.assert_blocked(self.bash("nice -n 5 git restore x"))

    def test_in_place_editors_in_main(self):
        self.assert_blocked(self.bash("sed -i '' 's/a/b/' %s" % VIEW))
        self.assert_blocked(self.bash("perl -pi -e 's/a/b/' %s" % VIEW))

    def test_redirections_and_tee_outside_the_boundary(self):
        # M6.32's falsifier wrote decompiler dumps with shell redirection (DECISIONS 56).
        self.assert_blocked(self.bash("ilspycmd x.dll > /tmp/mvc_all.cs", cwd=WT))
        self.assert_blocked(self.bash("echo x >> %s/README.md" % self.repo, cwd=WT))
        self.assert_blocked(self.bash("git show HEAD~1:%s > %s" % (VIEW, VIEW)))
        self.assert_blocked(self.bash("dotnet test 2> err.log"))
        self.assert_blocked(self.bash("make check &> %s/check.log" % LANE))
        self.assert_blocked(self.bash("git diff | tee %s/x.patch" % self.repo, cwd=WT))
        self.assert_blocked(self.bash("git diff | tee -a /tmp/x.patch", cwd=WT))
        self.assert_blocked(self.bash('dotnet test > "$W/log"', cwd=WT))

    def test_variable_paths(self):
        self.assert_blocked(self.bash('git -C "$W" restore f'))
        self.assert_blocked(self.bash('cd "$W" && git restore f'))

    def test_directory_changes_the_guard_cannot_follow(self):
        self.assert_blocked(self.bash("pushd %s && git restore f" % WT))
        self.assert_blocked(self.bash("(cd %s) && git restore f" % WT))
        self.assert_blocked(self.bash("cd %s && cd - && git restore f" % WT))
        self.assert_blocked(self.bash("cd && git restore f", cwd=WT))

    def test_overrides_and_global_options(self):
        self.assert_blocked(self.bash("git --work-tree=%s -C %s restore f" % (self.repo, WT)))
        self.assert_blocked(self.bash("GIT_DIR=%s/.git git -C %s reset" % (self.repo, WT)))
        self.assert_blocked(self.bash("git -c core.x=y -C %s restore f" % self.repo, cwd=WT))
        self.assert_blocked(self.bash("git --no-pager -C %s -C . restore f" % self.repo, cwd=WT))

    def test_worktree_paths_outside(self):
        self.assert_blocked(self.bash("git -C %s worktree add --detach /tmp/elsewhere HEAD" % self.repo))
        self.assert_blocked(self.bash("git -C %s worktree remove --force %s" % (self.repo, LANE)))

    def test_no_cwd_unknown_tool_and_lsp_rename(self):
        self.assert_blocked(guard.decide("bash", {"command": "git status"}, None))
        self.assert_blocked(guard.decide("python", {"code": "1"}, self.repo))
        self.assert_blocked(guard.decide("lsp", {"action": "rename", "file": VIEW}, self.repo))
        self.assert_blocked(guard.decide("lsp", {"action": "code_actions", "apply": True}, self.repo))

    def test_an_unlisted_tool_is_not_called_a_mutation(self):
        reason = guard.decide("python", {"code": "1"}, self.repo)
        self.assertIn("BLOCKED <ID> permission: <tool>", reason)
        self.assertNotIn("Mutations", reason)

    def test_a_file_change_says_where_it_belongs(self):
        reason = self.bash("git checkout HEAD -- %s" % VIEW)
        self.assertIn("Mutations belong in %s/<checkout>/worktrees/falsify-<ID>" % ROOT, reason)

    def test_a_falsifier_md_outside_the_main_runs_folder(self):
        self.assert_blocked(self.write_to(os.path.join(self.repo, "docs/features/M6.31/falsifier.md")))
        self.assert_blocked(self.write_to(os.path.join(self.repo, "docs/features/runs/falsifier.md")))
        with tempfile.TemporaryDirectory() as other:
            self.assert_blocked(self.write_to(os.path.join(other, "docs/features/runs/M6.31/falsifier.md")))
        self.assert_blocked(self.write_to(LANE + "/docs/features/runs/M6.31/falsifier.md"))


class AllowsTest(GuardCase):
    """What the falsifier skill itself does."""

    def test_restore_in_the_worktree(self):
        self.assert_allowed(self.bash("git -C %s restore f" % WT))
        self.assert_allowed(self.bash("git -C %s restore f" % WT_REAL))
        self.assert_allowed(self.bash("git -C %s checkout --detach %s" % (WT_REAL, SHA)))
        self.assert_allowed(self.bash("cd %s && git restore f && git status --porcelain" % WT))

    def test_the_skill_cd_idiom(self):
        self.assert_allowed(self.bash('cd "$(realpath /tmp/autonomics)/Autonomics/worktrees/falsify-M6.31" '
                                     "&& git restore f"))

    def test_worktree_add_from_the_tree(self):
        self.assert_allowed(self.bash("git -C %s worktree add --detach %s HEAD" % (self.repo, WT)))
        self.assert_allowed(self.bash("git -C %s worktree list --porcelain" % LANE))

    def test_reading_git_in_main(self):
        self.assert_allowed(self.bash("git status --porcelain && git diff %s && git log --oneline -5" % SHA))
        self.assert_allowed(self.bash("git -c color.ui=never --no-pager show HEAD:%s | head" % VIEW))

    def test_text_that_quotes_git_restore(self):
        self.assert_allowed(self.bash('rg "git restore" docs'))
        self.assert_allowed(self.bash("cat > /dev/null <<'EOF'\ngit restore --source=x -- y\nEOF\ngit status"))

    def test_edits_inside_the_worktree_and_the_verdict_file(self):
        self.assert_allowed(guard.decide("edit", {"input": "@@:open src/a.cs\n@@:find\na\n@@:rep\nb\n"}, WT))
        self.assert_allowed(self.write_to(WT + "/src/a.cs"))
        self.assert_allowed(self.write_to(os.path.join(self.repo, "docs/features/runs/M6.31/falsifier.md")))
        self.assert_allowed(self.write_to("docs/features/runs/M6.31/falsifier.md"))

    # passes-at-base: the guard must keep allowing these writes once it judges redirection targets
    def test_redirections_inside_the_boundary_to_the_verdict_file_and_devices(self):
        self.assert_allowed(self.bash("dotnet test > %s/test.log 2>&1" % WT, cwd=self.repo))
        self.assert_allowed(self.bash("cd %s && ilspycmd x.dll > mvc_all.cs" % WT_REAL))
        self.assert_allowed(self.bash("git diff | tee %s/x.patch" % WT))
        self.assert_allowed(self.bash("cat > %s/docs/features/runs/M6.31/falsifier.md <<'EOF'\n## Round 1 — %s\n"
                                      "**TASK:** GO\nEOF" % (self.repo, SHA[:8])))
        self.assert_allowed(self.bash("cat >> docs/features/runs/M6.31/falsifier.md <<EOF\nmore\nEOF"))
        self.assert_allowed(self.bash("make check >/dev/null 2>&1 && echo ok >&2"))

    def test_wait_for_a_background_job(self):  # B011-B014: 25 blocked calls, then `sleep 120` and `kill %sleep-1`
        self.assert_allowed(guard.decide("wait", {"i": "Wait for make test-py result"}, self.repo))
        self.assert_allowed(guard.decide("wait", {}, WT))

    def test_builds_and_tests_in_main(self):
        self.assert_allowed(self.bash("make check >/dev/null 2>&1; echo $?"))
        self.assert_allowed(self.bash("dotnet test src/Autonomics.Tests --filter X"))
        self.assert_allowed(guard.decide("read", {"path": VIEW}, self.repo))
        self.assert_allowed(guard.decide("lsp", {"action": "references", "file": VIEW}, self.repo))


class FileCommandsTest(GuardCase):
    """cp, mv, rm and the other commands that change files by name (M3.40, DECISIONS 63)."""

    def test_a_restore_by_cp_or_mv_into_main_or_a_lane(self):
        self.assert_blocked(self.bash("cp %s/%s %s/%s" % (WT, VIEW, self.repo, VIEW), cwd=WT))
        self.assert_blocked(self.bash("cp -p x.cs %s/src/a.cs" % LANE, cwd=WT))
        self.assert_blocked(self.bash("cp -t %s x.cs" % self.repo, cwd=WT))
        self.assert_blocked(self.bash("cp --target-directory=%s x.cs" % self.repo, cwd=WT))
        self.assert_blocked(self.bash("mv %s/%s %s/x.cs" % (self.repo, VIEW, WT), cwd=WT))
        self.assert_blocked(self.bash("cp x.cs y.cs", cwd=self.repo))

    def test_a_cleanup_by_rm_in_main(self):
        self.assert_blocked(self.bash("rm -rf %s/src" % self.repo, cwd=WT))
        self.assert_blocked(self.bash("cd %s && rm -f %s" % (self.repo, VIEW)))
        self.assert_blocked(self.bash("rm -f %s/x %s/y" % (WT, self.repo), cwd=WT))
        self.assert_blocked(self.bash("rm -- %s/x" % LANE, cwd=WT))
        self.assert_blocked(self.bash("touch %s/x" % self.repo, cwd=WT))
        self.assert_blocked(self.bash("mkdir -p %s/new" % self.repo, cwd=WT))
        self.assert_blocked(self.bash("ln -s /x %s/link" % self.repo, cwd=WT))
        self.assert_blocked(self.bash("ln -s /x", cwd=self.repo))

    def test_what_the_guard_cannot_place_or_hides_behind_another_command(self):
        self.assert_blocked(self.bash("rm -rf $W/x", cwd=WT))
        self.assert_blocked(self.bash("cd - && rm x", cwd=WT))
        self.assert_blocked(self.bash("env FOO=1 rm %s/x" % self.repo, cwd=WT))
        self.assert_blocked(self.bash("timeout 5 cp x %s/x" % self.repo, cwd=WT))

    def test_the_same_commands_inside_the_worktree(self):  # passes-at-base: the new rules keep these allowed
        self.assert_allowed(self.bash("cp %s/%s.orig %s/%s" % (WT, VIEW, WT, VIEW), cwd=self.repo))
        self.assert_allowed(self.bash("cp %s/%s %s/%s" % (self.repo, VIEW, WT, VIEW), cwd=self.repo))
        self.assert_allowed(self.bash("rm -rf bin obj && mkdir -p out && touch -r a.cs out/b", cwd=WT))
        self.assert_allowed(self.bash("mv -S .bak x.cs y.cs", cwd=WT))
        self.assert_allowed(self.bash("ln -s %s/src/Autonomics/ClientApp/node_modules %s/src/Autonomics/ClientApp/"
                                      "node_modules" % (self.repo, WT_REAL)))
        self.assert_allowed(self.bash("rm -rf %s" % WT, cwd=self.repo))


class LinkTest(GuardCase):
    """A symlink inside the worktree that points at main (DECISIONS 72): the link itself may go, its target may not."""

    def setUp(self):
        super().setUp()
        os.makedirs(ROOT, exist_ok=True)
        self.checkout = tempfile.mkdtemp(dir=ROOT)
        self.client = os.path.join(self.checkout, "worktrees", "falsify-M4.59", "src", "Autonomics", "ClientApp")
        os.makedirs(self.client)
        os.makedirs(os.path.join(self.repo, "node_modules"))
        self.link = os.path.join(self.client, "node_modules")
        os.symlink(os.path.join(self.repo, "node_modules"), self.link)

    def tearDown(self):
        shutil.rmtree(self.checkout, ignore_errors=True)
        super().tearDown()

    def test_the_link_itself_may_be_removed_or_replaced(self):  # B014: FixGroupB, FalsM459, FalsM233 were blocked
        self.assert_allowed(self.bash("rm %s" % self.link))
        self.assert_allowed(self.bash("rm -f node_modules", cwd=self.client))
        self.assert_allowed(self.bash("unlink %s" % self.link))
        self.assert_allowed(self.bash("ln -sfn %s/node_modules %s" % (self.repo, self.link)))
        self.assert_allowed(self.bash("mv %s %s.old" % (self.link, self.link)))

    def test_what_goes_through_the_link_is_still_judged_at_its_target(self):  # passes-at-base: the fix keeps these
        self.assert_blocked(self.bash("rm -rf %s/" % self.link))
        self.assert_blocked(self.bash("rm -rf %s/x" % self.link))
        self.assert_blocked(self.bash("cp -R x %s" % self.link, cwd=self.client))
        self.assert_blocked(self.bash("ln -sf /x %s" % self.link))
        self.assert_blocked(self.bash("mv x %s" % self.link, cwd=self.client))
        self.assert_blocked(self.bash("echo x > %s/a" % self.link))


class MainTest(GuardCase):
    """The stdin/exit-code contract the OMP extension relies on."""

    def run_main(self, text):
        """Run main() with text on stdin; returns (exit code, stdout)."""
        out = io.StringIO()
        with mock.patch("sys.stdin", io.StringIO(text)), mock.patch("sys.stdout", out):
            code = guard.main()
        return code, out.getvalue()

    def test_block_prints_the_reason_and_exits_1(self):
        code, out = self.run_main(json.dumps({"tool": "bash", "cwd": self.repo,
                                              "input": {"command": "git checkout HEAD -- %s" % VIEW}}))
        self.assertEqual((code, "git checkout" in out), (1, True))

    def test_allow_exits_0_silently(self):
        code, out = self.run_main(json.dumps({"tool": "bash", "cwd": self.repo, "input": {"command": "git status"}}))
        self.assertEqual((code, out), (0, ""))

    def test_bad_input_blocks(self):
        self.assertEqual(self.run_main("not json")[0], 1)
        self.assertEqual(self.run_main("[]")[0], 1)

    def test_module_has_no_third_party_imports(self):
        with open(os.path.join(TOOLS, "falsifier_guard.py"), encoding="utf-8") as f:
            imports = {line.split()[1].split(".")[0] for line in f if line.startswith(("import ", "from "))}
        self.assertEqual(imports - {"json", "os", "re", "shlex", "subprocess", "sys", "pathlib"}, set())


if __name__ == "__main__":
    unittest.main()
