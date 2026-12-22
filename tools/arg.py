"""The registry tool: docs/features/registry.yaml is the single source of sequence (milestones, batches, tasks).

Usage: arg.py COMMAND [options]              (exit 0 ok, 1 refused or a rule broken, 2 usage error, 3 NEW ROUND)
  next                        the next step: a runbook with [x] per stage done, <- YOU ARE HERE and the exact command
  status | status-short [--open]   milestones, the open batch and the tasks (short: the current milestone only;
                              --open: done and cancelled rows are left out, summaries still count them)
  order                       open tasks in dependency order, the open batch's run order (batch.tasks) first, each
                              row's batch position (b1, b2, ...; - outside), fix groups start-task takes as one
  todo [--plain]              the orchestrator's TODO panel rebuilt from the open batch: one OMP `todo` init call as
                              a JSON line (--plain: one 'status<TAB>phase<TAB>item' line per item, for Claude Code)
  show ID                     one task row, and whether its brief and report exist
  brief|report ID [--cat]     a task's brief or report (an id or a file path) through mdcat; --cat: plain text
  check                       lint the registry (make check runs it); prints one 'problem: ...' line per problem
  batch-facts B               the facts section of a batch review (tasks, falsifier rounds, NO-GOs, commits, days)
  add --milestone M --title T --tier T0|T1|T2 --kind K [--depends IDS] [--notes N] [--batch B] [--backlog]
                              (a fix row joining the open batch: at most caps.openFixes not started; fold the rest)
  fold ID --title T --fixes ID|none [--tier T] [--notes N] [--user-word Q]   one more item on a ready fix, docs,
                              infra or process row (at most caps.bundleItems in all); its brief needs a `## Done when`
                              line tagged [item <n>] before start-task and end-task accept it
  promote ID                  backlog -> ready
  retier ID TIER              raise a task's tier (never lower)
  reject ID --class work|tests   record a falsifier NO-GO; at the cap, stop
  block|fail|cancel ID --why TEXT
  unblock ID --why TEXT       blocked -> ready (the question was answered)
  reopen ID --why TEXT        failed -> ready with fresh rejection caps; lane/<ID> is kept as lane-old/<ID>-<n>
  note ID TEXT                append a dated note to a task
  retitle ID --title T --why TEXT   a new title for a task not done or cancelled; the old title goes to a note
  milestone-exit M --text T --why TEXT   a new exit condition for a milestone not done; the old text goes to a note
  milestone-add M --name N --exit T [--why TEXT]   a new planned milestone, listed before the M4 pool (milestones
                              open in list order, so it runs after the last one before it); --why goes to a note
  save-brief ID               commit docs/features/briefs/<ID>.md the moment it is written (never rewritten after)
  depends ID [--add IDS] [--remove IDS]   change a task's dependencies (cycles refused)
  start ID[,ID] [--force REASON]   make start-task: checks (brief committed), in-progress, commit registry, BASE and
                              markers; --force (the user's word): start in a lane despite a Scope clash with a unit
                              in progress (the reason is printed, noted on the task and in lanes.log)
  end ID[,ID]                 make end-task: markers, stamp, report, workflow-file lint, scratch worktrees no task
                              needs removed (refused if one stays), done, commit
  land ID[,ID]                make land (caps.lanes > 1): rebase lane/<ID> onto main, re-stamp or exit 3 NEW ROUND,
                              fast-forward main and hold the landing until end-task
  relane ID[,ID] --why TEXT   a refused, unlanded in-progress unit gets a fresh lane at main's HEAD; the old branch
                              is kept as lane-old/<ID>-<n> to cherry-pick from (never deleted)
  aside SHA... [--own] --why T  a commit on main that is not the in-progress unit's (--own: its work outside its
                              Scope); end-task refuses an unmarked commit outside the Scope (DECISIONS 73)
  scratch ID[,ID] [--at SHA]  make scratch: the falsifier's worktree falsify-<ID> made or moved to SHA (default the
                              lane's HEAD, else main's), main's .venv and node_modules linked in; prints W=
  cap NAME VALUE              make set-cap: change a registry cap, committed as workflow: caps.<name> <old> -> <new>
  batch-start [--ids IDS]     make start-batch: open a batch from the ids or the last review's proposal
  batch-end --review FILE     make end-batch: close the batch with the review's verdict (and the milestone); the
                              review must be committed by save-review
  save-review B FILE          make save-review: the review checks end-batch applies, then commit only that file as
                              batch(<B>): review (again after a rejection: a new commit)
  batch-add IDS [--next]      move existing ready/backlog tasks into the open batch, in dependency order (--next: before
                              the first task not yet started); the cap counts only tasks not yet settled
  batch-remove IDS            take tasks that have not started out of the open batch
  batch-move IDS --next|--before ID   change the run order of not-started tasks already in the open batch (one
                              commit; the batch plan file keeps its rows); make order and make next follow it

A dependency that is done or cancelled no longer holds a task back.

Write commands commit only the files they own (`git commit --only`), with `task(<ID>): ...` or `batch(<B>): ...`.
The registry's leading comment block is kept on every save. Colors only on a terminal with NO_COLOR unset;
--color[=always|never|auto] and --no-color decide otherwise, anywhere on the command line.
"""
import argparse
import contextlib
import datetime
import fcntl
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import textwrap

import yaml

import check
import review_facts
from check import Clr, paint

TASK_STATUSES = ("backlog", "ready", "in-progress", "done", "blocked", "failed", "cancelled")
TERMINAL = ("done", "failed", "cancelled")
SETTLED = TERMINAL + ("blocked",)  # a batch can close over these
OPEN = ("backlog", "ready", "in-progress", "blocked")
KINDS = ("feature", "fix", "infra", "docs", "process", "bootstrap")
GROUP_KINDS = ("fix", "docs", "infra", "process")
MILESTONE_STATUSES = ("done", "open", "planned")  # in this order along the list: one milestone runs at a time
MET = ("done", "cancelled")  # a dependency in these states no longer holds anything back (LetUsCook's rule)
VERDICTS = ("CONTINUE", "MILESTONE-DONE", "ASK")
CAPS = ("lanes", "batchTasks", "groupMax", "workNoGo", "testsNoGo", "openFixes", "bundleItems")
DEFAULT_CAPS = {"lanes": 1, "batchTasks": 40, "groupMax": 4, "workNoGo": 3, "testsNoGo": 4, "openFixes": 10,
                "bundleItems": 6}
EMPTY_HEADER = "# Autonomics task registry (see docs/features/README.md).\n# Created by tools/arg.py add.\n\n"
BACKLOG_MILESTONE = "M4"
NO_TASK = "none"  # add --fixes none: a defect in older code that no task owns
BRIEFS = "docs/features/briefs"
REPORTS = "docs/features/reports"
BATCHES = "docs/features/batches"
MILESTONE_ID = re.compile(r"^M\d+$")
BATCH_ID = re.compile(r"^B\d{3}$")
VERDICT_LINE = re.compile(r"^#.*—\s*(%s)\s*$" % "|".join(VERDICTS), re.MULTILINE)
COLOR_ON = ("always", "force", "yes", "1")
COLOR_OFF = ("never", "no", "0")
COLOR_HELP = ("colors: --color[=always|never|auto] (a bare --color is always), --no-color; auto is a terminal with "
              "NO_COLOR unset. They work anywhere on the command line (make: ARGS=--color).")
PROPOSAL = re.compile(r"^proposal:\s*\[([^\]]*)\]", re.MULTILINE)
LANE_PAIRS = re.compile(r"^lane pairs: .*$", re.MULTILINE)
WRITES = ("add", "promote", "retier", "reject", "block", "fail", "cancel", "start", "end", "batch-start", "batch-end",
          "batch-add", "batch-remove", "batch-move", "unblock", "reopen", "note", "retitle", "milestone-exit",
          "milestone-add", "save-brief", "depends", "land", "cap", "relane", "fold", "save-review")
LANE_CAPS = (1, 2, 3)
LANE_RANGE = "%d to %d" % (LANE_CAPS[0], LANE_CAPS[-1])
LANE_BRANCH = "lane/%s"
LANE_LINKS = (".venv", check.CLIENT + "/node_modules")  # linked from the main worktree into a lane, never copied
LOCKS = {}  # realpath of a registry.lock -> [open file holding the flock, nesting depth] (flock is per open file)


class RefusedError(Exception):
    """A command that cannot run in the current state (exit 1, with the reason)."""


class NewRoundError(Exception):
    """land: the rebased lane needs one more falsifier round before it lands (exit 3)."""


# ---------------------------------------------------------------- registry io


def registry_path(repo):
    """Absolute path of the registry (in the main worktree)."""
    return os.path.join(check.workflow_root(repo), check.REGISTRY)


@contextlib.contextmanager
def registry_lock(repo):
    """Hold the exclusive flock on <main git-path arg>/registry.lock; re-entrant within the process, so a write command
    that holds it can call save and commit_paths, which take it too."""
    path = os.path.realpath(check.arg_file(check.workflow_root(repo), "registry.lock"))
    held = LOCKS.get(path)
    if held is None:
        os.makedirs(os.path.dirname(path), exist_ok=True)
        handle = open(path, "a", encoding="utf-8")
        try:
            fcntl.flock(handle, fcntl.LOCK_EX)
        except BaseException:
            handle.close()
            raise
        held = LOCKS[path] = [handle, 0]
    held[1] += 1
    try:
        yield
    finally:
        held[1] -= 1
        if held[1] == 0:
            del LOCKS[path]
            fcntl.flock(held[0], fcntl.LOCK_UN)
            held[0].close()


def empty_registry():
    """A new empty registry dict with DEFAULT_CAPS."""
    return {"caps": dict(DEFAULT_CAPS), "milestones": [], "batches": [], "tasks": []}


def load(repo, allow_missing=False):
    """The registry; RefusedError when it does not exist unless allow_missing."""
    reg = check.load_registry(repo)
    if reg is None:
        if not allow_missing:
            raise RefusedError("%s does not exist yet" % check.REGISTRY)
        return empty_registry()
    for key in ("milestones", "batches", "tasks"):
        reg[key] = reg.get(key) or []
    reg["caps"] = reg.get("caps") or {}
    return reg


def save(repo, reg):
    """Rewrite the registry under the lock, keeping its leading comment block: a temp file beside it replaces it, so a
    reader never sees it half written."""
    path = registry_path(repo)
    with registry_lock(repo):
        existed = os.path.isfile(path)
        header = []
        if existed:
            for line in check.read_text(path).splitlines(keepends=True):
                if line.startswith("#") or not line.strip():
                    header.append(line)
                else:
                    break
        else:
            header = [EMPTY_HEADER]
        body = yaml.safe_dump(reg, sort_keys=False, allow_unicode=True, width=116, default_flow_style=None)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        fd, temp = tempfile.mkstemp(prefix=".registry.", suffix=".tmp", dir=os.path.dirname(path))
        os.close(fd)
        try:
            with open(temp, "w", encoding="utf-8") as f:
                f.write("".join(header) + body)
            if existed:
                shutil.copymode(path, temp)
            else:
                os.chmod(temp, 0o644)
            os.replace(temp, path)
        finally:
            if os.path.exists(temp):
                os.remove(temp)


def commit_paths(repo, paths, message):
    """Commit exactly these paths in the main worktree, under the lock (untracked ones added first); nothing else
    that is staged goes along."""
    root = check.workflow_root(repo)
    with registry_lock(root):
        check.git(root, "add", "--", *paths)
        proc = check.git(root, "commit", "-q", "--only", "-m", message, "--", *paths, check=False)
        if proc.returncode != 0:
            raise RefusedError("git commit failed, the files are written; commit them by hand: %s" %
                               (proc.stdout + proc.stderr).strip()[-300:])
        sys.stdout.write("committed %s: %s\n" % (check.head_sha(root)[:8], message))


def now():
    """Local time, to the minute, ISO 8601."""
    return datetime.datetime.now().astimezone().isoformat(timespec="minutes")


def id_key(task_id):
    """Natural sort key of a task id (M1.10 after M1.9)."""
    m = re.match(r"^M(\d+)\.(\d+)$", str(task_id))
    return (int(m.group(1)), int(m.group(2))) if m else (999, 999)


def task_of(reg, task_id):
    """The row of a task id; RefusedError when there is none."""
    for task in reg["tasks"]:
        if task.get("id") == task_id:
            return task
    raise RefusedError("no task %s in the registry" % task_id)


def milestone_of(reg, milestone_id):
    """The milestone row, or None."""
    return next((m for m in reg["milestones"] if m.get("id") == milestone_id), None)


def open_batch(reg):
    """The open batch, or None."""
    return next((b for b in reg["batches"] if b.get("status") == "open"), None)


def current_milestone(reg):
    """The one open milestone, or None (milestones run one at a time: done, then one open, then planned)."""
    return next((m for m in reg["milestones"] if m.get("status") == "open"), None)


def brief_path(task_id):
    """Repository path of a task's brief."""
    return "%s/%s.md" % (BRIEFS, task_id)


def report_path(task_id):
    """Repository path of a task's report."""
    return "%s/%s.md" % (REPORTS, task_id)


def exists(repo, path):
    """True when a repository path exists."""
    return os.path.isfile(os.path.join(repo, path))


def unmet(reg, task):
    """Dependencies of a task that still hold it back (anything but done or cancelled)."""
    rows = {t["id"]: t for t in reg["tasks"]}
    return [d for d in task.get("depends_on") or [] if rows.get(d, {}).get("status") not in MET]


def in_progress_units(reg):
    """In-progress work units: a fix group counts once."""
    return {t.get("group") or t["id"] for t in reg["tasks"] if t.get("status") == "in-progress"}


def cap(reg, name):
    """A cap of the registry."""
    return int(reg["caps"].get(name, 0))


# ---------------------------------------------------------------- lint


def lint_ids(reg):
    """Problems with milestone and task ids, enums and milestones of tasks."""
    problems = []
    milestones = [m.get("id") for m in reg["milestones"]]
    problems += ["milestone id %r is not M<n>" % m for m in milestones if not MILESTONE_ID.match(str(m))]
    problems += ["milestone %s is listed twice" % m for m in sorted(set(milestones)) if milestones.count(m) > 1]
    problems += ["milestone %s: status %r" % (m.get("id"), m.get("status")) for m in reg["milestones"]
                 if m.get("status") not in MILESTONE_STATUSES]
    states = [m.get("status") for m in reg["milestones"]]
    if states.count("open") > 1:
        problems.append("%d milestones are open: milestones run one at a time" % states.count("open"))
    if states != sorted(states, key=lambda s: MILESTONE_STATUSES.index(s) if s in MILESTONE_STATUSES else 9):
        problems.append("milestones must be in the order done..., one open, planned... (they run in sequence)")
    ids = [t.get("id") for t in reg["tasks"]]
    problems += ["task %s is listed twice" % i for i in sorted(set(ids), key=id_key) if ids.count(i) > 1]
    for task in reg["tasks"]:
        tid, milestone = task.get("id"), task.get("milestone")
        if not re.fullmatch(check.TASK_ID, str(tid)) or not str(tid).startswith("%s." % milestone):
            problems.append("task %s: id must be <milestone>.<n> of its milestone %s" % (tid, milestone))
        if milestone not in milestones:
            problems.append("task %s: milestone %s does not exist" % (tid, milestone))
        for field, allowed in (("status", TASK_STATUSES), ("tier", check.TIERS), ("kind", KINDS)):
            if task.get(field) not in allowed:
                problems.append("task %s: %s %r is not one of %s" % (tid, field, task.get(field), ", ".join(allowed)))
        if not str(task.get("title") or "").strip():
            problems.append("task %s: no title" % tid)
    return problems


def dependency_cycle(reg):
    """One dependency cycle as a list of ids, or []."""
    graph = {t["id"]: list(t.get("depends_on") or []) for t in reg["tasks"]}
    state = {}

    def visit(node, path):
        state[node] = "open"
        for dep in graph.get(node, []):
            if state.get(dep) == "open":
                return path[path.index(dep):] + [dep] if dep in path else [node, dep]
            if dep not in state:
                found = visit(dep, path + [dep])
                if found:
                    return found
        state[node] = "done"
        return []

    for node in sorted(graph, key=id_key):
        if node not in state:
            found = visit(node, [node])
            if found:
                return found
    return []


def lint_links(reg):
    """Problems with dependencies and batch links."""
    rows = {t.get("id"): t for t in reg["tasks"]}
    problems = ["task %s depends on %s, which does not exist" % (t["id"], d)
                for t in reg["tasks"] for d in t.get("depends_on") or [] if d not in rows]
    problems += ["task %s fixes %s, which does not exist" % (t["id"], t["fixes"])
                 for t in reg["tasks"] if t.get("fixes") not in (None, NO_TASK) and t["fixes"] not in rows]
    for task in reg["tasks"]:
        items = task.get("items") or []
        if [item.get("n") for item in items] != list(range(2, len(items) + 2)):
            problems.append("task %s: items are numbered 2, 3, ... in order" % task["id"])
        problems += ["task %s item %s fixes %s, which does not exist" % (task["id"], item.get("n"), item.get("fixes"))
                     for item in items if item.get("fixes") not in (None, NO_TASK) and item["fixes"] not in rows]
    cycle = dependency_cycle(reg)
    if cycle:
        problems.append("dependency cycle: %s" % " -> ".join(cycle))
    batches = {b.get("id"): b for b in reg["batches"]}
    problems += ["batch id %r is not B<nnn>" % b for b in batches if not BATCH_ID.match(str(b))]
    if sum(b.get("status") == "open" for b in reg["batches"]) > 1:
        problems.append("more than one batch is open")
    for batch in reg["batches"]:
        problems += ["batch %s lists %s, which does not exist" % (batch.get("id"), i)
                     for i in batch.get("tasks") or [] if i not in rows]
        if batch.get("status") == "closed" and batch.get("verdict") not in VERDICTS:
            problems.append("batch %s is closed without a verdict" % batch.get("id"))
    for task in reg["tasks"]:
        batch = batches.get(task.get("batch"))
        if task.get("batch") and (batch is None or task["id"] not in (batch.get("tasks") or [])):
            problems.append("task %s names batch %s, which does not list it" % (task["id"], task.get("batch")))
    return problems


def lint_state(reg, repo):
    """Problems with the state of tasks: caps, briefs, reports, stamps."""
    problems = ["caps.%s is missing" % c for c in CAPS if c not in reg["caps"]]
    units = in_progress_units(reg)
    if reg["caps"].get("lanes") is not None and reg["caps"]["lanes"] not in LANE_CAPS:
        problems.append("caps.lanes is %s: %s" % (reg["caps"]["lanes"], LANE_RANGE))
    if reg["caps"].get("lanes") is not None and len(units) > cap(reg, "lanes"):
        problems.append("%d tasks in progress (cap %d): %s" % (len(units), cap(reg, "lanes"),
                                                               ", ".join(sorted(units))))
    batch = open_batch(reg)
    for task in reg["tasks"]:
        tid, status, kind = task.get("id"), task.get("status"), task.get("kind")
        if status == "in-progress":
            if not exists(repo, brief_path(tid)):
                problems.append("task %s is in progress without %s" % (tid, brief_path(tid)))
            if batch is None or tid not in (batch.get("tasks") or []):
                problems.append("task %s is in progress outside the open batch" % tid)
        if status == "done" and kind != "bootstrap":
            if not exists(repo, report_path(tid)):
                problems.append("task %s is done without %s" % (tid, report_path(tid)))
            if task.get("tier") != "T0" and not task.get("falsifierGoSha"):
                problems.append("task %s (%s) is done without falsifierGoSha" % (tid, task.get("tier")))
    return problems


def problems_of(reg, repo):
    """Every registry problem."""
    return lint_ids(reg) + lint_links(reg) + lint_state(reg, repo)


def cmd_check(repo, _args):
    """arg.py check."""
    if not os.path.isfile(registry_path(repo)):
        sys.stdout.write("registry: empty (%s does not exist yet)\n" % check.REGISTRY)
        return 0
    reg = load(repo)
    problems = problems_of(reg, repo)
    for problem in problems:
        sys.stdout.write("problem: %s\n" % problem)
    if problems:
        return 1
    sys.stdout.write("registry: ok (%d milestones, %d batches, %d tasks)\n" %
                     (len(reg["milestones"]), len(reg["batches"]), len(reg["tasks"])))
    return 0


# ---------------------------------------------------------------- terminal


def terminal_width(default=120):
    """Columns of the terminal: COLUMNS, then /dev/tty, then the standard library's guess, else the default."""
    columns = os.environ.get("COLUMNS")
    if columns:
        try:
            return int(columns)
        except ValueError:
            pass
    try:
        with open("/dev/tty", encoding="utf-8") as tty:
            return os.get_terminal_size(tty.fileno()).columns
    except OSError:
        pass
    try:
        return shutil.get_terminal_size((default, 24)).columns
    except (ValueError, OSError):
        return default


def parse_color_choice(argv):
    """(choice, the rest of argv): --color[=X], --color X, --no-color are taken out wherever they stand."""
    choice, rest, i = "auto", [], 0
    while i < len(argv):
        word = argv[i]
        if word == "--color":
            nxt = argv[i + 1] if i + 1 < len(argv) else ""
            takes = nxt in ("always", "never", "auto")
            choice = nxt if takes else "always"
            i += takes
        elif word.startswith("--color="):
            choice = word.split("=", 1)[1].lower()
        elif word == "--no-color":
            choice = "never"
        else:
            rest.append(word)
        i += 1
    return choice, rest


def apply_color(choice):
    """Set the shared color codes: always and never are absolute; anything else asks the terminal and NO_COLOR."""
    if choice in COLOR_ON or choice in COLOR_OFF:
        check.configure_colors(choice in COLOR_ON)
    else:
        check.setup_colors(sys.stdout, os.environ)


# ---------------------------------------------------------------- read commands


def counts(tasks):
    """'3 done, 2 ready' for a list of tasks, in status order."""
    return ", ".join("%d %s" % (sum(t.get("status") == s for t in tasks), s) for s in TASK_STATUSES
                     if any(t.get("status") == s for t in tasks)) or "no tasks"


HIGHLIGHT = re.compile(
    r"(?P<rule>§\s*[0-9]+(?:\.[0-9]+)*[a-z]?(?:\s+rules?\s+\d+(?:[-,]\s*\d+)*)?|rules?\s+\d+(?:[-,]\s*\d+)*)"
    r"|(?P<path>\b(?:tools|docs|src|db|deploy|resources|\.claude|\.agents|\.omp)/[A-Za-z0-9_./-]+(?::\d+)?\b"
    r"|\b[A-Za-z0-9_.-]+\.(?:py|md|cs|sh|json|jsonl|yaml|yml|ts|tsx|sql)(?::\d+)?\b)"
    r"|(?P<task>\bM\d+(?:\.\d+)?\b|\bB\d{3}\b)"
    r"|(?P<dec>\bF-\d+\b)"
    r"|(?P<num>(?<!\w)[+-]?\d+(?:\.\d+)?(?:pp\b|%))"
    r"|(?P<rej>\brejected x\d+\b)"
)
ROW_INDENT = 27  # "      " + status (12) + " " + id (7) + " ": where a wrapped title continues


def highlight(text):
    """The text with rules, paths, ids, decisions, signed numbers and 'rejected xN' colored (plain when off)."""
    def paint_match(m):
        kind = m.lastgroup
        if kind == "num":
            value = float(m.group("num").rstrip("p%"))
            return paint(Clr.GRN if value > 0 else Clr.RED if value < 0 else Clr.BLU, m.group(0))
        return paint({"rule": Clr.HBLU, "path": Clr.CYN, "task": Clr.BYEL, "dec": Clr.MAG, "rej": Clr.BRED}[kind],
                     m.group(0))
    return HIGHLIGHT.sub(paint_match, text) if Clr.RST else text


def status_code(status):
    """The color of a task status (plain for anything else)."""
    return {"done": Clr.GRN, "in-progress": Clr.BYEL, "ready": Clr.CYN, "blocked": Clr.RED, "failed": Clr.RED,
            "backlog": Clr.DIM, "cancelled": Clr.DIM}.get(status, Clr.RST)


def status_cell(status, pad=12):
    """A status word padded to a column, in its color."""
    return paint(status_code(status), "%-*s" % (pad, status))


def status_summary(tasks):
    """'ready x3 · done x1': colored counts in status order (unknown statuses last), joined by a dim dot."""
    found = [t.get("status") for t in tasks]
    order = [s for s in TASK_STATUSES if s in found] + sorted({s for s in found if s not in TASK_STATUSES}, key=str)
    return paint(Clr.DIM, " · ").join(paint(status_code(s), "%s x%d" % (s, found.count(s))) for s in order)


def on_disk(repo, task, field, conventional):
    """A task's file: the registered path when it exists, else the conventional path when that exists, else None."""
    registered = task.get(field)
    if registered and exists(repo, registered):
        return registered
    return conventional if exists(repo, conventional) else None


def brief_on_disk(repo, task):
    """The brief's repository path (registered by start, or already written and waiting for it), or None."""
    return on_disk(repo, task, "brief", brief_path(task["id"]))


def report_on_disk(repo, task):
    """The report's repository path, or None."""
    return on_disk(repo, task, "report", report_path(task["id"]))


def id_cell(repo, task):
    """A task id padded to 7, bold yellow; italic while no brief is on disk (the architect still owes one)."""
    return paint(Clr.BYEL if brief_on_disk(repo, task) else Clr.BYIT, "%-7s" % task["id"])


def row_lines(repo, reg, task):
    """A status row: status, id, then the title with 'rejected xN' and '[after ...]', wrapped under the title."""
    rejected = int((task.get("rejections") or {}).get("work") or 0)
    waits = unmet(reg, task) if task.get("status") not in TERMINAL else []
    text = "%s%s%s" % (task.get("title") or "", "  rejected x%d" % rejected if rejected else "",
                       "  [after %s]" % ", ".join(waits) if waits else "")
    wrapped = textwrap.wrap(text, width=max(40, terminal_width() - ROW_INDENT), break_long_words=False,
                            break_on_hyphens=False) or [""]
    lines = ["      %s %s %s" % (status_cell(task.get("status")), id_cell(repo, task), highlight(wrapped[0]))]
    return lines + [" " * ROW_INDENT + highlight(line) for line in wrapped[1:]]


def milestone_mark(milestone):
    """[x] done, [~] the open milestone, [ ] planned."""
    return {"done": paint(Clr.BGRN, "[x]"), "open": paint(Clr.BYEL, "[~]")}.get(milestone.get("status"),
                                                                              paint(Clr.RED, "[ ]"))


def batch_line(reg):
    """The one-line batch description under the title of status and next."""
    batch = open_batch(reg)
    if batch is None:
        closed = [b for b in reg["batches"] if b.get("status") == "closed"]
        return "no open batch%s" % (" (last: %s, %s)" % (closed[-1]["id"], closed[-1].get("verdict")) if closed else "")
    rows = {t["id"]: t for t in reg["tasks"]}
    ids = [i for i in batch.get("tasks") or [] if i in rows]
    return "batch %s (%s) · %d/%d settled · base %s" % (batch["id"], batch.get("milestone"),
                                                       sum(rows[i].get("status") in SETTLED for i in ids), len(ids),
                                                       str(batch.get("base"))[:8])


def hours_between(start, end):
    """Hours from one ISO 8601 stamp to another, or None when either is missing or unreadable."""
    try:
        span = datetime.datetime.fromisoformat(str(end)) - datetime.datetime.fromisoformat(str(start))
        return span.total_seconds() / 3600
    except ValueError:
        return None


def scorecard_label(text):
    """A scorecard row's label, cyan, padded."""
    return paint(Clr.CYN, "  %-22s" % text)


def scorecard_lines(repo, batch, tasks):
    """The open batch's numbers: tasks done, falsifier rounds to close, NO-GOs, wall clock per done task."""
    counted = [t for t in tasks if t.get("status") != "backlog"]
    done = [t for t in counted if t.get("status") == "done"]
    found = [falsifier_rounds(repo, t) for t in counted]
    rounds = [r for r, _ in found if r]
    clocks = unit_clocks(done)
    round_text = paint(Clr.DIM, "— (no falsifier round yet)")
    if rounds:
        round_text = "max %s  mean %s" % (paint(Clr.BLD, str(max(rounds))),
                                          paint(Clr.BLD, "%.1f" % (sum(rounds) / len(rounds))))
    clock_lines = [paint(Clr.DIM, "— (no done task carries startedAt/doneAt)")]
    if any(hours is not None for _, hours in clocks):
        text = "  ".join("%s=%s" % (i, "%.1f" % h if h is not None else "—") for i, h in clocks)
        lines = wrapped(text, " " * 24)
        clock_lines = [highlight(lines[0][24:])] + [highlight(line) for line in lines[1:]]
    return [paint(Clr.BMAG, "scorecard %s" % batch["id"]),
            scorecard_label("tasks done") + "%s/%d" % (paint(Clr.BLD, str(len(done))), len(counted)),
            scorecard_label("rounds to close") + round_text,
            scorecard_label("falsifier NO-GOs") + paint(Clr.BLD, str(sum(n for _, n in found))),
            scorecard_label("wall clock (h)") + clock_lines[0], *clock_lines[1:]]


def shown(tasks, open_only):
    """The rows status prints: all of them, or (--open) all but done and cancelled ones. A row is left out whole, its
    wrapped title lines with it; summaries and the scorecard still count every row."""
    return [t for t in tasks if not open_only or t.get("status") not in MET]


def batch_block(repo, reg, batch, short, open_only=False):
    """[~] B001 with its tasks (all of them, in run order; --open: not done or cancelled) and the scorecard."""
    rows = {t["id"]: t for t in reg["tasks"]}
    tasks = [rows[i] for i in batch.get("tasks") or [] if i in rows]
    lines = ["%s %s  milestone %s, opened %s" % (paint(Clr.BYEL, "[~]"), paint(Clr.BLD, batch["id"]),
                                                  batch.get("milestone"), batch.get("openedAt"))]
    if short:
        lines += ["      " + (status_summary(tasks) or paint(Clr.DIM, "no tasks")), ""]
    for task in shown(tasks, open_only):
        lines += row_lines(repo, reg, task)
    return lines + ["", *scorecard_lines(repo, batch, tasks), ""]


def milestone_blocks(repo, reg, short, open_only=False):
    """A mark line per milestone (M4 is the POOL) with its rows; short: a summary, and rows for the open one only."""
    lines = []
    for m in reg["milestones"]:
        if m["id"] == BACKLOG_MILESTONE:
            continue
        tasks = [t for t in reg["tasks"] if t.get("milestone") == m["id"]]
        lines.append("%s %s  %s" % (milestone_mark(m), paint(Clr.BLD, m["id"]), m.get("name", "")))
        if short:
            lines += ["      " + (status_summary(tasks) or paint(Clr.DIM, "no tasks")), ""]
        if not short or m.get("status") == "open":
            lines += [line for t in shown(tasks, open_only) for line in row_lines(repo, reg, t)]
    return lines


def pool_block(repo, reg, short, open_only=False):
    """M4 last: candidates no batch owns, rows cut to one line each (short: only the counts)."""
    milestone = milestone_of(reg, BACKLOG_MILESTONE)
    tasks = [t for t in reg["tasks"] if t.get("milestone") == BACKLOG_MILESTONE]
    if milestone is None and not tasks:
        return []
    settled = bool(tasks) and all(t.get("status") in MET for t in tasks)
    note = "NOT scheduled: a batch review proposes a row, the user approves"
    if not tasks:
        note = "empty: no rows yet; a batch review proposes a row, the user approves"
    elif settled:
        note = "empty: every row done or cancelled; a batch review proposes new rows, the user approves"
    mark = paint(Clr.BGRN, "[x]") if settled else paint(Clr.RED, "[ ]")
    lines = ["%s %s %s  %s" % (mark, paint(Clr.BLD, "POOL"), BACKLOG_MILESTONE,
                              (milestone or {}).get("name", "")), *wrapped(paint(Clr.DIM, note), "      ")]
    if short:
        return lines + ["      " + (status_summary(tasks) or paint(Clr.DIM, "empty"))]
    room = max(40, terminal_width() - ROW_INDENT)
    for task in shown(tasks, open_only):
        title = " ".join(str(task.get("title")).split())
        cut = "%s…" % title[:room - 1] if len(title) > room else title
        lines.append("      %s %s %s" % (status_cell(task.get("status")), id_cell(repo, task), highlight(cut)))
    return lines


def wrapped(text, indent, first=None):
    """The text wrapped to the terminal width under an indent (the first line may start elsewhere)."""
    return textwrap.wrap(text, terminal_width(), initial_indent=indent if first is None else first,
                         subsequent_indent=indent, break_long_words=False, break_on_hyphens=False)


def cmd_status(repo, args):
    """arg.py status and status-short."""
    if not os.path.isfile(registry_path(repo)):
        sys.stdout.write("%s   registry is empty (%s does not exist yet)\n" %
                         (paint(Clr.BBLU, "Autonomics"), check.REGISTRY))
        return 0
    reg = load(repo)
    batch = open_batch(reg)
    out = ["%s   %s" % (paint(Clr.BBLU, "Autonomics"), highlight(batch_line(reg))), ""]
    out += batch_block(repo, reg, batch, args.short, args.open) if batch else []
    out += milestone_blocks(repo, reg, args.short, args.open) + pool_block(repo, reg, args.short, args.open)
    out += ["", paint(Clr.DIM, "order: make order")]
    sys.stdout.write("\n".join(out) + "\n")
    return 0


TODO_CLOSE = ("make check-batch", "arg-review", "make end-batch (on your approval)")
TODO_TITLE = 60


def todo_item(task):
    """One panel item: the task id and its title cut to one line."""
    title = " ".join(str(task.get("title")).split())
    return "%s %s" % (task["id"], "%s…" % title[:TODO_TITLE - 1] if len(title) > TODO_TITLE else title)


def todo_phases(reg):
    """(phase, items) of the open batch for the TODO panel, in run order: in progress, ready, blocked, the close.
    Settled rows leave the list (the first phase's name counts them); an empty phase is left out."""
    batch = open_batch(reg)
    if batch is None:
        return []
    rows = {t["id"]: t for t in reg["tasks"]}
    tasks = [rows[i] for i in batch.get("tasks") or [] if i in rows]
    settled = sum(t.get("status") in SETTLED for t in tasks)
    head = "%s %d/%d settled" % (batch["id"], settled, len(tasks))
    phases = [("%s · in progress" % head, [t for t in tasks if t.get("status") == "in-progress"]),
              ("%s · ready" % head, [t for t in tasks if t.get("status") in ("ready", "backlog")]),
              ("%s · blocked, questions for you" % head, [t for t in tasks if t.get("status") == "blocked"])]
    out = [(name, [todo_item(t) for t in items]) for name, items in phases if items]
    return out + [("%s · close" % batch["id"], list(TODO_CLOSE))]


def cmd_todo(repo, args):
    """arg.py todo: the whole TODO panel as one call, so it is rebuilt, never patched."""
    phases = todo_phases(load(repo, allow_missing=True))
    if args.plain:
        lines = ["%s\t%s\t%s" % ("in_progress" if not n and not k else "pending", name, item)
                 for k, (name, items) in enumerate(phases) for n, item in enumerate(items)]
        sys.stdout.write("".join(line + "\n" for line in lines))
        return 0
    call = {"op": "init", "list": [{"phase": name, "items": items} for name, items in phases]} if phases \
        else {"op": "rm"}
    sys.stdout.write(json.dumps(call, ensure_ascii=False) + "\n")
    return 0


def dependency_order(reg):
    """Unfinished tasks of the open milestone and of the open batch, in dependency order for batch-add (Kahn's
    algorithm; milestone order, then id, breaks ties). `order` plans with plan_order instead."""
    todo = order_scope(reg)
    rank = {m["id"]: n for n, m in enumerate(reg["milestones"])}
    order = []
    while todo:
        free = [t for t in todo.values() if not [d for d in unmet(reg, t) if d in todo]]
        if not free:
            order += sorted(todo.values(), key=lambda t: id_key(t["id"]))  # a cycle: check reports it
            break
        nxt = min(free, key=lambda t: (rank.get(t.get("milestone"), 99), id_key(t["id"])))
        order.append(nxt)
        del todo[nxt["id"]]
    return order


def order_scope(reg):
    """The unfinished tasks `order` plans: those of the open milestone and those of the open batch (which may pull
    from any milestone), by id."""
    current, batch = current_milestone(reg), open_batch(reg)
    pulled = set(batch.get("tasks") or []) if batch else set()
    return {t["id"]: t for t in reg["tasks"] if t.get("status") in OPEN
            and ((current and t.get("milestone") == current["id"]) or t["id"] in pulled)}


def order_weight(pending):
    """A function giving the work a task unblocks (itself plus everything that waits on it, transitively)."""
    dependents = {tid: [] for tid in pending}
    for tid, task in pending.items():
        for dep in task.get("depends_on") or []:
            if dep in dependents:
                dependents[dep].append(tid)
    weights = {}

    def weight(tid, seen=frozenset()):
        if tid not in weights:
            weights[tid] = 1 + sum(weight(d, seen | {tid}) for d in dependents[tid] if d not in seen)
        return weights[tid]
    return weight


def place_step(chosen, lane_of, lanes):
    """(lane, task) pairs of one step: a chain stays in the lane its predecessor ran in, the rest take free lanes."""
    free = list(range(1, max(lanes, len(chosen)) + 1))
    placed = []
    for task in sorted(chosen, key=lambda t: -len(t.get("depends_on") or [])):
        want = next((lane_of[d] for d in task.get("depends_on") or [] if lane_of.get(d) in free), free[0])
        free.remove(want)
        lane_of[task["id"]] = want
        placed.append((want, task))
    return sorted(placed, key=lambda p: p[0])


def fill_step(chosen, ready, lanes, clash):
    """Add ready tasks to a step until it holds `lanes` tasks, skipping one that clashes with a task already in it."""
    for task in ready:
        if len(chosen) >= lanes:
            break
        if clash is None or not any(clash(task, other) for other in chosen):
            chosen.append(task)
    return chosen


def plan_order(reg, lanes, clash=None):
    """Every unfinished task of the open milestone and batch in steps of at most `lanes` tasks. A task enters a step
    once its dependencies finished in an earlier step (done and cancelled count as finished); among those the open
    batch's tasks go first, a blocked one after the rest of the batch (make next skips it too), in batch.tasks order;
    then the tasks outside the batch: the older milestone, then the one that unblocks the most work, then registry
    order; clash(a, b), when given, keeps two tasks out of one step. Running tasks fill step 1.
    Returns the steps as (lane, task) lists and the tasks that wait on something nothing open will finish."""
    pending = order_scope(reg)
    index = {t["id"]: n for n, t in enumerate(reg["tasks"])}
    batch = open_batch(reg)
    run = {tid: n for n, tid in enumerate((batch.get("tasks") or []) if batch else [])}
    rank = {m["id"]: n for n, m in enumerate(reg["milestones"])}
    finished = {t["id"] for t in reg["tasks"] if t.get("status") in MET}
    weight = order_weight(pending)
    running = sorted((t for t in pending.values() if t.get("status") == "in-progress"), key=lambda t: index[t["id"]])
    steps, lane_of = [], {}
    while pending:
        chosen = list(running) if not steps else []
        ready = sorted((t for t in pending.values() if t not in chosen
                        and all(d in finished for d in t.get("depends_on") or [])),
                       key=lambda t: (t["id"] not in run, t.get("status") == "blocked", run.get(t["id"], 0),
                                      rank.get(t.get("milestone"), 99), -weight(t["id"]), index[t["id"]]))
        chosen = fill_step(chosen, ready, lanes, clash)
        if not chosen:
            break
        steps.append(place_step(chosen, lane_of, lanes))
        for _, task in steps[-1]:
            finished.add(task["id"])
            del pending[task["id"]]
    return steps, sorted(pending.values(), key=lambda t: index[t["id"]])


def order_state(reg, task):
    """What a planned task is: in-progress, backlog, blocked: <why>, ready or waits."""
    waits, status = unmet(reg, task), task.get("status")
    if status in ("in-progress", "backlog"):
        return status
    if status == "blocked" and not waits:
        return "blocked: " + " ".join(str(task.get("notes") or "see notes").split())[:60]
    return "waits" if waits else "ready"


def batch_position(batch, task):
    """Where a task sits in the open batch's run order: b1, b2, ...; - outside the batch."""
    order = (batch.get("tasks") or []) if batch else []
    return "b%d" % (order.index(task["id"]) + 1) if task["id"] in order else "-"


def groupable(reg, batch, tasks):
    """True when make start-task takes these planned tasks as one fix group once the steps before them finished:
    ready tasks of the batch, none waiting on another of them, and group_problems' rule."""
    ids = {t["id"] for t in tasks}
    return (all(t.get("status") == "ready" and t["id"] in (batch.get("tasks") or []) for t in tasks)
            and not any(d in ids for t in tasks for d in t.get("depends_on") or [])
            and not group_problems(reg, batch, tasks))


def order_groups(reg, tasks):
    """The fix groups of a one-lane plan: {first task id: "A,B"} for each longest run of planned tasks, from the
    front, that groupable accepts."""
    batch, groups, at = open_batch(reg), {}, 0
    while batch and at < len(tasks):
        size = 1
        while at + size < len(tasks) and groupable(reg, batch, tasks[at:at + size + 1]):
            size += 1
        if size > 1:
            groups[tasks[at]["id"]] = ",".join(t["id"] for t in tasks[at:at + size])
        at += size
    return groups


def order_row(reg, head, lane, task):
    """One planned task: step, lane, batch position, id, kind, the title cut to fit, its state and what it waits on
    (cut when the title would fall under 20 characters)."""
    tail = "  after %s" % ", ".join(unmet(reg, task)) if unmet(reg, task) else ""
    state = order_state(reg, task)
    where = batch_position(open_batch(reg), task)
    lead = "%s lane %d  %-4s %-7s %-10s " % (head, lane, where, task["id"], task.get("kind"))
    title = " ".join(str(task.get("title")).split())
    space = terminal_width() - len(lead) - 4
    tail_room = max(len("  after "), space - 20 - len(state))
    tail = tail if len(tail) <= tail_room else tail[:tail_room - 1] + "…"
    room = max(20, space - len(tail) - len(state))
    title = title if len(title) <= room else title[:room - 1] + "…"
    state_room = max(len("blocked: "), space - room - len(tail))
    state = state if len(state) <= state_room else state[:state_room - 1] + "…"
    return "%s %s  %-4s %s %-10s %s  %s%s" % (paint(Clr.BLD, head), paint(Clr.CYN, "lane %d" % lane), where,
                                              paint(Clr.BYEL, "%-7s" % task["id"]), task.get("kind"),
                                              highlight(title), status_cell(state, 0), paint(Clr.DIM, tail))


def stuck_row(reg, task):
    """A task that waits on something no open milestone or batch will finish."""
    rows = {t["id"]: t for t in reg["tasks"]}
    waits = ["%s (%s, %s)" % (d, rows[d].get("status"), rows[d].get("milestone")) if d in rows else d
             for d in unmet(reg, task)]
    return "  %s  %s  waits on %s — nothing open will finish it" % (paint(Clr.RED, "stuck"), task["id"],
                                                                   ", ".join(waits))


def scope_clasher(repo):
    """clash(a, b) for plan_order at caps.lanes > 1: both briefs name a Scope and the scopes overlap (a task without a
    brief yet pairs with anything; start-task refuses it later if it must)."""
    scopes = {}

    def scope(task):
        if task["id"] not in scopes:
            scopes[task["id"]] = unit_scope(repo, [task["id"]])
        return scopes[task["id"]]

    def clash(first, second):
        return bool(scope(first) and scope(second) and scope_clash(scope(first), scope(second))[0])
    return clash


def order_subtitle(repo, lanes):
    """The line under the order title: where each lane runs."""
    if lanes == 1:
        return "  lane 1 = this checkout"
    return "  each lane = a worktree %s/<ID> (make start-task); main lands them: make land ID=<ID>" % \
        os.path.dirname(lane_dir(repo, "x"))


def depends_on(reg, task_id, other):
    """True when task_id waits on other, directly or through a chain of dependencies."""
    rows, seen, todo = {t["id"]: t for t in reg["tasks"]}, set(), [task_id]
    while todo:
        for dep in rows.get(todo.pop(), {}).get("depends_on") or []:
            if dep == other:
                return True
            if dep not in seen:
                seen.add(dep)
                todo.append(dep)
    return False


def lane_pairs(repo, reg, ids):
    """(the `lane pairs:` line, a note per pair that cannot run side by side) over a set of tasks: a pair is free when
    neither waits on the other and both briefs name a Scope that does not clash (DECISIONS 75; B014's proposal ran
    two implementers together 14.7% of the time)."""
    scopes = {i: unit_scope(repo, [i]) if exists(repo, brief_path(i)) else [] for i in ids}
    free = unknown = 0
    notes = []
    pairs = [(a, b) for n, a in enumerate(ids) for b in ids[n + 1:]]
    for a, b in pairs:
        if depends_on(reg, a, b) or depends_on(reg, b, a):
            notes.append("  %s %s: one waits on the other" % (a, b))
        elif not scopes[a] or not scopes[b]:
            unknown += 1
            missing = " and ".join(i for i in (a, b) if not scopes[i])
            notes.append("  %s %s: no brief Scope yet for %s" % (a, b, missing))
        elif scope_clash(scopes[a], scopes[b])[0]:
            notes.append("  %s %s: clash on %s" % (a, b, ", ".join(scope_clash(scopes[a], scopes[b])[0][:3])))
        else:
            free += 1
    return "lane pairs: %d free of %d (%d without a brief Scope)" % (free, len(pairs), unknown), notes


def cmd_order(repo, args):
    """arg.py order [--tasks IDS]: the run order; with --tasks, the lane forecast of a proposed set."""
    if args.tasks:
        reg = load(repo, allow_missing=True)
        ids = split_list(args.tasks)
        for task_id in ids:
            task_of(reg, task_id)
        line, notes = lane_pairs(repo, reg, ids)
        sys.stdout.write("\n".join([line] + notes) + "\n")
        return 0
    if not os.path.isfile(registry_path(repo)):
        sys.stdout.write("%s — registry is empty (%s does not exist yet)\n" %
                         (paint(Clr.BBLU, "Autonomics order"), check.REGISTRY))
        return 0
    reg = load(repo)
    lanes = max(1, cap(reg, "lanes"))
    steps, stuck = plan_order(reg, lanes, scope_clasher(repo) if lanes > 1 else None)
    current, batch = current_milestone(reg), open_batch(reg)
    scope = ["milestone %s" % current["id"]] if current else []
    scope += ["batch %s" % batch["id"]] if batch else []
    title = "%s — %d lane(s) over %s" % (paint(Clr.BBLU, "Autonomics order"), lanes, " and ".join(scope) or "(nothing)")
    lines = [title, paint(Clr.DIM, order_subtitle(repo, lanes)), ""]
    groups = order_groups(reg, [task for step in steps for _, task in step]) if lanes == 1 else {}
    for n, step in enumerate(steps, 1):
        for i, (lane, task) in enumerate(step):
            if task["id"] in groups:
                lines.append("      group: %s" % paint(Clr.CYN, "make start-task ID=%s" % groups[task["id"]]))
            lines.append(order_row(reg, "%3d." % n if i == 0 else "    ", lane, task))
    if not steps:
        lines.append(paint(Clr.DIM, "  nothing left to run in the open milestone"))
    lines += [stuck_row(reg, task) for task in stuck]
    notes = ("A step is a slot, not a duration: a lane takes its next task when its current one is done.",
             "Heavy shared work (deploys, check-batch, end-to-end runs) is queued by tools/resource-lock.sh.")
    lines += [""] + [paint(Clr.DIM, line) for note in notes for line in wrapped(note, "    ", "  ")]
    sys.stdout.write("\n".join(lines) + "\n")
    return 0


def detect_terminal_theme():
    """dark or light: macOS's appearance setting, dark elsewhere."""
    if sys.platform != "darwin":
        return "dark"
    try:
        proc = subprocess.run(["defaults", "read", "-g", "AppleInterfaceStyle"], capture_output=True, text=True,
                              check=False)
    except OSError:
        return "dark"
    return "dark" if "Dark" in proc.stdout else "light"


def render_markdown(repo, path, plain):
    """Show a Markdown file through mdcat (full width, the terminal's theme); plain text when asked or without mdcat."""
    mdcat = shutil.which("mdcat")
    if plain or not mdcat:
        sys.stdout.write(check.read_text(path))
        return 0
    stdin = None if sys.stdin.isatty() else subprocess.DEVNULL
    command = [mdcat, "--theme", detect_terminal_theme(), "--full-width", os.path.relpath(path, repo)]
    return subprocess.run(command, cwd=repo, stdin=stdin, check=False).returncode


def find_document(repo, reg, ident, kind):
    """The file of `arg.py brief|report ID`: a file path, a task's registered or conventional file; RefusedError
    when there is none."""
    for candidate in (os.path.join(repo, ident), ident):
        if os.path.isfile(candidate):
            return candidate
    folder, on_disk_of = (BRIEFS, brief_on_disk) if kind == "brief" else (REPORTS, report_on_disk)
    task = next((t for t in reg["tasks"] if t.get("id") == ident), None)
    if task is not None:
        found = on_disk_of(repo, task)
        if found:
            return os.path.join(repo, found)
        raise RefusedError("%s not found for task %s (status: %s)" % (kind, ident, task.get("status")))
    for name in ("%s.md" % ident, ident):
        if os.path.isfile(os.path.join(repo, folder, name)):
            return os.path.join(repo, folder, name)
    raise RefusedError("%s not found for %s" % (kind, ident))


def cmd_view(repo, args):
    """arg.py brief ID and report ID."""
    return render_markdown(repo, find_document(repo, load(repo), args.id, args.command), args.plain)


def cmd_show(repo, args):
    """arg.py show ID."""
    reg = load(repo, allow_missing=True)
    task = task_of(reg, args.id)
    sys.stdout.write(yaml.safe_dump(task, sort_keys=False, allow_unicode=True, width=116))
    for label, path in (("brief", brief_path(args.id)), ("report", report_path(args.id))):
        sys.stdout.write("%s file: %s (%s)\n" % (label, path, "exists" if exists(repo, path) else "missing"))
    missing = item_problems(repo, task)
    for item in task.get("items") or []:
        covered = not any(item_tag(item["n"]) in p for p in missing)
        state = "covered" if covered else "MISSING"
        sys.stdout.write("%s %s in the brief's Done when\n" % (item_tag(item["n"]), state))
    return 0


def falsifier_rounds(repo, task):
    """(rounds, NO-GO verdicts) of a task in its falsifier.md. A fix-group member reads the group's file (its first
    id's run dir) and counts only the rounds with a `**TASK (<ID>):**` line for it, and only its own NO-GOs."""
    group = check.split_ids(task["group"]) if task.get("group") else [task["id"]]
    text = check.read_text(os.path.join(repo, check.run_dir(group), "falsifier.md"))
    if len(group) == 1:
        return len(check.ROUND.findall(text)), sum(v == "NO-GO" for _, _, v in check.VERDICT.findall(text))
    starts = [m.start() for m in check.ROUND.finditer(text)] + [len(text)]
    mine = [[v for _, named, v in check.VERDICT.findall(text[a:b]) if named == task["id"]]
            for a, b in zip(starts, starts[1:], strict=False)]
    mine = [verdicts for verdicts in mine if verdicts]
    return len(mine), sum(v == "NO-GO" for verdicts in mine for v in verdicts)


def unit_clocks(tasks):
    """[(label, hours)] of the done tasks, a fix group once (its ids joined with +, its earliest start to its latest
    end): the members share one implementer run, so summing them counts the run once per member."""
    units = {}
    for task in [t for t in tasks if t.get("status") == "done"]:
        units.setdefault(task.get("group") or task["id"], []).append(task)
    clocks = []
    for key, members in units.items():
        starts = [m.get("startedAt") for m in members if m.get("startedAt")]
        ends = [m.get("doneAt") for m in members if m.get("doneAt")]
        hours = hours_between(min(starts), max(ends)) if starts and ends else None
        clocks.append((key.replace(",", "+"), hours))
    return clocks


def batch_of(reg, batch_id):
    """The batch row; RefusedError when there is none."""
    batch = next((b for b in reg["batches"] if b.get("id") == batch_id), None)
    if batch is None:
        raise RefusedError("no batch %s in the registry" % batch_id)
    return batch


def facts_text(repo, batch_id):
    """The facts of a batch: registry counts, rounds, milestone, the check-batch gate, models and production
    (DECISIONS 74)."""
    batch = batch_of(load(repo), batch_id)
    start = review_facts.when(batch.get("openedAt")) or datetime.datetime.min.replace(tzinfo=datetime.UTC)
    end = review_facts.when(batch.get("closedAt")) or datetime.datetime.now(datetime.UTC)
    base, head = str(batch.get("base") or check.root_commit(repo)), check.head_sha(repo)
    log = os.path.join(repo, BATCHES, "%s-check-batch.log" % batch_id)
    gate = check.read_arg(repo, "check-batch.pass") if batch.get("status") == "open" else None
    lines = registry_facts(repo, batch_id) + [
        "", review_facts.check_batch_line(gate, check.read_text(log) if os.path.isfile(log) else ""),
        review_facts.models_line(repo, start, end, os.path.expanduser("~")),
        review_facts.production_line(repo, base, head)]
    return "\n".join(review_facts.wrapped(lines)) + "\n"


def cmd_batch_facts(repo, args):
    """arg.py batch-facts B [--write REVIEW]: the facts a review starts with; --write puts them into the review as its
    section 1, hashed, which save-review and end-batch hold unedited (DECISIONS 74)."""
    text = facts_text(repo, args.id)
    if not args.write:
        sys.stdout.write(text)
        return 0
    path = os.path.join(repo, args.write)
    old = check.read_text(path) if os.path.isfile(path) else ""
    with open(path, "w", encoding="utf-8") as f:
        f.write(review_facts.write_block(old, text))
    sys.stdout.write("wrote section 1 of %s\n" % args.write)
    return 0


def registry_facts(repo, batch_id):
    """The registry half of the facts, as lines."""
    reg = load(repo)
    batch = batch_of(reg, batch_id)
    rows = {t["id"]: t for t in reg["tasks"]}
    tasks = [rows[i] for i in batch.get("tasks") or [] if i in rows]
    base = batch.get("base") or check.root_commit(repo)
    commits = check.commits_since(repo, base)
    lines = ["batch %s · milestone %s · base %s · head %s" % (batch["id"], batch.get("milestone"), str(base)[:8],
                                                             check.head_sha(repo)[:8]),
             "opened %s · closed %s · %d commits since base" % (batch.get("openedAt"), batch.get("closedAt") or "-",
                                                                len(commits)),
             "tasks: %s" % counts(tasks), "",
             "| Task | Tier | Status | Falsifier rounds | NO-GOs | Rejections (work/tests) |",
             "| :-- | :-- | :-- | :-- | :-- | :-- |"]
    for task in tasks:
        rounds, nogos = falsifier_rounds(repo, task)
        rej = task.get("rejections") or {}
        lines.append("| %s | %s | %s | %d | %d | %d/%d |" % (task["id"], task.get("tier"), task.get("status"), rounds,
                                                            nogos, rej.get("work", 0), rej.get("tests", 0)))
    clocks = unit_clocks(tasks)
    known = [hours for _, hours in clocks if hours is not None]
    lines += ["", "units done: %d (a fix group counts once) · wall clock %s h summed over units%s" % (
        len(clocks), "%.1f" % sum(known) if known else "-",
        "" if len(known) == len(clocks) else " (%d without startedAt/doneAt)" % (len(clocks) - len(known)))]
    milestone = milestone_of(reg, batch.get("milestone")) or {}
    still = [t["id"] for t in reg["tasks"] if t.get("milestone") == milestone.get("id")
             and t.get("status") not in TERMINAL]
    lines += ["", "milestone exit: %s" % milestone.get("exit", "-"),
              "milestone tasks still open: %s" % (", ".join(sorted(still, key=id_key)) or "none")]
    return lines


# ---------------------------------------------------------------- next

STAGE_INDENT = " " * 17  # a stage header is "  n. TITLE" padded to 17; its details start under the mark
RUNBOOK_DOC = "docs/features/README.md §3"
NOTES_LIMIT = 400


def stage_mark(done, here):
    """[x], or [ ] with the YOU ARE HERE pointer on the first stage not done, or a dim [ ]."""
    if done:
        return paint(Clr.BGRN, "[x]")
    if here:
        return "%s %s" % (paint(Clr.BRED, "[ ]"), paint(Clr.BYEL, "<- YOU ARE HERE"))
    return paint(Clr.DIM, "[ ]")


def detail(text, code=""):
    """A stage's detail text wrapped under the mark, painted line by line."""
    return [paint(code, line) if code else line for line in wrapped(text, STAGE_INDENT)]


def stage(number, title, done, here, details, trail=""):
    """A stage: '  1. BRIEF       [x]' and its detail lines."""
    head = "  %s%s%s" % (paint(Clr.BLD, ("%d. %s" % (number, title)).ljust(15)), stage_mark(done, here), trail)
    return [head] + details + [""]


def runbook(stages):
    """Lines for (title, done, details[, trail]) stages; the first stage not done is 'here'."""
    here = next((n for n, st in enumerate(stages) if not st[1]), len(stages))
    return [line for n, st in enumerate(stages) for line in stage(n + 1, st[0], st[1], n == here, st[2], *st[3:])]


def next_in_batch(reg, batch):
    """The task (or group) the batch runs next: an in-progress one, else the first ready one whose dependencies are
    met; [] when none."""
    rows = {t["id"]: t for t in reg["tasks"]}
    tasks = [rows[i] for i in batch.get("tasks") or [] if i in rows]
    running = [t for t in tasks if t.get("status") == "in-progress"]
    if running:
        group = running[0].get("group")
        return [t for t in tasks if group and t.get("group") == group] or running[:1]
    return [t for t in tasks if t.get("status") == "ready" and not unmet(reg, t)][:1]


GOALS = {"T0": "implements (no falsifier at T0), make check-task, report, make end-task",
         "T1": "implements, falsifier TASK pass until GO, stamp, make check-task, report, make end-task",
         "T2": "implements, falsifier CODE + TASK until GO, stamp, make check-task, report, make end-task"}


def brief_stage(repo, tasks, tier):
    """Details of the BRIEF stage: where the briefs are, or who writes the first one."""
    first = tasks[0]
    if all(brief_on_disk(repo, t) for t in tasks):
        lines = []
        for task in tasks:
            lines += detail(brief_on_disk(repo, task), Clr.CYN)
            if not task.get("brief"):
                lines += detail("(on disk, not yet registered — `start` records it)", Clr.DIM)
        return lines + detail("Read it before spending anything on it; <=2 pages.")
    path = brief_path(first["id"])
    if tier != "T2":
        return detail("the orchestrator writes %s from the issue text" % path)
    return (detail("ARCHITECT · Opus") + detail("/arg-brief %s" % first["id"], Clr.CYN)
            + detail("omp -> /skill:arg-brief %s" % first["id"], Clr.CYN)
            + detail("-> writes %s, then stops. You review it." % path)
            + detail("or /arg-orchestrate: it briefs, implements and reviews each task", Clr.DIM))


def start_stage(tasks, ids):
    """Details of the START stage: since when, or the command."""
    first = tasks[0]
    if first.get("status") == "in-progress":
        return ["%s%s is %s since %s" % (STAGE_INDENT, paint(Clr.BYEL, ids), status_cell("in-progress", 0),
                                        first.get("startedAt", "?"))]
    return (["%sYOU: %s" % (STAGE_INDENT, paint(Clr.CYN, "make start-task ID=%s" % ids))]
            + detail("(brief already committed; commits the registry, records BASE)", Clr.DIM))


def lanes(ids, tier):
    """The IMPLEMENT stage's three harness launch forms, each with what it runs."""
    goal = wrapped("-> " + GOALS[tier], " " * 12, " " * 9)
    same = wrapped("-> same order and gates as lane A", " " * 12, " " * 9)
    omp = "/skill:arg-implement %s" % ids
    return (["", "     lane A (Claude Code)", "         Sonnet bypass -> " + paint(Clr.CYN, "/arg-implement %s" % ids)]
            + goal + ["", "     lane B (Antigravity)", "         agy -> " + paint(Clr.CYN, "/arg-implement %s" % ids)]
            + same + ["", "     omp (Oh My Pi)", "         omp -> " + paint(Clr.CYN, omp),
                      "         " + paint(Clr.DIM, "(omp has no bare /arg-implement; it arrives as plain text)")]
            + same + [""]
            + [paint(Clr.DIM, line) for line in wrapped("every lane runs make check-task and make end-task itself; "
                                                        "or /arg-orchestrate (omp: /skill:arg-orchestrate) runs the "
                                                        "whole batch", " " * 5)])


def lane_stage(repo, ids, tier):
    """Where a unit in a lane is: IMPLEMENT, LAND, CHECK-TASK or END."""
    if landing_unit(repo) == ids[0]:
        return "END" if check.marker_problem(repo, "check-task.pass", "") is None else "CHECK-TASK"
    lane = lane_dir(repo, ids[0])
    if os.path.isdir(lane) and (tier == "T0" or check.marker_problem(lane, "falsifier-go", "") is None):
        return "LAND"
    return "IMPLEMENT"


def lane_rows(repo, reg, batch):
    """At caps.lanes > 1: a row per lane: the unit in it, its stage and worktree; a free lane gets the next ready task
    of the batch whose scope does not clash."""
    rows = {t["id"]: t for t in reg["tasks"]}
    units = sorted(in_progress_units(reg), key=lambda u: id_key(check.split_ids(u)[0]))
    lines = ["%s   caps.lanes %d; main lands each lane (make land), then make check-task and make end-task" %
             (paint(Clr.BLD, "LANES"), cap(reg, "lanes"))]
    for n, unit in enumerate(units, 1):
        ids = check.split_ids(unit)
        stage_name = lane_stage(repo, ids, check.group_tier([rows[i] for i in ids]))
        lines.append("  lane %d  %-9s %-10s %s" % (n, unit, stage_name, lane_dir(repo, ids[0])))
    clash, running = scope_clasher(repo), [rows[check.split_ids(u)[0]] for u in units]
    ready = [rows[i] for i in batch.get("tasks") or [] if i in rows and rows[i].get("status") == "ready"
             and not unmet(reg, rows[i])]
    free = fill_step(list(running), ready, cap(reg, "lanes"), clash)[len(running):]
    lines += ["  lane %d  %-9s %-10s make start-task ID=%s" % (len(units) + n, t["id"], "ready", t["id"])
              for n, t in enumerate(free, 1)]
    return lines + [""]


def implement_state(repo, tasks, tier, in_lane):
    """(implemented, landed, where to implement) of a started task or group; landed is always true on one lane."""
    unit = tasks[0]["id"]
    if not in_lane:
        stamped = bool(check.read_arg(repo, "falsifier-go"))
        return stamped or tier == "T0", True, "   pick ONE lane, in this checkout on main"
    return (lane_stage(repo, [unit], tier) != "IMPLEMENT", landing_unit(repo) == unit,
            "   pick ONE harness, in the lane worktree " + lane_dir(repo, unit))


def task_stages(repo, batch, tasks, in_lane=False):
    """The stages of one task or fix group of the open batch, ready for printing; in a lane (caps.lanes > 1) LAND sits
    between IMPLEMENT and CHECK-TASK."""
    ids = ",".join(t["id"] for t in tasks)
    first = tasks[0]
    tier = check.group_tier(tasks)
    started = first.get("status") == "in-progress"
    implemented, landed, where = implement_state(repo, tasks, tier, in_lane)
    implemented, landed = started and implemented, started and landed
    passed = landed and check.marker_problem(repo, "check-task.pass", "") is None
    stages = [("BRIEF", all(brief_on_disk(repo, t) for t in tasks), brief_stage(repo, tasks, tier)),
              ("START", started, start_stage(tasks, ids)), ("IMPLEMENT", implemented, lanes(ids, tier), where)]
    if in_lane:
        stages.append(("LAND", landed, detail("make land ID=%s" % ids, Clr.CYN)
                       + detail("in main: rebase onto main, re-stamp or exit 3 NEW ROUND (one more falsifier round "
                                "in the lane), fast-forward main", Clr.DIM)))
    gate = "in main, queued on the tests lock; run it once in the background" if in_lane else \
        "minutes; run it once in the background"
    stages += [("CHECK-TASK", passed, detail("make check-task", Clr.CYN) + detail(gate, Clr.DIM)),
               ("END", False, detail("make end-task ID=%s" % ids, Clr.CYN)
                + detail("report first: %s" % report_path(first["id"]), Clr.DIM)),
               ("BATCH END", False, detail("make check-batch, /arg-review %s, make end-batch" % batch["id"], Clr.CYN),
                "   when no task in %s is left to run:" % batch["id"])]
    return runbook(stages)


def notes_lines(tasks):
    """The tasks' notes collapsed to one paragraph, cut at 400 characters, with the pointer to the rest."""
    lines = []
    for task in [t for t in tasks if t.get("notes")]:
        notes = " ".join(str(task["notes"]).split())
        prefix = "%s: " % task["id"] if len(tasks) > 1 else ""
        text = prefix + (notes[:NOTES_LIMIT] + "…" if len(notes) > NOTES_LIMIT else notes)
        body = textwrap.wrap(text, max(40, terminal_width() - 8))
        if len(notes) > NOTES_LIMIT:
            body.append("(`make show ID=%s` for the rest)" % task["id"])
        lead = " " * 8 if lines else "%s   " % paint(Clr.CYN, "notes")
        lines += [(lead if n == 0 else " " * 8) + highlight(line) for n, line in enumerate(body)]
    return lines


def next_head(tasks, why):
    """NEXT, why and notes for the task or group the batch runs next."""
    ids = ",".join(t["id"] for t in tasks)
    lead = "NEXT    %s  [%s %s]  " % (ids, check.group_tier(tasks), tasks[0].get("kind"))
    color_lead = "%s    %s  [%s %s]  " % (paint(Clr.BGRN, "NEXT"), paint(Clr.BYEL, ids), check.group_tier(tasks),
                                          paint(Clr.CYN, str(tasks[0].get("kind"))))
    title = wrapped(" / ".join(str(t.get("title")) for t in tasks), " " * 8, " " * len(lead))
    out = [color_lead + highlight(title[0][len(lead):])] if title else [color_lead]
    out += [highlight(line) for line in title[1:]]
    return out + ["%s     %s" % (paint(Clr.CYN, "why"), highlight(why))] + notes_lines(tasks)


def batch_end_runbook(repo, batch):
    """The runbook once every task of the open batch is settled."""
    review = "%s/%s.review.md" % (BATCHES, batch["id"])
    stages = [("CHECK-BATCH", check.marker_problem(repo, "check-batch.pass", "") is None,
               detail("make check-batch >%s/%s-check-batch.log 2>&1" % (BATCHES, batch["id"]), Clr.CYN)
               + detail("about 10 minutes: local deploy, e2e, smoke through Traefik", Clr.DIM)),
              ("REVIEW", exists(repo, review), detail("/arg-review %s   (Opus)" % batch["id"], Clr.CYN)
               + detail("writes %s with the next batch's proposal" % review, Clr.DIM)),
              ("END-BATCH", False, detail("make end-batch REVIEW=%s" % review, Clr.CYN)
               + detail("after you read and approve the review", Clr.DIM))]
    return runbook(stages)


def no_batch_runbook(reg):
    """The runbook while no batch is open."""
    closed = [b for b in reg["batches"] if b.get("status") == "closed"]
    proposal = (closed[-1].get("proposal") or []) if closed else []
    if proposal:
        review = closed[-1].get("review")
        return runbook([("REVIEW", True, detail("%s  (%s)" % (review, closed[-1].get("verdict")))),
                        ("START-BATCH", False, detail("read the review, then: make start-batch", Clr.CYN)
                         + detail("opens a batch with the proposal: %s" % ", ".join(proposal), Clr.DIM))])
    ready = [t for step in plan_order(reg, 1)[0] for _, t in step if t.get("status") == "ready" and not unmet(reg, t)]
    first = [t["id"] for t in ready[:max(1, cap(reg, "batchTasks") // 2)]]
    pick = detail("you pick the batch (make order lists the open tasks)")
    return runbook([("START-BATCH", False, pick + (detail("make start-batch IDS=%s" % ",".join(first), Clr.CYN)
                                                    if first else []))])


def nothing_to_run(why):
    """The NOTHING TO RUN headline."""
    return "%s — %s" % (paint(Clr.BYEL, "NOTHING TO RUN"), why)


def next_why(tasks, batch):
    """Why these tasks are next."""
    ids = ", ".join(t["id"] for t in tasks)
    if tasks[0].get("status") == "in-progress":
        return "%s is in-progress since %s: finish it" % (ids, tasks[0].get("startedAt", "?"))
    return "first ready task of %s in run order" % batch["id"]


def runbook_head():
    """The RUNBOOK heading and what it means, wrapped, then a blank line."""
    text = "RUNBOOK — who runs what; [x] = already done. Full detail: %s" % RUNBOOK_DOC
    lines = wrapped(text, " " * 10, " " * 2)
    first = lines[0].replace("RUNBOOK", paint(Clr.BLD, "RUNBOOK"), 1)
    return [first] + [paint(Clr.DIM, line) for line in lines[1:]] + [""]


def cmd_next(repo, _args):
    """arg.py next."""
    if not os.path.isfile(registry_path(repo)):
        sys.stdout.write("%s · registry is empty (%s does not exist yet)\n" %
                         (paint(Clr.BBLU, "Autonomics"), check.REGISTRY))
        return 0
    reg = load(repo)
    milestone = current_milestone(reg)
    if milestone is None:
        sys.stdout.write("%s · every milestone is done\n" % paint(Clr.BBLU, "Autonomics"))
        return 0
    lines = ["%s · milestone %s — %s" % (paint(Clr.BBLU, "Autonomics"), paint(Clr.BLD, milestone["id"]),
                                         milestone.get("name", "")), highlight(batch_line(reg))]
    lines += [paint(Clr.DIM, line) for line in wrapped("exit    %s" % milestone.get("exit", ""), " " * 8, "")]
    lines.append("")
    batch = open_batch(reg)
    tasks = next_in_batch(reg, batch) if batch else []
    if tasks:
        lines += next_head(tasks, next_why(tasks, batch)) + [""]
        lines += lane_rows(repo, reg, batch) if lanes_on(reg) else []
        lines += runbook_head()
        lines += task_stages(repo, batch, tasks, lanes_on(reg))
    elif batch:
        lines += [nothing_to_run("every task is settled in batch %s" % batch["id"]), ""]
        lines += batch_end_runbook(repo, batch)
    else:
        lines += [nothing_to_run("NO OPEN BATCH"), ""] + no_batch_runbook(reg)
    sys.stdout.write("\n".join(lines).rstrip("\n") + "\n")
    return 0


# ---------------------------------------------------------------- simple writes


def next_task_id(reg, milestone):
    """The next free id of a milestone."""
    numbers = [id_key(t["id"])[1] for t in reg["tasks"] if t.get("milestone") == milestone]
    return "%s.%d" % (milestone, max(numbers, default=0) + 1)


def split_list(value):
    """Ids from a comma-separated option."""
    return [part.strip() for part in (value or "").split(",") if part.strip()]


def cmd_add(repo, args):
    """arg.py add: a new task row."""
    missing = not os.path.isfile(registry_path(repo))
    reg = load(repo, allow_missing=True)
    if milestone_of(reg, args.milestone) is None:
        if not missing:
            raise RefusedError("no milestone %s" % args.milestone)
        if not MILESTONE_ID.match(args.milestone):
            raise RefusedError("milestone id %r is not M<n>" % args.milestone)
        status = "planned" if args.milestone == BACKLOG_MILESTONE else "open"
        reg["milestones"].append({"id": args.milestone, "name": args.milestone, "exit": "-", "status": status})
    depends = split_list(args.depends)
    for dep in depends:
        task_of(reg, dep)
    task_id = next_task_id(reg, args.milestone)
    backlog = args.backlog or args.milestone == BACKLOG_MILESTONE
    row = {"id": task_id, "milestone": args.milestone, "title": args.title, "tier": args.tier, "kind": args.kind,
           "status": "backlog" if backlog else "ready", "depends_on": depends}
    if args.notes:
        row["notes"] = args.notes
    join = fixes_join(reg, row, args)
    paths = [check.REGISTRY]
    if args.batch or join:
        batch = open_batch(reg)
        if batch is None or (args.batch and batch["id"] != args.batch):
            raise RefusedError("batch %s is not the open batch" % args.batch)
        refuse_open_fixes(reg, batch, [row])
        row["status"], row["batch"] = "ready", batch["id"]
        batch["tasks"] = list(batch.get("tasks") or []) + [task_id]
        paths.append(append_added(repo, batch, [row]))
    reg["tasks"].append(row)
    save(repo, reg)
    commit_paths(repo, paths, "task(%s): added" % task_id)
    sys.stdout.write("%s\n" % task_id)
    return 0


def is_fix(task):
    """True for a row that is itself a fix: kind fix, or one that fixes a task."""
    return task.get("kind") == "fix" or task.get("fixes") not in (None, NO_TASK)


def refuse_open_fixes(reg, batch, joining):
    """Refuse fix rows joining the open batch past caps.openFixes fix rows not yet started (DECISIONS.md #66): one
    row per review item made B013 92 rows; a further item is folded into a ready row of its area instead."""
    order = batch.get("tasks") or []
    waiting = [t["id"] for t in reg["tasks"] if t["id"] in order and is_fix(t) and t.get("status") == "ready"]
    adding = [t["id"] for t in joining if is_fix(t) and t["id"] not in waiting]
    if adding and len(waiting) + len(adding) > cap(reg, "openFixes"):
        raise RefusedError("%s already holds %d fix rows not started (caps.openFixes %d): %s. Fold the item into "
                           "the row of its area: tools/arg.py fold <ID> --title '<item>' --fixes <ID|none>"
                           % (batch["id"], len(waiting), cap(reg, "openFixes"), ", ".join(waiting)))


def item_tag(n):
    """The tag a brief's `## Done when` line carries for folded item n."""
    return "[item %d]" % n


def done_when(text):
    """The `## Done when` section of a brief ('' when it has none)."""
    found = re.search(r"^## Done when[^\n]*\n(.*?)(?=^## |\Z)", text, re.MULTILINE | re.DOTALL)
    return found.group(1) if found else ""


def item_problems(repo, task):
    """`<ID>: ...` for each folded item the brief's `## Done when` has no line tagged [item n] for (DECISIONS.md #66):
    a brief written before the fold must be amended before start-task and end-task accept it."""
    section = done_when(check.read_text(os.path.join(repo, brief_path(task["id"]))))
    return ["%s: the brief's ## Done when has no line tagged %s (folded %s: %s); add it, then tools/arg.py "
            "save-brief %s" % (task["id"], item_tag(item["n"]), str(item.get("at"))[:10], item.get("title"),
                               task["id"])
            for item in task.get("items") or [] if item_tag(item["n"]) not in section]


def cmd_fold(repo, args):
    """arg.py fold ID: one more item on a ready fix, docs, infra or process row (DECISIONS.md #66)."""
    title = " ".join(args.title.split())
    if not title:
        raise RefusedError("the title is empty")
    reg = load(repo)
    task = task_of(reg, args.id)
    problems = []
    if task.get("status") != "ready":
        problems.append("%s is %s: only a ready row takes an item (a started one cannot: file a row)" %
                        (task["id"], task.get("status")))
    if task.get("kind") not in GROUP_KINDS:
        problems.append("%s is a %s task: items fold into %s rows" % (task["id"], task.get("kind"),
                                                                      "/".join(GROUP_KINDS)))
    items = list(task.get("items") or [])
    if len(items) + 1 >= cap(reg, "bundleItems"):
        problems.append("%s holds %d items (caps.bundleItems %d): file a row for another area" %
                        (task["id"], len(items) + 1, cap(reg, "bundleItems")))
    if args.tier and check.TIERS.index(args.tier) < check.TIERS.index(task.get("tier") or "T0"):
        problems.append("%s is %s; a tier is only ever raised" % (task["id"], task.get("tier")))
    if args.fixes != NO_TASK:
        target = task_of(reg, args.fixes)
        batch = open_batch(reg)
        if is_fix(target) and batch and target.get("batch") == batch["id"] and not args.user_word:
            problems.append("%s is itself a fix: an item fixing it joins %s only with --user-word '<the user's "
                            "words>'" % (target["id"], batch["id"]))
    if problems:
        raise RefusedError("cannot fold into %s:\n  - %s" % (args.id, "\n  - ".join(problems)))
    n = len(items) + 2
    item = {"n": n, "title": title, "fixes": args.fixes, "at": now()}
    if args.notes:
        item["notes"] = args.notes
    if args.user_word:
        item["userWord"] = args.user_word
    task["items"] = items + [item]
    if args.tier:
        task["tier"] = args.tier
    append_note(task, "item %d" % n, "%s (fixes %s)" % (title, args.fixes))
    save(repo, reg)
    commit_paths(repo, [check.REGISTRY], "task(%s): item %d folded" % (task["id"], n))
    sys.stdout.write("%s item %d\n" % (task["id"], n))
    if exists(repo, brief_path(task["id"])):
        sys.stdout.write("the brief of %s does not cover item %d yet: add a `## Done when` line tagged %s, then "
                         "tools/arg.py save-brief %s\n" % (task["id"], n, item_tag(n), task["id"]))
    return 0


def fixes_join(reg, row, args):
    """Record --fixes on the new row; True when it joins the open batch (DECISIONS.md #60). A defect in a task of the
    open batch is fixed in that batch, outside the batch cap. A defect in a row that is itself a fix joins only on the
    user's word (--user-word); without it the row is blocked with the question, so the chain cannot grow alone."""
    if args.kind == "fix" and not args.fixes:
        raise RefusedError("a fix row says whose defect it is: --fixes <ID> (the task whose code has it; a task of the "
                           "open batch joins that batch) or --fixes %s (older code no task owns)" % NO_TASK)
    if not args.fixes:
        if args.user_word:
            raise RefusedError("--user-word goes with --fixes")
        return False
    row["fixes"] = args.fixes
    if args.fixes == NO_TASK:
        return False
    target, batch = task_of(reg, args.fixes), open_batch(reg)
    if batch is None or target.get("batch") != batch["id"]:
        return False
    if is_fix(target) and not args.user_word:
        if args.batch:
            raise RefusedError("%s is itself a fix: a fix of it joins %s only with --user-word '<the user's words>'"
                               % (target["id"], batch["id"]))
        row["status"] = "blocked"
        append_note(row, "blocked", "a defect in %s, itself a fix: fix it in %s too? Only on the user's word: "
                                    "tools/arg.py unblock %s and batch-add %s, or cancel it" %
                    (target["id"], batch["id"], row["id"], row["id"]))
        sys.stdout.write("%s is blocked: %s is itself a fix, so this one joins %s only on the user's word\n" %
                         (row["id"], target["id"], batch["id"]))
        return False
    if args.user_word:
        append_note(row, "note", "joined %s on the user's word: %s" % (batch["id"], args.user_word))
    return True


def update_task(repo, task_id, change, message):
    """Load, change one task with change(reg, task), save and commit with `task(<ID>): message`."""
    reg = load(repo)
    task = task_of(reg, task_id)
    change(reg, task)
    save(repo, reg)
    commit_paths(repo, [check.REGISTRY], "task(%s): %s" % (task_id, message))
    return reg, task


def transition(repo, task_id, before, after, message, why=None):
    """Move one task from one of the `before` statuses to `after` (with an optional dated note) and commit it."""
    def change(_reg, task):
        status = task.get("status")
        if status not in before:
            raise RefusedError("%s is already %s" % (task["id"], status) if status in TERMINAL else
                               "%s is %s, not %s" % (task["id"], status, " or ".join(before)))
        task["status"] = after
        if why:
            append_note(task, after, why)
    update_task(repo, task_id, change, message)
    return 0


def cmd_promote(repo, args):
    """arg.py promote ID: backlog -> ready."""
    return transition(repo, args.id, ("backlog",), "ready", "promoted")


def cmd_retier(repo, args):
    """arg.py retier ID TIER: only upwards."""
    def change(_reg, task):
        if check.TIERS.index(args.tier) <= check.TIERS.index(task.get("tier") or "T0"):
            raise RefusedError("%s is %s; a tier is only ever raised" % (task["id"], task.get("tier")))
        task["tier"] = args.tier
    update_task(repo, args.id, change, "retiered to %s" % args.tier)
    return 0


def cmd_settle(repo, args):
    """arg.py block, fail and cancel: the status, with the reason appended to the notes."""
    status = {"block": "blocked", "fail": "failed", "cancel": "cancelled"}[args.command]
    transition(repo, args.id, OPEN, status, status, args.why)
    settle_lane(repo, args.id, status)
    return 0


def cmd_reject(repo, args):
    """arg.py reject ID --class work|tests: count a falsifier NO-GO; exit 1 at the cap."""
    def change(_reg, task):
        rejections = dict(task.get("rejections") or {})
        rejections[args.cls] = int(rejections.get(args.cls, 0)) + 1
        task["rejections"] = rejections
    reg, task = update_task(repo, args.id, change, "falsifier NO-GO (%s)" % args.cls)
    count = task["rejections"][args.cls]
    limit = cap(reg, "workNoGo" if args.cls == "work" else "testsNoGo")
    if count >= limit:
        what = "stop and report" if args.cls == "work" else "ask the user how to prove it"
        sys.stdout.write("CAP: %d %s NO-GOs on %s (cap %d): %s\n" % (count, args.cls, args.id, limit, what))
        return 1
    sys.stdout.write("%s: %d %s NO-GOs (cap %d)\n" % (args.id, count, args.cls, limit))
    return 0


# ---------------------------------------------------------------- lanes (caps.lanes 2 or 3, DECISIONS.md #27 and #29)


def lanes_on(reg):
    """True when more than one task may run at once, each in its own lane worktree."""
    return cap(reg, "lanes") > 1


def real_casing(path):
    """path with every existing component's real on-disk name (APFS is case-insensitive but case-preserving, so a
    joined path can differ in case from the directory on disk; a component missing on disk is kept as given)."""
    parent, name = os.path.split(path)
    if not parent or parent == path:
        return path
    if not os.path.isdir(parent):
        return os.path.join(real_casing(parent), name)
    try:
        real = os.stat(os.path.join(parent, name))
    except OSError:
        return os.path.join(real_casing(parent), name)
    chosen = name
    for entry in os.listdir(parent):
        try:
            found = os.stat(os.path.join(parent, entry))
        except OSError:  # a broken symlink under WORK_ROOT is not this path
            continue
        if (found.st_dev, found.st_ino) == (real.st_dev, real.st_ino):
            chosen = entry
            break
    return os.path.join(real_casing(parent), chosen)


def lane_dir(repo, unit):
    """/tmp/autonomics/<checkout>/lanes/<unit>: the lane worktree of a unit (its first id); not created here, in the
    real on-disk casing so tools run through it load .editorconfig (M4.81)."""
    return real_casing(os.path.join(check.WORK_ROOT, os.path.basename(check.workflow_root(repo)), "lanes", unit))


def branch_exists(repo, branch):
    """True when a local branch exists."""
    return check.git(repo, "show-ref", "--verify", "--quiet", "refs/heads/" + branch, check=False).returncode == 0


def unit_scope(repo, ids):
    """The union of the briefs' Scope paths of a unit (check.unit_scope)."""
    return check.unit_scope(repo, ids)


def scope_clash(mine, theirs):
    """(hard, soft) overlaps of two scopes, a prediction for starting a lane: overlapping tokens, soft when both are
    docs/architecture/*.md or visual baselines, either is a wire-contract mirror (the DTO .cs files carry that
    overlap), or both are under ClientApp/visual/ and do not name the same file. An implicitly shared file clashes
    only when both name it; make land treats it as in every scope (DECISIONS.md #67, #68)."""
    hard, soft = [], []
    for first in mine:
        for second in theirs:
            if check.patterns_overlap(first, second):
                name = first if first == second else "%s ~ %s" % (first, second)
                visual = check.is_visual_harness(first) and check.is_visual_harness(second) \
                    and not (first == second and not first.endswith("/"))
                allowed = (check.is_soft(first) and check.is_soft(second)) or check.is_wire_mirror(first) \
                    or check.is_wire_mirror(second) or visual
                (soft if allowed else hard).append(name)
    return hard, soft


def lane_problems(repo, reg, ids, force=None):
    """(problems, info notes, forced) of starting a unit in a lane beside the units in progress (caps.lanes > 1).
    force (the user's reason) lifts the Scope clashes with units in progress (DECISIONS.md #30); forced is
    [(other unit, its clash)]. A missing Scope, a manifest and a left-over branch stay refused: make land needs the
    Scope to call a NEW ROUND; a manifest changes main's .venv and node_modules."""
    unit, scope = ",".join(ids), unit_scope(repo, ids)
    problems = [] if scope else ["%s: the brief's ## Scope names no file on its Touch: line (a lane needs one)" % unit]
    problems += ["%s: Scope names %s; .venv and node_modules are symlinked into lanes, so a manifest change runs "
                 "alone (make set-cap LANES=1)" % (unit, t) for t in scope if check.is_manifest(t)]
    notes, forced = [], []
    for other in sorted(in_progress_units(reg)):
        hard, soft = scope_clash(scope, unit_scope(repo, check.split_ids(other)))
        if hard and force:
            forced.append((other, hard))
        elif hard:
            problems.append("%s overlaps %s, in progress: %s (only on the user's word: tools/arg.py start %s --force "
                            "'<why, whose word>')" % (unit, other, ", ".join(hard), unit))
        elif soft:
            notes.append("%s and %s both touch %s (docs/architecture, wire-contract mirrors and the "
                         "visual harness: allowed)" % (unit, other, ", ".join(soft)))
    branch = LANE_BRANCH % ids[0]
    if branch_exists(repo, branch) and not os.path.isdir(lane_dir(repo, ids[0])):
        problems.append("%s is left from a run that did not land; keep it or delete it (your call): git branch -D %s"
                        % (branch, branch))
    if force and not forced and not problems:
        problems.append("--force: nothing to force (%s clashes with no unit in progress); start it without --force"
                        % unit)
    return problems, notes, forced


def link_shared_dirs(repo, lane):
    """Symlink the main worktree's .venv and node_modules into a lane or a scratch worktree, and keep the links out of
    git status; a link that points anywhere else is replaced (B014's FalsM459: a poisoned node_modules link)."""
    exclude = check.git(repo, "rev-parse", "--git-path", "info/exclude").stdout.strip()
    exclude = exclude if os.path.isabs(exclude) else os.path.join(repo, exclude)
    for rel in LANE_LINKS:
        source, target = os.path.join(repo, rel), os.path.join(lane, rel)
        if os.path.islink(target) and os.readlink(target) != source:
            os.unlink(target)
        if os.path.isdir(source) and not os.path.lexists(target):
            os.makedirs(os.path.dirname(target), exist_ok=True)
            os.symlink(source, target)
        if "/" + rel not in check.read_text(exclude).splitlines():
            check.write_line(exclude, "/" + rel, "a")


def start_lane(repo, ids, ident):
    """The lane half of start-task: a worktree on lane/<unit> at main's HEAD with its own BASE (a parked lane
    resumes as it was); main's arg markers are left alone. Prints LANE= and R=."""
    unit, head = ids[0], check.head_sha(repo)
    lane = lane_dir(repo, unit)
    if os.path.isdir(lane):
        sys.stdout.write("lane %s resumes; its BASE stays %s\n" % (LANE_BRANCH % unit, check.read_arg(lane, "base")))
    else:
        os.makedirs(os.path.dirname(lane), exist_ok=True)
        check.git(repo, "worktree", "add", "-q", "-b", LANE_BRANCH % unit, lane, head)
        check.write_arg(lane, "base", head)
        for marker in check.TASK_MARKERS:
            check.remove_arg(lane, marker)
        link_shared_dirs(repo, lane)
        sys.stdout.write("BASE recorded as %s in %s\n" % (head, LANE_BRANCH % unit))
    run = os.path.join(repo, check.run_dir(ids))
    os.makedirs(run, exist_ok=True)
    sys.stdout.write("LANE=%s\nR=%s\n" % (lane, run))
    sys.stdout.write("next: in $LANE red test, implement, make check, commit, falsifier, tools/check.py stamp "
                     "--task %s; then here: make land ID=%s, make check-task, report, make end-task ID=%s\n" %
                     (ident, ident, ident))
    return 0


def remove_lane(repo, unit):
    """Remove a unit's lane worktree (the symlinked .venv and node_modules are unlinked, never followed)."""
    lane = lane_dir(repo, unit)
    if os.path.isdir(lane):
        check.git(repo, "worktree", "remove", "--force", lane, check=False)
        shutil.rmtree(lane, ignore_errors=True)
    check.git(repo, "worktree", "prune", check=False)


SCRATCH_PREFIXES = ("falsify-", "undo-")  # per-task scratch worktrees under /tmp/autonomics/<checkout>/worktrees
SCRATCH_KEPT = ("in-progress", "blocked")  # a task in one of these may still use its scratch worktree


def scratch_owner(reg, name):
    """The task id a scratch worktree name belongs to (falsify-<ID>, undo-<ID>, <ID>-<suffix>, a group's first id), or
    None when no registry task matches."""
    rest = name.split("-", 1)[1].split(",")[0]
    ids = [t["id"] for t in reg["tasks"] if rest == t["id"] or rest.startswith(t["id"] + "-")]
    return max(ids, key=len) if ids else None


def scratch_worktrees(repo):
    """Paths of the falsify-*/undo-* worktrees of this checkout: those git lists and any folder of that name left on
    disk (lanes and other worktrees left out), in the real on-disk casing (M4.84, like lane_dir in M4.81)."""
    root = real_casing(os.path.realpath(
        os.path.join(check.WORK_ROOT, os.path.basename(check.workflow_root(repo)), "worktrees")))
    listed = check.git(repo, "worktree", "list", "--porcelain").stdout.splitlines()
    paths = [real_casing(os.path.realpath(line[len("worktree "):]))
             for line in listed if line.startswith("worktree ")]
    paths += [os.path.join(root, n) for n in (os.listdir(root) if os.path.isdir(root) else [])]
    return sorted({p for p in paths if os.path.dirname(p) == root and os.path.basename(p).startswith(SCRATCH_PREFIXES)})


def stale_scratch(repo, reg, ending):
    """The scratch worktrees no task still needs: the ending unit's, and those of a task neither in progress nor
    blocked (or of no task at all)."""
    status = {t["id"]: t.get("status") for t in reg["tasks"]}
    stale = []
    for path in scratch_worktrees(repo):
        owner = scratch_owner(reg, os.path.basename(path))
        if owner in ending or status.get(owner) not in SCRATCH_KEPT:
            stale.append(path)
    return stale


def sweep_scratch(repo, reg, ending):
    """Remove the stale scratch worktrees (make end-task); refuse when one survives, so no end leaves one behind."""
    for path in stale_scratch(repo, reg, ending):
        check.git(repo, "worktree", "remove", "--force", "--force", path, check=False)
        shutil.rmtree(path, ignore_errors=True)
        sys.stdout.write("removed scratch worktree %s\n" % path)
    check.git(repo, "worktree", "prune", check=False)
    left = stale_scratch(repo, reg, ending)
    if left:
        raise RefusedError("scratch worktrees could not be removed (git worktree remove --force --force <path>):\n"
                           "  - %s" % "\n  - ".join(left))


def scratch_dir(repo, unit):
    """realpath(/tmp/autonomics)/<checkout>/worktrees/falsify-<unit>: the falsifier's scratch worktree, in the real
    on-disk casing so tools run through it load .editorconfig (M4.84, like lane_dir in M4.81)."""
    return real_casing(os.path.join(os.path.realpath(check.WORK_ROOT),
                                    os.path.basename(check.workflow_root(repo)), "worktrees", "falsify-" + unit))


def cmd_scratch(repo, args):
    """arg.py scratch ID[,ID] [--at SHA] (make scratch): the falsifier's worktree, made or moved to SHA (default: the
    lane's HEAD, else main's) with main's .venv and node_modules linked in, so no falsifier runs ln or cp on them
    (DECISIONS 72). Prints W=<physical path>."""
    unit = check.split_ids(args.id)[0]
    lane = lane_dir(repo, unit)
    tree = lane if os.path.isdir(lane) else repo
    proc = check.git(tree, "rev-parse", "--verify", "--quiet", (args.at or "HEAD") + "^{commit}", check=False)
    if proc.returncode != 0:
        raise RefusedError("%s is not a commit in %s" % (args.at, tree))
    sha, where = proc.stdout.strip(), scratch_dir(repo, unit)
    if os.path.isdir(os.path.join(where, ".git")) or os.path.isfile(os.path.join(where, ".git")):
        dirty = [p for p in check.dirty_paths(where) if p not in LANE_LINKS]
        if dirty:
            raise RefusedError("%s has uncommitted mutations: %s; git -C %s restore them first" %
                               (where, ", ".join(dirty[:5]), where))
        check.git(where, "checkout", "-q", "--detach", sha)
    else:
        os.makedirs(os.path.dirname(where), exist_ok=True)
        check.git(repo, "worktree", "add", "-q", "--detach", where, sha)
    link_shared_dirs(repo, where)
    sys.stdout.write("W=%s\nat %s\n" % (where, sha[:8]))
    return 0


def landing_unit(repo):
    """The unit named by <main arg>/landing (it landed and holds main until its end-task), or None."""
    held = check.read_arg(repo, "landing")
    return check.split_ids(held)[0] if held else None


def clear_landing(repo, unit):
    """Delete <main arg>/landing when it names this unit."""
    if landing_unit(repo) == unit:
        check.remove_arg(repo, "landing")


def lanes_log(repo, unit, text):
    """Append a timestamped line to docs/features/runs/<unit>/lanes.log (gitignored)."""
    check.write_line(os.path.join(repo, check.run_dir([unit]), "lanes.log"), "%s %s" % (now(), text), "a")


def patch_id(repo, first, second):
    """git patch-id --stable of the diff first..second; '' for an empty diff."""
    diff = check.git(repo, "diff", "--binary", first, second).stdout
    if not diff:
        return ""
    proc = subprocess.run(["git", "patch-id", "--stable"], cwd=repo, input=diff, capture_output=True, text=True,
                          check=False)
    return (proc.stdout.split() or [""])[0]


def land_problems(repo, tasks, lane):
    """Every reason a unit cannot land now."""
    ids = ",".join(t["id"] for t in tasks)
    problems = ["%s is %s, not in-progress" % (t["id"], t.get("status")) for t in tasks
                if t.get("status") != "in-progress"]
    if check.git(repo, "symbolic-ref", "-q", "--short", "HEAD", check=False).stdout.strip() != "main":
        problems.append("the main worktree is not on branch main")
    dirty = check.dirty_paths(repo)
    problems += ["main has uncommitted work outside docs/features/: %s" % ", ".join(dirty[:5])] if dirty else []
    if not os.path.isdir(lane):
        return problems + ["no lane worktree at %s (make start-task makes it at caps.lanes > 1)" % lane]
    dirty = check.dirty_paths(lane)
    problems += ["the lane has uncommitted work: %s" % ", ".join(dirty[:5])] if dirty else []
    base = check.read_arg(lane, "base")
    if not base:
        return problems + ["the lane has no arg/base"]
    if check.group_tier(tasks) != "T0":
        stamp = check.marker_problem(lane, "falsifier-go", "falsifier round, then tools/check.py stamp --task %s "
                                     "in the lane" % ids)
        problems += [stamp] if stamp else []
    missing = [t["id"] for t in tasks if not exists(repo, report_path(t["id"]))]
    problems += ["no draft report in main for %s (%s): the lane's implementer writes it after the stamp (T0: after a "
                 "green make check), then hands back READY-TO-LAND; resume it to write the report" %
                 (", ".join(missing), ", ".join(report_path(i) for i in missing))] if missing else []
    inert = [p for p in check.git(lane, "diff", "--name-only", base, "HEAD").stdout.split() if check.is_inert(p)]
    problems += ["the lane commits workflow files (they are written in main): %s; tools/arg.py relane %s --why '...' "
                 "restarts it without them" % (", ".join(sorted(set(inert))[:5]), ids)] if inert else []
    return problems


def unmerged_paths(lane):
    """The paths a stopped rebase left in conflict."""
    return check.git(lane, "diff", "--name-only", "--diff-filter=U").stdout.split()


def rebase_lane(repo, lane, unit, onto):
    """Rebase the lane's branch onto main's HEAD; returns the visual baselines whose conflict took main's version (a
    lane re-accepts them in a NEW ROUND). Any other conflict: abort, log and refuse."""
    env = dict(os.environ, GIT_EDITOR="true")
    proc = check.git(lane, "rebase", "-q", onto, check=False)
    taken = []
    while proc.returncode != 0:
        conflicted = unmerged_paths(lane)
        if not conflicted or not all(p.startswith(check.BASELINES) for p in conflicted):
            check.git(lane, "rebase", "--abort", check=False)
            why = " ".join((proc.stdout + proc.stderr).split())[-200:]
            lanes_log(repo, unit, "rebase onto %s failed, aborted: %s" % (onto[:8], why))
            raise RefusedError("%s does not rebase cleanly onto main %s (aborted): tools/arg.py relane %s --why '...' "
                               "makes a fresh lane from main to cherry-pick the work into" %
                               (LANE_BRANCH % unit, onto[:8], unit))
        check.git(lane, "checkout", "--ours", "--", *conflicted)  # in a rebase, ours is main
        check.git(lane, "add", "--", *conflicted)
        taken += [p for p in conflicted if p not in taken]
        staged = check.git(lane, "diff", "--cached", "--quiet", check=False).returncode != 0
        proc = subprocess.run(["git", "rebase", "--continue" if staged else "--skip"], cwd=lane, env=env,
                              capture_output=True, text=True, check=False)
    return taken


def visual_problem(repo, lane, ids, old_base, new_base):
    """Why the rebased lane needs a new round for its screenshots, or None: when main's new commits and the lane both
    touch the SPA, make visual runs in the lane; docker down is a refusal."""
    brought = check.git(repo, "diff", "--name-only", old_base, new_base).stdout.split()
    mine = check.git(lane, "diff", "--name-only", new_base, "HEAD").stdout.split()
    if old_base == new_base or not any(map(check.visual_input, brought)) or not any(map(check.visual_input, mine)):
        return None
    lanes_log(repo, ids[0], "make visual in the lane: main and the lane both changed the SPA")
    found = [f for f in check.check_visual(lane, new_base, always=True) if f[1] == "FAIL"]
    if found and found[0][4].startswith("docker is not running"):
        raise RefusedError("cannot land %s: %s" % (",".join(ids), found[0][4]))
    if found:
        return "make visual red after the rebase onto %s (%s): make visual-accept in the lane if intended, commit, " \
               "falsifier round" % (new_base[:8], "; ".join(f[4] for f in found[1:4]) or found[0][4][:120])
    return None


def restamp_problem(repo, lane, ids, old, new):
    """Why the rebased lane needs a new round, or None: its patch-id changed (except a zero-commit lane), or main
    brought in code inside the unit's scope or an implicitly shared file. old and new are (base, head) pairs."""
    if not (old[0] == old[1] and new[0] == new[1]):
        before = patch_id(lane, *old)
        if not before or before != patch_id(lane, *new):
            return "the lane's patch-id changed in the rebase onto %s" % new[0][:8]
    moved = check.git(repo, "diff", "--name-only", old[0], new[0]).stdout.split()
    clash = check.scope_clash_paths(moved, unit_scope(repo, ids))
    if clash:
        return "main brought in code inside the scope of %s: %s" % (",".join(ids), ", ".join(clash[:5]))
    return None


def fast_forward(repo, lane, ids, tier, base):
    """Fast-forward main to the rebased lane, claim the landing, move BASE and the stamp into main's arg."""
    unit, head = ids[0], check.head_sha(lane)
    proc = check.git(repo, "merge", "--ff-only", "-q", head, check=False)
    if proc.returncode != 0:
        raise check.GitError("git merge --ff-only %s: %s" % (head[:8], (proc.stdout + proc.stderr).strip()))
    check.write_arg(repo, "landing", ",".join(ids))
    for where in (lane, repo):
        check.write_arg(where, "base", base)
        if tier == "T0":
            check.remove_arg(where, "falsifier-go")
        else:
            check.write_arg(where, "falsifier-go", head)
    check.remove_arg(repo, "check-task.pass")
    lanes_log(repo, unit, "landed %s on main (base %s)" % (head[:8], base[:8]))
    sys.stdout.write("landed %s: main is %s, base %s\nnext: make check-task, report, make end-task ID=%s\n" %
                     (LANE_BRANCH % unit, head[:8], base[:8], ",".join(ids)))


def cmd_land(repo, args):
    """arg.py land ID[,ID] (make land), under the registry lock: rebase, re-stamp or NEW ROUND, fast-forward."""
    ids = check.split_ids(args.id)
    unit = ids[0]
    tasks = [task_of(load(repo), i) for i in ids]
    held = landing_unit(repo)
    if held and held != unit:
        lanes_log(repo, unit, "waiting: %s holds the landing" % held)
        raise RefusedError("%s holds the landing (until its make end-task); land %s after it" % (held, args.id))
    lane = lane_dir(repo, unit)
    problems = land_problems(repo, tasks, lane)
    if problems:
        raise RefusedError("cannot land %s:\n  - %s" % (args.id, "\n  - ".join(problems)))
    tier = check.group_tier(tasks)
    old = (check.read_arg(lane, "base"), check.read_arg(lane, "falsifier-go"))
    base = check.head_sha(repo)
    taken = rebase_lane(repo, lane, unit, base)
    if tier != "T0":
        reason = ("baseline conflict on %s: took main's; make visual-accept in the lane, commit, falsifier round" %
                  ", ".join(os.path.basename(p) for p in taken)) if taken else None
        reason = reason or visual_problem(repo, lane, ids, old[0], base) or \
            restamp_problem(repo, lane, ids, old, (base, check.head_sha(lane)))
        if reason:
            check.remove_arg(lane, "falsifier-go")
            check.write_arg(lane, "base", base)  # the lane is rebased: the next round is judged from here
            lanes_log(repo, unit, "NEW ROUND: %s" % reason)
            raise NewRoundError(reason)
    fast_forward(repo, lane, ids, tier, base)
    return 0


def relane_problems(repo, reg, ids):
    """Every reason a unit cannot get a fresh lane: lanes on, the unit in progress, not landed, a clean old lane."""
    unit = ",".join(ids)
    problems = [] if lanes_on(reg) else ["caps.lanes is 1: there are no lanes"]
    for task in [task_of(reg, i) for i in ids]:
        if task.get("status") == "blocked":
            problems.append("%s is blocked: unblock it first (that passes the lane cap)" % task["id"])
        elif task.get("status") != "in-progress":
            problems.append("%s is %s, not in-progress" % (task["id"], task.get("status")))
    if unit not in in_progress_units(reg) and not problems:
        problems.append("%s is not an in-progress unit (a fix group is relaned whole)" % unit)
    if landing_unit(repo) == ids[0]:
        problems.append("%s has landed: a red make check-task is fixed on main" % unit)
    lane = lane_dir(repo, ids[0])
    if not branch_exists(repo, LANE_BRANCH % ids[0]):
        problems.append("%s has no %s to restart" % (unit, LANE_BRANCH % ids[0]))
    elif os.path.isdir(lane) and check.dirty_paths(lane):
        problems.append("the lane has uncommitted work: %s" % ", ".join(check.dirty_paths(lane)[:5]))
    return problems


def next_old_lane(repo, unit):
    """The next free name lane-old/<unit>-<n> for a lane branch that is kept."""
    taken = check.git(repo, "for-each-ref", "--format=%(refname)", "refs/heads/lane-old/").stdout.split()
    n = 1 + sum(1 for ref in taken if re.fullmatch(r"refs/heads/lane-old/%s-\d+" % re.escape(unit), ref))
    return "lane-old/%s-%d" % (unit, n)


def cmd_relane(repo, args):
    """arg.py relane ID[,ID] --why TEXT, under the registry lock: keep lane/<ID> as lane-old/<ID>-<n>, make a fresh lane
    at main's HEAD (new BASE, no stamp), note it on the task (DECISIONS.md #34)."""
    ids, why = check.split_ids(args.id), args.why.strip()
    reg = load(repo)
    problems = relane_problems(repo, reg, ids) + ([] if why else ["--why is blank"])
    if problems:
        raise RefusedError("cannot relane %s:\n  - %s" % (args.id, "\n  - ".join(problems)))
    unit, branch = ids[0], LANE_BRANCH % ids[0]
    old = next_old_lane(repo, unit)
    remove_lane(repo, unit)
    check.git(repo, "branch", "-m", branch, old)
    lanes_log(repo, unit, "relaned: %s kept as %s (%s)" % (branch, old, why))
    for task_id in ids:
        update_task(repo, task_id, lambda _reg, task: append_note(task, "relane", "%s kept as %s; %s" %
                                                                  (branch, old, why)), "relaned")
    start_lane(repo, ids, args.id)
    commits = check.git(repo, "log", "--oneline", "--reverse", "HEAD.." + old).stdout
    sys.stdout.write("kept %s; its commits not on main (cherry-pick what still applies):\n%s" % (old, commits))
    return 0


def settle_lane(repo, task_id, status):
    """After block, fail or cancel: free the landing; fail and cancel remove the lane but keep its branch."""
    task = task_of(load(repo), task_id)
    unit = check.split_ids(task.get("group") or task_id)[0]
    clear_landing(repo, unit)
    branch = LANE_BRANCH % unit
    if status != "blocked" and os.path.isdir(lane_dir(repo, unit)):
        remove_lane(repo, unit)
    if status != "blocked" and branch_exists(repo, branch):
        sys.stdout.write("kept %s (its work is not on main); delete it when you decide: git branch -D %s\n" %
                         (branch, branch))


def cmd_cap(repo, args):
    """arg.py cap NAME VALUE (make set-cap): change a cap, commit the registry as workflow: caps.<name>."""
    reg = load(repo)
    old, value = reg["caps"].get(args.name), args.value
    problems = [] if value >= 1 else ["caps.%s must be at least 1" % args.name]
    if args.name == "lanes" and value not in LANE_CAPS:
        problems.append("caps.lanes is %s" % LANE_RANGE)
    units = in_progress_units(reg)
    if args.name == "lanes" and value < len(units):
        problems.append("%d units are in progress: %s" % (len(units), ", ".join(sorted(units))))
    if old is not None and int(old) == value:
        problems.append("caps.%s is already %d" % (args.name, value))
    if problems:
        raise RefusedError("cannot set caps.%s:\n  - %s" % (args.name, "\n  - ".join(problems)))
    reg["caps"][args.name] = value
    save(repo, reg)
    commit_paths(repo, [check.REGISTRY], "workflow: caps.%s %s -> %d" % (args.name, old, value))
    return 0


# ---------------------------------------------------------------- start and end


def group_problems(reg, batch, tasks):
    """Why these tasks cannot run together as one fix group; [] for a single task or a valid group."""
    if len(tasks) == 1:
        return []
    order = list(batch.get("tasks") or [])
    positions = [order.index(t["id"]) for t in tasks if t["id"] in order]
    problems = []
    if len(tasks) > cap(reg, "groupMax"):
        problems.append("a group holds at most %d tasks" % cap(reg, "groupMax"))
    problems += ["%s is %s: only T0/T1 tasks form a group" % (t["id"], t.get("tier")) for t in tasks
                 if t.get("tier") not in ("T0", "T1")]
    problems += ["%s is a %s task: only %s tasks form a group" % (t["id"], t.get("kind"), "/".join(GROUP_KINDS))
                 for t in tasks if t.get("kind") not in GROUP_KINDS]
    if len(positions) == len(tasks) and positions != list(range(positions[0], positions[0] + len(tasks))):
        problems.append("a group is consecutive tasks of the batch, in batch order")
    return problems


def start_problems(repo, reg, tasks):
    """Every reason the tasks cannot start now."""
    batch = open_batch(reg)
    problems = [] if batch else ["no batch is open: make start-batch first"]
    for task in tasks:
        tid = task["id"]
        if task.get("status") != "ready":
            problems.append("%s is %s, not ready" % (tid, task.get("status")))
        if batch and tid not in (batch.get("tasks") or []):
            problems.append("%s is not in the open batch %s" % (tid, batch["id"]))
        if not exists(repo, brief_path(tid)):
            problems.append("%s has no brief: %s" % (tid, brief_path(tid)))
        elif brief_uncommitted(repo, tid):
            problems.append("%s: the brief is not committed: tools/arg.py save-brief %s" % (tid, tid))
        else:
            problems += finding_lines(lint_workflow_files(repo, [brief_path(tid)]))
            problems += brief_scope_problems(repo, tid)
            problems += item_problems(repo, task)
        problems += ["%s depends on %s, which is not done" % (tid, d) for d in unmet(reg, task)]
    if in_progress_units(reg) and len(in_progress_units(reg)) >= cap(reg, "lanes"):
        problems.append("in progress already: %s (cap %d)" % (", ".join(sorted(in_progress_units(reg))),
                                                              cap(reg, "lanes")))
    problems += group_problems(reg, batch, tasks) if batch else []
    dirty = check.dirty_paths(repo)
    if dirty:
        problems.append("the tree has uncommitted work outside docs/features/: %s" % ", ".join(dirty[:5]))
    return problems


def cmd_start(repo, args):
    """arg.py start ID[,ID] (make start-task)."""
    ids = check.split_ids(args.id)
    reg = load(repo, allow_missing=True)
    tasks = [task_of(reg, i) for i in ids]
    reason = None if args.force is None else " ".join(args.force.split())
    if args.force is not None and not reason:
        raise RefusedError("--force needs a reason: why the units cannot interfere, and whose word it is")
    problems, notes, forced = start_problems(repo, reg, tasks), [], []
    if lanes_on(reg):
        more, notes, forced = lane_problems(repo, reg, ids, reason)
        problems += more
    elif reason:
        problems.append("--force lifts a lane clash, and at caps.lanes 1 there are no lanes (make set-cap LANES=2)")
    if problems:
        raise RefusedError("cannot start %s:\n  - %s" % (args.id, "\n  - ".join(problems)))
    check.git(repo, "config", "core.hooksPath", "tools/hooks")  # idempotent: the commit-msg hook, every worktree
    sys.stdout.write("".join("info: %s\n" % note for note in notes))
    said = ["beside %s despite %s: %s" % (other, ", ".join(hard), reason) for other, hard in forced]
    sys.stdout.write("".join("forced: %s starts %s\n" % (args.id, line) for line in said))
    stamp = now()
    for task in tasks:
        task.update({"status": "in-progress", "startedAt": stamp, "brief": brief_path(task["id"])})
        if len(ids) > 1:
            task["group"] = args.id
        for line in said:
            append_note(task, "forced", line)
    save(repo, reg)
    commit_paths(repo, [check.REGISTRY], "task(%s): started" % args.id)
    if lanes_on(reg):
        code = start_lane(repo, ids, args.id)
        for line in said:
            lanes_log(repo, ids[0], "forced start " + line)
        return code
    base = check.head_sha(repo)
    check.write_arg(repo, "base", base)
    cleared = [m for m in check.TASK_MARKERS if check.remove_arg(repo, m)]
    run = check.run_dir(ids)
    os.makedirs(os.path.join(repo, run), exist_ok=True)
    sys.stdout.write("BASE recorded as %s%s\n" % (base, " (cleared %s)" % ", ".join(cleared) if cleared else ""))
    sys.stdout.write("R=%s\n" % run)
    sys.stdout.write("next: red test, implement, make check, commit, falsifier, tools/check.py stamp --task %s, "
                     "make check-task, report, make end-task ID=%s\n" % (args.id, args.id))
    return 0


def workflow_files(repo, ids):
    """The workflow files a task's end commits: reports, and the run dir's text files (logs are gitignored)."""
    files = [report_path(i) for i in ids if exists(repo, report_path(i))]
    run = os.path.join(repo, check.run_dir(ids))
    if os.path.isdir(run):
        for base, _, names in os.walk(run):
            files += [os.path.relpath(os.path.join(base, n), repo).replace(os.sep, "/") for n in sorted(names)
                      if not n.endswith(".log")]
    return files


def lint_workflow_files(repo, paths):
    """Markdown and personal-data findings on whole workflow files (they are never seen by make check); images get the
    image rules instead."""
    rules = check.redact_rules(repo)
    found = check.image_findings(repo, paths, rules)
    for path in [p for p in paths if not check.is_image(p)]:
        lines = check.read_text(os.path.join(repo, path)).splitlines()
        numbers = range(1, len(lines) + 1)
        if path.endswith(".md"):
            found += check.markdown_findings(path, lines, numbers)
        found += check.content_findings(path, lines, numbers, rules)
    return found


def finding_lines(findings):
    """One `path:line: message` line per FAIL finding."""
    return ["%s:%d: %s" % (f[2], f[3], f[4]) if f[2] else f[4] for f in findings if f[1] == "FAIL"]


def brief_scope_problems(repo, tid):
    """`<ID>: <problem>` for each Touch: path of a task's brief the lane check cannot read (DECISIONS.md #41) and each
    Commit plan area make check would refuse (DECISIONS.md #62)."""
    text = check.read_text(os.path.join(repo, brief_path(tid)))
    problems = check.scope_findings(repo, text) + check.commit_plan_findings(text)
    return ["%s: %s" % (tid, problem) for problem in problems]


def brief_uncommitted(repo, tid):
    """True when the task's brief is untracked or differs from HEAD."""
    return bool(check.git(repo, "status", "--porcelain", "--", brief_path(tid)).stdout.strip())


def refuse_findings(what, findings):
    """RefusedError with one line per FAIL finding, when there are any. The first line counts them and, for lines
    over 120 columns, names the command that splits them: it survives a display that trims the list."""
    bad = finding_lines(findings)
    if bad:
        wide = [f for f in findings if f[1] == "FAIL" and f[0] == "markdown" and "characters (limit" in f[4]]
        files = sorted({f[2] for f in wide})
        hint = "; %d over %d columns: .venv/bin/python tools/check.py wrap %s splits them" % (
            len(wide), check.MARKDOWN_WIDTH, " ".join(files)) if wide else ""
        raise RefusedError("%s (%d problems%s):\n  - %s" % (what, len(bad), hint, "\n  - ".join(bad)))


def task_commits(repo, base):
    """Short shas of the work commits since a task's BASE (registry commits and commits set aside left out)."""
    return [sha[:8] for sha, subject in check.counted_commits(repo, base)
            if not subject.startswith(("task(", "batch(", "workflow: caps."))]


def unscoped_problems(repo, ids, base):
    """end-task's refusal of each commit since BASE that touches nothing in the unit's Scope and is not marked: it would
    be recorded as the unit's work and judged by its falsifier (B014: 9bfccd2 recorded as M5.30's, DECISIONS 73)."""
    return ["%s %s touches nothing in %s's Scope: tools/arg.py aside %s --why '...' (not this unit's) or tools/arg.py "
            "aside --own %s --why '...' (this unit's, outside its Scope)" % (sha[:8], subject[:60], ",".join(ids),
                                                                            sha[:8], sha[:8])
            for sha, subject in check.unscoped_commits(repo, ids, base)]


def cmd_aside(repo, args):
    """arg.py aside SHA... [--own] --why TEXT: mark commits as not the in-progress unit's (or, --own, as its work
    outside its Scope); end-task's commit list, the unscoped refusal and falsifier coverage read the marks."""
    why = " ".join(args.why.split())
    if not why:
        raise RefusedError("--why is blank")
    kind, lines = "own" if args.own else "aside", []
    for name in args.shas:
        proc = check.git(repo, "rev-parse", "--verify", "--quiet", name + "^{commit}", check=False)
        if proc.returncode != 0:
            raise RefusedError("%s is not a commit" % name)
        lines.append("%s\t%s\t%s" % (proc.stdout.strip(), kind, why))
    path = check.arg_file(check.workflow_root(repo), check.ASIDE)
    for line in lines:
        check.write_line(path, line, "a")
        sys.stdout.write("%s %s: %s\n" % (kind, line[:8], why))
    return 0


def cmd_end(repo, args):
    """arg.py end ID[,ID] (make end-task)."""
    ids = check.split_ids(args.id)
    reg = load(repo)
    tasks = [task_of(reg, i) for i in ids]
    problems = ["%s is %s, not in-progress" % (t["id"], t.get("status")) for t in tasks
                if t.get("status") != "in-progress"]
    dirty = check.dirty_paths(repo)
    if dirty:
        problems.append("uncommitted work outside docs/features/: %s" % ", ".join(dirty[:5]))
    unit = ids[0]
    lane = os.path.isdir(lane_dir(repo, unit)) or branch_exists(repo, LANE_BRANCH % unit)
    if lane and landing_unit(repo) != unit:
        problems.append("%s has a lane that has not landed: make land ID=%s first" % (args.id, args.id))
    problems += [p for t in tasks for p in item_problems(repo, t)]
    base = check.read_arg(repo, "base") or check.root_commit(repo)
    problems += unscoped_problems(repo, ids, base)
    if problems:
        raise RefusedError("cannot end %s:\n  - %s" % (args.id, "\n  - ".join(problems)))
    refuse_findings("the report check failed", check.check_report(repo, ids))
    files = workflow_files(repo, ids)
    refuse_findings("the workflow files break a rule", lint_workflow_files(repo, files + [brief_path(i) for i in ids]))
    reds = check.red_runs(repo, "check-task", base)
    reruns = check.gate_rerun_problems(reds, check.read_arg(repo, "check-task.pass"),
                                       "\n".join(check.read_text(os.path.join(repo, report_path(i))) for i in ids),
                                       {t["id"] for t in reg["tasks"]})
    if reruns:
        raise RefusedError("cannot end %s:\n  - %s" % (args.id, "\n  - ".join(reruns)))
    sweep_scratch(repo, reg, ids)
    keep_red_logs(reds, os.path.join(repo, check.run_dir(ids)), "")
    stamp, done = check.read_arg(repo, "falsifier-go"), now()
    for task in tasks:
        task.update({"status": "done", "doneAt": done, "report": report_path(task["id"]),
                     "commits": task_commits(repo, base)})
        if task.get("tier") != "T0" and stamp:
            task["falsifierGoSha"] = stamp[:8]
    save(repo, reg)
    commit_paths(repo, [check.REGISTRY] + files, "task(%s): done" % args.id)
    if lane:
        remove_lane(repo, unit)
        check.git(repo, "branch", "-q", "-d", LANE_BRANCH % unit, check=False)
        clear_landing(repo, unit)
    return 0


def cmd_unblock(repo, args):
    """arg.py unblock ID --why: blocked -> ready (the question was answered)."""
    return transition(repo, args.id, ("blocked",), "ready", "unblocked", args.why)


def cmd_reopen(repo, args):
    """arg.py reopen ID --why TEXT: failed -> ready, fresh rejection caps; lane/<ID> is renamed lane-old/<ID>-<n>."""
    why = args.why.strip()
    if not why:
        raise RefusedError("--why is empty")
    unit, branch = args.id, LANE_BRANCH % args.id
    status = task_of(load(repo), unit).get("status")
    if status != "failed":
        raise RefusedError("%s is %s, not failed" % (unit, status))
    if os.path.isdir(lane_dir(repo, unit)):
        raise RefusedError("the lane directory of %s still exists: remove it first (%s)" % (unit, lane_dir(repo, unit)))
    old = next_old_lane(repo, unit) if branch_exists(repo, branch) else None
    if old:
        check.git(repo, "branch", "-m", branch, old)
        sys.stdout.write("renamed %s to %s (kept, never deleted)\n" % (branch, old))

    def change(_reg, task):
        rejections = dict(task.get("rejections") or {})
        append_note(task, "reopened", "%s; rejections were %s" % (why, rejections))
        task["status"] = "ready"
        if rejections:  # M4.90: falsifier.md continues across a reopen, so archive the counts for rejection_findings;
            archived = dict(task.get("archivedRejections") or {})  # the caps (cmd_reject) still count rejections only.
            for kind, count in rejections.items():
                archived[kind] = int(archived.get(kind, 0)) + int(count)
            task["archivedRejections"] = archived
        task.pop("rejections", None)
    update_task(repo, unit, change, "reopened")
    return 0


def append_note(task, label, text):
    """Append a dated note to a task row."""
    note = "[%s %s] %s" % (now()[:10], label, text)
    task["notes"] = (str(task["notes"]) + " " + note) if task.get("notes") else note


def cmd_note(repo, args):
    """arg.py note ID TEXT: append a dated note."""
    update_task(repo, args.id, lambda _reg, task: append_note(task, "note", args.text), "note")
    return 0


def cmd_retitle(repo, args):
    """arg.py retitle ID --title T --why W: a new title for a task not done or cancelled; the old one goes to a note."""
    title, why = args.title.strip(), args.why.strip()
    if not title or not why:
        raise RefusedError("the %s is empty" % ("title" if not title else "reason (--why)"))

    def change(_reg, task):
        old = str(task.get("title") or "")
        if task.get("status") in ("done", "cancelled"):
            raise RefusedError("%s is %s; a settled task keeps its title as recorded" % (task["id"], task["status"]))
        if title == old.strip():
            raise RefusedError("%s is already titled '%s'" % (task["id"], old))
        task["title"] = title
        append_note(task, "retitle", "was '%s': %s" % (old, why))
    update_task(repo, args.id, change, "retitled")
    return 0


def cmd_milestone_exit(repo, args):
    """arg.py milestone-exit M --text T --why W: a new exit for a milestone not done; the old one goes to a note."""
    text, why = args.text.strip(), args.why.strip()
    if not text or not why:
        raise RefusedError("the %s is empty" % ("text" if not text else "reason (--why)"))
    reg = load(repo)
    milestone = milestone_of(reg, args.id)
    if milestone is None:
        raise RefusedError("no milestone %s in the registry" % args.id)
    old = str(milestone.get("exit") or "")
    if milestone.get("status") == "done":
        raise RefusedError("%s is done; its exit is the record it closed against" % args.id)
    if text == old.strip():
        raise RefusedError("%s already has that exit" % args.id)
    milestone["exit"] = text
    append_note(milestone, "exit", "was '%s': %s" % (old, why))
    save(repo, reg)
    commit_paths(repo, [check.REGISTRY], "task(%s): exit changed" % args.id)
    return 0


def cmd_milestone_add(repo, args):
    """arg.py milestone-add M --name N --exit T [--why W]: a new planned milestone, before the backlog pool."""
    name, text = args.name.strip(), args.exit.strip()
    why = None if args.why is None else args.why.strip()
    if not MILESTONE_ID.fullmatch(args.id):
        raise RefusedError("milestone id %r is not M<n>" % args.id)
    if not name or not text or why == "":
        raise RefusedError("the %s is empty" % ("name" if not name else "exit" if not text else "reason (--why)"))
    reg = load(repo)
    if milestone_of(reg, args.id) is not None:
        raise RefusedError("%s is already in the registry" % args.id)
    milestone = {"id": args.id, "name": name, "exit": text, "status": "planned"}
    if why:
        append_note(milestone, "added", why)
    pool = milestone_of(reg, BACKLOG_MILESTONE)
    # batch-end opens the first planned milestone in list order: before a planned pool, never stuck behind it
    where = reg["milestones"].index(pool) if pool and pool.get("status") == "planned" else len(reg["milestones"])
    reg["milestones"].insert(where, milestone)
    save(repo, reg)
    commit_paths(repo, [check.REGISTRY], "task(%s): milestone added" % args.id)
    return 0


def cmd_save_brief(repo, args):
    """arg.py save-brief ID: commit a task's brief as soon as it is written, so it cannot be lost or overwritten
    unnoticed (a brief stays a workflow file: committing it never disturbs a running gate)."""
    task = task_of(load(repo), args.id)
    path = brief_path(args.id)
    if not exists(repo, path):
        raise RefusedError("%s does not exist" % path)
    if not brief_uncommitted(repo, args.id):
        sys.stdout.write("%s is already committed\n" % path)
        return 0
    again = ("%s is NOT committed: fix what is listed below, then run tools/arg.py save-brief %s again before the next "
             "brief or task. " % (path, args.id))
    refuse_findings(again + "The brief breaks a rule", lint_workflow_files(repo, [path]))
    scope = brief_scope_problems(repo, args.id)
    text = check.read_text(os.path.join(repo, path))
    scope += ["%s: %s" % (args.id, p) for p in check.brief_fact_findings(repo, text, task.get("tier"))]
    if scope:
        raise RefusedError(again + "The brief's Touch: line, Commit plan or facts fail a check:\n  - %s" %
                           "\n  - ".join(scope))
    commit_paths(repo, [path], "task(%s): brief" % args.id)
    return 0


def cmd_depends(repo, args):
    """arg.py depends ID [--add IDS] [--remove IDS]: change a task's dependencies (no unknown ids, no cycles)."""
    add, remove = split_list(args.add), split_list(args.remove)
    if not add and not remove:
        raise check.UsageError("depends needs --add and/or --remove")

    def change(reg, task):
        for dep in add + remove:
            task_of(reg, dep)
        current = [d for d in task.get("depends_on") or [] if d not in remove]
        task["depends_on"] = current + [d for d in add if d not in current and d != task["id"]]
        cycle = dependency_cycle(reg)
        if cycle:
            raise RefusedError("that would make a dependency cycle: %s" % " -> ".join(cycle))
        append_note(task, "depends", "added %s; removed %s" % (", ".join(add) or "-", ", ".join(remove) or "-"))
    update_task(repo, args.id, change, "dependencies changed")
    return 0


# ---------------------------------------------------------------- batches


def next_batch_id(reg):
    """B001, B002, ..."""
    numbers = [int(b["id"][1:]) for b in reg["batches"] if BATCH_ID.match(str(b.get("id")))]
    return "B%03d" % (max(numbers, default=0) + 1)


def batch_ids(reg, value):
    """The ids of a new batch: the given ones, else the last closed batch's proposal."""
    if value:
        return check.split_ids(value)
    closed = [b for b in reg["batches"] if b.get("status") == "closed"]
    proposal = list(closed[-1].get("proposal") or []) if closed else []
    if not proposal:
        raise RefusedError("no ids given and no review proposal to take them from: make start-batch IDS=M0.3,M0.4")
    return proposal


def batch_file_text(batch, tasks):
    """docs/features/batches/<B>.md: the plan of the batch."""
    lines = ["# Batch %s — %s" % (batch["id"], batch["milestone"]),
             "opened %s · base %s · tasks %d" % (batch["openedAt"][:10], batch["base"][:8], len(tasks)), "",
             "| # | Task | Tier | Kind | Title | Status |", "| :-- | :-- | :-- | :-- | :-- | :-- |"]
    lines += ["| %d | %s | %s | %s | %s | %s |" % (n, t["id"], t.get("tier"), t.get("kind"),
                                                  str(t.get("title")).replace("|", "/"), t.get("status"))
              for n, t in enumerate(tasks, 1)]
    return "\n".join(lines + ["", "## Notes", "<groups, decisions, blocked questions: written as the batch runs>", ""])


def cmd_batch_start(repo, args):
    """arg.py batch-start [--ids IDS] (make start-batch)."""
    reg = load(repo, allow_missing=True)
    if open_batch(reg):
        raise RefusedError("batch %s is still open: make end-batch first" % open_batch(reg)["id"])
    ids = batch_ids(reg, args.ids)
    tasks = [task_of(reg, i) for i in ids]
    problems = ["%s is %s: only ready or backlog tasks join a batch" % (t["id"], t.get("status")) for t in tasks
                if t.get("status") not in ("ready", "backlog")]
    if len(ids) > cap(reg, "batchTasks"):
        problems.append("%d tasks is over the batch cap %d" % (len(ids), cap(reg, "batchTasks")))
    dirty = check.dirty_paths(repo)
    if dirty:
        problems.append("uncommitted work outside docs/features/: %s" % ", ".join(dirty[:5]))
    if problems:
        raise RefusedError("cannot open a batch:\n  - %s" % "\n  - ".join(problems))
    current = current_milestone(reg)
    if current is None:
        raise RefusedError("no milestone is open: every milestone is done or planned")
    batch = {"id": next_batch_id(reg), "milestone": current["id"], "status": "open", "base": check.head_sha(repo),
             "tasks": ids, "openedAt": now()}
    for task in tasks:
        if task["status"] == "backlog":
            sys.stdout.write("promoted %s from the backlog\n" % task["id"])
        task.update({"status": "ready", "batch": batch["id"]})
    reg["batches"].append(batch)
    path = "%s/%s.md" % (BATCHES, batch["id"])
    os.makedirs(os.path.join(repo, BATCHES), exist_ok=True)
    with open(os.path.join(repo, path), "w", encoding="utf-8") as f:
        f.write(batch_file_text(batch, tasks))
    save(repo, reg)
    commit_paths(repo, [check.REGISTRY, path], "batch(%s): opened" % batch["id"])
    check.write_arg(repo, "batch-base", check.head_sha(repo))
    sys.stdout.write("batch %s opened with %s; next: /arg-orchestrate (or make next)\n" % (batch["id"], ", ".join(ids)))
    line, notes = lane_pairs(repo, reg, ids)
    sys.stdout.write("\n".join(["lane forecast, %s" % line] + notes) + "\n")
    return 0


def open_count(reg, ids):
    """How many of these tasks are not settled (the batch cap counts only work still to do)."""
    rows = {t["id"]: t for t in reg["tasks"]}
    return sum(1 for i in ids if rows.get(i, {}).get("status") not in TERMINAL)


def insert_position(reg, order, front):
    """Where new tasks go in the batch order: the end, or (front) before the first task not yet started."""
    if not front:
        return len(order)
    rows = {t["id"]: t for t in reg["tasks"]}
    return next((n for n, i in enumerate(order) if rows.get(i, {}).get("status") in ("ready", "backlog")),
                len(order))


def append_added(repo, batch, tasks):
    """Append a dated `## Added` section listing the tasks to the batch's plan file; returns its repository path."""
    path = "%s/%s.md" % (BATCHES, batch["id"])
    with open(os.path.join(repo, path), "a", encoding="utf-8") as f:
        f.write("\n## Added %s\n%s\n" % (now()[:10], "\n".join("- %s %s %s: %s" % (t["id"], t.get("tier"),
                                                                                  t.get("kind"), t.get("title"))
                                                                 for t in tasks)))
    return path


def cmd_batch_add(repo, args):
    """arg.py batch-add IDS [--next]: move existing ready or backlog tasks into the open batch, in dependency order."""
    reg = load(repo)
    batch = open_batch(reg)
    if batch is None:
        raise RefusedError("no batch is open: make start-batch IDS=... opens one")
    ids = check.split_ids(args.ids)
    tasks = [task_of(reg, i) for i in ids]
    order = list(batch.get("tasks") or [])
    problems = ["%s is already in %s" % (t["id"], batch["id"]) for t in tasks if t["id"] in order]
    problems += ["%s is %s: only ready or backlog tasks join a batch" % (t["id"], t.get("status")) for t in tasks
                 if t.get("status") not in ("ready", "backlog")]
    total = open_count(reg, order) + len(tasks)
    if total > cap(reg, "batchTasks"):
        problems.append("%d open tasks is over the batch cap %d" % (total, cap(reg, "batchTasks")))
    if problems:
        raise RefusedError("cannot add to %s:\n  - %s" % (batch["id"], "\n  - ".join(problems)))
    refuse_open_fixes(reg, batch, tasks)
    rank = {t["id"]: n for n, t in enumerate(dependency_order(reg))}
    added = sorted(tasks, key=lambda t: (rank.get(t["id"], len(rank)), id_key(t["id"])))
    for task in added:
        if task["status"] == "backlog":
            sys.stdout.write("promoted %s from the backlog\n" % task["id"])
        task.update({"status": "ready", "batch": batch["id"]})
    at = insert_position(reg, order, args.next)
    batch["tasks"] = order[:at] + [t["id"] for t in added] + order[at:]
    path = append_added(repo, batch, added)
    save(repo, reg)
    commit_paths(repo, [check.REGISTRY, path], "batch(%s): added %s" % (batch["id"], ", ".join(t["id"] for t in added)))
    return 0


def cmd_batch_remove(repo, args):
    """arg.py batch-remove IDS: take tasks that have not started out of the open batch (they stay ready)."""
    reg = load(repo)
    batch = open_batch(reg)
    if batch is None:
        raise RefusedError("no batch is open")
    ids = check.split_ids(args.ids)
    tasks = [task_of(reg, i) for i in ids]
    problems = ["%s is not in %s" % (t["id"], batch["id"]) for t in tasks if t["id"] not in (batch.get("tasks") or [])]
    problems += ["%s is %s: only a task that has not started leaves a batch" % (t["id"], t.get("status"))
                 for t in tasks if t.get("status") not in ("ready", "blocked")]
    if problems:
        raise RefusedError("cannot remove from %s:\n  - %s" % (batch["id"], "\n  - ".join(problems)))
    batch["tasks"] = [i for i in batch["tasks"] if i not in ids]
    for task in tasks:
        task.pop("batch", None)
    save(repo, reg)
    commit_paths(repo, [check.REGISTRY], "batch(%s): removed %s" % (batch["id"], ", ".join(ids)))
    return 0


def move_problems(reg, batch, ids, before):
    """Why these tasks cannot move inside the open batch (before: the task they go in front of, or None)."""
    order, rows = batch.get("tasks") or [], {t["id"]: t for t in reg["tasks"]}
    problems = ["%s is not in %s" % (i, batch["id"]) for i in ids + ([before] if before else []) if i not in order]
    problems += ["%s is %s: only a task not yet started moves" % (i, rows[i].get("status")) for i in ids
                 if i in order and rows.get(i, {}).get("status") not in ("ready", "backlog")]
    problems += ["%s is moved: it cannot also be the task they go before" % before] if before in ids else []
    return problems


def cmd_batch_move(repo, args):
    """arg.py batch-move IDS --next|--before ID: change the run order of tasks already in the open batch."""
    reg = load(repo)
    batch = open_batch(reg)
    if batch is None:
        raise RefusedError("no batch is open")
    ids = check.split_ids(args.ids)
    for task_id in ids + ([args.before] if args.before else []):
        task_of(reg, task_id)
    problems = move_problems(reg, batch, ids, args.before)
    if problems:
        raise RefusedError("cannot move in %s:\n  - %s" % (batch["id"], "\n  - ".join(problems)))
    order = [i for i in batch["tasks"] if i not in ids]
    at = order.index(args.before) if args.before else insert_position(reg, order, True)
    moved = order[:at] + ids + order[at:]
    pending = {t["id"] for t in reg["tasks"] if t.get("status") in ("ready", "backlog")}
    if [i for i in moved if i in pending] == [i for i in batch["tasks"] if i in pending]:
        raise RefusedError("%s already run%s in that place in %s" % (", ".join(ids), "" if len(ids) > 1 else "s",
                                                                      batch["id"]))
    batch["tasks"] = moved
    save(repo, reg)
    where = "before %s" % args.before if args.before else "to run next"
    commit_paths(repo, [check.REGISTRY], "batch(%s): moved %s %s" % (batch["id"], ", ".join(ids), where))
    return 0


def parse_review(text):
    """(verdict, proposal ids) of a review file; RefusedError when the verdict is missing."""
    verdict = VERDICT_LINE.search(text)
    if not verdict:
        raise RefusedError("the review has no title line ending in — %s" % " | ".join(VERDICTS))
    proposal = PROPOSAL.search(text)
    return verdict.group(1), split_list(proposal.group(1)) if proposal else []


def keep_red_logs(reds, folder, prefix):
    """Move the kept RED gate reports next to the unit's or batch's other logs (gitignored, never committed)."""
    os.makedirs(folder, exist_ok=True)
    for run in reds:
        shutil.move(run["path"], os.path.join(folder, prefix + run["name"]))


def open_fixes(reg, batch):
    """A defect found in a task of this batch is fixed before it closes (DECISIONS.md #60): every row that fixes one
    of its tasks is done or cancelled. A fix of a fix left outside the batch waits on the user's word, not on this."""
    rows, tasks = {t["id"]: t for t in reg["tasks"]}, batch.get("tasks") or []
    return ["%s fixes %s of %s and is %s: fix it in this batch, or cancel it (--why) on the user's word" %
            (t["id"], t["fixes"], batch["id"], t.get("status")) for t in reg["tasks"]
            if t.get("fixes") in tasks and t.get("status") not in MET
            and (t["id"] in tasks or not is_fix(rows[t["fixes"]]))]


def review_path(repo, name):
    """A review file as a repository path; refused when it does not exist."""
    review = os.path.relpath(os.path.realpath(os.path.join(repo, name)), os.path.realpath(repo)).replace(os.sep, "/")
    if not exists(repo, review):
        raise RefusedError("%s does not exist" % review)
    return review


def review_problems(repo, reg, batch, review):
    """What save-review and end-batch both refuse in a review file: the proposal, the facts block, the lane pairs
    line, the workflow-file rules (DECISIONS 74-76)."""
    text = check.read_text(os.path.join(repo, review))
    _, proposal = parse_review(text)
    rows = {t["id"]: t for t in reg["tasks"]}
    problems = ["the proposal names %s, which is not in the registry" % i for i in proposal if i not in rows]
    problems += ["the proposal names %s, a task of %s: the next batch never inherits this one's work" %
                 (i, batch["id"]) for i in proposal if i in (batch.get("tasks") or [])]
    problems += review_facts.block_problems(text)
    want = lane_pairs(repo, reg, [i for i in proposal if i in rows])[0]
    found = LANE_PAIRS.findall(text)
    if found != [want]:
        problems.append("the review's `lane pairs:` line is %s; make order TASKS=%s prints `%s`: copy it under "
                        "proposal: (and reorder or swap rows when few pairs are free)" %
                        ("missing" if not found else "`%s`" % found[-1], ",".join(proposal), want))
    problems += finding_lines(lint_workflow_files(repo, [review]))
    return problems


def review_state(repo, review):
    """'untracked', 'changed' or 'committed': the review file against git."""
    if check.git(repo, "ls-files", "--error-unmatch", "--", review, check=False).returncode != 0:
        return "untracked"
    if check.git(repo, "diff", "--quiet", "HEAD", "--", review, check=False).returncode != 0:
        return "changed"
    return "committed"


def cmd_save_review(repo, args):
    """arg.py save-review B FILE (make save-review): the checks end-batch applies to the review, then a commit of that
    file alone as batch(<B>): review; run again after a rejection, a new commit each time (DECISIONS 76)."""
    reg = load(repo)
    batch = batch_of(reg, args.id)
    if batch.get("status") != "open":
        raise RefusedError("%s is %s: a review is saved while its batch is open" % (args.id, batch.get("status")))
    review = review_path(repo, args.file)
    problems = review_problems(repo, reg, batch, review)
    if problems:
        raise RefusedError("cannot save the review of %s:\n  - %s" % (args.id, "\n  - ".join(problems)))
    if review_state(repo, review) == "committed":
        raise RefusedError("%s has nothing to save: it is committed as it is" % review)
    commit_paths(repo, [review], "batch(%s): review" % args.id)
    return 0


def cmd_batch_end(repo, args):
    """arg.py batch-end --review FILE (make end-batch): the review must be saved (committed) by save-review."""
    reg = load(repo)
    batch = open_batch(reg)
    if batch is None:
        raise RefusedError("no batch is open")
    review = review_path(repo, args.review)
    verdict, proposal = parse_review(check.read_text(os.path.join(repo, review)))
    rows = {t["id"]: t for t in reg["tasks"]}
    problems = ["%s is %s" % (i, rows[i].get("status")) for i in batch.get("tasks") or []
                if i in rows and rows[i].get("status") not in SETTLED]
    state = review_state(repo, review)
    if state != "committed":
        problems.append("%s is %s: the reviewer commits it with make save-review B=%s REVIEW=%s" %
                        (review, state, batch["id"], review))
    problems += review_problems(repo, reg, batch, review)
    problems += open_fixes(reg, batch)
    marker = check.marker_problem(repo, "check-batch.pass", "run make check-batch")
    problems += [marker] if marker else []
    # The marker (the open commit, as resolve_base stored it for check-batch) comes first: the registry base is its
    # parent, and a RED log stamped at the registry base matches nothing (M4.90). The fallbacks keep older batches.
    base = check.read_arg(repo, "batch-base") or batch.get("base") or check.root_commit(repo)
    reds = check.red_runs(repo, "check-batch", base)
    problems += check.gate_rerun_problems(reds, check.read_arg(repo, "check-batch.pass"),
                                          check.read_text(os.path.join(repo, review)), rows)
    if problems:
        raise RefusedError("cannot close %s:\n  - %s" % (batch["id"], "\n  - ".join(problems)))
    keep_red_logs(reds, os.path.join(repo, BATCHES), batch["id"] + "-")
    batch.update({"status": "closed", "closedAt": now(), "review": review, "verdict": verdict, "proposal": proposal})
    paths = [check.REGISTRY]
    if verdict == "MILESTONE-DONE":
        milestone = milestone_of(reg, batch["milestone"])
        milestone.update({"status": "done", "closedAt": batch["closedAt"], "evidence": review})
        following = next((m for m in reg["milestones"] if m.get("status") == "planned"), None)
        if following:
            following["status"] = "open"
            sys.stdout.write("milestone %s done; %s is open now\n" % (milestone["id"], following["id"]))
    save(repo, reg)
    commit_paths(repo, paths, "batch(%s): closed (%s)" % (batch["id"], verdict))
    check.remove_arg(repo, "batch-base")
    sys.stdout.write("batch %s closed: %s; proposal %s\n" % (batch["id"], verdict, ", ".join(proposal) or "none"))
    return 0


# ---------------------------------------------------------------- command line


def build_parser():
    """The command line."""
    parser = argparse.ArgumentParser(prog="arg.py", description="The Autonomics registry tool.", epilog=COLOR_HELP)
    sub = parser.add_subparsers(dest="command", required=True)
    for name in ("next", "order", "check"):
        sub.add_parser(name)
    sub.choices["order"].add_argument("--tasks", help="comma-separated ids: the lane forecast of a proposed set")
    for name, short in (("status", False), ("status-short", True)):
        view = sub.add_parser(name)
        view.set_defaults(short=short)
        view.add_argument("--open", action="store_true", help="leave out done and cancelled rows")
    todo = sub.add_parser("todo", help="the TODO panel rebuilt from the open batch")
    todo.add_argument("--plain", action="store_true")
    for name in ("show", "promote", "start", "end", "land", "batch-facts"):
        sub.add_parser(name).add_argument("id")
    sub.choices["batch-facts"].add_argument("--write", metavar="REVIEW",
                                            help="write the facts into the review as its section 1 (hashed)")
    aside = sub.add_parser("aside", help="mark commits as not the in-progress unit's (--own: its work outside its "
                                         "Scope)")
    aside.add_argument("shas", nargs="+")
    aside.add_argument("--own", action="store_true")
    aside.add_argument("--why", required=True)
    scratch = sub.add_parser("scratch", help="the falsifier's worktree falsify-<ID> at a commit, .venv and "
                                             "node_modules linked")
    scratch.add_argument("id")
    scratch.add_argument("--at", help="the commit (default: the lane's HEAD, else main's)")
    relane = sub.add_parser("relane", help="a fresh lane at main's HEAD for a refused unit; the old branch is kept")
    relane.add_argument("id")
    relane.add_argument("--why", required=True)
    sub.choices["start"].add_argument("--force", metavar="REASON",
                                      help="on the user's word: start in a lane despite a Scope clash with a unit in "
                                           "progress; the reason is printed, noted on the task and logged")
    for name in ("brief", "report"):
        view = sub.add_parser(name, help="show a task's %s (a task id or a file) through mdcat" % name)
        view.add_argument("id")
        view.add_argument("--no-mdcat", "--cat", dest="plain", action="store_true", help="plain text, no mdcat")
    add = sub.add_parser("add", help="a new task row")
    add.add_argument("--milestone", required=True)
    add.add_argument("--title", required=True)
    add.add_argument("--tier", required=True, choices=check.TIERS)
    add.add_argument("--kind", required=True, choices=KINDS)
    add.add_argument("--depends", help="comma-separated task ids")
    add.add_argument("--notes")
    add.add_argument("--batch", help="add the task to this (open) batch")
    add.add_argument("--fixes", metavar="ID|none",
                     help="the task whose defect this row fixes (required for --kind fix; a task of the open batch "
                          "puts the row in that batch), or none")
    add.add_argument("--user-word", metavar="QUOTE",
                     help="the user's words that put a fix of a fix into the open batch (noted on the row)")
    add.add_argument("--backlog", action="store_true", help="status backlog instead of ready")
    fold = sub.add_parser("fold", help="one more item on a ready fix, docs, infra or process row")
    fold.add_argument("id")
    fold.add_argument("--title", required=True)
    fold.add_argument("--fixes", metavar="ID|none", required=True,
                      help="the task whose defect this item fixes, or none")
    fold.add_argument("--tier", choices=check.TIERS, help="raise the row's tier to this one (never lower)")
    fold.add_argument("--notes", help="the evidence: a sha or file:line")
    fold.add_argument("--user-word", metavar="QUOTE", help="the user's words for an item fixing a fix of the batch")
    retier = sub.add_parser("retier")
    retier.add_argument("id")
    retier.add_argument("tier", choices=check.TIERS)
    reject = sub.add_parser("reject")
    reject.add_argument("id")
    reject.add_argument("--class", dest="cls", required=True, choices=("work", "tests"))
    for name in ("block", "fail", "cancel"):
        cmd = sub.add_parser(name)
        cmd.add_argument("id")
        cmd.add_argument("--why", required=True)
    sub.add_parser("batch-start").add_argument("--ids", help="comma-separated task ids (else the last proposal)")
    badd = sub.add_parser("batch-add", help="move existing tasks into the open batch")
    badd.add_argument("ids")
    badd.add_argument("--next", action="store_true", help="put them before the first task not yet started")
    sub.add_parser("batch-remove", help="take not-started tasks out of the open batch").add_argument("ids")
    bmove = sub.add_parser("batch-move", help="change the run order of tasks already in the open batch")
    bmove.add_argument("ids")
    where = bmove.add_mutually_exclusive_group(required=True)
    where.add_argument("--next", action="store_true", help="put them before the first task not yet started")
    where.add_argument("--before", metavar="ID", help="put them in front of this task of the batch")
    unblock = sub.add_parser("unblock")
    unblock.add_argument("id")
    unblock.add_argument("--why", required=True)
    reopen = sub.add_parser("reopen")
    reopen.add_argument("id")
    reopen.add_argument("--why", required=True)
    sub.add_parser("save-brief", help="commit a task's brief as soon as it is written").add_argument("id")
    note = sub.add_parser("note")
    note.add_argument("id")
    note.add_argument("text")
    retitle = sub.add_parser("retitle", help="a new title for a task not done or cancelled (the old one in a note)")
    retitle.add_argument("id")
    retitle.add_argument("--title", required=True)
    retitle.add_argument("--why", required=True)
    exit_parser = sub.add_parser("milestone-exit",
                                 help="a new exit condition for a milestone not done")
    exit_parser.add_argument("id")
    exit_parser.add_argument("--text", required=True)
    exit_parser.add_argument("--why", required=True)
    madd = sub.add_parser("milestone-add", help="a new planned milestone, listed before the backlog pool")
    madd.add_argument("id")
    madd.add_argument("--name", required=True)
    madd.add_argument("--exit", required=True)
    madd.add_argument("--why", help="why it is added (a dated note)")
    depends = sub.add_parser("depends")
    depends.add_argument("id")
    depends.add_argument("--add")
    depends.add_argument("--remove")
    sub.add_parser("batch-end").add_argument("--review", required=True)
    save_review = sub.add_parser("save-review", help="check and commit a batch review (batch(<B>): review)")
    save_review.add_argument("id")
    save_review.add_argument("file")
    cap_parser = sub.add_parser("cap", help="change a registry cap (committed as workflow: caps.<name>)")
    cap_parser.add_argument("name", choices=CAPS)
    cap_parser.add_argument("value", type=int)
    return parser


COMMANDS = {"next": cmd_next, "status": cmd_status, "status-short": cmd_status, "order": cmd_order, "show": cmd_show,
            "todo": cmd_todo,
            "brief": cmd_view, "report": cmd_view, "check": cmd_check, "batch-facts": cmd_batch_facts, "add": cmd_add,
            "promote": cmd_promote, "retier": cmd_retier, "reject": cmd_reject, "block": cmd_settle, "fail": cmd_settle,
            "cancel": cmd_settle, "start": cmd_start, "end": cmd_end, "batch-start": cmd_batch_start,
            "batch-end": cmd_batch_end, "batch-add": cmd_batch_add, "batch-remove": cmd_batch_remove,
            "batch-move": cmd_batch_move, "unblock": cmd_unblock, "reopen": cmd_reopen, "note": cmd_note,
            "fold": cmd_fold,
            "retitle": cmd_retitle,
            "milestone-exit": cmd_milestone_exit, "milestone-add": cmd_milestone_add, "save-brief": cmd_save_brief,
            "depends": cmd_depends, "land": cmd_land, "cap": cmd_cap,
            "relane": cmd_relane, "scratch": cmd_scratch, "aside": cmd_aside,
            "save-review": cmd_save_review}


def main(argv=None):
    """Entry point: dispatch the command and map errors to exit codes."""
    choice, rest = parse_color_choice(sys.argv[1:] if argv is None else argv)
    args = build_parser().parse_args(rest)
    apply_color(choice)
    try:
        repo = check.workflow_root(os.getcwd())
        with registry_lock(repo) if args.command in WRITES else contextlib.nullcontext():
            return COMMANDS[args.command](repo, args)
    except RefusedError as exc:
        sys.stderr.write("refused: %s\n" % exc)
        return 1
    except NewRoundError as exc:
        sys.stdout.write("NEW ROUND: %s\n" % exc)
        return 3
    except (check.UsageError, check.GitError, OSError, yaml.YAMLError) as exc:
        sys.stderr.write("error: %s\n" % exc)
        return 2


if __name__ == "__main__":
    sys.exit(main())
