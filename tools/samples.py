"""Turn one day of the local archive into a scrubbed mini-archive under resources/samples/. See docs/infra/DATA.md.

Usage: samples.py [--from DIR] [--date YYYY-MM-DD] [--repo DIR]    (exit 0 written, 1 refused, 2 usage error)

Reads data/ (or --from) read-only and writes resources/samples/garmin/ in the archive layout: one payload per daily
endpoint of one day, every profile payload and two activity meta files, with names, places, GPS, birth date, ids,
serials and uuids replaced by placeholders (the rules live in check.py, which also fails make check on a sample that
still holds one). Each of the two activities also gets `<synthetic id>.zip` holding `<synthetic id>_ACTIVITY.fit`: the
FIT file scrubbed by the keep-list of fit.py (training fields byte for byte, every other field, every developer field
and every undocumented message set to its invalid value, the CRC written again), in a zip with fixed metadata. The
meta files get synthetic elevation (gain and loss 60.0, min, max and average elevation and max vertical speed null,
split elevation 0.0). An
activity whose FIT cannot be read or has developer fields is not selected. Output that fails the check, or that still
holds a replaced value (the real activity id, a serial in the FIT), is refused and nothing is written. Stdout carries
the day, the counts and the synthetic activity ids only, never a real value.
"""
import argparse
import json
import re
import shutil
import sys
import tempfile
import zipfile
import zlib
from collections import defaultdict
from pathlib import Path

import data_archive
import fit
from data_archive import RefusedError, UsageError

import check

ROOT = Path(__file__).resolve().parents[1]
DAILY = re.compile(r"garmin/metrics/([^/]+)/(\d{4}-\d{2}-\d{2})\.json")
TIME_WORDS = ("time", "date", "gmt", "local")
EPOCH_MS_DIGITS = 13
MAX_SYNTHETIC = 999
MIN_DIGITS = 5
RUN_DISTANCE = 5000
SHOWN = 10
SYNTHETIC_GAIN = 60.0
NULL_ELEVATION = ("minElevation", "maxElevation", "avgElevation", "maxVerticalSpeed")
GAIN_KEYS = ("elevationGain", "elevationLoss")
SPLIT_KEYS = ("totalAscent", "maxElevationGain", "averageElevationGain", "elevationLoss")
POOLS = {"id": "id", "serial": "id", "uuid": "uuid"}


def time_key(key):
    """True for a key that holds a time: its numbers are never ids."""
    return bool(key) and any(word in key.lower() for word in TIME_WORDS)


def epoch_like(text):
    """True for a 13-digit run, an epoch in milliseconds (a sleep record id is one)."""
    return len(text) == EPOCH_MS_DIGITS


def load_json(path):
    """A parsed JSON source file; UsageError when it cannot be read."""
    try:
        return json.loads(Path(path).read_text(encoding="utf-8"))
    except (OSError, ValueError) as exc:
        raise UsageError("cannot read %s as JSON: %s" % (Path(path).name, exc.__class__.__name__)) from exc


# ---------------------------------------------------------------- selection


def pick_day(files, date):
    """The day to sample: DATE when every endpoint holds it, else the newest day every endpoint holds."""
    have = defaultdict(set)
    for rel, kind in files.items():
        match = DAILY.fullmatch(rel) if kind == "daily" else None
        if match:
            have[match.group(2)].add(match.group(1))
    endpoints = set().union(*have.values()) if have else set()
    complete = sorted(day for day, found in have.items() if found == endpoints)
    if date and date not in complete:
        raise UsageError("DATE %s is missing from at least one endpoint folder" % date)
    if not complete:
        raise UsageError("no day has a payload in every endpoint folder")
    return date or complete[-1]


def sample_fit(source, activity_id):
    """The FIT bytes of an activity zip that holds one .fit and no .gpx, which fit.py reads without developer fields."""
    path = Path(source, "garmin", "activities", "%s.zip" % activity_id)
    try:
        with zipfile.ZipFile(path) as archive:
            names = archive.namelist()
            if len(names) != 1 or not names[0].endswith(".fit"):
                return None
            data = archive.read(names[0])
        return None if fit.has_developer(data) else data
    except (OSError, zipfile.BadZipFile, zlib.error, EOFError, NotImplementedError, RuntimeError, fit.FitError):
        return None


def qualifies(meta, type_key):
    """True for a long run with power or a strength session with exercise sets."""
    if (meta.get("activityType") or {}).get("typeKey") != type_key:
        return False
    if type_key == "running":
        return bool(meta.get("avgPower")) and (meta.get("distance") or 0) >= RUN_DISTANCE
    return bool(meta.get("summarizedExerciseSets"))


def pick_activities(source, files, day):
    """[(activity id, meta)] of the newest qualifying running and strength_training activity on or before day."""
    found = []
    for rel in (r for r, kind in files.items() if kind == "meta"):
        meta = load_json(Path(source, rel))
        start = str(meta.get("startTimeLocal") or "")
        if start[:10] <= day:
            found.append((start, int(Path(rel).name.split("_")[0]), meta))
    chosen = []
    for type_key in ("running", "strength_training"):
        hits = [(s, i, m) for s, i, m in sorted(found, key=lambda x: x[:2], reverse=True)
                if qualifies(m, type_key) and sample_fit(source, i)]
        if not hits:
            raise UsageError("no %s activity with a readable .fit zip on or before %s" % (type_key, day))
        chosen.append((str(hits[0][1]), hits[0][2]))
    return chosen


def synthetic_elevation(meta):
    """A copy of an activity meta with every elevation value replaced by a fixed synthetic one (existing keys only)."""
    out = dict(meta)
    for key in GAIN_KEYS:
        if key in out:
            out[key] = SYNTHETIC_GAIN
    for key in NULL_ELEVATION:
        if key in out:
            out[key] = None
    if isinstance(out.get("splitSummaries"), list):
        out["splitSummaries"] = [
            {k: (0.0 if k in SPLIT_KEYS else v) for k, v in split.items()} if isinstance(split, dict) else split
            for split in out["splitSummaries"]]
    return out


def select(source, date):
    """(day, {relative path: parsed payload}, [(activity id, type)], {activity id: FIT bytes}) of what to sample."""
    files, _ = data_archive.scan(source)
    day = pick_day(files, date)
    chosen = {}
    for rel, kind in files.items():
        match = DAILY.fullmatch(rel)
        if kind == "profile" or (match and match.group(2) == day):
            chosen[rel] = load_json(Path(source, rel))
    activities = pick_activities(source, files, day)
    for activity_id, meta in activities:
        chosen["garmin/activities/%s_meta.json" % activity_id] = synthetic_elevation(meta)
    fits = {activity_id: sample_fit(source, activity_id) for activity_id, _ in activities}
    return day, chosen, [(i, m["activityType"]["typeKey"]) for i, m in activities], fits


# ---------------------------------------------------------------- real values


def collect(node, key, found):
    """Add the real ids and uuids under a node to found (a dict of sets); key is the nearest object key."""
    if isinstance(node, list):
        for item in node:
            collect(item, key, found)
    elif isinstance(node, dict):
        for name, value in node.items():
            if check.BIG_NUMBER.fullmatch(name):
                found["id"].add(name)
            collect(value, name, found)
    else:
        cls = check.key_class(key) if key else None
        if cls in POOLS and not check.value_ok(cls, node) and node is not None:
            found[POOLS[cls]].add(str(node))


def synthetic_ids(real):
    """{real id: synthetic id}: 9, zeros, an index (from the sorted values of that digit count), the same length."""
    by_length = defaultdict(list)
    for value in sorted(real):
        by_length[len(value)].append(value)
    mapping = {}
    for length, values in by_length.items():
        if length < MIN_DIGITS or len(values) > MAX_SYNTHETIC:
            raise RefusedError("cannot make synthetic ids of %d digits for %d values" % (length, len(values)))
        mapping.update({value: "9" + str(index).rjust(length - 1, "0") for index, value in enumerate(values, 1)})
    return mapping


def synthetic_uuids(real):
    """{real uuid: placeholder uuid}, numbered in sorted order."""
    return {value: "00000000-0000-4000-8000-%012d" % index for index, value in enumerate(sorted(real), 1)}


# ---------------------------------------------------------------- scrub


class Scrubber:
    """Rewrites a parsed payload: placeholders for every sensitive key, synthetic ids everywhere else."""

    def __init__(self, ids, uuids, rules):
        """The synthetic id and uuid maps and the redact rules [(pattern, replacement)]."""
        self.ids = ids
        self.uuids = uuids
        self.rules = rules

    def redact(self, text):
        """The text with every redact rule applied."""
        for pattern, replacement in self.rules:
            text = pattern.sub(replacement, text)
        return text

    def swap(self, text):
        """The synthetic id of a real id, unless the digits are an epoch or not an id."""
        return text if epoch_like(text) else self.ids.get(text, text)

    def run(self, match):
        """The replacement of one digit run of a string."""
        return self.swap(match.group())

    def scrub(self, node, key=None):
        """The scrubbed copy of a node; key is the nearest object key (it names the class of every scalar)."""
        if isinstance(node, list):
            return [self.scrub(item, key) for item in node]
        if isinstance(node, dict):
            return {self.scrub_key(name): self.scrub(value, name) for name, value in node.items()}
        cls = check.key_class(key) if key else None
        if cls and not check.value_ok(cls, node):
            return self.replace(cls, key, node)
        return self.sweep(node, key)

    def scrub_key(self, name):
        """An object key: a digit-only id key becomes its synthetic id, others get the redact rules."""
        return self.ids[name] if check.BIG_NUMBER.fullmatch(name) else self.redact(name)

    def sweep(self, value, key):
        """A scalar left by its key: redact rules on text, a real id anywhere in it replaced (never under time)."""
        if isinstance(value, str):
            value = self.redact(value)
            return value if time_key(key) else check.BIG_NUMBER.sub(self.run, value)
        if isinstance(value, int) and not isinstance(value, bool) and not time_key(key):
            return int(self.swap(str(value)))
        return value

    def replace(self, cls, key, value):
        """The placeholder of a scalar under a sensitive key."""
        if cls == "name":
            return "%s %s" % (check.SAMPLE_NAME, key)
        if cls == "birth":
            return check.SAMPLE_BIRTH
        if cls == "uuid":
            return self.uuids.get(value)
        if cls in ("id", "serial"):
            synthetic = self.ids[str(value)]
            return int(synthetic) if isinstance(value, int) else synthetic
        return None


def leaks(node, key, secrets):
    """The classes (id, uuid) of replaced real values still present in a scrubbed node."""
    found = set()
    if isinstance(node, list):
        for item in node:
            found |= leaks(item, key, secrets)
    elif isinstance(node, dict):
        for name, value in node.items():
            found |= text_leaks(name, secrets) | leaks(value, name, secrets)
    elif not time_key(key) and node is not None:
        found |= text_leaks(str(node), secrets)
    return found


def text_leaks(text, secrets):
    """The classes whose real values occur in a text (an epoch-sized digit string is never an id)."""
    if epoch_like(text) and text.isdigit():
        return set()
    return {cls for cls, pattern in secrets.items() if pattern.search(text)}


def secret_patterns(real):
    """{class: compiled alternation of the real values} for the classes that have any."""
    return {cls: re.compile("|".join(re.escape(v) for v in sorted(values))) for cls, values in real.items() if values}


# ---------------------------------------------------------------- write


def canonical(payload):
    """The file text: 4-space indent, source key order, LF, one trailing newline."""
    return json.dumps(payload, indent=4, ensure_ascii=False) + "\n"


def output_path(rel, scrubber):
    """The relative path of a sample: a real activity id in the name becomes its synthetic id."""
    return check.BIG_NUMBER.sub(scrubber.run, rel)


def fit_leaks(activity_id, data, clean, packed):
    """The classes (id, serial, field, unreadable) of real values still present in a scrubbed FIT and its zip."""
    found = set()
    if activity_id.encode() in clean or activity_id.encode() in packed:
        found.add("id")
    if any(secret in clean for secret in fit.secrets(data)):
        found.add("serial")
    try:
        if fit.unclean(clean):
            found.add("field")
    except fit.FitError:
        found.add("unreadable")
    return found


def stage_fit(staged, activity_id, data, scrubber):
    """Write the scrubbed zip of an activity under the staged folder; RefusedError when a real value is still in it."""
    clean = fit.scrub(data)
    synthetic = scrubber.ids[activity_id]
    packed = fit.fit_zip("%s_ACTIVITY.fit" % synthetic, clean)
    found = fit_leaks(activity_id, data, clean, packed)
    target = Path(staged, "garmin", "activities", "%s.zip" % synthetic)
    if found:
        raise RefusedError("a replaced real value is still in %s (%s); nothing written" %
                           (target.name, ", ".join(sorted(found))))
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(packed)


def refuse_unclean(staged, rules):
    """RefusedError naming file, JSON path and rule (never a value) when the staged files break a rule."""
    problems = check.sample_findings(staged, rules)
    if problems:
        listed = "; ".join("%s %s %s" % p for p in problems[:SHOWN])
        raise RefusedError("the scrubbed output fails the samples check (%d findings, nothing written): %s" %
                           (len(problems), listed))


def generate(source, out, date, rules):
    """Write the scrubbed mini-archive to out/garmin/ and return the stdout lines."""
    day, chosen, activities, fits = select(source, date)
    real = {"id": set(), "uuid": set()}
    for rel, payload in chosen.items():
        collect(payload, None, real)
        real["id"].update(check.BIG_NUMBER.findall(rel))
    scrubber = Scrubber(synthetic_ids(real["id"]), synthetic_uuids(real["uuid"]), rules)
    secrets = secret_patterns(real)
    with tempfile.TemporaryDirectory(prefix="autonomics-samples-") as staged:
        for rel, payload in chosen.items():
            clean = scrubber.scrub(payload)
            found = leaks(clean, None, secrets)
            if found:
                raise RefusedError("a replaced real value is still in %s (%s); nothing written" %
                                   (output_path(rel, scrubber), ", ".join(sorted(found))))
            target = Path(staged, output_path(rel, scrubber))
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text(canonical(clean), encoding="utf-8", newline="\n")
        for activity_id, data in fits.items():
            stage_fit(staged, activity_id, data, scrubber)
        refuse_unclean(staged, rules)
        destination = Path(out, "garmin")
        if destination.exists():
            shutil.rmtree(destination)
        shutil.copytree(Path(staged, "garmin"), destination)
    return report(day, chosen, activities, scrubber)


def report(day, chosen, activities, scrubber):
    """The stdout lines: the day, a count per kind and the synthetic activity ids with their type."""
    kinds = [data_archive.classify(rel) for rel in chosen]
    lines = ["sample day %s" % day]
    kinds += ["zip"] * len(activities)
    for kind, label in (("daily", "daily payloads"), ("profile", "profiles"), ("meta", "activity meta"),
                        ("zip", "activity zips")):
        lines.append("  %-28s %7d" % (label, kinds.count(kind)))
    return lines + ["activity %s %s" % (scrubber.ids[activity_id], type_key) for activity_id, type_key in activities]


def build_parser():
    """The command line parser."""
    parser = argparse.ArgumentParser(prog="samples.py", description=__doc__.splitlines()[0])
    parser.add_argument("--from", dest="source", help="archive folder to read (default: data/ of the repository)")
    parser.add_argument("--date", help="the day to sample (default: the newest day every endpoint holds)")
    parser.add_argument("--repo", default=str(ROOT), help="repository root (output, redact.json, default data/)")
    return parser


def main(argv=None):
    """Entry point: write resources/samples/ and map errors to exit codes."""
    args = build_parser().parse_args(argv)
    repo = Path(args.repo)
    try:
        source = data_archive.require_dir(args.source or str(repo / "data"), "FROM",
                                          "run make data-import or pass FROM=")
        lines = generate(source, repo / "resources" / "samples", args.date, check.redact_rules(str(repo)))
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
