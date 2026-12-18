"""The facts of a batch review that come from outside the registry, and the tool-only facts block (DECISIONS 74).

B014.review.md wrote "the same model as Swift's B013", "local Ollama" and "No production deploy happened" from
memory: the OMP model_change records said ThinkingCap Q8_0, and production's /api/status reported another commit.
`tools/arg.py batch-facts` prints what these functions read, `--write` puts it into the review as section 1 between
markers with a sha256 of the text, and `save-review` and `end-batch` refuse a section 1 that is anything else.
Standard library only.
"""
import datetime
import glob
import hashlib
import json
import os
import re
import ssl
import subprocess
import textwrap
import urllib.request

FACTS_HEADING = "## 1. Facts (written by tools/arg.py batch-facts --write; never edited)"
BEGIN = "<!-- batch-facts begin -->"
END = re.compile(r"<!-- batch-facts end sha256=([0-9a-f]{64}) -->")
SECTION_ONE = re.compile(r"^## 1\.[^\n]*\n(.*?)(?=^## |\Z)", re.MULTILINE | re.DOTALL)
WIDTH = 120
HOST_RULE = "AUTONOMICS_PROD_HOST_RULE"
SITE_SH = "deploy/scripts/site.sh"
SITE_LOCAL = "deploy/site.local.env"


def when(text):
    """An ISO time from the registry or a session record, as an aware datetime; None when it does not parse."""
    try:
        moment = datetime.datetime.fromisoformat(str(text).replace("Z", "+00:00"))
    except ValueError:
        return None
    return moment if moment.tzinfo else moment.replace(tzinfo=datetime.UTC)


def model_name(name):
    """A model id without its provider prefix (the OMP provider is named after the model server's host)."""
    return name.split("/", 1)[1] if "/" in name else name


def first_time(path):
    """The timestamp of a session file's first record that has one, or None."""
    with open(path, encoding="utf-8", errors="replace") as f:
        for line in f:
            try:
                stamp = json.loads(line).get("timestamp")
            except (ValueError, AttributeError):
                continue
            if stamp:
                return when(stamp)
    return None


def session_models(files, start, end, pick):
    """{model: sessions} over the session files that started inside [start, end]; pick(record) names a record's
    model or None."""
    counted = {}
    for path in files:
        began = first_time(path)
        if began is None or began < start or began > end:
            continue
        seen = set()
        with open(path, encoding="utf-8", errors="replace") as f:
            for line in f:
                try:
                    name = pick(json.loads(line))
                except (ValueError, AttributeError, TypeError):
                    continue
                if name:
                    seen.add(model_name(name))
        for name in seen:
            counted[name] = counted.get(name, 0) + 1
    return counted


def omp_model(record):
    """The model of an OMP model_change record."""
    return record.get("model") if record.get("type") == "model_change" else None


def claude_model(record):
    """The model of a Claude Code assistant message."""
    message = record.get("message") if record.get("type") == "assistant" else None
    return message.get("model") if isinstance(message, dict) else None


def models_line(repo, start, end, home):
    """`models:` per harness, counted in sessions that started inside the batch window."""
    rel = os.path.relpath(os.path.realpath(repo), os.path.realpath(home))
    omp = os.path.join(home, ".omp", "agent", "sessions", "-" + rel.replace(os.sep, "-"))
    claude = os.path.join(home, ".claude", "projects", re.sub(r"[/.]", "-", os.path.realpath(repo)))
    parts = []
    for harness, folder, pick in (("OMP", omp, omp_model), ("Claude Code", claude, claude_model)):
        found = session_models(sorted(glob.glob(os.path.join(folder, "**", "*.jsonl"), recursive=True)), start, end,
                               pick)
        if found:
            parts.append("%s %s" % (harness, ", ".join("%s x%d" % (m, n) for m, n in sorted(found.items()))))
    return "models (sessions started in the batch window): %s" % ("; ".join(parts) or "none recorded")


def prod_host(repo):
    """The production host the deploy scripts use (site_value, the override winning), or None without the override."""
    if not os.path.isfile(os.path.join(repo, SITE_LOCAL)):
        return None
    out = subprocess.run(["bash", "-c", 'source "%s"; site_value %s' % (SITE_SH, HOST_RULE)], cwd=repo,
                         capture_output=True, text=True, timeout=10, check=False).stdout
    match = re.search(r"`([^`]+)`", out)
    return match.group(1) if match else None


def git_relation(repo, base, head):
    """relation(commit): where a commit stands against the batch, from git."""
    def relation(commit):
        def git(*args):
            return subprocess.run(["git", "-C", repo, *args], capture_output=True, text=True, check=False)
        if head.startswith(commit[:8]):
            return "the batch head"
        if git("cat-file", "-e", commit + "^{commit}").returncode != 0:
            return "a commit this checkout does not have"
        if git("merge-base", "--is-ancestor", commit, base).returncode == 0:
            return "at or before the batch base (nothing of this batch deployed)"
        if git("merge-base", "--is-ancestor", commit, head).returncode == 0:
            behind = git("rev-list", "--count", commit + ".." + head).stdout.strip()
            return "inside this batch, %s commits behind its head" % behind
        return "not on this branch"
    return relation


def production_line(repo, base, head, opener=urllib.request.urlopen, relation=None):
    """`production:` the commit production's /autonomics/api/status reports and where it stands against the batch;
    the host is never printed (an identifier in a committed file)."""
    if not os.path.isfile(os.path.join(repo, SITE_LOCAL)):
        return "production: no site.local.env"
    host = prod_host(repo)
    if not host:
        return "production: no host in %s" % HOST_RULE
    context = ssl.create_default_context()
    context.check_hostname = False
    context.verify_mode = ssl.CERT_NONE  # curl -k: the status read must not depend on the certificate chain
    try:
        with opener("https://%s/autonomics/api/status" % host, timeout=10, context=context) as reply:
            commit = str(json.loads(reply.read().decode("utf-8")).get("commit") or "")
    except (OSError, ValueError, AttributeError) as err:
        return "production: unreachable (%s)" % type(err).__name__
    if not commit:
        return "production: /api/status names no commit"
    return "production: /api/status commit %s, %s" % (commit[:8], (relation or git_relation(repo, base, head))(commit))


def check_batch_line(gate_pass, log_text):
    """`check-batch:` the pass stamp's sha and the exit line of the batch log, or `not run`."""
    if not gate_pass and not log_text:
        return "check-batch: not run"
    exits = re.findall(r"^check(?:-batch)?: (GREEN|RED)\b.*$", log_text or "", re.MULTILINE)
    return "check-batch: pass stamp %s · log %s" % ((gate_pass or "none")[:8], exits[-1] if exits else "no verdict")


def wrapped(lines):
    """Lines within the Markdown width: a long one continues indented (a table row is never split)."""
    out = []
    for line in lines:
        if len(line) <= WIDTH or line.startswith("|"):
            out.append(line)
        else:
            out += textwrap.wrap(line, WIDTH, subsequent_indent="  ", break_long_words=False, break_on_hyphens=False)
    return out


def digest(text):
    """The sha256 of the facts text."""
    return hashlib.sha256(text.encode("utf-8")).hexdigest()


def block(text):
    """Section 1 of a review: the heading and the facts between the markers, hashed."""
    body = text.rstrip("\n")
    return "%s\n\n%s\n%s\n<!-- batch-facts end sha256=%s -->\n" % (FACTS_HEADING, BEGIN, body, digest(body))


def write_block(review_text, text):
    """The review with its section 1 replaced by the block (or the block put first when it has none)."""
    new = block(text) + "\n"
    match = SECTION_ONE.search(review_text)
    if match is None:  # before the first `## ` section, after the title and its header lines
        heading = re.search(r"^## ", review_text, re.MULTILINE)
        at = heading.start() if heading else len(review_text)
        head = review_text[:at].rstrip("\n")
        return (head + "\n\n" if head else "") + new + review_text[at:]
    return review_text[:match.start()] + new + review_text[match.end():]


def block_problems(review_text):
    """Why section 1 is not exactly one unedited facts block; [] when it is."""
    match = SECTION_ONE.search(review_text)
    if match is None:
        return ["the review has no `## 1.` facts section: tools/arg.py batch-facts <B> --write <review>"]
    body = match.group(1).strip("\n")
    lines = body.split("\n")
    end = END.fullmatch(lines[-1]) if lines else None
    if not lines or lines[0] != BEGIN or end is None:
        return ["section 1 holds more than the batch-facts block (or its markers were changed): rewrite it with "
                "tools/arg.py batch-facts <B> --write <review> and put any other fact in a later section"]
    if digest("\n".join(lines[1:-1])) != end.group(1):
        return ["section 1's facts were edited after batch-facts wrote them (sha256 differs): rewrite it with "
                "tools/arg.py batch-facts <B> --write <review>"]
    return []
