"""Shared helpers for the tool tests: throwaway git repositories (tests never touch the real one)."""
import os
import re
import subprocess
import sys
import tempfile
import unittest

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TOOLS = os.path.join(ROOT, "tools")
if TOOLS not in sys.path:
    sys.path.insert(0, TOOLS)

import data_archive  # noqa: E402, F401 re-exported to the tests
import falsifier_guard  # noqa: E402, F401 re-exported to the tests
import fit  # noqa: E402, F401 re-exported to the tests
import pipe_guard  # noqa: E402, F401 re-exported to the tests
import samples  # noqa: E402, F401 re-exported to the tests

import arg  # noqa: E402, F401 re-exported to the tests; tools/ is put on sys.path just above
import check  # noqa: E402 re-exported to the tests; tools/ is put on sys.path just above
import review_facts  # noqa: E402, F401 re-exported to the tests

# make BASE=sha (or an exported BASE) names a commit of this repository; check.resolve_base, or a nested make, would
# look for it in the tests' temporary ones.
for carrier in check.BASE_CARRIERS:
    os.environ.pop(carrier, None)

GIT_ENV = {"GIT_AUTHOR_NAME": "Test", "GIT_AUTHOR_EMAIL": "dev@example.com", "GIT_COMMITTER_NAME": "Test",
           "GIT_COMMITTER_EMAIL": "dev@example.com", "GIT_CONFIG_GLOBAL": os.devnull, "GIT_CONFIG_NOSYSTEM": "1"}


def sh(repo, *args):
    """Run git in repo with a fixed identity; returns stdout (raises on failure)."""
    env = dict(os.environ, **GIT_ENV)
    return subprocess.run(["git", "-c", "init.defaultBranch=main", "-c", "commit.gpgsign=false"] + list(args),
                          cwd=repo, env=env, capture_output=True, text=True, check=True).stdout


def normalise_registry_diff(diff):
    """Return the diff with timestamps as TS and shas as SHA, quoted or not (YAML quotes an all-digit sha)."""
    return re.sub(r"'?\b[0-9a-f]{8,40}\b'?", "SHA", re.sub(r"\d{4}-\d\d-\d\dT[\d:+-]+", "TS", diff))


class RepoCase(unittest.TestCase):
    """A test with a fresh git repository at self.repo holding one empty root commit (self.base)."""

    def setUp(self):
        """Make the repository."""
        self.tmp = tempfile.TemporaryDirectory()
        self.repo = os.path.realpath(self.tmp.name)
        sh(self.repo, "init", "-q")
        sh(self.repo, "config", "user.name", "Test")
        sh(self.repo, "config", "user.email", "dev@example.com")
        sh(self.repo, "config", "commit.gpgsign", "false")
        sh(self.repo, "commit", "-q", "--allow-empty", "-m", "chore: root")
        self.base = sh(self.repo, "rev-parse", "HEAD").strip()

    def tearDown(self):
        """Remove the repository."""
        self.tmp.cleanup()

    def write(self, path, text):
        """Write a file in the repository (parents created)."""
        full = os.path.join(self.repo, path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, "w", encoding="utf-8") as f:
            f.write(text)

    def read(self, path):
        """Text of a file in the repository."""
        with open(os.path.join(self.repo, path), encoding="utf-8") as f:
            return f.read()

    def commit(self, message, *paths):
        """Stage the paths (all when none) and commit; returns the new sha."""
        sh(self.repo, "add", *(paths or ["-A"]))
        sh(self.repo, "commit", "-q", "-m", message)
        return sh(self.repo, "rev-parse", "HEAD").strip()

    def head(self):
        """HEAD's sha."""
        return sh(self.repo, "rev-parse", "HEAD").strip()

    def add_worktree(self, branch="lane"):
        """Path of a linked worktree of the repository on a new branch, outside it (its path holds a space)."""
        holder = tempfile.TemporaryDirectory()
        self.addCleanup(holder.cleanup)  # cleanups run after tearDown has removed the main worktree
        path = os.path.join(os.path.realpath(holder.name), "lane one")
        sh(self.repo, "worktree", "add", "-q", "-b", branch, path)
        return path
