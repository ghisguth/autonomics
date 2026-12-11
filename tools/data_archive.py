"""Copy the POC archive's raw source files into data/ (import) and back (export). See docs/infra/DATA.md.

Usage: data_archive.py import --from DIR [--force] [--dry-run] [--data DIR]
       data_archive.py export --to DIR [--force] [--dry-run] [--data DIR]    (exit 0 ok, 1 refused, 2 usage error)

Only source files are copied: daily payloads, profile payloads, activity meta and zips, FitIndex CSVs. Derived files,
garmin/tokens/ and everything else are never read or written. Nothing is ever deleted. Import records the sha256 of
every file it copied in data/.import-manifest.json; export refuses a destination file that changed since (FORCE
overrides) and a destination repository with uncommitted changes under the directory. Output is counts per kind only.
"""
import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MANIFEST = ".import-manifest.json"
PATTERNS = (
    ("daily", re.compile(r"garmin/metrics/[^/]+/\d{4}-\d{2}-\d{2}\.json")),
    ("profile", re.compile(r"garmin/metrics/[^/]+\.json")),
    ("meta", re.compile(r"garmin/activities/\d+_meta\.json")),
    ("zip", re.compile(r"garmin/activities/\d+\.zip")),
    ("fitindex", re.compile(r"fitindex/[^/]+\.csv")),
)
LABELS = (("daily", "daily payloads"), ("profile", "profiles"), ("meta", "activity meta"), ("zip", "activity zips"),
          ("fitindex", "FitIndex CSVs"), ("skipped", "skipped (derived or other)"))
MAX_LISTED = 20


class RefusedError(Exception):
    """A safety rule refused the run (exit 1)."""


class UsageError(Exception):
    """The command line or a directory is wrong (exit 2)."""


def classify(rel):
    """The kind of a relative posix path, or None when it is not a source file."""
    for kind, pattern in PATTERNS:
        if pattern.fullmatch(rel):
            return kind
    return None


def scan(root):
    """(source files as {relative path: kind}, count of other files) under root; symlinks are never followed."""
    files, skipped = {}, 0
    for directory, _, names in os.walk(root):
        for name in names:
            path = Path(directory, name)
            kind = None if path.is_symlink() else classify(path.relative_to(root).as_posix())
            if kind:
                files[path.relative_to(root).as_posix()] = kind
            else:
                skipped += 1
    return files, skipped


def has_content(root):
    """True when root holds any file other than .DS_Store."""
    return any(name != ".DS_Store" for _, _, names in os.walk(root) for name in names)


def sha256(path):
    """The hex sha256 of a file."""
    digest = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


def same_json(left, right):
    """True when two parsed JSON values are equal and of the same types (true is not 1, 1 is not 1.0)."""
    if type(left) is not type(right):
        return False
    if isinstance(left, dict):
        return left.keys() == right.keys() and all(same_json(left[key], right[key]) for key in left)
    if isinstance(left, list):
        return len(left) == len(right) and all(same_json(a, b) for a, b in zip(left, right, strict=True))
    return left == right


def same_content(left, right):
    """True when two files are byte-equal, or both are .json with equal parsed content."""
    if left.stat().st_size == right.stat().st_size and sha256(left) == sha256(right):
        return True
    if left.suffix != ".json":
        return False
    try:
        return same_json(json.loads(left.read_bytes()), json.loads(right.read_bytes()))
    except ValueError:
        return False


def copy_file(source, target):
    """Copy a file (mtime kept) through a temp file and an atomic rename."""
    target.parent.mkdir(parents=True, exist_ok=True)
    temp = target.with_name("." + target.name + ".tmp")
    shutil.copy2(source, temp)
    os.replace(temp, target)


def load_manifest(data):
    """The manifest of data/ as {relative path: sha256}; empty when there is none."""
    path = data / MANIFEST
    if not path.exists():
        return {}
    try:
        manifest = json.loads(path.read_text(encoding="utf-8"))
    except ValueError as exc:
        raise UsageError("%s is not valid JSON (delete it to start over): %s" % (path, exc)) from exc
    if not isinstance(manifest, dict):
        raise UsageError("%s is not a JSON object (delete it to start over)" % path)
    return manifest


def save_manifest(data, manifest):
    """Write the manifest of data/ atomically."""
    path = data / MANIFEST
    temp = path.with_name(path.name + ".tmp")
    temp.write_text(json.dumps(manifest, indent=1, sort_keys=True) + "\n", encoding="utf-8")
    os.replace(temp, path)


def require_dir(value, flag, hint):
    """The directory named by a flag value; UsageError when it is missing or not a directory."""
    if not value:
        raise UsageError("%s is missing (%s)" % (flag, hint))
    path = Path(value)
    if not path.is_dir():
        raise UsageError("%s is not a directory: %s (%s)" % (flag, value, hint))
    return path


def table(title, counts, extra_column=None):
    """Lines of the per-kind counts; extra_column is a Counter shown next to them."""
    lines = [title]
    for kind, label in LABELS:
        line = "  %-28s %7d" % (label, counts[kind])
        if extra_column is not None and kind != "skipped":
            line += "  %7d" % extra_column[kind]
        lines.append(line)
    return lines


def import_archive(source, data, force, dry_run):
    """Copy the source files of the archive into data/; returns the output lines."""
    files, skipped = scan(source)
    if has_content(data) and not force:
        raise UsageError("data/ is not empty (pass FORCE=1 to overwrite)")
    counts = Counter(files.values())
    counts["skipped"] = skipped
    lines = table("data-import%s: %d source files" % (" (dry run, nothing written)" if dry_run else "", len(files)),
                  counts)
    if force:
        existing = scan(data)[0]
        lines.append("  in data/ but not in source: %d (kept, nothing is deleted)" % len(set(existing) - set(files)))
    if not dry_run:
        data.mkdir(parents=True, exist_ok=True)
        manifest = load_manifest(data) if force else {}
        for rel in sorted(files):
            copy_file(source / rel, data / rel)
            manifest[rel] = sha256(data / rel)
        save_manifest(data, manifest)
    return lines


def require_clean(dest):
    """Refuse when git shows changes under dest; UsageError when dest is not in a git repository."""
    run = subprocess.run(["git", "-C", str(dest), "status", "--porcelain", "--", "."], capture_output=True, text=True,
                         check=False)
    if run.returncode != 0:
        raise UsageError("%s is not in a git repository (the export must be reviewable with git)" % dest)
    if run.stdout.strip():
        raise RefusedError("the destination has uncommitted changes (%d paths; commit or stash them in its git "
                           "repository first)" % len(run.stdout.splitlines()))


def display(rel):
    """A relative path fit to print: FitIndex file names carry a real name and are withheld."""
    return "fitindex/(name withheld)" if rel.startswith("fitindex/") else rel


def plan_export(data, dest, files, manifest):
    """(files to copy, unchanged files, conflicting files) of an export."""
    copy, unchanged, conflicts = [], [], []
    for rel in sorted(files):
        target = dest / rel
        if not target.exists() and not target.is_symlink():
            copy.append(rel)
        elif target.is_symlink():
            conflicts.append(rel)
        elif same_content(data / rel, target):
            unchanged.append(rel)
        elif rel in manifest and sha256(target) == manifest[rel]:
            copy.append(rel)
        else:
            conflicts.append(rel)
    return copy, unchanged, conflicts


def refuse_conflicts(conflicts):
    """Raise the refusal that lists the conflicting files (capped)."""
    listed = [display(rel) for rel in conflicts[:MAX_LISTED]]
    if len(conflicts) > MAX_LISTED:
        listed.append("... and %d more" % (len(conflicts) - MAX_LISTED))
    raise RefusedError("%d destination files changed since import or are unknown to the manifest (FORCE=1 "
                       "overwrites them):\n  %s" % (len(conflicts), "\n  ".join(listed)))


def export_archive(data, dest, force, dry_run):
    """Copy the source files of data/ into the destination archive; returns the output lines."""
    files, skipped = scan(data)
    manifest = load_manifest(data)
    require_clean(dest)
    copy, unchanged, conflicts = plan_export(data, dest, files, manifest)
    if conflicts and not force:
        refuse_conflicts(conflicts)
    copy += conflicts
    copied = Counter(files[rel] for rel in copy)
    same = Counter(files[rel] for rel in unchanged)
    counts = Counter(files.values())
    counts["skipped"] = skipped
    lines = table("data-export%s: %d source files (columns: found, copied)" % (
        " (dry run, nothing written)" if dry_run else "", len(files)), counts, copied)
    lines.append("  unchanged (identical or equal JSON): %d" % sum(same.values()))
    if not dry_run:
        for rel in copy:
            copy_file(data / rel, dest / rel)
            manifest[rel] = sha256(dest / rel)
        manifest.update({rel: sha256(dest / rel) for rel in unchanged})
        save_manifest(data, manifest)
    return lines


def build_parser():
    """The command line."""
    parser = argparse.ArgumentParser(prog="data_archive.py", description=__doc__.split("\n\n")[0])
    sub = parser.add_subparsers(dest="command", required=True)
    for name, flag in (("import", "--from"), ("export", "--to")):
        cmd = sub.add_parser(name)
        cmd.add_argument(flag, dest="other", help="the POC archive directory")
        cmd.add_argument("--data", default=str(ROOT / "data"), help="the local data directory (default: data/)")
        cmd.add_argument("--force", action="store_true")
        cmd.add_argument("--dry-run", action="store_true")
    return parser


def main(argv=None):
    """Entry point: run import or export and map errors to exit codes."""
    args = build_parser().parse_args(argv)
    try:
        if args.command == "import":
            source = require_dir(args.other, "FROM", "pass FROM=<archive dir> or POC_DIR=<POC checkout>")
            data = Path(args.data)
            lines = import_archive(source, data, args.force, args.dry_run)
        else:
            dest = require_dir(args.other, "TO", "pass TO=<archive dir> or POC_DIR=<POC checkout>")
            data = require_dir(args.data, "--data", "run make data-import first")
            lines = export_archive(data, dest, args.force, args.dry_run)
    except RefusedError as exc:
        sys.stderr.write("refused: %s\n" % exc)
        return 1
    except (UsageError, OSError) as exc:
        sys.stderr.write("error: %s\n" % exc)
        return 2
    sys.stdout.write("\n".join(lines) + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
