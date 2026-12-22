"""Mechanical gate for a change: style, history and content checks on the lines ADDED since a BASE commit.

Usage: check.py COMMAND [options]            (exit 0 green, 1 a check failed, 2 usage error)
  quick [--base SHA] [-v]     about a minute: Python (ruff, strict ruff, waivers, AST checks), Markdown, history,
                              personal data (image metadata included), AGENTS.md size, registry lint, make targets
                              named in docs, C# build and whitespace format, solution and package rules, SPA type
                              check, eslint and prettier, new Python tests fail at BASE
  task [--base SHA] [-v]      minutes: quick, full dotnet format, C#, Python and vitest suites, tree unchanged, new
                              C# tests fail at BASE, tests-changed; writes <arg>/check-task.pass
  batch [--base SHA] [-v]     task from the batch base, then make deploy (Rancher Desktop, e2e) and the Traefik smoke
                              requests; writes <arg>/check-batch.pass
  verdict --task ID[,ID]      read-only: runs/<ID>/falsifier.md has the newest round's verdict lines and passes the
                              Markdown and personal-data rules of make end-task (the falsifier runs it before answering)
  stamp --task ID[,ID]        record HEAD in <arg>/falsifier-go when verdict is clean and the newest round says
                              TASK: GO (and CODE: GO for T2)
  report --task ID[,ID]       validate the task report(s) against the markers, the stamp and falsifier.md (which
                              names every image added since BASE)
  deploy-gate [--why TEXT]    refuse a production deploy unless check-batch.pass is HEAD (inert commits allowed)

<arg> is `git rev-parse --git-path arg`. BASE comes from --base, the BASE environment variable, <arg>/base (written by
`make start-task`), else adopted_since in tools/check.toml (a repository older than the workflow), else the root
commit. Old code is grandfathered: every style and content check looks only at added
lines (committed, uncommitted and untracked). Workflow files (docs/features/{briefs,reports,runs,batches}/ and
docs/features/registry.yaml) are inert: they never make the tree dirty for a gate. There is no warning level: a finding
is a FAIL, or INFO (a fact, never a failure). A deliberate exception carries "arg-allow: <check> <reason>" after a hash
(on the def line for C901 and dup-func); one without a reason, or naming another check, fails by itself. -v shows every
finding (else 10 per check). Colors only on a terminal with NO_COLOR unset. The strictness profile is tools/check.toml.
"""
import argparse
import ast
import contextlib
import datetime
import difflib
import fnmatch
import glob
import hashlib
import io
import json
import os
import re
import shlex
import shutil
import struct
import subprocess
import sys
import tempfile
import threading
import time
import tomllib
import xml.etree.ElementTree as ET
import zipfile
import zlib

import data_archive
import fit
import yaml

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
# <checkout name>/{worktrees,logs,lanes} below it. The physical path (/private/tmp on macOS): dotnet sees sources
# by their real path, and a build started under the /tmp link loses every .editorconfig section (CS1591 errors).
WORK_ROOT = os.path.realpath("/tmp/autonomics")
STRICT_CONFIG = os.path.join(ROOT, "tools", "ruff-strict.toml")
PROFILE_FILE = os.path.join("tools", "check.toml")
REGISTRY = "docs/features/registry.yaml"
SOLUTION = "Autonomics.slnx"
PACKAGES = "Directory.Packages.props"
CLIENT = "src/Autonomics/ClientApp"
SMOKE_URL = "https://localhost/autonomics"
BASELINES = CLIENT + "/visual/baselines/"
VISUAL = CLIENT + "/visual/"
VISUAL_SECTION = re.compile(r"^## Visual baselines[ \t]*$(.*?)(?=^## |\Z)", re.MULTILINE | re.DOTALL)
PNG_NAME = re.compile(r"[\w./@+-]+\.png")
PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"
RASTER_OTHER = (".jpg", ".jpeg", ".heic", ".heif", ".webp", ".gif", ".tif", ".tiff", ".bmp")
INERT_DIRS = ("docs/features/briefs/", "docs/features/reports/", "docs/features/runs/", "docs/features/batches/")
TASK_MARKERS = ("falsifier-go", "check-task.pass")  # what the previous task left in the arg folder
HARNESS_DIRS = (".claude/", ".agents/", ".omp/")
AREAS = ("api", "spa", "models", "garmin", "analytics", "storage", "console", "seeder", "mock", "db", "deploy", "tools",
         "tests", "workflow", "build", "docs", "data", "chore")
TASK_ID = r"M\d+\.\d+"
SCRATCH_WORKTREE = re.compile(r"^(?:falsify|undo)-(" + TASK_ID + r")(?:,|-|$)")  # matches tools/arg.py:1776
SUBJECT = re.compile(r"^(?:(?:%s): \S|task\((?:%s(?:,%s)*|M\d+)\): \S|batch\(B\d{3}\): \S)"
                     % ("|".join(AREAS), TASK_ID, TASK_ID))
HUNK = re.compile(r"^@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@")
NOQA = re.compile(r"#\s*noqa\b(?P<tail>[^\n]*)", re.IGNORECASE)
NOQA_CODES = re.compile(r"\s*:\s*[A-Z]+[0-9]+(?:\s*[, ]\s*[A-Z]+[0-9]+)*(?P<reason>.*)$")
ALLOW = re.compile(r"#\s*arg-allow\b(?P<tail>[^\n]*)")
ALLOW_TAIL = re.compile(r"^:\s*(?P<check>\S+)\s*(?P<reason>.*)$")
WAIVABLE = ("C901", "dup-func", "getattr-default")
UPPER = re.compile(r"^_?[A-Z][A-Z0-9_]+$")
HOME_PATH = re.compile(r"/(?:Users|home)/([A-Za-z0-9._-]+)/")
ALLOWED_HOMES = ("Shared", "you", "dev")
EMAIL = re.compile(r"[A-Za-z0-9._%+-]+@([A-Za-z0-9.-]+\.[A-Za-z]{2,})")
ALLOWED_EMAIL = ("example.com", "example.org", "users.noreply.github.com")
SAMPLES_DIR = os.path.join("resources", "samples")
SAMPLE_KINDS = ("daily", "profile", "meta", "zip")
GPS_SUFFIXES = ("latitude", "longitude", "lat", "lon", "lng")
NAME_KEYS = frozenset(("ownerdisplayname", "ownerfullname", "displayname", "activityname", "locationname", "fullname",
                       "username", "description", "postalcode", "isocountrycode", "devicename"))
IMAGE_PREFIX = "ownerprofileimageurl"
ID_SUFFIXES = tuple(base + plural for base in ("Id", "ID", "Pk", "PK") for plural in ("", "s"))
SAMPLE_NAME = "Sample"
SAMPLE_BIRTH = "1990-01-01"
NUMBER_TEXT = re.compile(r"-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?")
BIG_NUMBER = re.compile(r"\d{7,}")
SYNTHETIC_ID = re.compile(r"90+[1-9]\d{0,2}")
SYNTHETIC_UUID = re.compile(r"00000000-0000-4000-8000-\d{12}")
SAFE_SEGMENT = re.compile(r"[A-Za-z][A-Za-z0-9_]{0,39}")
LOCAL_DOMAINS = (".local", ".internal", ".localhost")  # user@host of a connection URL inside a cluster, not mail
VERBATIM = ("docs/ideas/",)  # the user's own documents, kept word for word: no Markdown style check
URL = re.compile(r"https?://\S+")
REF_LINK = re.compile(r"\[([^\]\n]+)\]\[([^\]\n]*)\]")
CODE_SPAN = re.compile(r"`([^`]*)`")
SCOPE_HEAD = re.compile(r"^## Scope\b.*$", re.MULTILINE)
SCOPE_TOUCH = re.compile(r"^\s*(?:[-*]\s+)?Touch:", re.MULTILINE)
SCOPE_END = re.compile(r"^\s*(?:[-*]\s+)?(?:Do not touch:|Reuse:|Existing tests)|^## ", re.MULTILINE)
SCOPE_SECTION = re.compile(r"\s*§.*$")
SCOPE_LINES = re.compile(r":\d+(?:-\d+)?$")
LOOSE_PATH = re.compile(r"(?<![\w./-])([A-Za-z][\w.-]*/[\w.*/-]*[\w*/])")
FILE_EXTENSION = re.compile(r"\.[A-Za-z0-9]+$")
SHARED_FILES = (PACKAGES, SOLUTION, "Makefile", "AGENTS.md", CLIENT + "/src/api/wireContract.json",
                CLIENT + "/src/api/types.ts")  # in every lane's scope: no two lanes change them at once
SHARED_TAILS = ("wireContract.json", "api/types.ts")  # how a brief may name the last two of them
WIRE_MIRRORS = ("api/types.ts", "wireContract.json", "api/wireContract.test.ts")  # mirror the C# DTOs (DECISIONS #67)
MANIFESTS = ("package.json", "package-lock.json", "pyproject.toml")  # .venv and node_modules are symlinked into lanes
SOFT_SCOPE = "docs/architecture/*.md"  # any lanes may touch these: an overlap is only an INFO note
MAKE_IN_SPAN = re.compile(r"\bmake ([a-z][a-z0-9-]*)")
MAKE_IN_FENCE = re.compile(r"^\s*(?:\$\s*)?make ([a-z][a-z0-9-]*)")
MAKE_TARGET = re.compile(r"^([A-Za-z0-9][A-Za-z0-9_-]*)\s*:(?!=)")
ROUND = re.compile(r"^## Round (\d+)\b.*$", re.MULTILINE)
VERDICT = re.compile(r"^\*\*(CODE|TASK)(?: \(([^)]*)\))?:\*\*\s*(GO|NO-GO|n/a)\b", re.MULTILINE)
EXPERIMENT = re.compile(r"^\*\*Experiment:\*\*\s*\S", re.MULTILINE)
EXPERIMENT_PARAGRAPH = re.compile(r"^\*\*Experiment:\*\*(.*?)(?=^\s*$|^#|^\*\*[^*\n]+:\*\*|\Z)",
                                  re.MULTILINE | re.DOTALL)
REPORT_EXPERIMENT = re.compile(r"^>\s*\*\*Experiment:\*\*(.*)$")
# The falsifier's `### Experiments` table (DECISIONS.md #61): `| E<n> | what I changed or ran | target | result |`.
# Rounds of tasks started before EXPERIMENTS_FROM keep the older rules.
EXPERIMENTS_FROM = "2026-12-14T10:45-08:00"
EXPERIMENT_ROW = re.compile(r"^\|\s*(E\d+)\s*\|(.*)\|\s*$", re.MULTILINE)
IN_SCOPE_TARGETS = ("done-when", "fix", "bug class", "gate")
OUTSIDE_TARGET = "outside"
RESULTS = ("caught", "escaped", "equivalent")
# The B013 review rules (DECISIONS.md #64) bind the rounds of tasks started at or after REVIEW_RULES_FROM.
REVIEW_RULES_FROM = "2026-12-16T12:15-08:00"
RESULT_WORD = re.compile(r"^(caught|escaped|equivalent):")
# A red that is no red: a filter that selected nothing, a pass "under an interpretation".
EMPTY_RED = re.compile(r"no tests? ran|\bexit(?: code)? 8\b|\b0 tests\b|vacuous|interpretation", re.IGNORECASE)
# Observations are wording, naming and style: an experiment outcome or a coverage gap written there is a finding.
COVERAGE_WORDS = re.compile(r"\b(?:untested|unpinned|uncovered|not covered|no test\w*|unmutated|not mutated|"
                            r"mutat\w*|vacuous\w*|stay(?:s|ed)? green|left (?:it|them) green|still green|"
                            r"pass(?:es|ed)? with the bug|passes at base|no tests? ran|E\d+)\b", re.IGNORECASE)
DONE_WHEN_STATUS = re.compile(r"\s[—–-]{1,2}\s+(?P<status>[^:]{0,40}?):")
DONE_WHEN_LATER = re.compile(r"check-task|check-batch|\breport\b|end-task", re.IGNORECASE)
# Branch lines of production code: every one is mutated (or shown equivalent) by a row no wider than MUTATION_SPAN.
BRANCH_LINE = re.compile(r"^(?:\}\s*)?(?:if|else|elif|case|catch|except|when|switch|default|finally)\b|"
                         r"\bif\s*\(|\bwhen\s|^[?:]\s|\s\?\s|\?\?|\s(?:&&|\|\|)\s")
COMMENT_LINE = re.compile(r"^\s*(?://|#|\*|/\*)")
MUTATION_SPAN = 6
FILE_LINE = re.compile(r"([\w./-]+\.[A-Za-z]{1,4}):(\d+)(?:-(\d+))?")
CODE_EXTENSIONS = (".cs", ".ts", ".tsx", ".py")
TEST_PATH = re.compile(r"(?:^|/)(?:tests?|visual)/|Tests?/|\.Testing/|\.(?:test|spec)\.tsx?$|(?:^|/)test_[^/]*\.py$|"
                       r"(?:^|/)test[A-Z]\w*\.tsx?$")
BASELINE_ROW = re.compile(r"^\|\s*`?([^|`]+?\.png)`?\s*\|(.*)\|\s*$", re.MULTILINE)
BASELINE_VERDICTS = ("right", "wrong")
REPORT_FIELD = re.compile(r"^>\s*\*\*[^*\n]+:\*\*")
QUOTES = (re.compile(r"""^\s*>\s*["“]([^"”\n]{20,})["”]""", re.MULTILINE),
          re.compile(r"""\*["“]([^"”\n]{20,})["”]\*"""))
BUILD_ERROR = re.compile(r"^\s*(?P<path>[^\s(][^(]*?)\((?P<line>\d+),\d+\): error (?P<msg>[^\[]*)")
FORMAT_ERROR = re.compile(r"^\s*(?P<path>[^\s(][^(]*?)\((?P<line>\d+),\d+\): error (?P<msg>.*)$")
PACKAGE_VERSION = re.compile(r"<PackageVersion\s+Include=\"([^\"]+)\"\s+Version=\"([^\"]+)\"")
INLINE_VERSION = re.compile(r"<PackageReference\b[^>]*\bVersion=")
SEVERITY_RANK = {"none": 0, "silent": 1, "refactoring": 1, "suggestion": 2, "warning": 3, "default": 3, "error": 4}
PRAGMA_DISABLE = re.compile(r"^\s*#\s*pragma\s+warning\s+disable\b", re.IGNORECASE)
SUPPRESS_ATTR = re.compile(r"\[\s*(?:(?:assembly|module)\s*:\s*)?(?:System\.Diagnostics\.CodeAnalysis\.)?"
                           r"(?:Unconditional)?SuppressMessage(?:Attribute)?\b")
CS_COMMENT = re.compile(r"//.*$")
PROJECT_SUPPRESS = re.compile(
    r"<(?:NoWarn|WarningsNotAsErrors)\b"
    r"|<(?:TreatWarningsAsErrors|RunAnalyzers(?:DuringBuild|DuringLiveAnalysis)?"
    r"|EnableNETAnalyzers|EnforceCodeStyleInBuild)>\s*false\b"
    r"|<AnalysisMode>\s*None\b|\bAction\s*=\s*[\"']None[\"']",
    re.IGNORECASE,
)
EC_SECTION = re.compile(r"^\s*\[([^\]]+)\]\s*$")
EC_SEVERITY_KEY = re.compile(
    r"^(?:dotnet_diagnostic\.[^.]+|dotnet_analyzer_diagnostic(?:\.[^.]+)?|dotnet_naming_rule\.[^.]+)\.severity$",
    re.IGNORECASE,
)
EC_STYLE_KEY = re.compile(r"^(?:dotnet_|csharp_)", re.IGNORECASE)
CS_BUILD_FILES = (".cs", ".csproj", ".props", ".targets", ".slnx", ".editorconfig", ".ruleset", ".rsp")
CS_BUILD_NAMES = ("global.json", "stylecop.json")
MARKDOWN_WIDTH = 120
AGENTS_LIMIT = 24000
SHOWN = 10
NAME_WIDTH = 18
WIDTH = 120
TIERS = ("T0", "T1", "T2")
MEANINGS = {
    "ruff": ("repo ruff rules are broken", "run .venv/bin/ruff check . and fix what it lists"),
    "ruff-strict": ("a strict rule is broken on a line you added or touched", "fix it (C901: split the function)"),
    "noqa": ("a noqa comment is bare or has no reason", "name the rule codes and write a reason after them"),
    "arg-allow": ("an arg-allow comment has no reason or an unknown check", "write: arg-allow: <check> <reason>"),
    "alias": ("a module-level name only renames another name", "use the original name where it is needed"),
    "test-only": ("a new top-level name is used by tests only, or nowhere", "use it in the tool or delete it"),
    "test-seam": ("an internal C# member or an SPA export is used by tests only",
                  "test through the public behaviour, or move the seam into the test project"),
    "dup-func": ("a function copies another one", "reuse it; a real exception: arg-allow on the def line"),
    "getattr-default": ("getattr with a default hides a missing field", "read the attribute directly"),
    "markdown": ("a Markdown line is too wide, has trailing space or a split code span",
                 "re-wrap it to 120: .venv/bin/python tools/check.py wrap <file> splits every line too wide"),
    "history": ("a commit subject or the history shape is wrong", "use 'area: text' subjects, no merges"),
    "unscoped": ("a commit since the unit's BASE touches nothing in its Scope and is not marked: make end-task "
                 "refuses it", "tools/arg.py aside <sha> --why '...' (not the unit's) or aside --own (the unit's)"),
    "paths": ("a real user's home path is in an added line", "write a relative path, ~ or /Users/you/"),
    "email": ("an e-mail address other than the placeholders is in an added line", "write dev@example.com"),
    "samples": ("a committed sample holds personal data or is not an archive JSON file",
                "run make samples, or scrub the file the finding names"),
    "redact": ("an added line matches a rule of resources/redact.json", "remove or rewrite that text"),
    "tracked-logs": ("a gate or run log under docs/features/ is tracked: logs hold absolute paths and stay local",
                     "git rm --cached <log> (.gitignore keeps them out; never git add -f one)"),
    "images": ("an added image is not a PNG, carries Exif or personal data in its name or text chunks, or no "
               "falsifier round names it", "save a clean PNG (no metadata); the falsifier opens and names each one"),
    "agents-size": ("AGENTS.md is over the 24,000 bytes Antigravity accepts", "shorten AGENTS.md"),
    "registry": ("docs/features/registry.yaml breaks a registry rule", "fix the row; tools/arg.py check lists all"),
    "make-targets": ("a doc names a make target the Makefile does not have", "fix the name or add the target"),
    "dotnet-build": ("dotnet build has errors (warnings are errors)", "run make build and fix the first error"),
    "cs-format": ("changed C# files are not formatted", "run make format (dotnet format) and commit"),
    "solution": ("a project or package rule is broken", "list the project in Autonomics.slnx; versions only in "
                 "Directory.Packages.props, never removed"),
    "cs-suppressions": ("a C# analyzer suppression was added or widened (.editorconfig, #pragma, SuppressMessage, "
                        "NoWarn)", "fix the code instead of silencing the analyzer"),
    "spa-types": ("the SPA does not type-check", "cd src/Autonomics/ClientApp && npm run typecheck"),
    "spa-lint": ("eslint reports problems in the SPA", "npm run lint (npm run lint:fix for the fixable ones)"),
    "spa-format": ("SPA files are not prettier-formatted", "make format, or npm run prettify in ClientApp"),
    "cs-format-full": ("dotnet format --verify-no-changes fails on the solution", "run make format and commit"),
    "tests-cs": ("a C# unit or component test fails", "run make test and fix the first failure"),
    "tests-py": ("a Python tool test fails", "run make test-py and fix the first failure"),
    "tests-client": ("a vitest test fails", "run make test-client and fix the first failure"),
    "tree-unchanged": ("running the tests changed files in the tree", "stop the test writing into the repository"),
    "tests-fail-at-base": ("a new test passes at BASE, so it tests nothing",
                           "make it fail without the change; a guard of behaviour the change must keep (or a lock of "
                           "existing behaviour) carries 'passes-at-base: <what it keeps>' on the line above it"),
    "tests-changed": ("code changed and no test did", "add or change a test for the change"),
    "visual": ("make visual found the SPA differing from its baselines, or docker is not running",
               "open make visual-report; an intended change is make visual-accept in its own commit"),
    "visual-baselines": ("a changed baseline PNG is not listed under '## Visual baselines' in the report, or the "
                         "report lists one that did not change",
                         "list every added, changed or deleted PNG with its reason"),
    "deploy": ("the local deploy (build, migrations, rollout, e2e) failed", "read the deploy log named above"),
    "smoke": ("a request through Traefik and TLS failed", "curl -sk the failing URL; check the IngressRoute"),
    "verdict": ("falsifier.md lacks a verdict line, or a line fails the Markdown or personal-data rules",
                "keep the bold labels; re-wrap to 120 with each code span on one line"),
    "stamp": ("the falsifier verdict does not allow a stamp", "get GO on every pass the tier needs"),
    "report": ("the task report does not match the markers or falsifier.md", "run check-task, stamp, fix quotes"),
    "deploy-gate": ("production needs a green make check-batch at HEAD", "run make check-batch (or WHY='...')"),
}
TEST_RUNNER = """
import json, sys, unittest
class Result(unittest.TestResult):
    def __init__(self):
        super().__init__()
        self.passed = []
    def addSuccess(self, test):
        self.passed.append(test.id())
result = Result()
unittest.defaultTestLoader.loadTestsFromNames(sys.argv[1:]).run(result)
print("RESULT " + json.dumps(result.passed))
"""


class Clr:
    """ANSI codes; empty strings while colors are off."""

    RED = GRN = YEL = CYN = DIM = BLD = RST = ""
    MAG = BLU = BRED = BGRN = BYEL = BBLU = BMAG = BCYN = BYIT = HBLU = ""


def configure_colors(on):
    """Turn the color codes on or off."""
    codes = {"RED": "\033[31m", "GRN": "\033[32m", "YEL": "\033[33m", "CYN": "\033[36m", "DIM": "\033[2m",
             "BLD": "\033[1m", "RST": "\033[0m", "MAG": "\033[35m", "BLU": "\033[34m", "BRED": "\033[1;31m",
             "BGRN": "\033[1;32m", "BYEL": "\033[1;33m", "BBLU": "\033[1;34m", "BMAG": "\033[1;35m",
             "BCYN": "\033[1;36m", "BYIT": "\033[1;3;33m", "HBLU": "\033[94m"}
    for name, code in codes.items():
        setattr(Clr, name, code if on else "")


def setup_colors(stream, environ):
    """Colors only for a terminal with NO_COLOR unset; returns whether they are on."""
    on = bool(stream.isatty() and not environ.get("NO_COLOR"))
    configure_colors(on)
    return on


class UsageError(Exception):
    """A problem with how the tool was called (exit 2)."""


class GitError(Exception):
    """A git command that had to succeed did not."""


def fail(check, path, line, message):
    """A finding that makes the run red."""
    return (check, "FAIL", path, line, message)


def info(check, message):
    """A fact shown with the findings of a check; it never fails the run."""
    return (check, "INFO", "", 0, message)


def clip(text, width=WIDTH):
    """The text cut to the width with '...' (every printed line stays within the width)."""
    if len(text) <= width:
        return text
    return text[:width - 3] + "..."


def paint(code, text):
    """The text in a color; Clr holds empty strings when colors are off."""
    return code + text + Clr.RST


def section_lines(findings, verbose):
    """The findings of one check under its result line, grouped by file (10 FAILs unless verbose), then the notes."""
    fails = [f for f in findings if f[1] == "FAIL"]
    shown = fails if verbose else fails[:SHOWN]
    lines = []
    by_path = {}
    for finding in shown + [f for f in findings if f[1] != "FAIL"]:
        by_path.setdefault(finding[2], []).append(finding)
    for path, group in by_path.items():
        if path:
            lines.append(paint(Clr.CYN, clip("  " + path)))
        for _, level, _, line, message in group:
            text = clip("%s%s%s%s" % ("    " if path else "  ", "info: " if level == "INFO" else "",
                                      "%d: " % line if line else "", message))
            lines.append(paint(Clr.RED if level == "FAIL" else Clr.DIM, text))
    if len(shown) < len(fails):
        lines.append("  ... %d more, -v shows all" % (len(fails) - len(shown)))
    return lines


def result_line(name, counts, took):
    """One row: check, status (ok, INFO or FAIL), number of findings, time; padding comes before the colors."""
    status = "FAIL" if counts["FAIL"] else "INFO" if counts["INFO"] else "ok"
    color = {"FAIL": Clr.RED, "INFO": Clr.DIM, "ok": Clr.GRN}[status]
    return "%-*s %s %5d  %.1fs" % (NAME_WIDTH, name, paint(color, "%-6s" % status), counts["FAIL"] or counts["INFO"],
                                   took)


class Report:
    """Findings per check, shown one check at a time: on a terminal a live line says what runs and for how long, in
    a pipe a line says what starts; either way the result line and the findings follow the moment a check ends."""

    TICK = 1.0  # seconds between redraws of the live line

    def __init__(self, out=None, verbose=False):
        """Start empty; out is the stream the lines go to (default stdout)."""
        self.out = out or sys.stdout
        self.verbose = verbose
        self.live = bool(self.out.isatty())
        self.order = []
        self.counts = {}
        self.times = {}
        self.status = ""
        self.started = 0.0
        self.lock = threading.Lock()
        self.stop = threading.Event()
        self.ticker = None

    def register(self, names):
        """Make sure the checks appear in the summary even without findings."""
        for name in names:
            if name not in self.counts:
                self.order.append(name)
                self.counts[name] = {"FAIL": 0, "INFO": 0}

    def draw(self):
        """Redraw the live line (terminal only): what runs and the seconds so far."""
        width = max(1, shutil.get_terminal_size().columns - 1)
        text = clip("%s  %ds" % (self.status, time.time() - self.started), width)
        with self.lock:
            self.out.write("\r" + paint(Clr.DIM, text.ljust(width)))
            self.out.flush()

    def tick(self):
        """The ticker thread: a redraw every second until the check ends."""
        while not self.stop.wait(self.TICK):
            self.draw()

    def begin(self, name, doing):
        """A check starts: the live line on a terminal, one line elsewhere."""
        self.status = "%s: %s" % (name, doing)
        self.started = time.time()
        if self.live:
            self.stop.clear()
            self.draw()
            self.ticker = threading.Thread(target=self.tick, daemon=True)
            self.ticker.start()
        else:
            self.out.write("> %s\n" % clip(self.status, WIDTH - 2))
            self.out.flush()

    def end(self):
        """The running check ended: stop the ticker and wipe the live line."""
        if self.ticker:
            self.stop.set()
            self.ticker.join()
            self.ticker = None
            with self.lock:
                self.out.write("\r" + " " * max(1, shutil.get_terminal_size().columns - 1) + "\r")

    def record(self, names, findings, took):
        """Show a finished check: its result line, then its findings; the secondary names of a group follow."""
        grouped = {name: [] for name in names}
        for finding in findings:
            grouped.setdefault(finding[0], []).append(finding)
        for name, items in grouped.items():
            self.register([name])
            for finding in items:
                self.counts[name][finding[1]] += 1
            self.times[name] = took if name == names[0] else 0.0
            self.out.write("\n".join([result_line(name, self.counts[name], self.times[name])] +
                                     section_lines(items, self.verbose)) + "\n")
        self.out.flush()

    def run(self, names, func, *args, doing=""):
        """Run one check (func returns findings); `doing` says what it runs."""
        self.register(names)
        self.begin(names[0], doing or "running")
        started = time.time()
        try:
            findings = func(*args)
        finally:
            self.end()
        self.record(names, findings, time.time() - started)

    def failures(self):
        """Number of FAIL findings so far."""
        return sum(c["FAIL"] for c in self.counts.values())

    def finish(self):
        """Print the summary, what each failed check means and the verdict; return the exit code."""
        head = "%-*s %-6s %5s  %s" % (NAME_WIDTH, "check", "status", "count", "time")
        rows = [result_line(n, self.counts[n], self.times.get(n, 0.0)) for n in self.order]
        self.out.write("\n" + "\n".join([paint(Clr.BLD, head)] + rows) + "\n")
        bad = [n for n in self.order if self.counts[n]["FAIL"]]
        if bad:
            self.out.write("\nwhat the failures mean, and what to do\n")
            for name in bad:
                means, todo = MEANINGS[name]
                self.out.write(clip("  %s: means: %s / do: %s" % (name, means, todo)) + "\n")
        failures = self.failures()
        self.out.write("check: GREEN\n" if not failures else "check: RED (%d failures)\n" % failures)
        self.out.flush()
        return 1 if failures else 0


def run_cmd(cmd, cwd, env=None, timeout=None):
    """Run a command and return the CompletedProcess with text output."""
    return subprocess.run(cmd, cwd=cwd, capture_output=True, text=True, encoding="utf-8", errors="replace",
                          env=env, timeout=timeout, check=False)


def git(repo, *args, check=True, env=None):
    """Run git in repo; raise GitError on failure unless check is false."""
    proc = run_cmd(["git", "-c", "core.quotepath=off"] + list(args), repo, env)
    if check and proc.returncode != 0:
        raise GitError("git %s: %s" % (" ".join(args), proc.stderr.strip()))
    return proc


def workflow_root(repo):
    """The main worktree, where the workflow files (registry, briefs, reports, runs, batches) live: git worktree list
    names it first from the main worktree, a linked one, or a subdirectory of either."""
    for line in git(repo, "worktree", "list", "--porcelain").stdout.splitlines():
        if line.startswith("worktree "):
            return line[len("worktree "):]
    raise GitError("git worktree list named no worktree in %s" % repo)


def arg_file(repo, name):
    """Path of a file in the per-worktree arg folder (git rev-parse --git-path works in linked worktrees)."""
    folder = git(repo, "rev-parse", "--git-path", "arg").stdout.strip()
    if not os.path.isabs(folder):
        folder = os.path.join(repo, folder)
    return os.path.join(folder, name)


def write_line(path, text, mode="w"):
    """Write (mode a: append) one line to a file, its folder created; returns the path."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, mode, encoding="utf-8") as f:
        f.write(text + "\n")
    return path


def write_arg(repo, name, text):
    """Write a marker file into the arg folder; returns its path."""
    return write_line(arg_file(repo, name), text)


def read_arg(repo, name):
    """Content of an arg marker, or None when it does not exist."""
    path = arg_file(repo, name)
    if not os.path.isfile(path):
        return None
    with open(path, encoding="utf-8") as f:
        return f.read().strip()


def remove_arg(repo, name):
    """Delete an arg marker; True when it existed."""
    path = arg_file(repo, name)
    if not os.path.isfile(path):
        return False
    os.remove(path)
    return True


def head_sha(repo):
    """Full sha of HEAD."""
    return git(repo, "rev-parse", "HEAD").stdout.strip()


def is_inert(path):
    """True for the workflow files that never make the tree dirty for a gate."""
    return path == REGISTRY or path.startswith(INERT_DIRS)


def is_code(path):
    """True for a path a falsifier stamp covers: everything except inert files and prose Markdown (Markdown under the
    agent harness folders is behaviour and counts)."""
    if is_inert(path):
        return False
    return not path.endswith(".md") or path.startswith(HARNESS_DIRS)


def brief_scope(text):
    """The paths a brief's `## Scope` names on its Touch: line(s), in order, without duplicates: backticked tokens
    up to Do not touch: / Reuse: / Existing tests: / the next heading, with a § section or :line suffix cut; a token is
    a path when it has no whitespace, does not start with -, and holds a / or a file extension or is Makefile (a
    trailing / is a directory, * a glob)."""
    found = []
    for region in touch_regions(text):
        for span in CODE_SPAN.findall(region):
            token = SCOPE_LINES.sub("", SCOPE_SECTION.sub("", span.strip()))
            if (token and not re.search(r"\s", token) and not token.startswith("-") and token not in found
                    and ("/" in token or FILE_EXTENSION.search(token) or token == "Makefile")):
                found.append(token)
    return found


def touch_regions(text):
    """The text of each Touch: line of a brief's `## Scope`, up to Do not touch: / Reuse: / Existing tests: / the
    next heading."""
    head = SCOPE_HEAD.search(text)
    if not head:
        return []
    section = text[head.end():]
    end = re.search(r"^## ", section, re.MULTILINE)
    section = section[:end.start()] if end else section
    regions = []
    for touch in SCOPE_TOUCH.finditer(section):
        stop = SCOPE_END.search(section, touch.end())
        regions.append(section[touch.end():stop.start() if stop else len(section)])
    return regions


COMMIT_PLAN_HEAD = re.compile(r"^## Commit plan[ \t]*$", re.MULTILINE)
COMMIT_PLAN_AREA = re.compile(r"^[ \t]*(?:[-*]|\d+[.)])?[ \t]*[`\"']?([a-z][a-z-]*)[`\"']?:[ \t]")


def commit_plan_findings(text):
    """One message per line of a brief's `## Commit plan` that opens with a commit area outside AREAS (spa:,
    `client`:, - api: ...): the history gate only sees a bad subject after the commit exists (M3.41, DECISIONS 62)."""
    head = COMMIT_PLAN_HEAD.search(text)
    if not head:
        return []
    section = text[head.end():]
    end = re.search(r"^#{1,2} ", section, re.MULTILINE)
    found = []
    for line in (section[:end.start()] if end else section).splitlines():
        m = COMMIT_PLAN_AREA.match(line)
        if m and m.group(1) not in AREAS:
            found.append("the Commit plan names the area `%s`, which make check refuses in a subject; use one of: %s"
                         % (m.group(1), " ".join(AREAS)))
    return found


REPO_PATH = re.compile(r"(?<![\w./-])((?:src|tools|db|deploy|docs|resources|visual)/[\w.*/@+-]*[\w*/])"
                       r"(?::(\d+)(?:-(\d+))?)?")
NEW_MARK = re.compile(r"^`?\s*\((?:new|created|added)\b", re.IGNORECASE)
LATER_FILES = ("docs/features/reports/", "docs/features/runs/", "docs/features/batches/")
FENCE = re.compile(r"^```[^\n]*\n(.*?)^```", re.MULTILINE | re.DOTALL)
DOTNET_TEST = re.compile(r"dotnet test\b([^`\n]*)")
PY_UNITTEST = re.compile(r"-m\s+unittest\s+(\S+)")
PY_DISCOVER = re.compile(r"-m\s+unittest\s+discover\b")
# A negative example: the paragraph says the command itself dies or cannot run, or offers it as a falsifier
# (DECISIONS 79). "The test fails" is not in the set: a red test is what a failing example is for.
PY_DEAD = re.compile(r"\b(?:dies?|died|falsif\w*|ModuleNotFoundError|NO\s+TESTS\s+RAN|cannot|can'?t|"
                     r"doesn'?t\s+run|does\s+not\s+run|would\s+not\s+run)\b", re.IGNORECASE)
PY_NEW_TEST = re.compile(r"\bnew\s+(?:tests?|class(?:es)?)\b(?:\s+(?:tests?|class(?:es)?))*", re.IGNORECASE)
PY_RUNNABLE = ".venv/bin/python -m unittest discover -s tools/tests -k <Name>"
# Runs in a child process with the brief's `-k` patterns as arguments: unittest's own TestLoader answers what
# `-k` selects (DECISIONS 79), so the check cannot disagree with real discovery the way a source scan did.
PY_LOADER = """import sys
import unittest


def flatten(suite):
    \"\"\"Yield the tests of a suite, descending into the per-module suites discovery nests.\"\"\"
    for test in suite:
        if isinstance(test, unittest.TestSuite):
            yield from flatten(test)
        else:
            yield test


def module_of(entry):
    \"\"\"A broken module's name from a loader.errors entry: a string in 3.12+, a (module, error) tuple before.\"\"\"
    if isinstance(entry, tuple):
        return str(entry[0])
    first = str(entry).splitlines()[0]
    return first.rsplit(": ", 1)[-1] if ": " in first else first


seen = set()
args = sys.argv[1:]
for pattern, start in zip(args[0::2], args[1::2]):
    loader = unittest.TestLoader()
    loader.testNamePatterns = [pattern if "*" in pattern else "*%s*" % pattern]
    suite = flatten(loader.discover(start))
    for entry in loader.errors:
        module = module_of(entry)
        if module not in seen:
            seen.add(module)
            print("broken\\t%s" % module)
    print("count\\t%s\\t%s\\t%d" % (pattern, start, sum(1 for t in suite if "_FailedTest" not in t.id())))
"""
TEST_NAMESPACE = re.compile(r"^namespace\s+([\w.]+)", re.MULTILINE)
CS_CLASS_OR_TEST = re.compile(r"\bclass\s+(\w+)|"
                              r"\b(?:public|internal)\s+(?:async\s+)?(?:Task|ValueTask|void)\s+(\w+)\s*\(")
SEARCHED = re.compile(r"^\s*(?:[-*]\s+)?Searched:(.*)$", re.MULTILINE)
SEARCH_LIMIT = 15
TARGET_CLAIM = re.compile(r"\b(?:44|24)\s?(?:CSS\s)?px\b|\btarget[- ]size\b|\b2\.5\.[58]\b", re.IGNORECASE)
CLAIM_MET = re.compile(r"\b(?:meets?|met|satisf\w*|clears?|passes|complies|at least|large enough)\b|≥", re.IGNORECASE)
CLAIM_NOT = re.compile(r"\b(?:not|never|below|under|smaller|fails?|misses|short of|too small)\b|n't", re.IGNORECASE)
MEASURED = re.compile(r"boundingBox|getBoundingClientRect|\.(?:test|spec)\.tsx?\b", re.IGNORECASE)


def repo_or_client(repo, path):
    """The existing location of a path written from the repo root or, as vitest and playwright commands write it,
    from the ClientApp folder; None when it is in neither."""
    for root in (repo, os.path.join(repo, CLIENT)):
        full = os.path.join(root, path)
        if any(c in path for c in "*?[") and glob.glob(full):
            return full
        if os.path.exists(full):
            return full
    return None


def touchless(text):
    """The brief with its Touch: regions blanked (same length, so offsets hold)."""
    for region in touch_regions(text):
        at = text.find(region)
        if at >= 0:
            text = text[:at] + re.sub(r"[^\n]", " ", region) + text[at + len(region):]
    return text


def brief_code(text):
    """(text, end offset in the brief) of each code span and fenced block of a brief: where it names paths and
    commands."""
    found = [(m.group(1), m.end()) for m in FENCE.finditer(text)]
    rest = FENCE.sub(lambda m: " " * len(m.group(0)), text)
    return found + [(m.group(1), m.end()) for m in CODE_SPAN.finditer(rest)]


def path_fact_findings(repo, text):
    """Each repo path a brief names in code (a span or a fence) outside its Touch: line (a plan, which scope_findings
    reads) exists at HEAD, from the root or from ClientApp, unless `(new)` follows its span; a path:line points inside
    the file (DECISIONS.md #64)."""
    found = []
    for code, end in brief_code(touchless(text)):
        for m in REPO_PATH.finditer(code):
            path = m.group(1)
            if path.startswith(LATER_FILES) or "." not in path.rsplit("/", 1)[-1] and not path.endswith(("/", "*")):
                continue  # a report written later, or a bare word such as kubectl's deploy/postgres
            where = repo_or_client(repo, path)
            if where is None:
                if not NEW_MARK.match(text[end:end + 12].lstrip()):
                    found.append("`%s` does not exist at HEAD (a file the task creates is marked `(new)` right after "
                                 "its span)" % path)
                continue
            line = int(m.group(3) or m.group(2) or 0)
            if line and os.path.isfile(where):
                count = len(read_text(where).splitlines())
                if line > count:
                    found.append("`%s:%d` is past the end of the file (%d lines)" % (path, line, count))
    return found


def test_names(repo, project):
    """{"--filter-class": fully qualified class names, "--filter-method": fully qualified method names} declared in
    a C# project folder."""
    names = {"--filter-class": [], "--filter-method": []}
    for path in git(repo, "ls-files", "--", project.rstrip("/") + "/*.cs").stdout.splitlines():
        text = read_text(os.path.join(repo, path))
        ns = TEST_NAMESPACE.search(text)
        prefix = ns.group(1) + "." if ns else ""
        current = ""
        for m in CS_CLASS_OR_TEST.finditer(text):
            if m.group(1):
                current = prefix + m.group(1)
                names["--filter-class"].append(current)
            elif current:
                names["--filter-method"].append(current + "." + m.group(2))
    return names


def paragraph_at(text, start, end):
    """The blank-line-delimited block of the brief holding [start, end): a negative example is judged by its
    paragraph, where "It dies with" may sit in the sentence after the command (M4.86)."""
    begin = text.rfind("\n\n", 0, start)
    stop = text.find("\n\n", end)
    return text[begin + 2 if begin != -1 else 0:stop if stop != -1 else len(text)]


def python_k_probe(repo, keeps):
    """(count per (pattern, start dir), broken modules, error) from unittest's own loader in one child process:
    the same TestLoader, testNamePatterns (`*<p>*` wrapping, as unittest.main builds it) and discover `-k` runs,
    so the check agrees with real discovery by construction. A `_FailedTest` never counts: a broken module cannot
    make `-k` look satisfied. `env` drops PYTHONPATH so a broken one cannot leak into the child (M4.86 trap)."""
    env = {k: v for k, v in os.environ.items() if k != "PYTHONPATH"}
    try:
        proc = subprocess.run([sys.executable, "-c", PY_LOADER] + [x for pair in keeps for x in pair],
                              cwd=repo, env=env, capture_output=True, text=True, timeout=60, check=False)
    except subprocess.TimeoutExpired:
        return {}, [], "`-k` check: unittest's loader did not answer within 60 s"
    if proc.returncode != 0:
        detail = (proc.stderr.strip().splitlines() or ["no output"])[-1]
        return {}, [], "`-k` check: unittest's loader failed in tools/tests: %s" % detail
    counts, broken = {}, []
    for line in proc.stdout.splitlines():
        fields = line.split("\t")
        if fields[0] == "count":
            counts[("\t".join(fields[1:-2]), fields[-2])] = int(fields[-1])
        elif fields[0] == "broken":
            broken.append(fields[-1])
    return counts, broken, None


def discover_k_patterns(code):
    """The (`-k` pattern, start dir) of the real `discover` lines in one code block: a placeholder or a missing
    pattern names no real command, and a `-s` that resolves elsewhere is no tools/tests command, so none is
    judged. A bare `discover` starts at the repo root, where tools/tests is no package, so its start dir is `.`
    (M4.86, round 5: `-s tools/tests/` is still tools/tests; a trailing slash does not change what runs)."""
    patterns = []
    for line in code.splitlines():
        if not PY_DISCOVER.search(line):
            continue
        try:
            words = shlex.split(line)
        except ValueError:
            continue
        if "-k" not in words:
            continue
        i = words.index("-k")
        if i + 1 >= len(words) or placeholder(words[i + 1]):
            continue
        start = "."
        if "-s" in words:
            given = words[words.index("-s") + 1:words.index("-s") + 2]
            if not given or os.path.normpath(given[0]) != "tools/tests":
                continue
            start = "tools/tests"
        patterns.append((words[i + 1], start))
    return patterns


def placeholder(token):
    """A `<pattern>` or `tools.tests...` token names no real command: skip it (M4.86)."""
    return any(c in token for c in "<>…") or "..." in token


def marks_new_test(text, pattern):
    """True when the brief calls the pattern itself a new test or new class: the identifier follows the phrase with
    no other identifier in between (round 1: a same-line substring let an unrelated pattern ride the phrase)."""
    for m in PY_NEW_TEST.finditer(text):
        tail = text[m.end():]
        i = tail.find(pattern)
        if i < 0:
            continue
        if not re.sub(r"\W", "", tail[:i + len(pattern)].replace(pattern, "")):
            return True
    return False


def test_command_findings(repo, text):
    """Each `dotnet test` a brief names runs a real project and its --filter-class / --filter-method selects at least
    one class or test there; --filter (VSTest syntax) is refused, Microsoft Testing Platform ignores it. Python
    unittest commands run as written too (python_test_findings)."""
    return dotnet_test_findings(repo, text) + python_test_findings(repo, text)


def dotnet_test_findings(repo, text):
    """The `dotnet test` half of test_command_findings."""
    found = []
    for code, _ in brief_code(text):
        for m in DOTNET_TEST.finditer(code):
            try:
                words = shlex.split(m.group(1))
            except ValueError:
                continue
            project = next((b for a, b in zip(words, words[1:], strict=False) if a == "--project"), None)
            if "--filter" in words:
                found.append("`dotnet test … --filter` is VSTest syntax: use --filter-class or --filter-method")
            if not project or not os.path.isdir(os.path.join(repo, project.rstrip("/"))):
                continue
            names = None
            for flag, pattern in zip(words, words[1:], strict=False):
                if flag not in ("--filter-class", "--filter-method"):
                    continue
                names = test_names(repo, project) if names is None else names
                if not any(fnmatch.fnmatchcase(n, pattern) or fnmatch.fnmatchcase(n.rsplit(".", 1)[-1], pattern)
                           for n in names[flag]):
                    found.append("`%s %s` selects no test in %s" % (flag, pattern, project))
    return found


def python_test_findings(repo, text):
    """The Python half of test_command_findings (DECISIONS 79): a dotted `tools.tests.` module dies on `helpers`
    before it tests anything (M4.81's brief), unless the paragraph quotes it as a dead example; a
    `discover -s tools/tests -k` pattern must select a test by unittest's own loader (python_k_probe, once per
    brief), or be a new test the brief creates, and a test module that fails to import is named. Placeholders
    (`<Name>`, `...`) name no real command."""
    found = []
    keeps = []
    for code, end in brief_code(text):
        dead = None
        for m in PY_UNITTEST.finditer(code):
            token = m.group(1)
            if "." not in token or placeholder(token):
                continue
            if dead is None:
                dead = bool(PY_DEAD.search(paragraph_at(text, end - len(code), end)))
            if not dead:
                found.append("`python -m unittest %s` cannot run: the modules in tools/tests import `helpers` by "
                             "name, so run it through discovery instead: `%s`" % (token, PY_RUNNABLE))
        keeps.extend(discover_k_patterns(code))
    if keeps:
        counts, broken, error = python_k_probe(repo, sorted(set(keeps)))
        if error:
            found.append(error)
        else:
            for module in broken:
                found.append("`tools/tests/%s.py` fails to import during discovery, so no `-k` count over "
                             "tools/tests can be trusted until it does: fix the import" % module.replace(".", "/"))
            for pattern, start in keeps:
                if not counts.get((pattern, start)) and not marks_new_test(text, pattern):
                    found.append("`-k %s` selects no test in tools/tests: -k matches, case-sensitively, a class or "
                                 "`def test_` name there (a module name too), so the test must exist or the brief "
                                 "must call it a new test or new class" % pattern)
    return found


def diagnosis_findings(text):
    """The Diagnosis cites the code it diagnoses: at least one `path:line` (a diagnosis that restates the row's notes
    cites none)."""
    head = re.search(r"^## Diagnosis[ \t]*$", text, re.MULTILINE)
    if not head:
        return []
    section = text[head.end():]
    end = re.search(r"^## ", section, re.MULTILINE)
    section = section[:end.start()] if end else section
    if any(m.group(2) for code, _ in brief_code(section) for m in REPO_PATH.finditer(code)):
        return []
    return ["the Diagnosis cites no `path:line` it opened: read the code, not the row's notes"]


def search_findings(repo, text):
    """The brief's `Searched:` line names the `git grep` commands its writer ran for helpers to reuse; each is run
    again, and every file it finds is named in the brief (reused, or said why not)."""
    lines = SEARCHED.findall(text)
    commands = [c for line in lines for c in CODE_SPAN.findall(line) if c.strip().startswith("git grep")]
    if not commands:
        return ["no `Searched:` line with a backticked `git grep` command: search for the helpers, constants and "
                "formatters the task needs and name what it found"]
    found = []
    for command in commands:
        try:
            words = shlex.split(command)
        except ValueError:
            found.append("`%s` does not parse" % command)
            continue
        if any(w.startswith(("-O", "--open-files-in-pager", "--ext")) or w in ("|", ";", "&&") for w in words[2:]):
            found.append("`%s` is not a plain git grep" % command)
            continue
        files = [f for f in git(repo, "grep", "-l", *words[2:], check=False).stdout.splitlines()
                 if not f.startswith("docs/features/")]
        if len(files) > SEARCH_LIMIT:
            found.append("`%s` finds %d files: narrow it to at most %d" % (command, len(files), SEARCH_LIMIT))
            continue
        found += ["`%s` finds %s, which the brief never names: reuse it or say why not" % (command, f)
                  for f in files if os.path.basename(f) not in text]
    return found


def target_size_findings(text):
    """A paragraph about a target size (44 px, 24 px, target size, WCAG 2.5.5/2.5.8) with a sentence that says it is
    met needs a measurement in it: the test that reads the size (boundingBox). M6.83 claimed the 44 px rule met by
    `h-5`, which is 20 px."""
    found = []
    for block in re.split(r"\n\s*\n|\n(?=#)", text):
        paragraph = re.sub(r"^#.*$", "", block, flags=re.MULTILINE)
        if MEASURED.search(paragraph):
            continue
        if not TARGET_CLAIM.search(paragraph):
            continue
        for sentence in re.split(r"(?<=[.;])\s+", normalise_space(paragraph)):
            if CLAIM_MET.search(sentence) and not CLAIM_NOT.search(sentence):
                found.append("a target-size claim with no measurement in its paragraph (name the test that reads "
                             "the size): %s" % sentence[:90])
                break
    return found


def brief_fact_findings(repo, text, tier):
    """What save-brief checks a brief states truly (DECISIONS.md #64): its paths and lines exist, its test commands
    select tests, its Diagnosis cites code, its search is on record (T1/T2), its target-size claims are measured."""
    found = path_fact_findings(repo, text) + test_command_findings(repo, text) + target_size_findings(text)
    if tier != "T0":
        found += diagnosis_findings(text) + search_findings(repo, text)
    return list(dict.fromkeys(found))


def scope_findings(repo, text):
    """What makes a brief's Touch: paths unreadable for the lane check (overlaps, make land's NEW ROUND, the stamp
    carry-over), one message each: a Scope with no Touch: line (`Touch (14):` is not one), no backticked path, a path
    left unbackticked, a brace set, an absolute or ./ path,
    a path whose first folder is not at the repo root, a bare name of a tracked file elsewhere, a directory without its
    trailing /. A bare name with no tracked match is a new root file; a bare docs/architecture/<DOC>.md and the shared
    tails (wireContract.json, api/types.ts) stay legal (DECISIONS.md #41)."""
    regions = touch_regions(text)
    if not regions:
        return ["the ## Scope has no `Touch:` line (spelled so, at the start of a line)"] if SCOPE_HEAD.search(text) \
            else []
    tokens = brief_scope(text)
    found = [] if tokens else ["the Touch: line names no path: backtick each one, from the repo root"]
    for region in regions:
        for loose in LOOSE_PATH.findall(CODE_SPAN.sub(" ", region)):
            word = loose.rstrip(".,;:)")
            if (FILE_EXTENSION.search(word) or word.endswith("/")) and \
                    os.path.isdir(os.path.join(repo, word.split("/")[0])):
                found.append("`%s` is not backticked: Touch: reads only backticked paths" % word)
    tracked = None
    for token in tokens:
        if is_shared(token):
            continue
        if "{" in token or "}" in token:
            found.append("`%s` is a brace set: name each file in its own backticks" % token)
            continue
        if token.startswith(("/", "./", "../")):
            found.append("`%s` is not a path from the repo root" % token)
            continue
        first = token.split("/")[0]
        if "/" not in token and (os.path.exists(os.path.join(repo, token))
                                 or os.path.isfile(os.path.join(repo, "docs/architecture", token))):
            continue
        if "/" in token and os.path.exists(os.path.join(repo, first)):
            if not token.endswith("/") and not any(c in token for c in "*?[") and \
                    os.path.isdir(os.path.join(repo, token)):
                found.append("`%s` is a directory: end it with / so it covers the files in it" % token)
            continue
        if tracked is None:
            tracked = git(repo, "ls-files").stdout.splitlines()
        matches = list(dict.fromkeys(m for m in (full_path(p, token) for p in tracked) if m))
        if "/" not in token and not matches:
            continue  # a new file at the repo root
        found.append("`%s` is not a path from the repo root%s" % (token, ": did you mean %s?" % ", ".join(
            "`%s`" % m for m in matches[:3]) if matches else " (its first folder is not there)"))
    return found


def full_path(tracked, token):
    """The repo-root form of a short Scope token that a tracked path ends with (a file) or holds (a directory), or
    None."""
    tail, prefixed = "/" + token.rstrip("/"), "/" + tracked
    if prefixed.endswith(tail) and not token.endswith("/"):
        return tracked
    cut = prefixed.find(tail + "/")
    return None if cut < 0 or "/" not in token.rstrip("/") and not token.endswith("/") else \
        tracked[:cut - 1 + len(tail)] + "/"


def scope_covers(pattern, path):
    """True when a Scope token covers a path: a directory (trailing /) by prefix, a glob by fnmatch, else equality."""
    if pattern.endswith("/"):
        return path.startswith(pattern) or path + "/" == pattern
    if any(c in pattern for c in "*?["):
        return fnmatch.fnmatchcase(path, pattern)
    return path == pattern


def unit_scope(repo, ids):
    """The union of the briefs' Scope paths of a unit, read from the main worktree; a bare <DOC>.md under
    docs/architecture/ is named in full."""
    root, found = workflow_root(repo), []
    for task_id in ids:
        for token in brief_scope(read_text(os.path.join(root, "docs/features/briefs/%s.md" % task_id))):
            doc = "docs/architecture/" + token
            path = doc if "/" not in token and token.endswith(".md") and os.path.isfile(os.path.join(root, doc)) \
                else token
            if path not in found:
                found.append(path)
    return found


def scope_clash_paths(paths, scope):
    """The code paths a falsifier stamp cannot carry across for a unit with this Scope: inside it or an implicitly
    shared file, never a soft one (DECISIONS.md #36). make land and the end-task gate apply the same rule."""
    return [p for p in paths if is_code(p) and not is_soft(p)
            and (is_shared(p) or any(scope_covers(s, p) for s in scope))]


def patterns_overlap(first, second):
    """True when two Scope tokens may name the same file."""
    return scope_covers(first, second) or scope_covers(second, first)


def is_shared(token):
    """True when a Scope token or a path names an implicitly shared file (in every lane's scope)."""
    return (any(scope_covers(token, shared) for shared in SHARED_FILES)
            or any(token == tail or token.endswith("/" + tail) for tail in SHARED_TAILS))


def is_wire_mirror(token):
    """True for a Scope token naming a wire-contract mirror of the C# DTOs (types.ts, wireContract.json and its test).
    Only the lane start prediction reads it: two units changing one DTO clash on its .cs file. make land still counts
    the mirrors as shared (scope_clash_paths), so main's change to one is a NEW ROUND (DECISIONS.md #67)."""
    return any(token == tail or token.endswith("/" + tail) for tail in WIRE_MIRRORS)


def is_visual_harness(token):
    """True for a Scope token under ClientApp/visual/ (the folder, a spec, a fixture, a baseline). Only the lane start
    prediction reads it: a brief may name the whole folder (DECISIONS.md #51); make land still runs make visual and
    counts main's visual code inside the Scope as a NEW ROUND (DECISIONS.md #68)."""
    return token.startswith(VISUAL)


def is_soft(token):
    """True for a docs/architecture/*.md token or a visual baseline (the directory, a PNG or a glob in it): lanes
    touching it is an INFO note, not an overlap; make land settles baselines (DECISIONS.md #33)."""
    return fnmatch.fnmatchcase(token, SOFT_SCOPE) or token.startswith(BASELINES)


def is_manifest(token):
    """True for a dependency manifest (lanes symlink .venv and node_modules, so a manifest change runs alone)."""
    return os.path.basename(token.rstrip("/")) in MANIFESTS


def dirty_paths(repo):
    """Paths git status lists, inert workflow files left out."""
    found = []
    for line in git(repo, "status", "--porcelain", "-uall").stdout.splitlines():
        path = line[3:].split(" -> ")[-1].strip('"')
        if not is_inert(path):
            found.append(path)
    return found


def changed_since(repo, sha, keep):
    """Paths changed between a commit and HEAD for which keep(path) is true."""
    return [p for p in git(repo, "diff", "--name-only", sha, "HEAD").stdout.split() if keep(p)]


def marker_problem(repo, name, what):
    """None when the marker names HEAD, or a commit whose only successors add inert files; else the problem."""
    sha = read_arg(repo, name)
    if not sha:
        return "no %s marker: %s" % (name, what)
    if git(repo, "merge-base", "--is-ancestor", sha, "HEAD", check=False).returncode != 0:
        return "%s names %s, which is not an ancestor of HEAD: %s" % (name, sha[:8], what)
    moved = changed_since(repo, sha, lambda p: not is_inert(p))
    if moved:
        return "%s is %s and %d files changed since (%s): %s" % (name, sha[:8], len(moved), ", ".join(moved[:3]), what)
    return None


def root_commit(repo):
    """The first commit of the history."""
    return git(repo, "rev-list", "--max-parents=0", "HEAD").stdout.split()[0]


def resolve_base(repo, arg=None, env=None, stored_name="base"):
    """Return (sha, where it came from): --base, env BASE, the arg marker, adopted_since, else the root commit."""
    env = os.environ if env is None else env
    stored = read_arg(repo, stored_name)
    adopted = str(check_config(repo).get("adopted_since", ""))
    if arg:
        source, ref = "--base", arg
    elif env.get("BASE"):
        source, ref = "env BASE", env["BASE"]
    elif stored:
        source, ref = "arg/%s marker" % stored_name, stored
    elif adopted:
        source, ref = "adopted_since in %s" % PROFILE_FILE, adopted
    else:
        source, ref = "root commit", root_commit(repo)
    proc = git(repo, "rev-parse", "--verify", "--quiet", ref + "^{commit}", check=False)
    if proc.returncode != 0:
        raise UsageError("BASE %s (%s) is not a commit" % (ref, source))
    return proc.stdout.strip(), source


def parse_added(diff_text):
    """Map path to the set of added line numbers (new side) from a zero-context diff."""
    added = {}
    path = None
    in_header = False
    for line in diff_text.splitlines():
        if line.startswith("diff --git "):
            in_header, path = True, None
        elif in_header and line.startswith("+++ "):
            path = line[6:].rstrip("\t") if line.startswith("+++ b/") else None
            if path is not None:
                added.setdefault(path, set())
        elif path is not None and HUNK.match(line):
            in_header = False
            m = HUNK.match(line)
            start = int(m.group(1))
            count = 1 if m.group(2) is None else int(m.group(2))
            added[path].update(range(start, start + count))
    return added


def read_bytes(path):
    """Bytes of a file, or None when it is missing."""
    if not os.path.isfile(path):
        return None
    with open(path, "rb") as f:
        return f.read()


def count_lines(data):
    """Number of lines in a bytes object (a last line without newline counts)."""
    return data.count(b"\n") + (1 if data and not data.endswith(b"\n") else 0)


def collect_added(repo, base):
    """Added lines per path: the working tree against base, plus every line of untracked files. Inert workflow files
    are left out: they are written by other roles while a task runs (a brief saved ahead, a falsifier round) and are
    linted by the command that commits them (save-brief, end-task, end-batch), never by a task's gate."""
    diff = git(repo, "diff", base, "--unified=0", "--no-color", "--no-renames", "--no-ext-diff", "--no-textconv",
               "--diff-filter=d").stdout
    added = {p: lines for p, lines in parse_added(diff).items() if not is_inert(p)}
    for path in git(repo, "ls-files", "--others", "--exclude-standard").stdout.splitlines():
        data = read_bytes(os.path.join(repo, path))
        if data is not None and b"\0" not in data and not is_inert(path):
            added[path] = set(range(1, count_lines(data) + 1))
    return added


def source_path(path):
    """True for the Python tool files the AST checks cover: tools/*.py, tests left out."""
    return path.endswith(".py") and path.startswith("tools/") and not path.startswith("tools/tests/")


class Ctx:
    """A repo, a base and the added lines of the change; files are read and parsed once."""

    def __init__(self, repo, base, added=None, ruff=None, python=None):
        """Collect the added lines unless they are given."""
        self.repo = repo
        self.base = base
        self.added = collect_added(repo, base) if added is None else added
        self.ruff = ruff
        self.python = python
        self.texts = {}
        self.trees = {}

    def lines(self, path):
        """Lines of a working-tree file; None when it is missing or binary."""
        if path not in self.texts:
            data = read_bytes(os.path.join(self.repo, path))
            self.texts[path] = None if data is None or b"\0" in data else \
                data.decode("utf-8", errors="replace").splitlines()
        return self.texts[path]

    def text(self, path):
        """Whole text of a working-tree file ('' when missing)."""
        return "\n".join(self.lines(path) or [])

    def tree(self, path):
        """Parsed AST of a Python file; None on a syntax error or a missing file."""
        if path not in self.trees:
            tree = None
            if self.lines(path) is not None:
                with contextlib.suppress(SyntaxError, ValueError):
                    tree = ast.parse(self.text(path), filename=path)
            self.trees[path] = tree
        return self.trees[path]

    def changed(self, keep):
        """Sorted changed paths (still present) for which keep(path) is true."""
        return sorted(p for p in self.added if keep(p) and os.path.isfile(os.path.join(self.repo, p)))

    def python_files(self, folder):
        """Every .py file directly in or below a folder of the working tree (relative, '/'-separated)."""
        found = []
        for base, dirs, files in os.walk(os.path.join(self.repo, folder)):
            dirs[:] = [d for d in dirs if d not in ("__pycache__", "bin", "obj", "node_modules")]
            found += [os.path.relpath(os.path.join(base, f), self.repo).replace(os.sep, "/")
                      for f in files if f.endswith(".py")]
        return sorted(found)

    def source_files(self):
        """The Python tool files (tools/*.py, tests left out)."""
        return [p for p in self.python_files("tools") if source_path(p)]

    def text_files(self):
        """(path, lines, added line numbers) of every changed text file."""
        for path in sorted(self.added):
            lines = self.lines(path)
            if lines is not None:
                yield path, lines, self.added[path]


def decorators(node):
    """Decorator expressions of a def or class node (none for any other node)."""
    return node.decorator_list if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef)) else []


def intersects(node, lines):
    """True when a node's line range (decorators included) holds an added line."""
    first = min([node.lineno] + [d.lineno for d in decorators(node)])
    return any(n in lines for n in range(first, (node.end_lineno or node.lineno) + 1))


# ---------------------------------------------------------------- Python


def check_ruff_repo(ctx):
    """The repository's own ruff configuration over everything."""
    proc = run_cmd([ctx.ruff, "check", "--output-format", "concise", "--no-cache", "."], ctx.repo)
    if proc.returncode == 0:
        return []
    found = []
    for line in proc.stdout.splitlines():
        m = re.match(r"^(.+?):(\d+):\d+: (.*)$", line)
        if m:
            found.append(fail("ruff", m.group(1), int(m.group(2)), m.group(3)))
    return found or [fail("ruff", "", 0, (proc.stdout + proc.stderr).strip()[:300])]


def function_touched(filename, row, lines):
    """True when the function defined at `row` has an added line anywhere in its body: a function that grows past
    the complexity limit is the change's problem even when its def line is old."""
    if not lines:
        return False
    try:
        with open(filename, encoding="utf-8") as f:
            tree = ast.parse(f.read())
    except (OSError, SyntaxError, ValueError):
        return False
    for node in ast.walk(tree):
        if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef)) and node.lineno == row:
            return intersects(node, lines)
    return False


def ruff_findings(proc, repo, added):
    """Strict ruff diagnostics (JSON) on added lines only, plus C901 on a function whose body was touched."""
    try:
        diags = json.loads(proc.stdout or "[]")
    except ValueError:
        return [fail("ruff-strict", "", 0, "ruff did not run: " + (proc.stderr.strip() or "no output"))]
    if proc.returncode not in (0, 1):
        return [fail("ruff-strict", "", 0, "ruff failed: " + proc.stderr.strip())]
    found = []
    top = os.path.realpath(repo)
    for diag in diags:
        rel = os.path.relpath(os.path.realpath(diag["filename"]), top).replace(os.sep, "/")
        row = diag["location"]["row"]
        lines = added.get(rel, ())
        message = "%s %s" % (diag["code"], diag["message"])
        if row in lines or (diag["code"] == "C901" and function_touched(diag["filename"], row, lines)):
            found.append(fail("ruff-strict", rel, row, message))
    return sorted(found, key=lambda f: (f[2], f[3]))


def check_ruff_strict(ctx):
    """tools/ruff-strict.toml over the changed Python files, kept to added lines."""
    files = ctx.changed(lambda p: p.endswith(".py"))
    if not files:
        return []
    cmd = [ctx.ruff, "check", "--config", STRICT_CONFIG, "--output-format", "json", "--no-cache", "--force-exclude"]
    found = ruff_findings(run_cmd(cmd + files, ctx.repo), ctx.repo, ctx.added)
    return [f for f in found if not (f[4].startswith("C901") and waived_by(ctx, f[2], f[3], "C901"))]


def noqa_problem(line):
    """What is wrong with the noqa comment on a line (bare, or codes without a reason); None when fine."""
    m = NOQA.search(line)
    if not m:
        return None
    codes = NOQA_CODES.match(m.group("tail"))
    if not codes:
        return "bare noqa: name the rule codes and give a reason after them"
    if not codes.group("reason").strip():
        return "noqa without a reason after the codes"
    return None


def allow_problem(line):
    """What is wrong with the arg-allow comment on a line (no check, an unknown one, no reason); None when fine."""
    m = ALLOW.search(line)
    if not m:
        return None
    tail = ALLOW_TAIL.match(m.group("tail").strip())
    if not tail:
        return "arg-allow needs a colon, a check and a reason (%s)" % ", ".join(WAIVABLE)
    if tail.group("check") not in WAIVABLE:
        return "arg-allow names %r, which cannot be waived (%s)" % (tail.group("check"), ", ".join(WAIVABLE))
    return None if tail.group("reason").strip() else "arg-allow %s without a reason" % tail.group("check")


def waived_by(ctx, path, line, check):
    """True when the line carries a valid arg-allow comment for the check (a problem one waives nothing)."""
    lines = ctx.lines(path) or []
    text = lines[line - 1] if 0 < line <= len(lines) else ""
    m = ALLOW.search(text)
    tail = ALLOW_TAIL.match(m.group("tail").strip()) if m else None
    return bool(tail) and allow_problem(text) is None and tail.group("check") == check


def scan_comments(ctx, check, problem_of):
    """One finding for every added line of a Python file that problem_of(line) objects to."""
    found = []
    for path in ctx.changed(lambda p: p.endswith(".py")):
        lines = ctx.lines(path) or []
        for n in sorted(ctx.added[path]):
            problem = problem_of(lines[n - 1]) if n <= len(lines) else None
            if problem:
                found.append(fail(check, path, n, problem))
    return found


def check_noqa(ctx):
    """Added noqa comments must name codes and give a reason."""
    return scan_comments(ctx, "noqa", noqa_problem)


def check_allow(ctx):
    """Added arg-allow comments must name a waivable check and give a reason."""
    return scan_comments(ctx, "arg-allow", allow_problem)


def module_bindings(tree, modules):
    """(project module names, other names) a module binds by import or top-level def/class."""
    mods, others = set(), set()
    for node in tree.body:
        if isinstance(node, ast.Import):
            mods.update((a.asname or a.name.split(".")[0]) for a in node.names if a.name.split(".")[-1] in modules)
        elif isinstance(node, ast.ImportFrom):
            for a in node.names:
                (mods if a.name in modules else others).add(a.asname or a.name)
        elif isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef)):
            others.add(node.name)
    return mods, others


def alias_of(value, mods, others):
    """Describe an assignment value that merely renames something else; None when it does not."""
    if isinstance(value, ast.Attribute) and isinstance(value.value, ast.Name) and value.value.id in mods:
        return "%s.%s" % (value.value.id, value.attr)
    if isinstance(value, ast.Name) and value.id in others:
        return value.id
    return None


def check_alias(ctx):
    """Module-level one-name aliases of another module's attribute or of a function or class."""
    modules = {os.path.splitext(os.path.basename(p))[0] for p in ctx.source_files()}
    found = []
    for path in ctx.changed(source_path):
        tree = ctx.tree(path)
        if tree is None:
            continue
        mods, others = module_bindings(tree, modules)
        for node in tree.body:
            single = isinstance(node, ast.Assign) and len(node.targets) == 1 and isinstance(node.targets[0], ast.Name)
            target = alias_of(node.value, mods, others) if single and intersects(node, ctx.added[path]) else None
            if target:
                found.append(fail("alias", path, node.lineno, "%s is an alias of %s: use the original" %
                                  (node.targets[0].id, target)))
    return found


def module_constants(tree):
    """(name, line) of the UPPER_CASE names assigned at module level."""
    names = []
    for node in tree.body:
        if isinstance(node, (ast.Assign, ast.AnnAssign)):
            targets = node.targets if isinstance(node, ast.Assign) else [node.target]
            names += [(t.id, node.lineno) for t in targets if isinstance(t, ast.Name) and UPPER.match(t.id)]
    return names


def top_level_names(tree):
    """(name, line) of top-level defs, classes and UPPER_CASE constants."""
    kinds = (ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef)
    return [(n.name, n.lineno) for n in tree.body if isinstance(n, kinds)] + module_constants(tree)


def used_elsewhere(name, own_path, own_line, texts):
    """True when the name occurs in a file other than at its own definition line."""
    word = re.compile(r"\b%s\b" % re.escape(name))
    for path, lines in texts.items():
        for n, line in enumerate(lines, 1):
            if word.search(line) and not (path == own_path and n == own_line):
                return True
    return False


CS_INTERNAL_HEAD = re.compile(r"^[^(){}=;]*\binternal\b[^(){}=;]*")
CS_TYPE_WORDS = re.compile(r"\b(?:class|record|struct|interface|enum|delegate|event|operator|implicit|explicit)\b")
CS_MODIFIERS = {"internal", "public", "private", "protected", "static", "async", "sealed", "override", "virtual",
                "readonly", "new", "partial", "required", "const", "volatile", "extern", "unsafe", "abstract"}
TS_EXPORT = re.compile(r"^export\s+(?:default\s+)?(?:async\s+)?(?:function\*?|const|let|class)\s+([A-Za-z_$][\w$]*)")


def seam_name(path, line):
    """The member a changed line declares as a seam candidate: an `internal` C# member (not a type), or a TypeScript
    export of the SPA's src (a function, const or class); None otherwise."""
    if COMMENT_LINE.match(line):
        return None
    if path.endswith(".cs"):
        head = CS_INTERNAL_HEAD.match(line)
        if not head or CS_TYPE_WORDS.search(head.group(0)):
            return None
        words = re.findall(r"[A-Za-z_]\w*", re.sub(r"<[^<>]*>", " ", head.group(0)))
        return words[-1] if words and words[-1] not in CS_MODIFIERS else None
    m = TS_EXPORT.match(line.strip())
    return m.group(1) if m else None


def seam_path(path):
    """True for production C# (src/ and tools/ projects) and the SPA's non-test TypeScript."""
    if TEST_PATH.search(path):
        return False
    if path.endswith(".cs"):
        return path.startswith(("src/", "tools/"))
    return path.startswith(CLIENT + "/src/") and path.endswith((".ts", ".tsx"))


def check_test_seams(ctx):
    """An internal C# member or an exported SPA function that only tests use: a test seam in production code, which no
    brief can license (DECISIONS.md #64). A use in code outside the tests, its own file included, clears it; a
    comment is no use."""
    found = []
    for path in ctx.changed(seam_path):
        lines = ctx.lines(path) or []
        for number in sorted(ctx.added[path]):
            name = seam_name(path, lines[number - 1]) if number <= len(lines) else None
            if not name:
                continue
            glob = "*.cs" if path.endswith(".cs") else CLIENT + "/*.ts*"
            hits = git(ctx.repo, "grep", "-n", "-w", "--untracked", "-e", name, "--", glob, check=False).stdout
            uses = [h.split(":", 2) for h in hits.splitlines() if h.count(":") >= 2]
            elsewhere = [f for f, n, text in uses
                         if not (f == path and int(n) == number) and not COMMENT_LINE.match(text)]
            if elsewhere and all(TEST_PATH.search(f) for f in elsewhere):
                found.append(fail("test-seam", path, number, "%s is used by tests only: a test seam in production "
                                                             "code; test through the public behaviour" % name))
    return found


def check_test_only(ctx):
    """New top-level names that only tests use, or that nothing uses at all."""
    changed = [p for p in ctx.changed(source_path) if ctx.tree(p) is not None]
    if not changed:
        return []
    sources = {p: ctx.lines(p) or [] for p in ctx.source_files()}
    tests = {p: ctx.lines(p) or [] for p in ctx.python_files("tools/tests")}
    found = []
    for path in changed:
        tree = ctx.tree(path)
        callables = {n.name for n in tree.body if isinstance(n, (ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef))}
        for name, line in top_level_names(tree):
            if line not in ctx.added[path] or name.startswith("__") or name in ("main", "run"):
                continue
            if used_elsewhere(name, path, line, sources):
                continue
            if used_elsewhere(name, path, line, tests):
                found.append(fail("test-only", path, line, "%s is used by tests only: dead code in the tool" % name))
            elif name in callables:
                found.append(fail("test-only", path, line, "%s is used nowhere: dead code" % name))
    return found


def node_tokens(node):
    """Preorder tokens of a node: types plus attribute names, literals and keyword names (no variable names)."""
    out = []
    stack = [node]
    while stack:
        current = stack.pop()
        out.append(type(current).__name__)
        if isinstance(current, ast.Attribute):
            out.append(current.attr)
        elif isinstance(current, ast.Constant):
            out.append(repr(current.value))
        elif isinstance(current, ast.keyword) and current.arg:
            out.append(current.arg)
        stack.extend(reversed(list(ast.iter_child_nodes(current))))
    return out


def function_tokens(func):
    """Token list of a function body with variable and argument names normalised away (docstring left out)."""
    body = list(func.body)
    if body and isinstance(body[0], ast.Expr) and isinstance(body[0].value, ast.Constant):
        body = body[1:]
    return [token for stmt in body for token in node_tokens(stmt)]


def statement_count(func):
    """Statements inside a function, nested ones included."""
    return sum(isinstance(n, ast.stmt) for n in ast.walk(func)) - 1


def function_infos(ctx, path):
    """(node, statements, tokens) of every function of a file with at least 3 statements."""
    tree = ctx.tree(path)
    infos = []
    for node in ast.walk(tree) if tree is not None else []:
        if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef)) and statement_count(node) >= 3:
            infos.append((node, statement_count(node), function_tokens(node)))
    return infos


def best_match(tokens, count, others):
    """(ratio, other path, other function) of the most similar function among the candidates."""
    matcher = difflib.SequenceMatcher(None, autojunk=False)
    matcher.set_seq2(tokens)
    best = (0.0, "", None)
    for path, func, other_count, other_tokens in others:
        if abs(other_count - count) > 2:
            continue
        matcher.set_seq1(other_tokens)
        if matcher.real_quick_ratio() < 0.8 or matcher.quick_ratio() < 0.8:
            continue
        ratio = 1.0 if other_tokens == tokens else matcher.ratio()
        if ratio > best[0]:
            best = (ratio, path, func)
    return best


def check_dup_func(ctx):
    """New or changed functions (5+ statements) that copy another function of the Python tools."""
    mine = []
    for path in ctx.changed(source_path):
        mine += [(path,) + item for item in function_infos(ctx, path)
                 if statement_count(item[0]) >= 5 and intersects(item[0], ctx.added[path])]
    if not mine:
        return []
    others = [(p, f, c, t) for p in ctx.source_files() for f, c, t in function_infos(ctx, p)]
    pairs = {}
    for path, func, count, tokens in mine:
        ratio, other_path, other = best_match(tokens, count, [o for o in others if o[1] is not func])
        if ratio >= 0.8:
            pairs[frozenset([(path, func.lineno), (other_path, other.lineno)])] = (ratio, (path, func),
                                                                                  (other_path, other))
    found = []
    for ratio, left, right in pairs.values():
        (path, func), (other_path, other) = sorted([left, right], key=lambda s: (s[0], s[1].lineno), reverse=True)
        if not (waived_by(ctx, path, func.lineno, "dup-func") or waived_by(ctx, other_path, other.lineno, "dup-func")):
            found.append(fail("dup-func", path, func.lineno, "%s is %d%% like %s (%s:%d)" %
                              (func.name, round(ratio * 100), other.name, other_path, other.lineno)))
    return sorted(found, key=lambda f: (f[2], f[3]))


def check_getattr_default(ctx):
    """getattr with a literal name and a default hides a missing field."""
    found = []
    for path in ctx.changed(source_path):
        for node in ast.walk(ctx.tree(path)) if ctx.tree(path) is not None else []:
            is_call = isinstance(node, ast.Call) and isinstance(node.func, ast.Name) and node.func.id == "getattr"
            if is_call and len(node.args) == 3 and isinstance(node.args[1], ast.Constant) \
                    and isinstance(node.args[1].value, str) and node.lineno in ctx.added[path] \
                    and not waived_by(ctx, path, node.lineno, "getattr-default"):
                found.append(fail("getattr-default", path, node.lineno,
                                  "getattr(x, %r, default): read the attribute directly or fix the producer" %
                                  node.args[1].value))
    return found


# ---------------------------------------------------------------- Markdown, history, content


def markdown_scan(lines):
    """Per line number: (text, exempt) for a Markdown file; code fences and a leading front matter are exempt."""
    out = {}
    front = bool(lines) and lines[0].strip() == "---"
    fenced = False
    for n, line in enumerate(lines, 1):
        if front:
            out[n] = (line, True)
            front = n == 1 or line.strip() != "---"
            continue
        marker = line.lstrip().startswith(("```", "~~~"))
        out[n] = (line, fenced or marker)
        fenced = fenced != marker
    return out


def reference_definitions(lines):
    """Lower-cased names of the link reference definitions ([name]: url) of a Markdown file."""
    names = set()
    for line in lines:
        m = re.match(r"^\s*\[([^\]]+)\]:\s", line)
        if m:
            names.add(m.group(1).strip().lower())
    return names


def markdown_line_problems(line, definitions):
    """Problems of one prose line of Markdown: width, trailing space, split code span, missing link definition."""
    problems = []
    plain = URL.sub("", line) if URL.search(line) else line
    if len(plain) > MARKDOWN_WIDTH and not line.startswith("|"):
        problems.append("line is %d characters (limit %d)" % (len(line), MARKDOWN_WIDTH))
    if line != line.rstrip():
        problems.append("trailing whitespace")
    if line.count("`") % 2:
        problems.append("odd number of backticks (code span split across lines?)")
    for m in REF_LINK.finditer(CODE_SPAN.sub("", line)):
        ref = (m.group(2) or m.group(1)).strip().lower()
        if ref not in definitions:
            problems.append("link reference [%s] has no definition in this file" % ref)
    return problems


WRAP_PREFIX = re.compile(r"^((?:>\s?)*)(\s*)((?:[-*+]|\d+[.)])\s+)?")


def too_wide(line):
    """True when the width rule flags a prose line (URLs do not count, table rows are exempt)."""
    return len(URL.sub("", line)) > MARKDOWN_WIDTH and not line.startswith("|")


def wrap_line(line, width=MARKDOWN_WIDTH):
    """One prose line split at spaces outside code spans, each piece within width where a space allows; the
    continuation lines keep the quote markers and indent under the list marker. A heading stays whole."""
    if line.lstrip().startswith("#"):
        return [line]
    quote, indent, marker = WRAP_PREFIX.match(line).groups()
    head = quote + indent + (marker or "")
    follow = quote + indent + " " * len(marker or "")
    text, out, prefix = line[len(head):], [], head
    while len(prefix) + len(text) > width:
        ticks, cuts = 0, []
        for i, char in enumerate(text):
            ticks += char == "`"
            if char == " " and ticks % 2 == 0 and i > 0:
                cuts.append(i)
        fits = [i for i in cuts if len(prefix) + i <= width]
        if not fits and not cuts:
            break
        cut = fits[-1] if fits else cuts[0]
        out.append((prefix + text[:cut]).rstrip())
        text, prefix = text[cut:].lstrip(" "), follow
    return out + [(prefix + text).rstrip() if out else prefix + text]


def wrap_text(text):
    """(new text, lines wrapped) of a Markdown file: only prose lines the width rule flags are split; code fences,
    front matter, table rows and headings stay as they are."""
    lines = text.split("\n")
    scan = markdown_scan(lines)
    out, wrapped = [], 0
    for n, line in enumerate(lines, 1):
        if not scan.get(n, (line, True))[1] and too_wide(line):
            pieces = wrap_line(line)
            wrapped += len(pieces) > 1
            out += pieces
        else:
            out.append(line)
    return "\n".join(out), wrapped


def check_wrap(repo, paths):
    """check.py wrap: split the too-wide prose lines of each Markdown file in place, then lint the whole file as
    make end-task, end-batch and save-brief do (what still fails is a FAIL)."""
    found = []
    rules = redact_rules(repo)
    for path in paths:
        full = os.path.join(os.getcwd(), path)
        rel = os.path.relpath(os.path.realpath(full), os.path.realpath(repo)).replace(os.sep, "/")
        rel = path if rel.startswith("../") else rel
        if not path.endswith(".md") or not os.path.isfile(full):
            found.append(fail("markdown", rel, 0, "not a Markdown file"))
            continue
        text = read_text(full)
        new, wrapped = wrap_text(text)
        if new != text:
            with open(full, "w", encoding="utf-8") as f:
                f.write(new)
        lines = new.splitlines()
        numbers = range(1, len(lines) + 1)
        found.append(info("markdown", "%s: %d lines wrapped" % (rel, wrapped)))
        found += markdown_findings(rel, lines, numbers) + content_findings(rel, lines, numbers, rules)
    return found


def markdown_findings(path, lines, numbers):
    """Markdown findings for the given line numbers of one file."""
    scan = markdown_scan(lines)
    definitions = reference_definitions(lines)
    found = []
    for n in sorted(numbers):
        line, exempt = scan.get(n, ("", True))
        if not exempt:
            found += [fail("markdown", path, n, p) for p in markdown_line_problems(line, definitions)]
    return found


def check_markdown(ctx):
    """Added lines of changed Markdown files."""
    found = []
    for path in ctx.changed(lambda p: p.endswith(".md") and not p.startswith(VERBATIM)):
        found += markdown_findings(path, ctx.lines(path) or [], ctx.added[path])
    return found


def commits_since(repo, base):
    """(sha, subject) of the commits in BASE..HEAD, oldest first."""
    out = git(repo, "log", "--reverse", "--format=%H%x00%s", base + "..HEAD").stdout
    return [tuple(line.split("\0", 1)) for line in out.splitlines() if line]


ASIDE = "aside"  # in the main worktree's arg folder: <sha> TAB aside|own TAB why, one per line (DECISIONS 73)


def aside_marks(repo):
    """{full sha: "aside" | "own"} that tools/arg.py aside wrote into the main worktree's arg folder."""
    marks = {}
    for line in (read_arg(workflow_root(repo), ASIDE) or "").splitlines():
        parts = line.split("\t")
        if len(parts) >= 2 and parts[1] in ("aside", "own"):
            marks[parts[0]] = parts[1]
    return marks


def counted_commits(repo, base):
    """commits_since(base) without the commits set aside as not the unit's."""
    marks = aside_marks(repo)
    return [(sha, subject) for sha, subject in commits_since(repo, base) if marks.get(sha) != "aside"]


def paths_of_commit(repo, sha):
    """The paths one commit changes."""
    return [p for p in git(repo, "show", "--name-only", "--format=", "--no-renames", sha).stdout.splitlines() if p]


def unscoped_commits(repo, ids, base):
    """(sha, subject) of each commit since base that touches nothing in the unit's Scope (nor an implicitly shared
    file) and is not marked aside or own; the unit's own task(<ID>) commits and commits of inert workflow files only
    are exempt. A unit without a Scope has none. B014: 9bfccd2, an architect tools commit, was recorded as M5.30's."""
    scope = unit_scope(repo, ids)
    if not scope:
        return []
    marks = aside_marks(repo)
    found = []
    for sha, subject in commits_since(repo, base):
        named = re.match(r"task\(([^)]*)\)", subject)
        if sha in marks or (named and set(named.group(1).split(",")) & set(ids)):  # task(M2): a milestone, no unit
            continue
        paths = paths_of_commit(repo, sha)
        if all(is_inert(p) for p in paths):
            continue
        if not any(is_shared(p) or any(scope_covers(t, p) for t in scope) for p in paths):
            found.append((sha, subject))
    return found


def check_unscoped(ctx):
    """INFO for each commit make end-task would refuse as touching nothing in the unit's Scope (DECISIONS 73)."""
    ids = started_task_ids(ctx.repo)
    if not ids:
        return []
    return [info("unscoped", "%s %s: touches nothing in %s's Scope; make end-task refuses it until it is marked: "
                             "tools/arg.py aside %s --why '...' or aside --own" % (sha[:8], subject[:60],
                                                                                   ",".join(ids), sha[:8]))
            for sha, subject in unscoped_commits(ctx.repo, ids, ctx.base)]


def aside_added(repo, base):
    """{path: set of stripped lines} added by the commits since base that are set aside, and {paths} they alone
    change: what coverage leaves out (DECISIONS 73)."""
    marks = aside_marks(repo)
    lines, aside_paths, counted_paths = {}, set(), set()
    for sha, _ in commits_since(repo, base):
        if marks.get(sha) != "aside":
            counted_paths.update(paths_of_commit(repo, sha))
            continue
        diff = git(repo, "show", "--format=", "--unified=0", "--no-color", "--no-renames", "--no-ext-diff", sha).stdout
        path = None
        for line in diff.splitlines():
            if line.startswith("+++ "):
                path = line[6:] if line.startswith("+++ b/") else None
                if path:
                    aside_paths.add(path)
            elif path and line.startswith("+"):
                lines.setdefault(path, set()).add(line[1:].strip())
    return lines, aside_paths - counted_paths


def check_history(ctx):
    """BASE is an ancestor, no merges, `area: subject` (or task/batch registry) subjects."""
    repo = ctx.repo
    if git(repo, "merge-base", "--is-ancestor", ctx.base, "HEAD", check=False).returncode != 0:
        return [fail("history", "", 0, "history rewritten since BASE (amend/rebase?)")]
    merges = git(repo, "rev-list", "--merges", ctx.base + "..HEAD").stdout.split()
    found = [fail("history", "", 0, "merge commit %s in BASE..HEAD" % m[:8]) for m in merges]
    for sha, subject in commits_since(repo, ctx.base):
        if not SUBJECT.match(subject):
            found.append(fail("history", "", 0, "%s: subject %r is not 'area: text' (areas: %s)" %
                              (sha[:8], subject, " ".join(AREAS))))
    return found


def home_problem(line):
    """True when a line holds the home directory of a real user."""
    return any(name not in ALLOWED_HOMES for name in HOME_PATH.findall(line))


def email_problem(line):
    """True when a line holds an e-mail address outside the placeholder domains."""
    return any(d.lower() not in ALLOWED_EMAIL and not d.lower().endswith(LOCAL_DOMAINS) for d in EMAIL.findall(line))


def redact_rules(repo):
    """[(pattern, replacement)] of the gitignored resources/redact.json: this tree's, else the main worktree's (a linked
    worktree has no copy); empty when there is none (or repo is no git tree)."""
    path = os.path.join(repo, "resources", "redact.json")
    if not os.path.isfile(path):
        try:
            path = os.path.join(workflow_root(repo), "resources", "redact.json")
        except GitError:
            return []
        if not os.path.isfile(path):
            return []
    with open(path, encoding="utf-8") as f:
        return [(re.compile(p), r) for p, r in json.load(f)]


def content_findings(path, lines, numbers, rules):
    """Personal-data findings (home paths, e-mail addresses, redaction rules) for line numbers of one file."""
    found = []
    for n in sorted(numbers):
        line = lines[n - 1] if n <= len(lines) else ""
        if home_problem(line):
            found.append(fail("paths", path, n, "home path of a real user: use a relative path, ~ or /Users/you/"))
        if email_problem(line):
            found.append(fail("email", path, n, "e-mail address: use dev@example.com"))
        found += [fail("redact", path, n, "matches a redaction rule (replacement: %s)" % r)
                  for p, r in rules if p.search(line)]
    return found


def check_content(ctx):
    """Home paths, e-mail addresses and redaction rules on the added lines of every changed text file."""
    rules = redact_rules(ctx.repo)
    found = []
    for path, lines, added in ctx.text_files():
        found += content_findings(path, lines, added, rules)
    return found


def is_number(value):
    """True for a JSON number (a bool is not one)."""
    return isinstance(value, (int, float)) and not isinstance(value, bool)


def is_big_id(value):
    """True for an integer or a digit string of seven or more digits."""
    if isinstance(value, int) and not isinstance(value, bool):
        return value >= 10 ** 6
    return isinstance(value, str) and BIG_NUMBER.fullmatch(value) is not None


def numeric_text(value):
    """True for a string that reads as a number."""
    return isinstance(value, str) and NUMBER_TEXT.fullmatch(value) is not None


def is_sample_name(value):
    """True for null or the placeholder text of a scrubbed name."""
    return value is None or isinstance(value, str) and value.startswith(SAMPLE_NAME)


def synthetic_digits(value):
    """True for null or a synthetic id (digits as text or as a number)."""
    return value is None or SYNTHETIC_ID.fullmatch(str(value)) is not None


def key_class(key):
    """The scrub class of a JSON key (gps, name, image, id, uuid, serial, birth) or None."""
    low = key.lower()
    if low.endswith(GPS_SUFFIXES):
        return "gps"
    if low in NAME_KEYS:
        return "name"
    if low.startswith(IMAGE_PREFIX):
        return "image"
    if low.endswith("uuid"):
        return "uuid"
    return other_key_class(key, low)


def other_key_class(key, low):
    """key_class for the id, serial and birth date keys."""
    if low in ("id", "pk") or key.endswith(ID_SUFFIXES):
        return "id"
    return {"serialnumber": "serial", "birthdate": "birth"}.get(low)


def value_ok(cls, value):
    """True when a scalar under a key of class cls is the placeholder, null or not sensitive."""
    if cls == "gps":
        return not is_number(value) and not numeric_text(value)
    if cls == "name":
        return is_sample_name(value)
    if cls == "image":
        return value is None
    if cls == "id":
        return not is_big_id(value) or synthetic_digits(value)
    if cls == "uuid":
        return value is None or isinstance(value, str) and SYNTHETIC_UUID.fullmatch(value) is not None
    if cls == "serial":
        return synthetic_digits(value)
    return value is None or value == SAMPLE_BIRTH


def text_problem(text, rules):
    """The rule (email, paths, redact) a key or string breaks, or None."""
    if email_problem(text):
        return "email"
    if home_problem(text):
        return "paths"
    return "redact" if any(p.search(text) for p, _ in rules) else None


def sample_segment(key, rules):
    """A JSON key as it may be shown in a finding: plain names only, anything else is <key>."""
    ok = SAFE_SEGMENT.fullmatch(key) and not text_problem(key, rules)
    return key if ok else "<key>"


def scalar_findings(path, key, value, rules):
    """The rules one scalar breaks, as (JSON path, rule) pairs; key is the key it sits under (None for none)."""
    found = []
    cls = key_class(key) if key else None
    if cls and not value_ok(cls, value):
        found.append((path, cls))
    if isinstance(value, str) and text_problem(value, rules):
        found.append((path, text_problem(value, rules)))
    return found


def node_findings(node, path, key, rules):
    """(JSON path, rule) pairs of a parsed JSON node; key is the nearest object key above it."""
    if isinstance(node, list):
        return [f for i, item in enumerate(node) for f in node_findings(item, "%s[%d]" % (path, i), key, rules)]
    if not isinstance(node, dict):
        return scalar_findings(path, key, node, rules)
    found = []
    for name, value in node.items():
        child = path + "." + sample_segment(name, rules)
        if text_problem(name, rules):
            found.append((path + ".<key>", text_problem(name, rules)))
        if BIG_NUMBER.fullmatch(name) and not SYNTHETIC_ID.fullmatch(name):
            found.append((path + ".<key>", "id"))
        found += node_findings(value, child, name, rules)
    return found


def fit_findings(data):
    """(path, rule) pairs of a FIT file: a walker error, a developer field or a value outside the keep-list."""
    try:
        bad = fit.unclean(data)
    except fit.FitError as exc:
        return [("$", "fit: %s" % exc)]
    return [("$.m%d.dev" % message, "fit-developer: a developer field") if number is None else
            ("$.m%d.f%d" % (message, number), "fit-field: a field outside the keep-list holds a value")
            for message, number in bad]


def zip_name_findings(zip_id, names):
    """(path, rule) pairs for the member names of a sample zip: count, name, GPX and ids."""
    found = [("$", "zip: expected one member, found %d" % len(names))] if len(names) != 1 else []
    if any(name.endswith(".gpx") for name in names):
        found.append(("$", "gpx: the zip holds a GPX file"))
    if any(name != "%s_ACTIVITY.fit" % zip_id for name in names):
        found.append(("$", "name: a member is not <zip id>_ACTIVITY.fit"))
    digits = re.findall(r"\d+", " ".join(names)) + [zip_id]
    if not all(SYNTHETIC_ID.fullmatch(run) for run in digits):
        found.append(("$", "id: the zip or a member name holds an id that is not synthetic"))
    return found


def zip_split(raw):
    """(header, deflate bytes, directory) of a one-member zip, with the size and offset fields blanked."""
    name, size = struct.unpack_from("<H", raw, 26)[0], struct.unpack_from("<I", raw, 18)[0]
    header, tail = bytearray(raw[:30 + name]), bytearray(raw[30 + name + size:])
    header[18:22] = tail[20:24] = tail[-6:-2] = bytes(4)
    return bytes(header), raw[30 + name:30 + name + size], bytes(tail)


def zip_extra_findings(raw, name, data):
    """(path, rule) pairs for zip bytes `fit.fit_zip` would not write: header fields, comments, gaps, stream tails."""
    try:
        header, stream, tail = zip_split(raw)
        expected = zip_split(fit.fit_zip(name, data))
        inflater = zlib.decompressobj(-15)
        clean = (header, tail) == (expected[0], expected[2]) and inflater.decompress(stream) == data and inflater.eof
        clean = clean and not inflater.unused_data
    except (struct.error, zlib.error):
        clean = False
    return [] if clean else [("$", "zip: a header field, comment, extra field or stray bytes a scrub would not write")]


def zip_findings(full):
    """(path, rule) pairs of a sample zip: one scrubbed FIT member named for the zip, with its meta file beside it."""
    zip_id = os.path.basename(full)[:-len(".zip")]
    try:
        with zipfile.ZipFile(full) as archive:
            names = archive.namelist()
            found = zip_name_findings(zip_id, names)
            if len(names) == 1:
                with open(full, "rb") as stream:
                    found += zip_extra_findings(stream.read(), names[0], archive.read(names[0]))
            if len(names) == 1 and names[0].endswith(".fit"):
                found += fit_findings(archive.read(names[0]))
    except (zipfile.BadZipFile, zlib.error, EOFError, NotImplementedError, RuntimeError, OSError):
        return [("$", "zip: the file cannot be read as a zip")]
    if not os.path.isfile(os.path.join(os.path.dirname(full), zip_id + "_meta.json")):
        found.append(("$", "meta: no <id>_meta.json beside the zip"))
    return found


def file_findings(root, rel, rules):
    """(file, JSON path, rule) findings of one file under the samples folder."""
    full = os.path.join(root, rel)
    kind = data_archive.classify(rel.replace(os.sep, "/"))
    if os.path.islink(full) or kind not in SAMPLE_KINDS:
        return [(rel, "$", "file: not a daily, profile, activity meta or activity zip file of the archive layout")]
    if kind == "zip":
        return [(rel, path, rule) for path, rule in zip_findings(full)]
    try:
        with open(full, encoding="utf-8") as f:
            node = json.load(f)
    except (ValueError, OSError):
        return [(rel, "$", "json: the file cannot be read as JSON")]
    return [(rel, "$" + path, rule) for path, rule in node_findings(node, "", None, rules)]


def sample_findings(root, rules):
    """(file relative to root, JSON path, rule) of everything personal under a samples folder, sorted."""
    found = []
    for base, _, names in os.walk(root):
        for name in names:
            if name != ".DS_Store":
                rel = os.path.relpath(os.path.join(base, name), root).replace(os.sep, "/")
                found += file_findings(root, rel, rules)
    return sorted(found)


def check_samples(ctx):
    """Every file under resources/samples/ is a scrubbed archive JSON file or FIT zip (all files, every line)."""
    root = os.path.join(ctx.repo, SAMPLES_DIR)
    return [fail("samples", os.path.join(SAMPLES_DIR, rel), 0, "%s: %s" % (path, rule))
            for rel, path, rule in sample_findings(root, redact_rules(ctx.repo))]


def check_agents_size(ctx):
    """AGENTS.md size in bytes; Antigravity caps rule files at 24,000 bytes. INFO when it was edited."""
    path = os.path.join(ctx.repo, "AGENTS.md")
    size = os.path.getsize(path) if os.path.isfile(path) else 0
    found = []
    if size > AGENTS_LIMIT:
        found.append(fail("agents-size", "AGENTS.md", 0, "%d bytes is over %d" % (size, AGENTS_LIMIT)))
    if "AGENTS.md" in ctx.added:
        found.append(info("agents-size", "AGENTS.md is %d bytes (limit %d)" % (size, AGENTS_LIMIT)))
    return found


def check_registry(ctx):
    """tools/arg.py check on the registry (a note while there is no registry yet)."""
    if not os.path.isfile(os.path.join(workflow_root(ctx.repo), REGISTRY)):
        return [info("registry", "%s does not exist yet" % REGISTRY)]
    proc = run_cmd([ctx.python, os.path.join("tools", "arg.py"), "check"], ctx.repo)
    problems = [line[len("problem: "):] for line in proc.stdout.splitlines() if line.startswith("problem: ")]
    if proc.returncode == 0:
        return []
    return [fail("registry", REGISTRY, 0, p) for p in problems] or \
        [fail("registry", REGISTRY, 0, "arg.py check exited %d: %s" % (proc.returncode,
                                                                       (proc.stderr or proc.stdout).strip()[-200:]))]


def make_targets(text):
    """The target names a Makefile defines."""
    return {m.group(1) for m in (MAKE_TARGET.match(line) for line in text.splitlines()) if m}


def named_targets(lines, numbers):
    """(line, target) of the `make <target>` commands in code spans and fenced lines of a Markdown file."""
    scan = markdown_scan(lines)
    found = []
    for n in sorted(numbers):
        line, fenced = scan.get(n, ("", True))
        if "LetUsCook" in line:
            continue  # a command of the sibling repository
        if fenced:
            found += [(n, m.group(1)) for m in [MAKE_IN_FENCE.match(line)] if m]
        else:
            found += [(n, m.group(1)) for span in CODE_SPAN.findall(line) for m in MAKE_IN_SPAN.finditer(span)]
    return found


def check_make_targets(ctx):
    """Every `make <target>` a Markdown file names exists (added lines; every doc when the Makefile changed).

    Workflow files are never scanned: a brief names targets its task will add, a report the ones that existed then.
    """
    targets = make_targets(ctx.text("Makefile"))
    if "Makefile" in ctx.added:
        docs = [p for p in git(ctx.repo, "ls-files", "*.md").stdout.splitlines()
                if not is_inert(p) and ctx.lines(p) is not None]
        scope = {p: range(1, len(ctx.lines(p)) + 1) for p in docs}
    else:
        scope = {p: ctx.added[p] for p in ctx.changed(lambda p: p.endswith(".md"))}
    found = []
    for path, numbers in sorted(scope.items()):
        found += [fail("make-targets", path, n, "make %s: no such target in the Makefile" % t)
                  for n, t in named_targets(ctx.lines(path) or [], numbers) if t not in targets]
    return found


# ---------------------------------------------------------------- C# and SPA


def cs_relevant(path):
    """True for a path that can change the result of dotnet build."""
    if path.startswith(CLIENT + "/"):
        return False
    name = os.path.basename(path)
    return name in CS_BUILD_NAMES or name.startswith("Directory.") or path.endswith(CS_BUILD_FILES) or \
        (path.startswith(("src/", "tools/Autonomics.")) and path.endswith(".json"))


def build_findings(name, proc, pattern, repo):
    """Findings from MSBuild-style error lines (path(line,col): error ...), one per distinct line."""
    found = []
    seen = set()
    for line in (proc.stdout + proc.stderr).splitlines():
        m = pattern.match(line)
        if not m:
            continue
        path = m.group("path").strip()
        rel = os.path.relpath(path, repo).replace(os.sep, "/") if os.path.isabs(path) else path
        key = (rel, int(m.group("line")), m.group("msg").strip())
        if key not in seen:
            seen.add(key)
            found.append(fail(name, rel, key[1], key[2]))
    if proc.returncode != 0 and not found:
        tail = [x for x in (proc.stdout + proc.stderr).strip().splitlines() if x.strip()][-5:]
        found.append(fail(name, "", 0, "exit code %d: %s" % (proc.returncode, " | ".join(tail))))
    return found


def check_dotnet_build(ctx):
    """dotnet build of the solution (warnings are errors), when a build input changed."""
    if not any(cs_relevant(p) for p in ctx.added):
        return [info("dotnet-build", "skipped: no C# or build file changed since BASE")]
    proc = run_cmd(["dotnet", "build", SOLUTION, "-nologo", "-v:q", "-clp:NoSummary", "-p:SkipClientApp=true"],
                   ctx.repo)
    return build_findings("dotnet-build", proc, BUILD_ERROR, ctx.repo)


def check_cs_format(ctx):
    """dotnet format whitespace on the changed C# files."""
    files = ctx.changed(lambda p: p.endswith(".cs"))
    if not files:
        return []
    proc = run_cmd(["dotnet", "format", "whitespace", ".", "--folder", "--verify-no-changes", "--include"] + files,
                   ctx.repo)
    return build_findings("cs-format", proc, FORMAT_ERROR, ctx.repo)


def package_versions(text):
    """{package: version} of the PackageVersion items of Directory.Packages.props."""
    return {m.group(1): m.group(2) for m in PACKAGE_VERSION.finditer(text)}


def check_solution(ctx):
    """Every project is in the solution; no inline package versions; no PackageVersion removed since BASE."""
    listed = set(re.findall(r'Path="([^"]+\.csproj)"', ctx.text(SOLUTION)))
    tracked = git(ctx.repo, "ls-files", "--cached", "--others", "--exclude-standard", "*.csproj").stdout.splitlines()
    found = [fail("solution", p, 0, "project is not listed in %s" % SOLUTION) for p in sorted(set(tracked) - listed)]
    found += [fail("solution", p, 0, "%s lists a project that does not exist" % SOLUTION)
              for p in sorted(listed) if not os.path.isfile(os.path.join(ctx.repo, p))]
    for path in ctx.changed(lambda p: p.endswith((".csproj", ".props", ".targets")) and p != PACKAGES):
        lines = ctx.lines(path) or []
        found += [fail("solution", path, n, "inline package version: versions live only in %s" % PACKAGES)
                  for n in sorted(ctx.added[path]) if n <= len(lines) and INLINE_VERSION.search(lines[n - 1])]
    base_text = git(ctx.repo, "show", "%s:%s" % (ctx.base, PACKAGES), check=False).stdout
    before, now = package_versions(base_text), package_versions(ctx.text(PACKAGES))
    found += [fail("solution", PACKAGES, 0, "PackageVersion %s was removed (the list is append-only)" % name)
              for name in sorted(set(before) - set(now))]
    found += [info("solution", "%s: %s -> %s" % (name, before[name], now[name]))
              for name in sorted(set(before) & set(now)) if before[name] != now[name]]
    return found


def split_brace_options(inner):
    """Top-level comma-separated options inside an .editorconfig '{...}' group."""
    parts, depth, start = [], 0, 0
    for i, ch in enumerate(inner):
        if ch == "{":
            depth += 1
        elif ch == "}":
            depth -= 1
        elif ch == "," and depth == 0:
            parts.append(inner[start:i])
            start = i + 1
    parts.append(inner[start:])
    return parts


def expand_braces(pattern):
    """Expand nested '{a,b}' glob groups in an .editorconfig section header into concrete patterns."""
    open_idx = pattern.find("{")
    if open_idx < 0:
        return [pattern]
    depth, close_idx = 0, -1
    for i in range(open_idx, len(pattern)):
        if pattern[i] == "{":
            depth += 1
        elif pattern[i] == "}":
            depth -= 1
            if depth == 0:
                close_idx = i
                break
    if close_idx < 0:
        return [pattern]
    prefix, suffix = pattern[:open_idx], pattern[close_idx + 1:]
    out = []
    for option in split_brace_options(pattern[open_idx + 1:close_idx]):
        for head in expand_braces(prefix + option):
            out.extend(expand_braces(head + suffix))
    return out


def editorconfig_severity(key, value):
    """(rule_key, severity_rank, severity_name) for an .editorconfig diagnostic or style severity entry; else None."""
    low_key = key.lower()
    if EC_SEVERITY_KEY.match(low_key):
        sev = value.lower()
        return low_key, SEVERITY_RANK.get(sev, 0), sev
    if EC_STYLE_KEY.match(low_key) and ":" in value:
        sev = value.rsplit(":", 1)[1].strip().lower()
        if sev in SEVERITY_RANK:
            return low_key, SEVERITY_RANK[sev], sev
    return None


def editorconfig_rules(text):
    """Map (expanded_section, rule_key) -> (severity_rank, severity_name, line_no) for an .editorconfig file."""
    rules, sections = {}, [""]
    for n, raw in enumerate(text.splitlines(), 1):
        line = raw.strip()
        if not line or line.startswith(("#", ";")):
            continue
        m = EC_SECTION.match(line)
        if m:
            sections = expand_braces(m.group(1).strip())
            continue
        if "=" not in line:
            continue
        key, value = (part.strip() for part in line.split("=", 1))
        parsed = editorconfig_severity(key, value)
        if parsed:
            rule_key, rank, sev = parsed
            for sec in sections:
                rules[(sec, rule_key)] = (rank, sev, n)
    return rules


def editorconfig_findings(path, base_text, now_text):
    """Findings for any diagnostic rule added below 'error', weakened, or dropped from 'error' in .editorconfig."""
    before, after = editorconfig_rules(base_text), editorconfig_rules(now_text)
    found = []
    for (sec, key), (rank, sev, line) in sorted(after.items(), key=lambda item: (item[1][2], item[0])):
        prev = before.get((sec, key))
        if prev is None and rank < SEVERITY_RANK["error"]:
            found.append(fail("cs-suppressions", path, line,
                              "new .editorconfig suppression %s = %s for [%s]: fix the code instead" %
                              (key, sev, sec)))
        elif prev is not None and rank < prev[0]:
            found.append(fail("cs-suppressions", path, line,
                              ".editorconfig weakens %s from %s to %s for [%s]" % (key, prev[1], sev, sec)))
    for (sec, key), (prev_rank, prev_sev, _) in sorted(before.items()):
        if prev_rank == SEVERITY_RANK["error"] and (sec, key) not in after:
            found.append(fail("cs-suppressions", path, 0,
                              ".editorconfig removes error rule %s (%s) from [%s]" % (key, prev_sev, sec)))
    return found


def cs_line_suppression(path, line):
    """Reason an added line of a C# or MSBuild file is an analyzer suppression; None when clean."""
    if path.endswith(".cs"):
        if PRAGMA_DISABLE.search(line):
            return "#pragma warning disable is forbidden: fix the code instead"
        if SUPPRESS_ATTR.search(CS_COMMENT.sub("", line)):
            return "[SuppressMessage] is forbidden: fix the code instead"
        return None
    m = PROJECT_SUPPRESS.search(line)
    if m:
        return "project analyzer suppression (%s) is forbidden: fix the code instead" % m.group(0).strip()
    return None


def suppressions_base(repo, base):
    """Effective baseline for cs-suppressions: base, floored at cs_suppressions_since from tools/check.toml."""
    since = check_config(repo).get("cs_suppressions_since", "")
    if since and git(repo, "merge-base", "--is-ancestor", since, "HEAD", check=False).returncode == 0 \
            and git(repo, "merge-base", "--is-ancestor", base, since, check=False).returncode == 0:
        return since
    return base


def check_cs_suppressions(ctx):
    """No new or widened C# analyzer suppressions (.editorconfig, #pragma, SuppressMessage, project files)."""
    base = suppressions_base(ctx.repo, ctx.base)
    added = ctx.added if base == ctx.base else collect_added(ctx.repo, base)
    found = []
    for path in sorted(added):
        if not os.path.isfile(os.path.join(ctx.repo, path)):
            continue
        if os.path.basename(path) == ".editorconfig":
            base_text = git(ctx.repo, "show", "%s:%s" % (base, path), check=False).stdout
            now_text = ctx.text(path)
            found += editorconfig_findings(path, base_text, now_text)
            if path != ".editorconfig" and re.search(r"^\s*root\s*=\s*true\b", now_text, re.M | re.I):
                found.append(fail("cs-suppressions", path, 0,
                                  "nested .editorconfig sets root = true, bypassing the root analyzer config"))
        elif path.endswith((".cs", ".csproj", ".props", ".targets", ".ruleset")):
            lines = ctx.lines(path) or []
            for n in sorted(added[path]):
                problem = cs_line_suppression(path, lines[n - 1]) if n <= len(lines) else None
                if problem:
                    found.append(fail("cs-suppressions", path, n, problem))
    return found


def check_spa(ctx):
    """tsc -b, eslint and prettier --check in the SPA, when a file under ClientApp changed."""
    if not any(p.startswith(CLIENT + "/") for p in ctx.added):
        return [info("spa-types", "skipped: nothing under %s changed since BASE" % CLIENT)]
    client = os.path.join(ctx.repo, CLIENT)
    if not os.path.isdir(os.path.join(client, "node_modules")):
        return [fail("spa-types", CLIENT, 0, "node_modules is missing: run make bootstrap")]
    found = []
    for name, script in (("spa-types", "typecheck"), ("spa-lint", "lint"), ("spa-format", "ispretty")):
        proc = run_cmd(["npm", "run", "--silent", script], client)
        if proc.returncode != 0:
            lines = [x.strip() for x in (proc.stdout + proc.stderr).splitlines() if x.strip()]
            found += [fail(name, CLIENT, 0, line) for line in lines[:20]] or \
                [fail(name, CLIENT, 0, "npm run %s exited %d" % (script, proc.returncode))]
    return found


def changed_paths(repo, base):
    """Every path that differs from base in the working tree (deleted ones included) or is untracked."""
    names = git(repo, "diff", "--name-only", base).stdout.splitlines()
    names += git(repo, "ls-files", "--others", "--exclude-standard").stdout.splitlines()
    return sorted(set(names))


def visual_input(path):
    """True for a path whose change can move a pixel of the SPA: sources, the visual harness, the page, the build."""
    return (path.startswith((CLIENT + "/src/", CLIENT + "/visual/"))
            or path in (CLIENT + "/index.html", CLIENT + "/vite.config.ts")
            or re.fullmatch(re.escape(CLIENT) + r"/package[^/]*\.json", path) is not None)


def docker_findings(repo):
    """A FAIL naming Rancher Desktop when docker is missing or stopped; [] when it answers."""
    try:
        proc = run_cmd(["docker", "info"], repo, timeout=120)
    except (OSError, subprocess.TimeoutExpired):
        proc = None
    if proc is not None and proc.returncode == 0:
        return []
    return [fail("visual", "", 0, "docker is not running: start Rancher Desktop (make visual renders in a container)")]


def shot_lines(output):
    """The failing-test lines of a Playwright list reporter ('1) [project] > file > shot')."""
    return [line.strip() for line in output.splitlines() if re.match(r"\s*\d+\) ", line)]


def check_visual(repo, base, always=False):
    """make visual under the visual lock when the SPA or its baselines changed since base (always: the batch gate).
    Never make visual-accept: a gate compares, it does not take new baselines."""
    if not always and not any(visual_input(p) for p in changed_paths(repo, base)):
        return [info("visual", "skipped: no SPA change since BASE")]
    problem = docker_findings(repo)
    if problem:
        return problem
    started = time.monotonic()
    proc = run_cmd(["bash", "tools/resource-lock.sh", "visual", "run", "make-visual", "make", "visual"], repo,
                   env=dict(os.environ, NO_COLOR="1"))
    seconds = time.monotonic() - started
    if proc.returncode == 0:
        return [info("visual", "make visual: every shot matches its baseline (%d s)" % seconds)]
    report = os.path.join(work_dir(repo, "visual"), "report", "index.html")
    output = proc.stdout + proc.stderr
    return [fail("visual", "", 0, "make visual exited %d: the SPA differs from its baselines (report: %s, make "
                                  "visual-report opens it; an intended change is make visual-accept in its own commit)"
                 % (proc.returncode, report))] + \
        [fail("visual", "", 0, line) for line in (shot_lines(output)[:20] or output_tail(output, 10))]


def listed_baselines(report_text):
    """The PNG names the '## Visual baselines' section of a report lists: the first PNG of each entry line; one named
    only in a reason (on the entry line or an indented continuation line) does not count."""
    found = VISUAL_SECTION.search(report_text)
    lines = [line for line in found.group(1).splitlines() if not line[:1].isspace()] if found else []
    return [m.group(0) for m in (PNG_NAME.search(line) for line in lines) if m]


def _baseline_pngs(repo, base):
    """Baseline PNG paths that changed since base."""
    return [p for p in changed_paths(repo, base) if p.startswith(BASELINES) and p.endswith(".png")]


def baseline_findings(repo, base, reports, listed_base=None):
    """Findings for the changed baseline PNGs against the PNGs the given reports list under '## Visual baselines'."""
    changed = _baseline_pngs(repo, base)
    allowed = changed if not listed_base or listed_base == base else sorted(
        set(changed) | set(_baseline_pngs(repo, listed_base)))
    listed = sorted({name for text in reports for name in listed_baselines(text)})
    found = [fail("visual-baselines", p, 0, "changed since BASE but the report's '## Visual baselines' section does "
                                           "not list it with a reason")
             for p in changed if not any(p == name or p.endswith("/" + name) for name in listed)]
    return found + [fail("visual-baselines", "", 0, "the report lists %s under '## Visual baselines', but it did not "
                                                    "change since BASE" % name)
                    for name in listed if not any(p == name or p.endswith("/" + name) for p in allowed)]


def unit_start_commit(repo, ids, base=None):
    """Commit sha for an exact 'task(<unit>): started' subject (ancestor of base when given), or None."""
    if not ids:
        return None
    subject = "task(%s): started" % ",".join(ids)
    out = git(repo, "log", "--format=%H%x00%s", "--fixed-strings", "--grep=" + subject, check=False).stdout
    for line in out.splitlines():
        sha, _, text = line.partition("\x00")
        if text != subject:
            continue
        if base is None or git(repo, "merge-base", "--is-ancestor", sha, base, check=False).returncode == 0:
            return sha
    return None


def png_chunks(data):
    """(text of every tEXt/zTXt/iTXt chunk, True when an eXIf chunk is present), or None when data is no PNG."""
    if not data.startswith(PNG_SIGNATURE):
        return None
    texts, exif, at = [], False, len(PNG_SIGNATURE)
    while at + 8 <= len(data):
        size, kind = struct.unpack(">I4s", data[at:at + 8])
        body = data[at + 8:at + 8 + size]
        at += 12 + size
        if kind == b"eXIf":
            exif = True
        elif kind in (b"tEXt", b"zTXt", b"iTXt"):
            texts.append(png_text(kind, body))
    return texts, exif


def png_text(kind, body):
    """The keyword and text of one PNG text chunk ('<unreadable>' when its compressed text does not inflate)."""
    keyword, _, rest = body.partition(b"\0")
    try:
        if kind == b"zTXt":
            rest = zlib.decompress(rest[1:])
        elif kind == b"iTXt":
            compressed, rest = rest[:1] == b"\1", rest[2:].split(b"\0", 2)[-1]
            rest = zlib.decompress(rest) if compressed else rest
    except zlib.error:
        return "<unreadable>"
    return "%s %s" % (keyword.decode("latin-1"), rest.decode("utf-8", errors="replace"))


def is_image(path):
    """True for a raster image outside the synthetic visual baselines."""
    return path.lower().endswith((".png",) + RASTER_OTHER) and not path.startswith(BASELINES)


def image_findings(repo, paths, rules):
    """Personal-data findings for the added images among paths: PNG only, no Exif, name and text chunks clean."""
    found = []
    for path in [p for p in paths if is_image(p)]:
        data = read_bytes(os.path.join(repo, path))
        if data is None:
            continue
        chunks = None if path.lower().endswith(RASTER_OTHER) else png_chunks(data)
        if chunks is None:
            found.append(fail("images", path, 0, "not a PNG: save screenshots as PNG (the check reads PNG metadata)"))
            continue
        texts, exif = chunks
        if exif:
            found.append(fail("images", path, 0, "carries an Exif chunk (it can hold a place or a device): strip it"))
        found += [fail("images", path, 0, "the %s holds personal data (%s)" % (where, rule))
                  for where, rule in [("file name", text_problem(path, rules))]
                  + [("text chunk", text_problem(t, rules)) for t in texts] if rule]
    return found


def unnamed_image_findings(repo, base, falsifier_text):
    """An image added since base that no falsifier round names: nobody looked at its pixels for identifiers."""
    return [fail("images", p, 0, "no falsifier round names it: the falsifier opens every added image and checks it "
                                 "shows no identifier (a T0 task has no falsifier: retier it T1)")
            for p in changed_paths(repo, base)
            if is_image(p) and os.path.isfile(os.path.join(repo, p)) and os.path.basename(p) not in falsifier_text]


def check_tracked_logs(repo):
    """Gate and run logs under docs/features/ are gitignored (they carry home paths and stack traces); one tracked
    anyway (git add -f) FAILs, so a RED run's report never reaches git (DECISIONS.md #59)."""
    out = git(repo, "ls-files", "--cached", "--", ":(glob)docs/features/**/*.log").stdout.split("\n")
    return [fail("tracked-logs", path, 0, "tracked log: remove it from the index") for path in out if path]


def check_images(ctx):
    """Every image added since BASE (workflow folders included) against the image rules."""
    paths = [p for p in changed_paths(ctx.repo, ctx.base) if os.path.isfile(os.path.join(ctx.repo, p))]
    return image_findings(ctx.repo, paths, redact_rules(ctx.repo))


def _group_ids(repo, task_id):
    """The unit's task ids: the registry row's group when present, else [task_id]."""
    registry = load_registry(repo) or {}
    for row in registry.get("tasks") or []:
        if row.get("id") == task_id:
            return split_ids(row["group"]) if row.get("group") else [task_id]
    return [task_id]


def started_task_ids(repo):
    """The task this tree works on: the lane branch's unit, else the unit main is landing, else the scratch
    worktree's unit (none in another detached tree), else every in-progress task of the registry."""
    branch = git(repo, "rev-parse", "--abbrev-ref", "HEAD", check=False).stdout.strip()
    if re.fullmatch(r"lane/" + TASK_ID, branch):
        return _group_ids(repo, branch[len("lane/"):])
    landing = read_arg(repo, "landing")
    if landing:
        return split_ids(landing)
    if branch == "HEAD":
        match = SCRATCH_WORKTREE.match(os.path.basename(os.path.realpath(repo)))
        return _group_ids(repo, match.group(1)) if match else []
    registry = load_registry(repo) or {}
    return [t.get("id") for t in registry.get("tasks") or [] if t.get("status") == "in-progress"]


def check_visual_baselines(ctx):
    """Changed baselines are listed with a reason in the task report; INFO while no report exists yet (make end-task
    runs the same rule through check_report)."""
    root = workflow_root(ctx.repo)
    ids = started_task_ids(ctx.repo)
    reports = [read_text(os.path.join(root, "docs/features/reports/%s.md" % i)) for i in ids]
    reports = [text for text in reports if text.strip()]
    if reports:
        return baseline_findings(ctx.repo, ctx.base, reports, unit_start_commit(ctx.repo, ids, ctx.base))
    if _baseline_pngs(ctx.repo, ctx.base):
        return [info("visual-baselines", "baselines changed and the task has no report yet: it must list them under "
                                         "'## Visual baselines' (make end-task checks)")]
    return []


QUICK_CHECKS = (
    (("ruff",), check_ruff_repo, "ruff check ."),
    (("ruff-strict",), check_ruff_strict, "ruff check --config tools/ruff-strict.toml on the changed .py files"),
    (("noqa",), check_noqa, "scanning added lines for noqa comments"),
    (("arg-allow",), check_allow, "scanning added lines for arg-allow comments"),
    (("alias",), check_alias, "parsing changed tools for one-name aliases"),
    (("test-only",), check_test_only, "looking for new names that only tests use"),
    (("test-seam",), check_test_seams, "looking for new internal C# members and SPA exports only tests use"),
    (("dup-func",), check_dup_func, "comparing new or changed functions with every tool function"),
    (("getattr-default",), check_getattr_default, "parsing changed tools for getattr with a default"),
    (("markdown",), check_markdown, "scanning added lines of changed .md files"),
    (("history",), check_history, "git log BASE..HEAD: subjects and merges"),
    (("unscoped",), check_unscoped, "commits since BASE outside the unit's Scope, not set aside"),
    (("paths", "email", "redact"), check_content, "scanning added lines for personal data"),
    (("images",), check_images, "every image added since BASE against the image rules"),
    (("tracked-logs",), lambda ctx: check_tracked_logs(ctx.repo), "no workflow log is tracked by git"),
    (("samples",), check_samples, "every file under resources/samples/ against the personal-data rules"),
    (("agents-size",), check_agents_size, "size of AGENTS.md against the rule loaders' limit"),
    (("registry",), check_registry, "tools/arg.py check"),
    (("make-targets",), check_make_targets, "make targets named in Markdown against the Makefile"),
    (("dotnet-build",), check_dotnet_build, "dotnet build Autonomics.slnx (warnings are errors)"),
    (("cs-format",), check_cs_format, "dotnet format whitespace on the changed .cs files"),
    (("solution",), check_solution, "solution membership and central package rules"),
    (("cs-suppressions",), check_cs_suppressions,
     "scanning added C# and .editorconfig changes for analyzer suppressions"),
    (("spa-types", "spa-lint", "spa-format"), check_spa, "npm run typecheck, lint and ispretty in ClientApp"),
    (("visual-baselines",), check_visual_baselines, "changed baseline PNGs against the report's Visual baselines"),
    (("tests-fail-at-base",), lambda ctx: check_tests_fail_at_base(ctx),
     "new Python and C# tests against a BASE worktree"),
)


def venv_tools(repo):
    """(python, ruff) of the repo's .venv; a UsageError when it is missing."""
    python = os.path.join(repo, ".venv", "bin", "python")
    ruff = os.path.join(repo, ".venv", "bin", "ruff")
    for tool in (python, ruff):
        if not os.path.exists(tool):
            raise UsageError("%s does not exist: run 'make bootstrap' (the checks never fall back to system python)"
                             % os.path.relpath(tool, repo))
    return python, ruff


def run_quick(report, repo, base):
    """The quick level: every style, history and content check on the change since base; returns the Ctx."""
    python, ruff = venv_tools(repo)
    ctx = Ctx(repo, base, ruff=ruff, python=python)
    for names, func, doing in QUICK_CHECKS:
        report.run(names, func, ctx, doing=doing)
    return ctx


# ---------------------------------------------------------------- task level


def check_config(repo):
    """Parsed tools/check.toml dict (empty when the file does not exist)."""
    data = read_bytes(os.path.join(repo, PROFILE_FILE))
    return tomllib.loads(data.decode("utf-8")) if data else {}


def profile(repo):
    """The strictness profile of tools/check.toml: 'bootstrap' or 'full'."""
    value = check_config(repo).get("profile", "full")
    if value not in ("bootstrap", "full"):
        raise UsageError("%s: profile %r is not bootstrap or full" % (PROFILE_FILE, value))
    return value


def output_tail(output, count=20):
    """The last non-empty lines of a command's output."""
    return [line.strip() for line in output.splitlines() if line.strip()][-count:]


def check_command(name, cmd, cwd, summary):
    """Run a test command: INFO with the lines matching summary on success, FAIL with the output's tail otherwise."""
    proc = run_cmd(cmd, cwd, env=dict(os.environ, NO_COLOR="1", DOTNET_CLI_TELEMETRY_OPTOUT="1"))
    output = proc.stdout + proc.stderr
    if proc.returncode == 0:
        lines = [line.strip() for line in output.splitlines() if re.search(summary, line)]
        return [info(name, line) for line in lines[-6:]] or [info(name, "passed")]
    bad = [line.strip() for line in output.splitlines() if re.search(r"\b(failed|error|FAIL|ERROR)\b", line)]
    return [fail(name, "", 0, "exit code %d" % proc.returncode)] + \
        [fail(name, "", 0, line) for line in (bad[:20] or output_tail(output))]


def suite_findings(name, returncode, output):
    """Findings of one unittest run: any failure or error is red, there is no allowance for known failures."""
    ran = re.search(r"^Ran (\d+) tests?", output, re.MULTILINE)
    counts = re.search(r"^FAILED \((.*)\)", output, re.MULTILINE)
    bad = [line.strip() for line in output.splitlines() if re.match(r"^(FAIL|ERROR): ", line)]
    if returncode == 0 and ran and not counts:
        return [info(name, "%s tests" % ran.group(1))]
    head = "%s tests, %s" % (ran.group(1) if ran else "no", counts.group(1) if counts else "exit code %d" % returncode)
    found = [fail(name, "", 0, head)] + [fail(name, "", 0, line) for line in bad[:20]]
    if not ran:
        found.append(fail(name, "", 0, output.strip()[-300:]))
    return found


PY_SUITE_BLIND = ("src/", "docs/")  # tools/tests reads tools/, deploy/, the harness folders, root files; never these


BASE_CARRIERS = ("BASE", "MAKEFLAGS")  # make BASE=... exports both; MAKEFLAGS hands it to any nested make


def test_env(**extra):
    """The environment of a child Python test run: this one without the BASE carriers (the tests' temporary
    repositories have no such commit), plus extra."""
    env = {k: v for k, v in os.environ.items() if k not in BASE_CARRIERS}
    return dict(env, PYTHONDONTWRITEBYTECODE="1", **extra)


def check_python_suite(repo, python, base=None, always=True):
    """The Python tool tests (tools/tests); at the task level (always False) skipped when every path changed since
    base is under src/ or docs/, which the suite never reads (DECISIONS.md #66); the batch gate always runs it."""
    if not always and not [p for p in changed_paths(repo, base) if not p.startswith(PY_SUITE_BLIND)]:
        return [info("tests-py", "skipped: nothing outside src/ and docs/ changed since BASE")]
    proc = run_cmd([python, "-m", "unittest", "discover", "-s", "tools/tests"], repo,
                   env=test_env(NO_COLOR="1"))
    return suite_findings("tests-py", proc.returncode, proc.stdout + proc.stderr)


def tree_snapshot(repo):
    """git status --porcelain plus a content hash of every listed file (status alone misses edits); inert workflow
    files are left out, like in dirty_paths."""
    lines = []
    hashes = {}
    for line in git(repo, "status", "--porcelain", "-uall").stdout.splitlines():
        path = line[3:].split(" -> ")[-1].strip('"')
        if is_inert(path):
            continue
        lines.append(line)
        data = read_bytes(os.path.join(repo, path))
        if data is not None:
            hashes[path] = hashlib.sha1(data).hexdigest()
    return "\n".join(lines), hashes


def snapshot_findings(name, before, after, what):
    """Findings for two snapshots that should be equal."""
    if before == after:
        return []
    paths = sorted(set(before[1]) ^ set(after[1]) | {p for p in before[1] if before[1].get(p) != after[1].get(p)})
    return [fail(name, p, 0, "%s changed the tree" % what) for p in (paths or ["(status output differs)"])[:20]]


def work_dir(repo, folder):
    """/tmp/autonomics/<checkout>/<folder>, created (the main worktree's name, shared by its lanes)."""
    path = os.path.join(WORK_ROOT, os.path.basename(workflow_root(repo)), folder)
    os.makedirs(path, exist_ok=True)
    return path


@contextlib.contextmanager
def throwaway_worktree(repo, rev):
    """A temporary detached worktree of rev under /tmp/autonomics/<checkout>/worktrees, always removed afterwards."""
    path = tempfile.mkdtemp(prefix="wt-", dir=work_dir(repo, "worktrees"))
    try:
        git(repo, "worktree", "add", "--detach", path, rev)
        yield path
    finally:
        git(repo, "worktree", "remove", "--force", path, check=False)
        shutil.rmtree(path, ignore_errors=True)
        git(repo, "worktree", "prune", check=False)


def test_method_ids(tree, module):
    """{module.Class.method: def line} of the test methods in a parsed test file."""
    found = {}
    for cls in [n for n in ast.walk(tree) if isinstance(n, ast.ClassDef)] if tree is not None else []:
        for node in cls.body:
            if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef)) and node.name.startswith("test_"):
                found["%s.%s.%s" % (module, cls.name, node.name)] = node.lineno
    return found


def new_test_methods(ctx, path):
    """(module.Class.method, line) of the NEW test methods of a file: a def line the change added, for a test that
    did not exist at BASE. An edited or re-wrapped existing test may pass at BASE; a new one must not."""
    module = os.path.splitext(os.path.basename(path))[0]
    try:
        base_tree = ast.parse(git(ctx.repo, "show", "%s:%s" % (ctx.base, path)).stdout)
    except (GitError, SyntaxError, ValueError):
        base_tree = None
    existing = test_method_ids(base_tree, module)
    return [(tid, line) for tid, line in test_method_ids(ctx.tree(path), module).items()
            if line in ctx.added[path] and tid not in existing]


PASSES_AT_BASE = re.compile(r"(?:#|//)\s*passes-at-base:\s*\S")


def passes_at_base_waived(lines, line):
    """True when a test's def line or the line above carries a passes-at-base reason."""
    return any(PASSES_AT_BASE.search(lines[i]) for i in (line - 1, line - 2) if 0 <= i < len(lines))


def run_tests_at(python, root, ids):
    """Ids of the tests that pass when run in the tree at root (the venv Python, PYTHONPATH on that tree's
    tools/tests, so PyYAML imports and each test file imports that tree's tools)."""
    env = test_env(PYTHONPATH=os.path.join(root, "tools", "tests"))
    proc = run_cmd([python, "-c", TEST_RUNNER] + ids, root, env=env, timeout=600)
    for line in reversed(proc.stdout.splitlines()):
        if line.startswith("RESULT "):
            return set(json.loads(line[7:]))
    return set()


CS_TEST_ATTRIBUTE = re.compile(r"^\s*\[\s*(?:Fact|Theory)\b")
CS_NAMESPACE = re.compile(r"^\s*namespace\s+([\w.]+)")
CS_CLASS = re.compile(r"^\s*(?:(?:public|internal|private|protected|sealed|static|abstract|partial|file)\s+)*"
                      r"(?:class|record|struct)\s+(\w+)")
CS_METHOD = re.compile(r"(\w+)\s*(?:<[^>()]*>)?\s*\(")
CS_STRING = re.compile(r'"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])\'')
CS_TEST_PROJECT = re.compile(r"^((?:[^/]+/)*?[^/]+\.(?:Tests|ComponentTests))/")
DOTNET_STEP_TIMEOUT = 1800
DOTNET_ENV = {"NO_COLOR": "1", "DOTNET_CLI_TELEMETRY_OPTOUT": "1"}


def cs_attribute_end(lines, index):
    """Index of the last line of the C# attribute list that starts on lines[index]: where its brackets balance."""
    depth = 0
    for i in range(index, len(lines)):
        text = CS_STRING.sub('""', lines[i])
        depth += text.count("[") - text.count("]")
        if depth <= 0:
            return i
    return len(lines) - 1


def cs_declaration(lines, index):
    """Index of the method declaration of the test attribute on lines[index]: blank lines, comments and any number of
    further (multi-line) attribute lists are skipped."""
    decl = cs_attribute_end(lines, index) + 1
    while decl < len(lines) and (not lines[decl].strip() or lines[decl].lstrip().startswith(("//", "["))):
        decl = cs_attribute_end(lines, decl) + 1 if lines[decl].lstrip().startswith("[") else decl + 1
    return decl


def cs_test_methods(lines):
    """{Namespace.Class.Method: (attribute line, first attribute line, declaration line)} of the [Fact] and [Theory]
    methods of a C# file (lines 1-based; file-scoped or block namespace, one class level)."""
    found = {}
    namespace = cls = ""
    index = 0
    while index < len(lines):
        space, klass = CS_NAMESPACE.match(lines[index]), CS_CLASS.match(lines[index])
        namespace = space.group(1) if space else namespace
        cls = klass.group(1) if klass else cls
        if not CS_TEST_ATTRIBUTE.match(lines[index]):
            index += 1
            continue
        decl = cs_declaration(lines, index)
        method = CS_METHOD.search(lines[decl]) if decl < len(lines) else None
        first = index
        while first > 0 and lines[first - 1].lstrip().startswith("["):
            first -= 1
        if method:
            name = ".".join(part for part in (namespace, cls, method.group(1)) if part)
            found[name] = (index + 1, first + 1, decl + 1)
        index = max(decl, index + 1)
    return found


def new_cs_methods(ctx, path):
    """(Namespace.Class.Method, attribute line, first attribute line, declaration line) of the NEW C# tests of a
    file: an attribute or declaration line the change added (a rename adds one), for a method absent at BASE."""
    existing = cs_test_methods(git(ctx.repo, "show", "%s:%s" % (ctx.base, path), check=False).stdout.splitlines())
    return [(tid, *where) for tid, where in cs_test_methods(ctx.lines(path)).items()
            if ctx.added[path] & set(range(where[1], where[2] + 1)) and tid not in existing]


def new_cs_tests(ctx):
    """{test project dir: {path: new C# tests}} of the changed *.Tests and *.ComponentTests projects (EndToEndTests
    need the deployed app and are left out)."""
    found = {}
    for path in ctx.changed(lambda p: p.endswith(".cs")):
        match = CS_TEST_PROJECT.match(path)
        methods = new_cs_methods(ctx, path) if match else []
        if methods:
            found.setdefault(match.group(1), {})[path] = methods
    return found


def cs_waived(lines, first, decl):
    """True when a C# test carries a passes-at-base reason on the line above its attributes or as the first line of
    its body (after the declaration, blank lines and a lone brace are skipped; an expression body has no such line)."""
    if passes_at_base_waived(lines, first):
        return True
    if "=>" in lines[decl - 1]:
        return False
    body = [text for text in lines[decl:] if text.strip() not in ("", "{")]
    return bool(body) and PASSES_AT_BASE.search(body[0]) is not None


def xunit_passes(report):
    """{Namespace.Class.Method: True when every case passed or was skipped} of an xunit v3 report. A skip tests
    nothing, so it counts as a pass; a method with no <test> element is absent."""
    outcome = {}
    for test in ET.parse(report).getroot().iter("test"):
        tid = "%s.%s" % (test.get("type"), test.get("method"))
        outcome[tid] = outcome.get(tid, True) and test.get("result") in ("Pass", "Skip")
    return outcome


def dotnet_step(args, cwd):
    """A dotnet command's CompletedProcess; None when it ran out of time."""
    try:
        return run_cmd(["dotnet"] + args, cwd, env=dict(os.environ, **DOTNET_ENV), timeout=DOTNET_STEP_TIMEOUT)
    except subprocess.TimeoutExpired:
        return None


def cs_base_outcome(root, project, ids, where="BASE"):
    """(outcome, findings) of one test project at BASE: {id: passed} from its xunit report, or None when the project
    does not compile there (then every new test of it counts as failing, an INFO). A restore error, a build that fails
    without a compile error, a timeout or a missing report is a FAIL of the check, never read as a red test."""
    name = os.path.basename(project)
    csproj = os.path.join(root, project, name + ".csproj")
    if not os.path.isfile(csproj):
        return None, [info("tests-fail-at-base", "%s does not exist at %s: its new tests count as failing there" %
                           (name, where))]
    restore = dotnet_step(["restore", csproj, "-nologo", "-v:q", "-p:SkipClientApp=true"], root)
    if restore is None or restore.returncode != 0:
        why = "timeout" if restore is None else " | ".join(output_tail(restore.stdout + restore.stderr, 3))
        return None, [fail("tests-fail-at-base", project, 0, "dotnet restore failed at %s: %s" % (where, why))]
    build = dotnet_step(["build", csproj, "--no-restore", "-nologo", "-v:q", "-clp:NoSummary",
                         "-p:SkipClientApp=true"], root)
    text = "" if build is None else build.stdout + build.stderr
    if build is None or (build.returncode != 0 and not re.search(r"error CS\d+", text)):
        return None, [fail("tests-fail-at-base", project, 0, "dotnet build failed at %s without a compile error: %s" %
                           (where, "timeout" if build is None else " | ".join(output_tail(text, 3))))]
    if build.returncode != 0:
        return None, [info("tests-fail-at-base", "%s does not compile at %s: its %d new tests count as failing "
                           "there" % (name, where, len(ids)))]
    results = os.path.join(root, ".cs-base-results", name)  # inside the throwaway worktree: lanes never share it
    args = ["test", "--project", os.path.join(root, project), "--no-build", "--report-xunit", "--report-xunit-filename",
            "report.xml", "--results-directory", results] + [arg for tid in ids for arg in ("--filter-method", tid)]
    run = dotnet_step(args, root)
    report = os.path.join(results, "report.xml")
    try:
        return xunit_passes(report), []
    except (OSError, ET.ParseError):
        why = "timeout" if run is None else "dotnet test exit %d: %s" % (
            run.returncode, " | ".join(output_tail(run.stdout + run.stderr, 3)))
        return None, [fail("tests-fail-at-base", project, 0, "no readable xunit report at %s (%s)" % (where, why))]


def cs_at_base(ctx, root, projects, where="BASE"):
    """Findings for the new C# tests: those that pass at BASE (a Theory only when every case does) and are not waived
    FAIL at their attribute line; one with no entry in the BASE report is a FAIL too (a parser or filter bug)."""
    found = []
    failing = waived = 0
    for project, files in projects.items():
        copy_to_base(ctx, root, ctx.changed(lambda p, prefix=project + "/": p.startswith(prefix)))
        entries = [(path, test) for path, tests in files.items() for test in tests]
        outcome, notes = cs_base_outcome(root, project, [test[0] for _, test in entries], where)
        found += notes
        for path, (tid, line, first, decl) in entries:
            if outcome is None or outcome.get(tid) is False:
                failing += 1
            elif tid not in outcome:
                found.append(fail("tests-fail-at-base", path, line, "%s has no entry in the %s test report "
                                  "(parser or filter bug)" % (tid, where)))
            elif cs_waived(ctx.lines(path), first, decl):
                waived += 1
            else:
                found.append(fail("tests-fail-at-base", path, line, passes_message(tid, where, "//")))
    if any(f[1] == "FAIL" for f in found):
        return found
    return found + [info("tests-fail-at-base", "%d new C# tests fail at %s, %d waived (passes-at-base)" %
                         (failing, where, waived))]


def copy_to_base(ctx, root, paths):
    """Copy working-tree files into the BASE worktree at the same paths."""
    for path in paths:
        target = os.path.join(root, path)
        os.makedirs(os.path.dirname(target), exist_ok=True)
        shutil.copyfile(os.path.join(ctx.repo, path), target)


def passes_message(test, where, marker):
    """The FAIL text for a new test that passes at BASE, or at the batch base for a test-only change."""
    if where == "BASE":
        return "%s passes at BASE: it does not test the change (or add '%s passes-at-base: reason')" % (test, marker)
    return ("%s passes at %s, so make check-batch will fail it: a lock of existing behaviour carries "
            "'%s passes-at-base: <what it locks>'" % (test, where, marker))


def python_at_base(ctx, root, tests, where="BASE"):
    """Findings for the new Python tests ({path: [(id, line)]}), run in the BASE worktree at root."""
    copy_to_base(ctx, root, tests)
    passed = run_tests_at(ctx.python, root, [test for methods in tests.values() for test, _ in methods])
    found = []
    waived = 0
    for path, methods in tests.items():
        for test, line in [(t, n) for t, n in methods if t in passed]:
            if passes_at_base_waived(ctx.lines(path), line):
                waived += 1
            else:
                found.append(fail("tests-fail-at-base", path, line, passes_message(test, where, "#")))
    count = sum(len(methods) for methods in tests.values())
    return found or [info("tests-fail-at-base", "%d new Python tests fail at %s, %d waived (passes-at-base)" %
                          (count - waived, where, waived))]


def check_tests_fail_at_base(ctx, python=True, cs=True):
    """Every new Python and C# test must fail at BASE; one that passes there tests nothing of the change. A test-only
    change (every changed path a test or a workflow file) cannot be judged at BASE (BASE with the changed tests copied
    in is HEAD), so it is judged at the open batch's base, as make check-batch will judge it (DECISIONS.md #42); with
    no batch open it is an INFO and the falsifier's experiment is its evidence (DECISIONS.md #31). make check judges
    both, so the implementer sees a test that needs a waiver before the falsifier's round (DECISIONS.md #39, #47)."""
    python_tests = {}
    if python:
        files = ctx.changed(lambda p: p.startswith("tools/tests/") and p.endswith(".py"))
        python_tests = {path: new_test_methods(ctx, path) for path in files}
        python_tests = {path: methods for path, methods in python_tests.items() if methods}
    cs_tests = new_cs_tests(ctx) if cs else {}
    python_count = sum(len(methods) for methods in python_tests.values())
    cs_count = sum(len(tests) for files in cs_tests.values() for tests in files.values())
    if not python_count and not cs_count:
        return [info("tests-fail-at-base", "no new %s tests" % " or ".join(
            name for name, on in (("Python", python), ("C#", cs)) if on))]
    if all(is_test_path(p) or is_inert(p) for p in changed_paths(ctx.repo, ctx.base)):
        batch = open_batch_base(ctx.repo, ctx.base)
        if batch:
            return tests_at_batch_base(ctx, batch, python_tests, cs_tests)
        return [info("tests-fail-at-base", "test-only change, %d new Python tests, %d new C# tests: red at BASE cannot "
                     "apply (BASE with the changed tests is HEAD) and no batch base is open; the falsifier's "
                     "experiment is the evidence" % (python_count, cs_count))]
    with throwaway_worktree(ctx.repo, ctx.base) as root:
        return (python_at_base(ctx, root, python_tests) if python_count else []) + \
            (cs_at_base(ctx, root, cs_tests) if cs_count else [])


def open_batch_base(repo, base):
    """The open batch's base (the main worktree's batch-base marker) when it is an ancestor of HEAD and not BASE
    itself, else None: at make check-batch BASE is the batch base, and an all-test-only batch stays unjudged."""
    stored = read_arg(workflow_root(repo), "batch-base")
    sha = stored and git(repo, "rev-parse", "--verify", "--quiet", stored + "^{commit}", check=False).stdout.strip()
    if not sha or sha == git(repo, "rev-parse", base).stdout.strip():
        return None
    return sha if git(repo, "merge-base", "--is-ancestor", sha, "HEAD", check=False).returncode == 0 else None


def tests_at_batch_base(ctx, batch, python_tests, cs_tests):
    """A test-only change's new tests judged as make check-batch will judge them: in a worktree at the batch base,
    with every test file changed since then copied in; a pass there FAILs now instead of at the batch gate, where it
    costs a fix row (M3.13, M2.31; DECISIONS.md #42). The tests judged are the ones new since BASE; the files copied
    are those check-batch copies."""
    wide = Ctx(ctx.repo, batch, ruff=ctx.ruff, python=ctx.python)
    mine = {test for methods in python_tests.values() for test, _ in methods}
    python_wide = {path: new_test_methods(wide, path) for path in python_tests}
    python_wide = {path: [m for m in methods if m[0] in mine] for path, methods in python_wide.items()}
    python_wide = {path: methods for path, methods in python_wide.items() if methods}
    mine_cs = {test[0] for files in cs_tests.values() for tests in files.values() for test in tests}
    cs_wide = {}
    for project, files in (new_cs_tests(wide) if mine_cs else {}).items():
        for path, tests in files.items():
            kept = [test for test in tests if test[0] in mine_cs]
            if kept:
                cs_wide.setdefault(project, {})[path] = kept
    where = "the batch base %s" % batch[:8]
    note = info("tests-fail-at-base", "test-only change: its new tests are judged at %s, as make check-batch will "
                "judge them" % where)
    with throwaway_worktree(ctx.repo, batch) as root:
        copy_to_base(wide, root, [path for path in wide.changed(lambda p: p.startswith("tools/tests/") and
                                                                 p.endswith(".py")) if new_test_methods(wide, path)])
        return [note] + (python_at_base(wide, root, python_wide, where) if python_wide else []) + \
            (cs_at_base(wide, root, cs_wide, where) if cs_wide else [])


def is_test_path(path):
    """True for a test file: a *.Tests / *.ComponentTests / *.EndToEndTests project, tools/tests, or a SPA test."""
    return bool(re.search(r"\.(Tests|ComponentTests|EndToEndTests)/", path)) or path.startswith("tools/tests/") or \
        bool(re.search(r"\.test\.tsx?$", path))


def comment_lines(lines, python):
    """1-based numbers of the lines that are blank or only a comment: `#` in Python (a docstring is code), `//`, `///`
    and `/* */` blocks (also across lines) in C# and TypeScript."""
    found = set()
    in_block = False
    for number, text in enumerate(lines, 1):
        if python:
            code = text.strip() != "" and not text.lstrip().startswith("#")
        else:
            code, i = False, 0
            while i < len(text) and not code:
                end = text.find("*/", i) if in_block else -1
                if in_block:
                    in_block, i = end < 0, len(text) if end < 0 else end + 2
                elif text.startswith("//", i):
                    break
                elif text.startswith("/*", i):
                    in_block, i = True, i + 2
                else:
                    code, i = not text[i].isspace(), i + 1
        if not code:
            found.add(number)
    return found


def has_code_change(ctx, path):
    """True when a changed file adds a line that is not blank or a comment (a file that cannot be read counts)."""
    lines = ctx.lines(path)
    return lines is None or bool(ctx.added[path] - comment_lines(lines, path.endswith(".py")))


def check_tests_changed(ctx, level):
    """Code changed (C#, Python tools, SPA sources) but no test did: INFO in bootstrap, FAIL in full. A file whose added
    lines are all blank or comments is not code (a comment edit needs no test)."""
    code = [p for p in ctx.added if p.endswith((".cs", ".py", ".ts", ".tsx")) and not is_test_path(p)
            and has_code_change(ctx, p)]
    if not code or any(is_test_path(p) for p in ctx.added):
        return []
    message = "%d code files changed (%s) and no test did" % (len(code), ", ".join(sorted(code)[:3]))
    return [info("tests-changed", message + " (profile bootstrap)")] if level == "bootstrap" else \
        [fail("tests-changed", "", 0, message)]


def run_task(report, repo, base, visual_always=False):
    """The task level; returns the Ctx, or None when quick is red. make visual runs when the SPA changed and tests-py
    when something outside src/ and docs/ did (both always in the batch)."""
    ctx = run_quick(report, repo, base)
    if report.failures():
        return None
    level = profile(repo)
    before = tree_snapshot(repo)
    report.run(["cs-format-full"], check_command, "cs-format-full",
               ["dotnet", "format", SOLUTION, "--verify-no-changes"], repo, r"(?!)",
               doing="dotnet format Autonomics.slnx --verify-no-changes")
    report.run(["tests-cs"], check_command, "tests-cs", ["make", "test"], repo,
               r"(total|Total tests|Passed!|succeeded):?", doing="make test (C# unit and component tests)")
    report.run(["tests-py"], check_python_suite, repo, ctx.python, base, visual_always,
               doing="python -m unittest discover -s tools/tests (only when a path outside src/ and docs/ changed)")
    report.run(["tests-client"], check_command, "tests-client", ["npm", "test"], os.path.join(repo, CLIENT),
               r"^\s*(Tests|Test Files)\s", doing="vitest run")
    report.run(["visual"], check_visual, repo, base, visual_always,
               doing="make visual against the baselines (only when the SPA changed)")
    report.run(["tree-unchanged"], snapshot_findings, "tree-unchanged", before, tree_snapshot(repo), "the tests",
               doing="git status and file hashes against the start of the tests")
    report.run(["tests-changed"], check_tests_changed, ctx, level, doing="code changes against test changes")
    return ctx


def write_pass(report, repo, name):
    """Write a pass marker on a green run (not on a dirty tree), delete it on a red one; return the exit code."""
    if report.failures():
        remove_arg(repo, name)
    elif dirty_paths(repo):
        report.out.write("note: no %s written, the tree is dirty (commit, then run the check again)\n" % name)
    else:
        report.out.write("note: wrote %s\n" % write_arg(repo, name, head_sha(repo)))
    return report.finish()


# ---------------------------------------------------------------- batch level


def run_logged(cmd, repo, log_name):
    """Run a long command with its output in /tmp/autonomics/<checkout>/logs/<log_name>; (exit code, log path)."""
    log = os.path.join(work_dir(repo, "logs"), log_name)
    with open(log, "w", encoding="utf-8") as out:
        proc = subprocess.run(cmd, cwd=repo, stdout=out, stderr=subprocess.STDOUT, check=False)
    return proc.returncode, log


E2E_MARKER = "Running end-to-end tests in-cluster"


def e2e_summary(text):
    """(total, failed) of the in-cluster e2e run in a deploy.log, or None. Only lines after the e2e marker count:
    deploy.sh runs the unit and component tests first and their summary is in the same log."""
    _, marker, after = text.rpartition(E2E_MARKER)
    if not marker:
        return None
    counts = {}
    for line in after.splitlines():
        found = re.match(r"\[autonomics-e2e\]\s+(total|failed):\s*(\d+)\s*$", line)
        if found:
            counts[found.group(1)] = int(found.group(2))
    return (counts["total"], counts.get("failed", 0)) if "total" in counts else None


def check_deploy(repo):
    """make deploy on Rancher Desktop: images, unit and component tests, migrations, rollout, in-cluster e2e."""
    code, log = run_logged(["make", "deploy"], repo, "deploy.log")
    with open(log, encoding="utf-8", errors="replace") as f:
        text = f.read()
    if code != 0:
        return [fail("deploy", "", 0, "make deploy exited %d (log: %s)" % (code, log))] + \
            [fail("deploy", "", 0, line) for line in output_tail(text, 15)]
    summary = e2e_summary(text)
    if summary is None or summary[0] == 0:
        reason = "no end-to-end summary after the verify step" if summary is None else "the e2e suite ran 0 tests"
        return [fail("deploy", "", 0, "%s (log: %s)" % (reason, log))]
    sync = [line.strip() for line in text.splitlines() if re.match(r"ok\s+sync run \d+ succeeded", line)]
    return [info("deploy", "make deploy passed: end-to-end %d tests, %d failed (log: %s)" % (*summary, log))] + \
        [info("deploy", line) for line in sync]


def check_smoke(repo):
    """The smoke requests through Traefik and TLS from the host."""
    proc = run_cmd(["bash", "deploy/scripts/smoke.sh", SMOKE_URL], repo)
    lines = [line for line in proc.stdout.splitlines() if line.strip()]
    found = [fail("smoke", "", 0, line) for line in lines if line.startswith("FAIL")]
    if proc.returncode != 0 and not found:
        found.append(fail("smoke", "", 0, "smoke.sh exited %d: %s" % (proc.returncode, proc.stderr.strip()[-200:])))
    return found or [info("smoke", "%d requests answered as expected" % len(lines))]


def run_batch(report, repo, base):
    """The batch level: task from the batch base, then the local deploy and the smoke requests."""
    if run_task(report, repo, base, visual_always=True) is None or report.failures():
        return
    report.run(["deploy"], check_deploy, repo, doing="make deploy to Rancher Desktop (about 10 minutes)")
    if not report.failures():
        report.run(["smoke"], check_smoke, repo, doing="smoke.sh %s" % SMOKE_URL)


# ---------------------------------------------------------------- stamp, report, deploy gate


def read_text(path):
    """Text of a file; '' when it does not exist."""
    data = read_bytes(path)
    return "" if data is None else data.decode("utf-8", errors="replace")


def cmd_subject(path):
    """`check.py subject <file>` for the commit-msg hook (DECISIONS 78): 0 when the message's first line matches
    SUBJECT, else 1 with one stderr line (check_history's wording). SUBJECT and AREAS only, no second regex."""
    subject = read_text(path).split("\n", 1)[0]
    if SUBJECT.match(subject):
        return 0
    sys.stderr.write("subject %r is not 'area: text' (areas: %s)\n" % (subject, " ".join(AREAS)))
    return 1


def load_registry(repo):
    """The registry (in the main worktree) as a dict, or None when it does not exist."""
    path = os.path.join(workflow_root(repo), REGISTRY)
    return yaml.safe_load(read_text(path)) or {} if os.path.isfile(path) else None


def split_ids(value):
    """Task ids from 'M1.7' or 'M1.7,M1.8'."""
    ids = [part.strip() for part in (value or "").split(",") if part.strip()]
    if not ids or any(not re.fullmatch(TASK_ID, i) for i in ids):
        raise UsageError("task id(s) %r: use M<m>.<n>, or a comma-separated group" % value)
    return ids


def task_rows(repo, ids):
    """The registry rows of the ids (a UsageError when the registry or a row is missing)."""
    reg = load_registry(repo)
    if reg is None:
        raise UsageError("%s does not exist" % REGISTRY)
    rows = {t.get("id"): t for t in reg.get("tasks") or []}
    missing = [i for i in ids if i not in rows]
    if missing:
        raise UsageError("no task %s in %s" % (", ".join(missing), REGISTRY))
    return [rows[i] for i in ids]


def group_tier(rows):
    """The highest tier of a task or group."""
    return max((r.get("tier") or "T2" for r in rows), key=TIERS.index)


def run_dir(ids):
    """The run dir of a task or group (a group uses its first id)."""
    return "docs/features/runs/%s" % ids[0]


def newest_round(text):
    """(round number, its text) of the last '## Round <n>' section of falsifier.md; (0, '') when there is none."""
    rounds = list(ROUND.finditer(text))
    if not rounds:
        return 0, ""
    return int(rounds[-1].group(1)), text[rounds[-1].start():]


def experiment_paragraph(section):
    """The text after '**Experiment:**' in a falsifier round, up to a blank line, heading or next field."""
    m = EXPERIMENT_PARAGRAPH.search(section)
    return normalise_space(m.group(1)) if m else ""


def report_experiment(body):
    """The report's '> **Experiment:**' blockquote (its '>' lines up to the next '> **Field:**'), without the
    prefixes and the outer *"..."* pair; None when the report has no such line."""
    taken = None
    for line in body.splitlines():
        if taken is None:
            m = REPORT_EXPERIMENT.match(line)
            if m:
                taken = [m.group(1)]
        elif line.startswith(">") and not REPORT_FIELD.match(line):
            taken.append(line[1:])
        else:
            break
    if taken is None:
        return None
    text = normalise_space(" ".join(taken))
    for opening, closing in (('*"', '"*'), ("*“", "”*")):
        if text.startswith(opening) and text.endswith(closing) and len(text) >= 4:
            return text[2:-2].strip()
    return text


def experiment_findings(path, body, falsifier_text):
    """For T1/T2: the report's Experiment is the newest round's whole Experiment paragraph."""
    quoted = report_experiment(body)
    if quoted is None:
        return [fail("report", path, 0, "the report has no '> **Experiment:**' line")]
    number, section = newest_round(falsifier_text)
    if quoted != experiment_paragraph(section):
        return [fail("report", path, 0, "the report's Experiment is not round %d's Experiment paragraph in "
                                        "falsifier.md (copy it whole)" % number)]
    return []


def subsection(section, title):
    """The text under `### <title>` in a falsifier round, up to the next heading; None when it is missing."""
    m = re.search(r"^### %s[ \t]*$" % re.escape(title), section, re.MULTILINE)
    if not m:
        return None
    end = re.search(r"^#{2,3} ", section[m.end():], re.MULTILINE)
    return section[m.end():m.end() + end.start() if end else len(section)]


def started_since(rows, since):
    """True when the unit's tasks started at or after since, an ISO time (a row with no startedAt has not started yet:
    it will start under the rule)."""
    cutoff = datetime.datetime.fromisoformat(since)
    for row in rows:
        started = row.get("startedAt")
        if started and datetime.datetime.fromisoformat(str(started)) < cutoff:
            return False
    return bool(rows)


def experiments_problems(number, section, rows):
    """The newest round's `### Experiments` table: rows `| E<n> | change | target | result |` with a known target and
    result; an escaped in-scope experiment, or a finding, under a round with no NO-GO; a fix with no bug-class row."""
    table = subsection(section, "Experiments")
    if table is None:
        return ["round %d has no '### Experiments' table (| E<n> | what I changed or ran | target | result |)" % number]
    entries = [(m.group(1), [c.strip() for c in m.group(2).split("|")]) for m in EXPERIMENT_ROW.finditer(table)]
    if not entries:
        return ["round %d: the Experiments table has no `| E<n> |` row" % number]
    no_go = any(value == "NO-GO" for _, _, value in VERDICT.findall(section))
    problems = []
    for name, cells in entries:
        target, result = (cells[-2], cells[-1]) if len(cells) >= 3 else ("", "")
        target_l, result_l = target.lower().strip("`*"), result.lower().strip("`*")
        scope = next((t for t in IN_SCOPE_TARGETS + (OUTSIDE_TARGET,) if target_l.startswith(t)), None)
        outcome = next((r for r in RESULTS if result_l.startswith(r)), None)
        if scope is None:
            problems.append("round %d: %s's target starts with none of %s" % (
                number, name, ", ".join(IN_SCOPE_TARGETS + (OUTSIDE_TARGET,))))
        if outcome is None:
            problems.append("round %d: %s's result starts with none of %s" % (number, name, ", ".join(RESULTS)))
        if outcome == "escaped" and scope in IN_SCOPE_TARGETS and not no_go:
            problems.append("round %d: %s escaped on its %s and the round says GO: an escaped experiment on the "
                            "task's own claim is a NO-GO (class tests or work)" % (number, name, scope))
    findings = subsection(section, "Findings")
    if not no_go and findings is not None and findings.strip().lower().rstrip(".") not in ("", "none"):
        problems.append("round %d says GO with Findings: a finding is a NO-GO; style goes under Observations, a "
                        "defect in older code under Outside the change" % number)
    if any(r.get("kind") == "fix" for r in rows) and not any(
            cells[-2].lower().strip("`*").startswith("bug class") for _, cells in entries if len(cells) >= 3):
        problems.append("round %d: a fix needs a `bug class` experiment (the other paths into the defect it fixes)"
                        % number)
    return problems


def verdict_problems(text, tier, ids, rows=()):
    """What the newest falsifier round lacks for a stamp: CODE: GO for T2, TASK: GO (per item for a group), and for
    tasks started under the rule, a clean Experiments table."""
    number, section = newest_round(text)
    if not number:
        return ["falsifier.md has no '## Round <n>' section"]
    verdicts = VERDICT.findall(section)
    problems = []
    if tier == "T2" and not any(kind == "CODE" and value == "GO" for kind, _, value in verdicts):
        problems.append("round %d has no '**CODE:** GO' line (tier T2)" % number)
    tasks = [(item, value) for kind, item, value in verdicts if kind == "TASK"]
    if not tasks:
        problems.append("round %d has no '**TASK:**' line" % number)
    problems += ["round %d: TASK%s is %s" % (number, " (%s)" % item if item else "", value)
                 for item, value in tasks if value != "GO"]
    if len(ids) > 1:
        named = {item for item, _ in tasks}
        problems += ["round %d has no '**TASK (%s):**' line" % (number, i) for i in ids if i not in named]
    if not EXPERIMENT.search(section):
        problems.append("round %d has no '**Experiment:**' line" % number)
    if started_since(rows, EXPERIMENTS_FROM):
        problems += experiments_problems(number, section, rows)
    if started_since(rows, REVIEW_RULES_FROM):
        problems += round_rule_problems(number, section)
    return problems


def experiment_cells(section):
    """(name, change, target, result) of each `| E<n> |` row of a round's Experiments table."""
    table = subsection(section, "Experiments") or ""
    cells = [(m.group(1), [c.strip() for c in m.group(2).split("|")]) for m in EXPERIMENT_ROW.finditer(table)]
    return [(name, " | ".join(c[:-2]), c[-2], c[-1]) for name, c in cells if len(c) >= 3]


def round_rule_problems(number, section):
    """DECISIONS.md #64 on the newest round: each result is a bare `caught:`/`escaped:`/`equivalent:` and a caught
    one is a real red; Observations hold no experiment outcome or coverage gap; on a GO round every Done-when line
    is `met:`, or `pending:` for what runs after the GO (check-task, the report)."""
    problems = []
    for name, _, _, result in experiment_cells(section):
        plain = result.strip("`* ")
        if not RESULT_WORD.match(plain.lower()):
            problems.append("round %d: %s's result must open with `caught:`, `escaped:` or `equivalent:` (no "
                            "qualifier: a red that needs one is an escape)" % (number, name))
        elif plain.lower().startswith("caught") and EMPTY_RED.search(plain):
            problems.append("round %d: %s is `caught` by a run that tested nothing (%s): it is escaped"
                            % (number, name, EMPTY_RED.search(plain).group(0)))
    observations = subsection(section, "Observations") or ""
    for line in observations.splitlines():
        hit = COVERAGE_WORDS.search(line)
        if hit:
            problems.append("round %d: an Observation says `%s`: an experiment outcome or a coverage gap is a row of "
                            "the Experiments table (escaped = NO-GO), never an Observation" % (number, hit.group(0)))
    if any(value == "NO-GO" for _, _, value in VERDICT.findall(section)):
        return problems
    done_when = subsection(section, "Done-when") or ""
    for item in re.split(r"\n(?=- )", done_when.strip()):
        if not item.startswith("- "):
            continue
        status = DONE_WHEN_STATUS.search(item)
        word = status.group("status").strip().lower() if status else ""
        head = normalise_space(item)[:70]
        if word not in ("met", "pending"):
            problems.append("round %d says GO but a Done-when line is not `— met:`: %s" % (number, head))
        elif word == "pending" and not DONE_WHEN_LATER.search(item):
            problems.append("round %d: `pending:` is only for what runs after the GO (check-task, the report): %s"
                            % (number, head))
        elif EMPTY_RED.search(item):
            problems.append("round %d says GO on a Done-when line met %s: %s"
                            % (number, EMPTY_RED.search(item).group(0), head))
    return problems


def production_path(path):
    """True for a source file whose new branches the falsifier mutates: C#, TypeScript and Python under src/ or
    tools/, test projects, test files, the visual harness and fixtures left out."""
    return path.startswith(("src/", "tools/")) and path.endswith(CODE_EXTENSIONS) and not TEST_PATH.search(path)


def branch_lines(repo, base):
    """{path: [(line, text)]} of the branch lines (if, else, case, catch, when, ternary, ??, && and ||) a change
    adds to production code since base."""
    diff = git(repo, "diff", base, "HEAD", "--unified=0", "--no-color", "--no-renames", "--no-ext-diff",
               "--diff-filter=d").stdout
    aside = aside_added(repo, base)[0]  # a line only a commit set aside added is not the change's
    found = {}
    for path, numbers in parse_added(diff).items():
        if not production_path(path):
            continue
        lines = read_text(os.path.join(repo, path)).splitlines()
        hits = [(n, lines[n - 1].strip()) for n in sorted(numbers) if n <= len(lines)
                and not COMMENT_LINE.match(lines[n - 1]) and BRANCH_LINE.search(lines[n - 1].strip())
                and lines[n - 1].strip() not in aside.get(path, ())]
        if hits:
            found[path] = hits
    return found


def mutated_spans(text):
    """(file, first, last) of each file:line or file:a-b no wider than MUTATION_SPAN named in an Experiments row of
    any round with a caught or equivalent result: what a falsifier mutated."""
    spans = []
    for section in round_sections(text):
        for _, change, target, result in experiment_cells(section):
            if not result.strip("`* ").lower().startswith(("caught", "equivalent")):
                continue
            for m in FILE_LINE.finditer(change + " " + target):
                first = int(m.group(2))
                last = int(m.group(3) or first)
                if 0 <= last - first < MUTATION_SPAN:
                    spans.append((m.group(1), first, last))
    return spans


def coverage_problems(repo, base, text, rows):
    """DECISIONS.md #64, for the stamp and end-task: every branch line the change adds to production code is named by
    a narrow caught or equivalent experiment row of some round; every baseline PNG changed since base has a
    `### Baselines` row of some round, the last one `right:`."""
    if not started_since(rows, REVIEW_RULES_FROM):
        return []
    spans = mutated_spans(text)
    problems = []
    for path, hits in branch_lines(repo, base).items():
        for line, code in hits:
            if not any((path == f or path.endswith("/" + f)) and a <= line <= b for f, a, b in spans):
                problems.append("no experiment row mutates `%s:%d` (`%s`), a branch the change adds: one row naming "
                                "that line (at most %d lines wide), caught or equivalent" %
                                (path, line, code[:60], MUTATION_SPAN))
    judged = {}
    for m in BASELINE_ROW.finditer("\n".join(subsection(s, "Baselines") or "" for s in round_sections(text))):
        verdict = m.group(2).split("|")[-1].strip().strip("`* ").lower()
        judged[m.group(1).strip()] = verdict
    aside_only = aside_added(repo, base)[1]
    for png in [p for p in changed_paths(repo, base) if p.startswith(BASELINES) and p.endswith(".png")
                and p not in aside_only]:
        name = png[len(BASELINES):]
        verdict = next((v for k, v in judged.items() if k == png or k.endswith(name) or png.endswith("/" + k)), None)
        if verdict is None:
            problems.append("baseline %s changed and no round's `### Baselines` table judges it against the defect"
                            % name)
        elif not verdict.startswith(BASELINE_VERDICTS[0] + ":"):
            problems.append("baseline %s: the last judgement is not `right:` (%s)" % (name, verdict[:60]))
    return problems


def round_sections(text):
    """The text of every '## Round <n>' section, oldest first."""
    starts = [m.start() for m in ROUND.finditer(text)] + [len(text)]
    return [text[a:b] for a, b in zip(starts, starts[1:], strict=False)]


def check_verdict(repo, ids, name="verdict", base=None):
    """Findings for runs/<ID>/falsifier.md, read from the main worktree (a lane has no copy): the newest round's
    verdict lines, and the Markdown and personal-data rules make end-task applies to the whole file; with a base,
    also the branch and baseline coverage of the change since it."""
    path = os.path.join(run_dir(ids), "falsifier.md")
    lines = read_text(os.path.join(workflow_root(repo), path)).splitlines()
    numbers = range(1, len(lines) + 1)
    rows = task_rows(repo, ids)
    found = [fail(name, path, 0, p) for p in verdict_problems("\n".join(lines), group_tier(rows), ids, rows)]
    if base:
        found += [fail(name, path, 0, p) for p in coverage_problems(repo, base, "\n".join(lines), rows)]
    found += [fail(name, f[2], f[3], f[4]) for f in markdown_findings(path, lines, numbers)
              + content_findings(path, lines, numbers, redact_rules(repo)) if f[1] == "FAIL"]
    return found


def check_stamp(repo, ids):
    """Findings for a falsifier stamp of HEAD; writes falsifier-go (this worktree's) when there are none."""
    rows = task_rows(repo, ids)
    tier = group_tier(rows)
    if tier == "T0":
        return [fail("stamp", "", 0, "T0 tasks have no falsifier: nothing to stamp")]
    dirty = dirty_paths(repo)
    if dirty:
        return [fail("stamp", p, 0, "uncommitted: commit first, the stamp is for HEAD") for p in dirty[:10]]
    found = check_verdict(repo, ids, "stamp", resolve_base(repo)[0])
    if found:
        return found
    write_arg(repo, "falsifier-go", head_sha(repo))
    return [info("stamp", "falsifier-go recorded for %s (%s, %s)" % (head_sha(repo)[:8], ",".join(ids), tier))]


def normalise_space(text):
    """Whitespace-normalised text, for quote matching."""
    return " ".join(text.split())


def clash_place(path, scope):
    """Why a clash path counts, for the report: in the Scope, an implicitly shared file outside it, or no Scope."""
    if not scope:
        return ""
    if any(scope_covers(s, path) for s in scope):
        return ", inside the Scope"
    return ", an implicitly shared file"


def falsifier_findings(repo, ids):
    """For T1/T2: the falsifier-go stamp still describes the code, and the verdict file allows it."""
    found = []
    stamp = read_arg(repo, "falsifier-go")
    if not stamp:
        found.append(fail("report", "", 0, "no falsifier-go stamp: tools/check.py stamp --task %s" % ",".join(ids)))
    elif git(repo, "merge-base", "--is-ancestor", stamp, "HEAD", check=False).returncode != 0:
        found.append(fail("report", "", 0, "falsifier-go %s is not an ancestor of HEAD" % stamp[:8]))
    else:
        moved, scope = changed_since(repo, stamp, is_code), unit_scope(repo, ids)
        clash = scope_clash_paths(moved, scope) if scope else moved  # no Scope: every code change counts
        found += [fail("report", p, 0, "changed since the falsifier stamp (%s)%s: a new round is needed"
                       % (stamp[:8], clash_place(p, scope))) for p in clash]
        carried = [p for p in moved if p not in clash]
        if carried:
            found.append(info("report", "the falsifier stamp %s carries over %d code file(s) changed outside the Scope "
                                        "of %s: %s" % (stamp[:8], len(carried), ",".join(ids), ", ".join(carried[:5]))))
    path = os.path.join(run_dir(ids), "falsifier.md")
    rows = task_rows(repo, ids)
    text = read_text(os.path.join(workflow_root(repo), path))
    found += [fail("report", path, 0, p) for p in verdict_problems(text, group_tier(rows), ids, rows)]
    found += [fail("report", path, 0, p) for p in coverage_problems(repo, resolve_base(repo)[0], text, rows)]
    return found


def quote_findings(report_path, body, evidence):
    """Quoted spans of a report that are not in the falsifier file."""
    found = []
    for pattern in QUOTES:
        for m in pattern.finditer(body):
            if normalise_space(m.group(1)) not in evidence:
                found.append(fail("report", report_path, body[:m.start()].count("\n") + 1,
                                  "quote not found in falsifier.md: %s" % m.group(1)[:60]))
    return found


def unlanded_commit_findings(repo, report_path, body):
    """Commit ids a report cites that HEAD's history lacks: a lane's pre-rebase commits after make land (M4.15). The
    falsifier quotes (blockquote lines and QUOTES spans) keep the lane's history verbatim and are not read; a token that
    is all digits or names no commit (an agent id, a pruned object) is not a commit id here."""
    found, seen = [], set()
    for number, line in enumerate(body.splitlines(), 1):
        if line.lstrip().startswith(">"):
            continue
        text = line
        for pattern in QUOTES:
            text = pattern.sub("", text)
        for token in re.findall(r"\b[0-9a-f]{7,40}\b", text):
            if token.isdigit() or token in seen:
                continue
            seen.add(token)
            proc = git(repo, "rev-parse", "--verify", "--quiet", token + "^{commit}", check=False)
            if proc.returncode != 0:
                continue
            if git(repo, "merge-base", "--is-ancestor", proc.stdout.strip(), "HEAD", check=False).returncode == 1:
                found.append(fail("report", report_path, number, "cites commit %s, which is not on HEAD's history (a "
                                  "lane's pre-rebase commit?): cite the landed one from git log" % token))
    return found


def rejection_findings(repo, ids):
    """Each id's falsifier NO-GO rounds (CODE and TASK in one round count once) against its recorded rejections."""
    text = read_text(os.path.join(workflow_root(repo), run_dir(ids), "falsifier.md"))
    sections = re.split(r"^## Round ", text, flags=re.MULTILINE)[1:]
    found = []
    for row in task_rows(repo, ids):
        task_id = row.get("id")
        nogo = sum(any(v == "NO-GO" and item in ("", task_id) for _, item, v in VERDICT.findall(section))
                   for section in sections)
        # plus the pre-reopen archive: falsifier.md survives a reopen, so its rounds must stay reconciled (M4.90)
        counts = dict(row.get("rejections") or {})
        for kind, count in (row.get("archivedRejections") or {}).items():
            counts[kind] = int(counts.get(kind, 0)) + int(count or 0)
        rejected = sum(int(n or 0) for n in counts.values())
        if nogo > rejected:
            found.append(fail("report", "", 0, "%s has %d NO-GO round(s) in falsifier.md but %d recorded rejection(s): "
                              "run tools/arg.py reject %s --class work|tests for each missing one (one per round)"
                              % (task_id, nogo, rejected, task_id)))
    return found


def check_report(repo, ids):
    """Validate the report(s) of a task or group: markers, stamp, falsifier verdicts, quotes and HEAD's sha."""
    head = head_sha(repo)
    problem = marker_problem(repo, "check-task.pass", "run make check-task")
    found = [fail("report", "", 0, problem)] if problem else []
    tier = group_tier(task_rows(repo, ids))
    if tier != "T0":
        found += falsifier_findings(repo, ids) + rejection_findings(repo, ids)
    root = workflow_root(repo)
    falsifier_text = read_text(os.path.join(root, run_dir(ids), "falsifier.md"))
    evidence = normalise_space(falsifier_text)
    for task_id in ids:
        path = "docs/features/reports/%s.md" % task_id
        body = read_text(os.path.join(root, path))
        if not body.strip():
            found.append(fail("report", path, 0, "report is missing or empty"))
            continue
        if tier != "T0":
            found += quote_findings(path, body, evidence)
        shas = re.findall(r"\b[0-9a-f]{7,40}\b", body)
        if not any(head.startswith(s) for s in shas):
            found.append(fail("report", path, 0, "the report does not contain HEAD's sha (%s)" % head[:8]))
        found += unlanded_commit_findings(repo, path, body)
        if tier != "T0":
            found += experiment_findings(path, body, falsifier_text)
        if started_since(task_rows(repo, [task_id]), REVIEW_RULES_FROM):
            found += [fail("report", path, 0, p) for p in target_size_findings(body)]
    bodies = [read_text(os.path.join(root, "docs/features/reports/%s.md" % i)) for i in ids]
    base = resolve_base(repo)[0]
    listed_base = unit_start_commit(repo, ids, base)
    return (found + baseline_findings(repo, base, bodies, listed_base)
            + unnamed_image_findings(repo, base, falsifier_text))


def check_deploy_gate(repo, why):
    """Production deploys need check-batch.pass at HEAD (inert commits allowed) and a clean tree; WHY overrides."""
    problems = [marker_problem(repo, "check-batch.pass", "run make check-batch")]
    dirty = dirty_paths(repo)
    if dirty:
        problems.append("uncommitted changes: %s" % ", ".join(dirty[:5]))
    problems = [p for p in problems if p]
    if problems and why:
        return [info("deploy-gate", "overridden: %s (WHY: %s)" % (p, why)) for p in problems]
    return [fail("deploy-gate", "", 0, p) for p in problems] or [info("deploy-gate", "check-batch.pass covers HEAD")]


# ---------------------------------------------------------------- command line


def build_parser():
    """The command line."""
    parser = argparse.ArgumentParser(prog="check.py", description="Mechanical gate for a change since BASE.")
    sub = parser.add_subparsers(dest="command", required=True)
    for name in ("quick", "task", "batch"):
        cmd = sub.add_parser(name, help="%s level checks" % name)
        cmd.add_argument("--base", help="BASE commit (else env BASE, the recorded one, adopted_since, the root commit)")
        cmd.add_argument("-v", "--verbose", action="store_true", help="show every finding, not 10 per check")
    wrap = sub.add_parser("wrap", help="split the Markdown lines over 120 columns in place, then lint the files")
    wrap.add_argument("files", nargs="+", help="Markdown files (a review, a brief, a report, a falsifier.md)")
    for name, text in (("verdict", "read-only: lint runs/<ID>/falsifier.md as stamp and end-task will"),
                       ("stamp", "record HEAD as falsifier-go from runs/<ID>/falsifier.md"),
                       ("report", "validate the report(s) of a task or group")):
        cmd = sub.add_parser(name, help=text)
        cmd.add_argument("--task", required=True, help="task id, or a comma-separated fix group")
        if name == "verdict":
            cmd.add_argument("--base", help="the task's BASE: also judge the branch and baseline coverage since it")
    gate = sub.add_parser("deploy-gate", help="refuse a production deploy without check-batch.pass at HEAD")
    gate.add_argument("--why", help="override the gate, with the reason printed")
    subject = sub.add_parser("subject", help="read-only: exit 0 when a commit message file's subject is 'area: text' "
                                             "(the commit-msg hook, DECISIONS 78); else 1, naming it and the areas")
    subject.add_argument("file", help="the commit message file (git passes the commit-msg hook its path)")
    return parser


class Tee:
    """A stream that writes to a terminal or pipe and keeps a copy (the report of a gate run, for its RED log)."""

    def __init__(self, stream):
        """Write through to stream; the copy starts empty."""
        self.stream = stream
        self.copy = io.StringIO()

    def write(self, text):
        """Write to both."""
        self.copy.write(text)
        return self.stream.write(text)

    def flush(self):
        """Flush the stream."""
        self.stream.flush()

    def isatty(self):
        """As the stream: Report draws its live line only on a terminal."""
        return self.stream.isatty()


ANSI = re.compile(r"\033\[[0-9;]*m")
RED_LEVELS = {"task": "check-task", "batch": "check-batch"}
RED_HEADER = re.compile(r"^RED (check-task|check-batch) head=([0-9a-f]{40}) base=([0-9a-f]{40}) checks=(\S*)$")
INFRA_CHECKS = ("deploy", "smoke")  # a RED here may be the environment: an `env: <cause>` explains a rerun


def red_dir(repo):
    """Where a RED gate run's report is kept until make end-task or end-batch moves it (main's arg folder)."""
    return arg_file(workflow_root(repo), "red")


def keep_red_run(repo, level, base, report, text):
    """Write a RED gate run's report (live-line redraws and colours taken out) under a name that a rerun never
    overwrites, headed with HEAD, BASE and the failed checks; returns the path."""
    head = head_sha(repo)
    failed = [name for name in report.order if report.counts[name]["FAIL"]]
    plain = "\n".join(line.rpartition("\r")[2] for line in ANSI.sub("", text).split("\n"))
    stamp = datetime.datetime.now(datetime.timezone.utc).strftime("%Y%m%dT%H%M%S%fZ")
    path = os.path.join(red_dir(repo), "%s.red-%s-%s.log" % (RED_LEVELS[level], head[:8], stamp))
    resolved = git(repo, "rev-parse", base).stdout.strip()
    return write_line(path, "RED %s head=%s base=%s checks=%s\n%s" % (RED_LEVELS[level], head, resolved,
                                                                     ",".join(failed), plain))


def red_runs(repo, level, base):
    """[{name, path, head, checks}] of the kept RED runs of a level (check-task, check-batch) from one base."""
    folder = red_dir(repo)
    base = git(repo, "rev-parse", base).stdout.strip()
    runs = []
    for name in sorted(os.listdir(folder)) if os.path.isdir(folder) else []:
        with open(os.path.join(folder, name), encoding="utf-8", errors="replace") as f:
            found = RED_HEADER.match(f.readline().rstrip("\n"))
        if found and found.group(1) == level and found.group(3) == base:
            runs.append({"name": name, "path": os.path.join(folder, name), "head": found.group(2),
                         "checks": [c for c in found.group(4).split(",") if c]})
    return runs


def gate_rerun_problems(runs, green, text, known_ids):
    """A RED run at the commit that later went GREEN is a rerun with no change: the report or review must explain it
    on a `## Gate reruns` line naming the log, with a registry id (a new row, or the known flake's), or, when every
    failed check is an infrastructure step (deploy, smoke), `env: <cause>`."""
    section = re.search(r"^## Gate reruns\s*$(.*?)(?=^## |\Z)", text, re.MULTILINE | re.DOTALL)
    lines = section.group(1).splitlines() if section else []
    problems = []
    for run in [r for r in runs if green and r["head"] == green]:
        named = [line for line in lines if run["name"] in line]
        ids = [i for line in named for i in re.findall(TASK_ID, line) if i in known_ids]
        infra = bool(run["checks"]) and all(c in INFRA_CHECKS for c in run["checks"])
        env = any(re.search(r"\benv:\s*\S", line) for line in named)
        if ids or (infra and env):
            continue
        need = "a registry id (a new row, or the known flake's)" + (" or env: <cause>" if infra else "")
        problems.append("%s went RED (%s) at %s, which then went GREEN with no change: name it on a '## Gate reruns' "
                        "line with %s" % (run["name"], ", ".join(run["checks"]) or "?", run["head"][:8], need))
    return problems


def command_levels(repo, args):
    """check.py quick, task and batch; a RED task or batch run keeps its report (red_dir), so a rerun never
    overwrites the evidence (DECISIONS.md #59)."""
    stored = "batch-base" if args.command == "batch" else "base"
    base, source = resolve_base(repo, args.base, stored_name=stored)
    out = Tee(sys.stdout)
    out.write("BASE: %s (%s)\n" % (base, source))
    report = Report(out=out, verbose=args.verbose)
    if args.command == "quick":
        run_quick(report, repo, base)
        return report.finish()
    if args.command == "task":
        run_task(report, repo, base)
        code = write_pass(report, repo, "check-task.pass")
    else:
        run_batch(report, repo, base)
        if not report.failures() and not dirty_paths(repo):
            write_arg(repo, "check-task.pass", head_sha(repo))
        code = write_pass(report, repo, "check-batch.pass")
    if report.failures():
        sys.stdout.write("note: kept this RED run's report at %s\n" % keep_red_run(repo, args.command, base, report,
                                                                                     out.copy.getvalue()))
    return code


def main(argv=None):
    """Entry point: dispatch the command and map errors to exit codes."""
    args = build_parser().parse_args(argv)
    if args.command == "subject":
        return cmd_subject(args.file)
    setup_colors(sys.stdout, os.environ)
    try:
        repo = git(os.getcwd(), "rev-parse", "--show-toplevel").stdout.strip()
        if args.command in ("quick", "task", "batch"):
            return command_levels(repo, args)
        report = Report()
        if args.command == "verdict":
            base = resolve_base(repo, args.base)[0] if args.base else None
            report.run(["verdict"], check_verdict, repo, split_ids(args.task), "verdict", base,
                       doing="falsifier.md as stamp reads it")
        elif args.command == "stamp":
            report.run(["stamp"], check_stamp, repo, split_ids(args.task), doing="the newest falsifier round")
        elif args.command == "wrap":
            report.run(["markdown", "paths", "email", "redact"], check_wrap, repo, args.files,
                       doing="split the too-wide lines, then lint the whole file")
        elif args.command == "report":
            report.run(["report"], check_report, repo, split_ids(args.task),
                       doing="the report against the markers and falsifier.md")
        else:
            report.run(["deploy-gate"], check_deploy_gate, repo, args.why, doing="check-batch.pass against HEAD")
        return report.finish()
    except (UsageError, GitError, OSError) as exc:
        sys.stderr.write("error: %s\n" % exc)
        return 2


if __name__ == "__main__":
    sys.exit(main())
