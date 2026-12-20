"""Export a filtered copy of this repository's history with git filter-repo and verify it blob by blob.

Usage:
  public_export.py plan [--source REPO] [--config PATH]
  public_export.py export --to DIR [--source REPO] [--config PATH] [--show-rules]
  public_export.py verify DIR [--source REPO] [--config PATH]

Exit codes: 0 clean, 1 findings, 2 usage error or missing input.
Never runs git filter-repo in the source checkout or prints replacement values (unless --show-rules on export).
"""
import argparse
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile

import yaml

import check

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_CONFIG = os.path.join(ROOT, "tools", "public_export.yaml")
IMAGE_EXTENSIONS = (".png", ".jpg", ".jpeg")
HOST_BACKTICK = re.compile(r"`([^`]+)`")
GPS_JSON_FIELD = re.compile(r'"[^"]*(?:' + "|".join(check.GPS_SUFFIXES) + r')"\s*:\s*-?\d+(?:\.\d+)?', re.IGNORECASE)
BINARY_PREFIX_LEN = 8192


class ExportError(Exception):
    """User or configuration error reported with exit code 2."""


def run_git(repo, *args, check_rc=True, input_bytes=None):
    """Run git in repo and return CompletedProcess (binary stdout)."""
    proc = subprocess.run(["git", "-C", repo] + list(args), input=input_bytes, capture_output=True)
    if check_rc and proc.returncode != 0:
        detail = proc.stderr.decode("utf-8", errors="replace").strip() or "git failed"
        raise ExportError("git %s failed in %s (%s)" % (" ".join(args[:2]), repo, detail))
    return proc


def load_config(path):
    """Load and normalise tools/public_export.yaml."""
    if not os.path.isfile(path):
        raise ExportError("config file missing: %s" % path)
    with open(path, encoding="utf-8") as f:
        raw = yaml.safe_load(f) or {}
    return {
        "drop_paths": list(raw.get("drop_paths") or []),
        "strip_blobs": list(raw.get("strip_blobs") or []),
        "allowed_email_domains": tuple(d.lower() for d in (raw.get("allowed_email_domains") or [])),
        "rename_words": dict(raw.get("rename_words") or {}),
    }


def parse_env_file(path):
    """Return {KEY: value} for AUTONOMICS_* lines of a plain KEY=VALUE env file."""
    values = {}
    with open(path, encoding="utf-8") as f:
        for line in f:
            stripped = line.rstrip("\r\n")
            if not stripped or stripped.startswith("#") or "=" not in stripped:
                continue
            key, value = stripped.split("=", 1)
            if key.startswith("AUTONOMICS_"):
                values[key] = value
    return values


def require_inputs(source):
    """Return (redact_path, tracked_site_path, local_site_path), or raise ExportError when a required file is absent."""
    redact_path = os.path.join(source, "resources", "redact.json")
    if not os.path.isfile(redact_path):
        raise ExportError("missing %s (create resources/redact.json with the owner's redaction rules)" % redact_path)
    tracked_site = os.path.join(source, "deploy", "site.env")
    if not os.path.isfile(tracked_site):
        raise ExportError("missing %s (source repo must carry deploy/site.env)" % tracked_site)
    local_site = os.path.join(source, "deploy", "site.local.env")
    if not os.path.isfile(local_site):
        raise ExportError("missing %s (copy deploy/site.env to deploy/site.local.env and set site values)" % local_site)
    return redact_path, tracked_site, local_site


def site_literal_pairs(tracked_path, local_path):
    """Return deduplicated (old, new) literal pairs mapping local site values to tracked values."""
    tracked = parse_env_file(tracked_path)
    local = parse_env_file(local_path)
    pairs = set()
    for key in sorted(local):
        local_val = local[key]
        tracked_val = tracked.get(key)
        if not local_val or tracked_val is None or local_val == tracked_val:
            continue
        pairs.add((local_val, tracked_val))
        if key == "AUTONOMICS_PROD_HOST_RULE":
            tracked_hosts = HOST_BACKTICK.findall(tracked_val)
            local_hosts = HOST_BACKTICK.findall(local_val)
            if tracked_hosts:
                for host in local_hosts:
                    if host not in tracked_hosts:
                        pairs.add((host, tracked_hosts[0]))
    return list(pairs)


def rename_word_rules(rename_words):
    """Return [(compiled_regex, pattern_str, replacement)] for three spellings of each rename word."""
    entries = []
    for word in sorted(rename_words):
        repl = rename_words[word]
        seen = set()
        for src, dst in ((word, repl), (word.lower(), repl.lower()), (word.upper(), repl.upper())):
            if not src or src in seen or src == dst:
                continue
            seen.add(src)
            pattern = r"\b" + re.escape(src) + r"\b"
            entries.append((re.compile(pattern), pattern, dst))
    return entries


def collect_rule_parts(source, config):
    """Return (literals, redact_regexes, rename_regexes) built deterministically from source and config."""
    _, tracked_path, local_path = require_inputs(source)
    home = os.path.expanduser("~")
    literals_set = set(site_literal_pairs(tracked_path, local_path))
    if home and home != "~":
        literals_set.add((home, "~"))
    literals = sorted(literals_set, key=lambda pair: (-len(pair[0]), pair[0], pair[1]))
    redact_entries = [(pat, pat.pattern, repl) for pat, repl in check.redact_rules(source)]
    rename_entries = rename_word_rules(config["rename_words"])
    return literals, redact_entries, rename_entries


def build_rules(source, config):
    """Return ordered git-filter-repo rule lines; raise ExportError if any rule cannot be expressed."""
    literals, redact_entries, rename_entries = collect_rule_parts(source, config)
    lines = []
    for old, new in literals:
        lines.append("literal:%s==>%s" % (old, new))
    for _, pattern, repl in redact_entries:
        lines.append("regex:%s==>%s" % (pattern, repl))
    for _, pattern, repl in rename_entries:
        lines.append("regex:%s==>%s" % (pattern, repl))
    validate_rule_parts(literals, redact_entries, rename_entries)
    return lines


def validate_rule_parts(literals, redact_entries, rename_entries):
    """Raise ExportError naming only the rule index (never its value) if a rule holds ==> or a newline."""
    all_pairs = list(literals) + [(p, r) for _, p, r in redact_entries] + [(p, r) for _, p, r in rename_entries]
    for index, (old, new) in enumerate(all_pairs):
        if "==>" in old or "==>" in new or "\n" in old or "\n" in new or "\r" in old or "\r" in new:
            raise ExportError("rule %d contains '==>' or a newline and cannot be expressed for git-filter-repo" % index)


def apply_rules_bytes(data, literals, regex_entries):
    """Apply literal and regex rules to bytes in git-filter-repo order."""
    out = data
    for old_b, new_b in literals:
        out = out.replace(old_b, new_b)
    for compiled_b, repl_b in regex_entries:
        out = compiled_b.sub(repl_b, out)
    return out


def is_binary(data):
    """True when data holds a NUL byte in its first 8 KiB (matches git-filter-repo)."""
    return b"\0" in data[:BINARY_PREFIX_LEN]


def is_dropped(path, drop_paths):
    """True when path matches any file or trailing-slash directory entry in drop_paths."""
    for entry in drop_paths:
        if entry.endswith("/"):
            if path.startswith(entry):
                return True
        elif path == entry:
            return True
    return False


def mask_match(text):
    """Return a masked form showing first and last character and length (never the full value)."""
    length = len(text)
    if length <= 2:
        return "%s (len %d)" % ("*" * length, length)
    return "%s***%s (len %d)" % (text[0], text[-1], length)


def find_filter_repo():
    """Return the path to git-filter-repo next to sys.executable or on PATH, else None."""
    sibling = os.path.join(os.path.dirname(os.path.abspath(sys.executable)), "git-filter-repo")
    if os.path.isfile(sibling) and os.access(sibling, os.X_OK):
        return sibling
    return shutil.which("git-filter-repo")


def list_non_baseline_images(repo):
    """Return [(path, first_commit_short, blob_sha, size)] for PNG/JPEG blobs outside visual baselines on main."""
    raw = run_git(repo, "log", "--reverse", "--format=__C__%h", "--raw", "--no-abbrev",
                  "--no-renames", "--diff-filter=AM", "main").stdout.decode("utf-8", errors="replace")
    seen_blobs = {}
    commit_short = ""
    for line in raw.splitlines():
        if line.startswith("__C__"):
            commit_short = line[5:13]
            continue
        if not line.startswith(":") or "\t" not in line:
            continue
        meta, path = line.split("\t", 1)
        if not path.lower().endswith(IMAGE_EXTENSIONS) or path.startswith(check.BASELINES):
            continue
        parts = meta.split()
        if len(parts) < 5:
            continue
        blob_sha = parts[3]
        if blob_sha not in seen_blobs and not set(blob_sha) == {"0"}:
            seen_blobs[blob_sha] = (path, commit_short)
    if not seen_blobs:
        return []
    shas = sorted(seen_blobs)
    sizes = batch_object_sizes(repo, shas)
    rows = [(seen_blobs[sha][0], seen_blobs[sha][1], sha, sizes.get(sha, 0)) for sha in shas]
    return sorted(rows, key=lambda item: (item[0], item[1], item[2]))


def batch_object_sizes(repo, shas):
    """Return {sha: byte_size} using git cat-file --batch-check."""
    if not shas:
        return {}
    payload = ("\n".join(shas) + "\n").encode("ascii")
    out = run_git(repo, "cat-file", "--batch-check=%(objectname) %(objectsize)", input_bytes=payload).stdout
    sizes = {}
    for line in out.decode("ascii", errors="replace").splitlines():
        parts = line.split()
        if len(parts) == 2 and parts[1].isdigit():
            sizes[parts[0]] = int(parts[1])
    return sizes


def read_objects_batch(repo, shas):
    """Yield (sha, data_bytes) for each object in shas via git cat-file --batch. Fails closed: a missing object, a
    short read or a failed git raises ExportError, so the verify never counts an unread blob as clean."""
    if not shas:
        return
    payload = ("\n".join(shas) + "\n").encode("ascii")
    with tempfile.TemporaryFile() as feed:
        feed.write(payload)
        feed.seek(0)
        proc = subprocess.Popen(["git", "-C", repo, "cat-file", "--batch"], stdin=feed, stdout=subprocess.PIPE)
        try:
            while True:
                header = proc.stdout.readline()
                if not header:
                    break
                parts = header.decode("ascii", errors="replace").split()
                if len(parts) < 3:
                    text = header.decode("ascii", "replace").strip()
                    raise ExportError("git cat-file could not read object: %s" % text)
                sha, size = parts[0], int(parts[2])
                data = proc.stdout.read(size)
                if len(data) != size:
                    raise ExportError("short read of object %s: %d of %d bytes" % (sha, len(data), size))
                proc.stdout.read(1)  # trailing newline
                yield sha, data
        finally:
            proc.stdout.close()
            code = proc.wait()
        if code != 0:
            raise ExportError("git cat-file --batch exited %d" % code)


def count_dropped_only_commits(repo, drop_paths):
    """Return (total_commits, dropped_only_commits) reachable from main."""
    raw = run_git(repo, "log", "--no-merges", "--format=__C__%H", "--name-only", "main").stdout.decode(
        "utf-8", errors="replace")
    total = 0
    dropped_only = 0
    current_paths = None
    for line in raw.splitlines():
        if line.startswith("__C__"):
            if current_paths and all(is_dropped(p, drop_paths) for p in current_paths):
                dropped_only += 1
            total += 1
            current_paths = []
        elif line:
            current_paths.append(line)
    if current_paths and all(is_dropped(p, drop_paths) for p in current_paths):
        dropped_only += 1
    return total, dropped_only


def collect_commit_blobs(repo):
    """Return ({blob_sha: (path, commit_short)}, commit_count) for every blob referenced on main."""
    raw = run_git(repo, "log", "--format=__C__%h", "--raw", "--no-abbrev", "--no-renames", "main").stdout.decode(
        "utf-8", errors="replace")
    blobs = {}
    commits = 0
    commit_short = ""
    for line in raw.splitlines():
        if line.startswith("__C__"):
            commits += 1
            commit_short = line[5:13]
            continue
        if not line.startswith(":") or "\t" not in line:
            continue
        meta, path = line.split("\t", 1)
        parts = meta.split()
        if len(parts) < 5 or parts[1] == "160000":
            continue
        blob_sha = parts[3]
        if blob_sha not in blobs and set(blob_sha) != {"0"}:
            blobs[blob_sha] = (path, commit_short)
    return blobs, commits


def png_exif_bytes(data):  # arg-allow: dup-func check.png_chunks returns only a bool for eXIf; check.py is out of scope
    """Return raw bytes of all eXIf chunks in a PNG, or empty list."""
    if not data.startswith(check.PNG_SIGNATURE):
        return []
    found = []
    at = len(check.PNG_SIGNATURE)
    while at + 8 <= len(data):
        size, kind = struct.unpack(">I4s", data[at:at + 8])
        body = data[at + 8:at + 8 + size]
        at += 12 + size
        if kind == b"eXIf":
            found.append(body)
    return found


def build_scan_spec(source, config):
    """Return scan spec dict holding compiled rules and literal checks for verify."""
    literals, redact_entries, rename_entries = collect_rule_parts(source, config)
    allowed_emails = tuple(check.ALLOWED_EMAIL) + config["allowed_email_domains"]
    return {
        "literals": literals,
        "redact": redact_entries,
        "rename": rename_entries,
        "allowed_emails": allowed_emails,
        "drop_paths": config["drop_paths"],
        "strip_blobs": config["strip_blobs"],
    }


def scan_text_identifiers(text, spec):
    """Return [(rule_name, masked_match)] for identifier hits in text."""
    findings = []
    for name in check.HOME_PATH.findall(text):
        if name not in check.ALLOWED_HOMES:
            findings.append(("home-path", mask_match(name)))
    for domain in check.EMAIL.findall(text):
        low = domain.lower()
        if low not in spec["allowed_emails"] and not low.endswith(check.LOCAL_DOMAINS):
            findings.append(("email", mask_match(domain)))
    for old, _ in spec["literals"]:
        if old in text:
            findings.append(("site-value", mask_match(old)))
    for compiled, _, _ in spec["redact"]:
        match = compiled.search(text)
        if match:
            findings.append(("redact", mask_match(match.group(0))))
    for compiled, _, _ in spec["rename"]:
        match = compiled.search(text)
        if match:
            findings.append(("rename-word", mask_match(match.group(0))))
    return findings


def scan_png(path, commit_short, data, spec):
    """Return verify finding lines for identifier hits in PNG text/eXIf chunks."""
    chunks = check.png_chunks(data)
    if chunks is None:
        return []
    texts, has_exif = chunks
    all_texts = list(texts)
    if has_exif:
        for body in png_exif_bytes(data):
            all_texts.append(body.decode("latin-1"))
    found = []
    for text in all_texts:
        for rule_name, masked in scan_text_identifiers(text, spec):
            found.append("png-chunk %s %s %s:%s" % (path, commit_short, rule_name, masked))
    return found


def scan_history_structure(target, spec):
    """Return verify finding lines for dropped paths, stripped blobs, extra authors and merge commits."""
    found = []
    raw_paths = run_git(target, "log", "--all", "--format=__C__%h", "--name-only").stdout.decode(
        "utf-8", errors="replace")
    commit_short = ""
    for line in raw_paths.splitlines():
        if line.startswith("__C__"):
            commit_short = line[5:]
        elif line and is_dropped(line, spec["drop_paths"]):
            found.append("dropped-path %s %s" % (line, commit_short))
    for blob_id in spec["strip_blobs"]:
        if run_git(target, "cat-file", "-e", blob_id, check_rc=False).returncode == 0:
            found.append("strip-blob - %s" % blob_id[:12])
    authors = set(filter(None, run_git(target, "log", "--format=%an <%ae>", "main").stdout.decode(
        "utf-8", errors="replace").splitlines()))
    if len(authors) > 1:
        found.append("author - - count=%d" % len(authors))
    merges = run_git(target, "rev-list", "--merges", "main").stdout.decode("ascii", errors="replace").split()
    for merge_sha in merges:
        found.append("merge - %s" % merge_sha[:8])
    return found


def scan_commit_messages(target, spec):
    """Return verify finding lines for identifier hits in commit messages reachable from main."""
    raw = run_git(target, "log", "--format=%h%x00%B%x1e", "main").stdout.decode("utf-8", errors="replace")
    found = []
    for raw_record in raw.split("\x1e"):
        record = raw_record.lstrip("\n")
        if not record or "\x00" not in record:
            continue
        commit_short, message = record.split("\x00", 1)
        for rule_name, masked in scan_text_identifiers(message, spec):
            found.append("%s <commit-message> %s %s" % (rule_name, commit_short, masked))
    return found


def list_tree_blobs(repo):
    """Return {path: blob_sha} for all files in repo's main tree."""
    raw = run_git(repo, "ls-tree", "-r", "-z", "main").stdout
    tree = {}
    for entry in raw.split(b"\0"):
        if not entry:
            continue
        meta, path_bytes = entry.split(b"\t", 1)
        parts = meta.decode("ascii").split()
        if parts[0] == "160000":
            continue
        tree[path_bytes.decode("utf-8", errors="replace")] = parts[2]
    return tree


def scan_head_parity(target, source, spec):
    """Return verify finding lines comparing target main HEAD tree to source main HEAD after rules."""
    head_short = run_git(target, "rev-parse", "--short", "main").stdout.decode("ascii").strip()
    source_tree = {p: sha for p, sha in list_tree_blobs(source).items() if not is_dropped(p, spec["drop_paths"])}
    target_tree = list_tree_blobs(target)
    found = []
    for path in sorted(set(source_tree) - set(target_tree)):
        found.append("head-missing %s %s" % (path, head_short))
    for path in sorted(set(target_tree) - set(source_tree)):
        found.append("head-extra %s %s" % (path, head_short))
    common = sorted(set(source_tree) & set(target_tree))
    src_objs = dict(read_objects_batch(source, list({source_tree[p] for p in common})))
    dst_objs = dict(read_objects_batch(target, list({target_tree[p] for p in common})))
    literal_bytes = [(old.encode("utf-8"), new.encode("utf-8")) for old, new in spec["literals"]]
    regex_bytes = [(re.compile(pattern.encode("utf-8")), repl.encode("utf-8"))
                   for _, pattern, repl in list(spec["redact"]) + list(spec["rename"])]
    for path in common:
        src_data = src_objs[source_tree[path]]
        dst_data = dst_objs[target_tree[path]]
        expected = src_data if is_binary(src_data) else apply_rules_bytes(src_data, literal_bytes, regex_bytes)
        if expected != dst_data:
            found.append("head-diff %s %s" % (path, head_short))
    return found


def verify_repo(target, source, config, check_head=False):
    """Run all verify checks on target; return (exit_code, output_lines)."""
    if not os.path.isdir(os.path.join(target, ".git")):
        raise ExportError("not a git repository: %s" % target)
    spec = build_scan_spec(source, config)
    found = []
    found.extend(scan_history_structure(target, spec))
    found.extend(scan_commit_messages(target, spec))
    blobs, commit_count = collect_commit_blobs(target)
    for sha, data in read_objects_batch(target, sorted(blobs)):
        path, commit_short = blobs[sha]
        if path.lower().endswith(".png") or data.startswith(check.PNG_SIGNATURE):
            found.extend(scan_png(path, commit_short, data, spec))
        if is_binary(data):
            continue
        text = data.decode("utf-8", errors="replace")
        for rule_name, masked in scan_text_identifiers(text, spec):
            found.append("%s %s %s %s" % (rule_name, path, commit_short, masked))
        if path.lower().endswith(".json"):
            for match in GPS_JSON_FIELD.findall(text):
                found.append("gps %s %s %s" % (path, commit_short, mask_match(match)))
    if check_head:
        found.extend(scan_head_parity(target, source, spec))
    summary = "verify: %s (%d finding(s), %d blob(s), %d commit(s))" % (
        "clean" if not found else "FAILED", len(found), len(blobs), commit_count)
    return (0 if not found else 1), found + [summary]


def cmd_plan(args):
    """Print drop paths, strip blob ids, rule count, dropped-only commit count and non-baseline images."""
    config = load_config(args.config)
    rules = build_rules(args.source, config)
    total, dropped_only = count_dropped_only_commits(args.source, config["drop_paths"])
    images = list_non_baseline_images(args.source)
    print("drop paths (%d):" % len(config["drop_paths"]))
    for path in config["drop_paths"]:
        print("  %s" % path)
    print("strip blobs (%d):" % len(config["strip_blobs"]))
    for blob_id in config["strip_blobs"]:
        print("  %s" % blob_id)
    print("replacement rules: %d" % len(rules))
    print("total commits on main: %d" % total)
    print("dropped-only commits: %d" % dropped_only)
    print("images outside visual baselines (%d):" % len(images))
    for path, commit_short, _, size in images:
        print("  %s %s %d" % (path, commit_short, size))
    return 0


def cmd_export(args):
    """Clone source's main into a fresh directory, run git-filter-repo, remove origin, and verify with --source."""
    target = os.path.abspath(args.to)
    source = os.path.abspath(args.source)
    if os.path.exists(target) and (not os.path.isdir(target) or os.listdir(target)):
        raise ExportError("target directory exists and is non-empty: %s" % target)
    config = load_config(args.config)
    rules = build_rules(source, config)
    filter_repo = find_filter_repo()
    if filter_repo is None:
        raise ExportError("git-filter-repo not found (run make bootstrap)")
    if args.show_rules:
        for line in rules:
            print(line)
    os.makedirs(os.path.dirname(target), exist_ok=True)
    run_git(source, "clone", "--no-local", "--single-branch", "--branch", "main", source, target)
    with tempfile.TemporaryDirectory(prefix="autonomics-export-") as scratch:
        rules_path = os.path.join(scratch, "replacements.txt")
        with open(rules_path, "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(rules) + ("\n" if rules else ""))
        cmd = [filter_repo, "--replace-text", rules_path, "--replace-message", rules_path]
        if config["drop_paths"]:
            cmd.append("--invert-paths")
            for path in config["drop_paths"]:
                cmd.extend(["--path", path])
        if config["strip_blobs"]:
            strip_path = os.path.join(scratch, "strip-blobs.txt")
            with open(strip_path, "w", encoding="utf-8", newline="\n") as f:
                f.write("\n".join(config["strip_blobs"]) + "\n")
            cmd.extend(["--strip-blobs-with-ids", strip_path])
        proc = subprocess.run(cmd, cwd=target, capture_output=True, text=True)
        if proc.returncode != 0:
            raise ExportError("git-filter-repo failed (%s)" % (proc.stderr.strip() or proc.stdout.strip()))
    remotes = run_git(target, "remote").stdout.decode("utf-8", errors="replace").split()
    if "origin" in remotes:
        run_git(target, "remote", "remove", "origin")
    code, lines = verify_repo(target, source, config, check_head=True)
    for line in lines:
        print(line)
    return code


def cmd_verify(args):
    """Verify an exported repository clone against identifier rules, history rules and optional --source HEAD."""
    config = load_config(args.config)
    check_head = args.source is not None
    source = os.path.abspath(args.source) if args.source is not None else ROOT
    code, lines = verify_repo(os.path.abspath(args.dir), source, config, check_head=check_head)
    for line in lines:
        print(line)
    return code


def build_parser():
    """Return the argument parser for plan, export and verify."""
    parser = argparse.ArgumentParser(description="Export a filtered copy of Autonomics history.")
    sub = parser.add_subparsers(dest="command", required=True)

    p_plan = sub.add_parser("plan", help="Show drop paths, strip blobs, rule count and non-baseline images.")
    p_plan.add_argument("--source", default=ROOT, help="Source repository (default: this repo).")
    p_plan.add_argument("--config", default=DEFAULT_CONFIG, help="Path to public_export.yaml.")

    p_export = sub.add_parser("export", help="Clone main into DIR, run git-filter-repo and verify.")
    p_export.add_argument("--to", required=True, help="Empty or nonexistent target directory.")
    p_export.add_argument("--source", default=ROOT, help="Source repository (default: this repo).")
    p_export.add_argument("--config", default=DEFAULT_CONFIG, help="Path to public_export.yaml.")
    p_export.add_argument("--show-rules", action="store_true", help="Print the generated rule lines.")

    p_verify = sub.add_parser("verify", help="Verify an exported clone blob by blob.")
    p_verify.add_argument("dir", help="Repository clone to verify.")
    p_verify.add_argument("--source", default=None, help="Source repo for HEAD parity and input files.")
    p_verify.add_argument("--config", default=DEFAULT_CONFIG, help="Path to public_export.yaml.")
    return parser


def main(argv=None):
    """CLI entrypoint returning 0 clean, 1 findings, 2 usage/input error."""
    try:
        args = build_parser().parse_args(argv)
    except SystemExit as exc:
        return exc.code if isinstance(exc.code, int) else 2
    try:
        if args.command == "plan":
            return cmd_plan(args)
        if args.command == "export":
            return cmd_export(args)
        return cmd_verify(args)
    except ExportError as exc:
        print("error: %s" % exc, file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
