"""Tests for tools/check.py: every check has a red proof (the violation seeded, the check fails) and a clean case."""
import contextlib
import io
import json
import os
import re
import shutil
import struct
import subprocess
import tempfile
import unittest
import zipfile
import zlib
from unittest import mock

from fitdata import SERIAL, invented

from helpers import GIT_ENV, ROOT, TOOLS, RepoCase, check, fit, sh

PYTHON = os.path.join(ROOT, ".venv", "bin", "python")
RUFF = os.path.join(ROOT, ".venv", "bin", "ruff")
NOQA = "# no" + "qa"
ALLOW = "# arg-" + "allow"
HOME = "/" + "Users/" + "alice/"
MAIL = "alice" + "@" + "corp.com"
REAL_ID = "12345" + "67890"
REAL_NAME = "Ali" + "ce Smith"


def names(findings, level="FAIL"):
    """The check names of the findings at a level."""
    return [f[0] for f in findings if f[1] == level]


class CtxCase(RepoCase):
    """A RepoCase with a Ctx over the working tree against the root commit."""

    def ctx(self):
        """A fresh Ctx (added lines collected now)."""
        return check.Ctx(self.repo, self.base, ruff=RUFF, python=PYTHON)


class SubjectTest(unittest.TestCase):
    def test_area_task_and_batch_subjects_pass(self):
        for subject in ("tools: add the gate", "task(M1.4): started", "task(M1.7,M1.8): done", "batch(B001): opened",
                        "task(M3): exit changed"):
            self.assertTrue(check.SUBJECT.match(subject), subject)

    def test_unknown_area_and_bad_ids_fail(self):
        for subject in ("feature: x", "Tools: x", "task(1.4): x", "batch(B1): x", "tools:x", "fixup! tools: x",
                        "task(M3,M1.2): x", "task(M): x"):
            self.assertFalse(check.SUBJECT.match(subject), subject)


class CommitSubjectHookTest(CtxCase):
    """The versioned commit-msg hook refuses a subject outside AREAS at commit time (DECISIONS 78): a temp repo points
    core.hooksPath at this checkout's tools/hooks (never this repo's config) and symlinks .venv like a lane does."""

    def setUp(self):
        """The repo with the hook on and the checkout's venv linked (the hook runs its python)."""
        super().setUp()
        sh(self.repo, "config", "core.hooksPath", os.path.join(TOOLS, "hooks"))
        os.symlink(os.path.join(ROOT, ".venv"), os.path.join(self.repo, ".venv"))

    def refuses(self, message):
        """A commit the hook must refuse: git exits non-zero and HEAD does not move."""
        head = self.head()
        with self.assertRaises(subprocess.CalledProcessError):
            sh(self.repo, "commit", "-q", "--allow-empty", "-m", message)
        self.assertEqual(self.head(), head)

    def test_subjects_outside_areas_are_refused(self):
        for subject in ("test: x", "client: x"):
            self.refuses(subject)

    # passes-at-base: the registry subjects the hook must keep accepting (no-regression next to the refusals)
    def test_registry_subjects_are_accepted(self):
        subjects = ("tests: x", "task(M1.2): x", "batch(B001): x")
        for subject in subjects:
            sh(self.repo, "commit", "-q", "--allow-empty", "-m", subject)
        log = sh(self.repo, "log", "--format=%s", self.base + "..HEAD")
        self.assertEqual(log.splitlines(), list(subjects)[::-1])  # git log lists newest first

    def test_bootstrap_sets_the_hook_path(self):
        """The dry run of make bootstrap prints the recipe that enables the hook (DECISIONS 78); -n never executes."""
        out = subprocess.run(["make", "-n", "-C", ROOT, "bootstrap"], capture_output=True, text=True)
        self.assertIn("git config core.hooksPath tools/hooks", out.stdout)

    def test_subject_command_reads_a_message_file(self):
        self.write("good.msg", "tests: the hook\n# a comment line\n")
        self.write("bad.msg", "test: x\n")
        good = subprocess.run([PYTHON, os.path.join(TOOLS, "check.py"), "subject",
                               os.path.join(self.repo, "good.msg")], capture_output=True, text=True)
        bad = subprocess.run([PYTHON, os.path.join(TOOLS, "check.py"), "subject",
                              os.path.join(self.repo, "bad.msg")], capture_output=True, text=True)
        self.assertEqual(good.returncode, 0, good.stderr)
        self.assertEqual(bad.returncode, 1, bad.stderr)


class HistoryTest(CtxCase):
    def test_good_subjects_pass(self):
        self.write("a.txt", "a\n")
        self.commit("docs: a")
        self.assertEqual(check.check_history(self.ctx()), [])

    def test_bad_subject_fails(self):
        self.write("a.txt", "a\n")
        self.commit("Add a")
        self.assertEqual(names(check.check_history(self.ctx())), ["history"])

    def test_base_not_an_ancestor_fails(self):
        self.write("a.txt", "a\n")
        self.commit("docs: a")
        ctx = self.ctx()
        self.write("b.txt", "b\n")
        other = self.commit("docs: b")
        subprocess.run(["git", "reset", "-q", "--hard", "HEAD~1"], cwd=self.repo, check=True)
        ctx.base = other
        self.assertIn("rewritten", check.check_history(ctx)[0][4])


class MarkdownTest(CtxCase):
    def test_clean_lines_pass(self):
        self.write("doc.md", "# Title\nshort `code` line\n```\n" + "x" * 200 + "\n```\n| " + "y" * 200 + " |\n")
        self.assertEqual(check.check_markdown(self.ctx()), [])

    def test_wide_trailing_split_span_and_reference_fail(self):
        self.write("doc.md", "w" * 121 + "\ntrailing \nsplit `span\nsee [x][missing]\n")
        found = check.check_markdown(self.ctx())
        self.assertEqual([f[3] for f in found], [1, 2, 3, 4])

    def test_only_added_lines_are_judged(self):
        self.write("doc.md", "w" * 130 + "\n")
        self.commit("docs: old debt")
        ctx = check.Ctx(self.repo, self.head(), ruff=RUFF, python=PYTHON)
        self.write("doc.md", "w" * 130 + "\nnew line\n")
        self.assertEqual(check.check_markdown(ctx), [])

    def test_verbatim_documents_are_exempt(self):
        self.write("docs/ideas/blueprint.md", "w" * 300 + "\n")
        self.assertEqual(check.check_markdown(self.ctx()), [])


class InertScopeTest(CtxCase):
    def test_workflow_files_are_outside_a_tasks_gate(self):
        self.write("docs/features/briefs/M1.2.md", "w" * 200 + " " + HOME + "\n")
        self.commit("task(M1.2): brief")
        self.write("docs/features/runs/M1.1/falsifier.md", "split `span\n")
        self.write("docs/a.md", "w" * 130 + "\n")
        ctx = self.ctx()
        self.assertEqual(sorted(ctx.added), ["docs/a.md"])
        self.assertEqual(names(check.check_markdown(ctx)), ["markdown"])
        self.assertEqual(check.check_content(ctx), [])


class WaiverTest(CtxCase):
    def test_noqa_with_codes_and_reason_passes(self):
        self.write("tools/a.py", "import os  %s: F401 kept for the re-export\n" % NOQA)
        self.assertEqual(check.check_noqa(self.ctx()), [])

    def test_bare_and_reasonless_noqa_fail(self):
        self.write("tools/a.py", "import os  %s\nimport re  %s: F401\n" % (NOQA, NOQA))
        self.assertEqual(len(check.check_noqa(self.ctx())), 2)

    def test_allow_rules(self):
        self.write("tools/a.py", "x = 1  %s: dup-func needed twice\ny = 2  %s: markdown why\nz = 3  %s: C901\n" %
                   (ALLOW, ALLOW, ALLOW))
        found = check.check_allow(self.ctx())
        self.assertEqual([f[3] for f in found], [2, 3])


class AstTest(CtxCase):
    def test_alias_fails_and_plain_constant_passes(self):
        self.write("tools/a.py", "import os\n\n\ndef f():\n    return 1\n\n\nG = f\nH = 3\n")
        found = check.check_alias(self.ctx())
        self.assertEqual([(f[0], f[3]) for f in found], [("alias", 8)])

    def test_test_only_and_unused_names_fail(self):
        self.write("tools/a.py", "def used():\n    return 1\n\n\ndef tested():\n    return 2\n\n\ndef dead():\n"
                                 "    return 3\n\n\nX = used()\n")
        self.write("tools/tests/test_a.py", "from a import tested\n")
        found = check.check_test_only(self.ctx())
        self.assertEqual(sorted(f[4].split()[0] for f in found), ["dead", "tested"])

    def test_dup_func_fails_and_waiver_passes(self):
        body = "    a = x + 1\n    b = a * 2\n    c = b - 3\n    d = c // 4\n    return d\n"
        self.write("tools/a.py", "def one(x):\n" + body + "\n\ndef two(y):\n" + body.replace("x", "y") + "\n")
        self.assertEqual(names(check.check_dup_func(self.ctx())), ["dup-func"])
        self.write("tools/a.py", "def one(x):\n" + body + "\n\ndef two(y):  %s: dup-func kept apart on purpose\n" %
                   ALLOW + body.replace("x", "y") + "\n")
        self.assertEqual(check.check_dup_func(self.ctx()), [])

    def test_getattr_default_fails(self):
        self.write("tools/a.py", "def f(o):\n    return getattr(o, 'name', None)\n\n\ndef g(o, n):\n"
                                 "    return getattr(o, n, None)\n")
        found = check.check_getattr_default(self.ctx())
        self.assertEqual([f[3] for f in found], [2])


class RuffTest(CtxCase):
    def test_strict_rule_on_added_line_fails(self):
        self.write("tools/a.py", "import os\n")
        self.assertEqual(names(check.check_ruff_strict(self.ctx())), ["ruff-strict"])

    def test_clean_file_passes(self):
        self.write("tools/a.py", '"""Doc."""\n\n\ndef f():\n    """Doc."""\n    return 1\n')
        self.assertEqual(check.check_ruff_strict(self.ctx()), [])


class ContentTest(CtxCase):
    def test_home_path_and_mail_fail(self):
        self.write("notes.txt", "see %s\nmail %s\n" % (HOME + "x", MAIL))
        self.assertEqual(sorted(names(check.check_content(self.ctx()))), ["email", "paths"])

    def test_placeholders_and_cluster_dsn_pass(self):
        self.write("notes.txt", "~/x /" + "Users/you/x dev@example.com postgres://u:p" + "@" +
                   "postgres.ns.svc.cluster.local:5432/db\n")
        self.assertEqual(check.check_content(self.ctx()), [])

    def test_redaction_rule_fails_without_printing_the_text(self):
        self.write("resources/redact.json", '[["Secret[ ]Place", "a town"]]')
        self.write("notes.txt", "we met in Secret Place\n")
        found = [f for f in check.check_content(self.ctx()) if f[0] == "redact"]
        self.assertEqual(len(found), 1)
        self.assertNotIn("Secret", found[0][4])


def png(*chunks):
    """A PNG byte string with an IHDR and the given (type, body) chunks."""
    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + b"\0\0\0\0"
    ihdr = chunk(b"IHDR", struct.pack(">IIBBBBB", 1, 1, 8, 0, 0, 0, 0))
    return check.PNG_SIGNATURE + ihdr + b"".join(chunk(k, b) for k, b in chunks) + chunk(b"IEND", b"")


class ImagesTest(CtxCase):
    SHOT = "docs/features/runs/M1.1/throttle.png"

    def put(self, path, data):
        """Write a binary file in the repository."""
        full = os.path.join(self.repo, path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, "wb") as f:
            f.write(data)

    def test_a_clean_png_with_real_metrics_passes(self):
        self.put(self.SHOT, png((b"tEXt", b"Software\0screenshot"), (b"IDAT", b"VO2 max 52")))
        self.assertEqual(check.check_images(self.ctx()), [])

    def test_mail_in_a_text_chunk_fails_even_in_the_workflow_folders(self):
        self.put(self.SHOT, png((b"tEXt", b"Author\0" + MAIL.encode())))
        self.assertEqual([(f[0], f[2]) for f in check.check_images(self.ctx())], [("images", self.SHOT)])

    def test_compressed_and_international_chunks_are_read(self):
        z = b"Comment\0\0" + zlib.compress(HOME.encode())
        i = b"XML:com.adobe.xmp\0\1\0\0\0" + zlib.compress(MAIL.encode())
        self.put("docs/a.png", png((b"zTXt", z)))
        self.put("docs/b.png", png((b"iTXt", i)))
        self.assertEqual(sorted(f[2] for f in check.check_images(self.ctx())), ["docs/a.png", "docs/b.png"])

    def test_a_redact_rule_in_the_file_name_fails(self):
        self.write("resources/redact.json", '[["ali[c]e", "the owner"]]')
        self.put("docs/alice-sleep.png", png())
        found = check.check_images(self.ctx())
        self.assertEqual(len(found), 1)
        self.assertIn("file name", found[0][4])

    def test_exif_and_other_formats_fail(self):
        self.put("docs/a.png", png((b"eXIf", b"MM\0*")))
        self.put("docs/b.jpg", b"\xff\xd8\xff")
        self.put("docs/c.png", b"not a png")
        messages = sorted(f[2] + ": " + f[4] for f in check.check_images(self.ctx()))
        self.assertEqual([m.split(":")[0] for m in messages], ["docs/a.png", "docs/b.jpg", "docs/c.png"])
        self.assertIn("Exif", messages[0])

    def test_visual_baselines_are_left_to_their_own_check(self):
        self.put(check.BASELINES + "x.png", b"not a png")
        self.assertEqual(check.check_images(self.ctx()), [])

    def test_make_check_runs_it(self):
        self.assertIn((("images",), check.check_images), [(n, f) for n, f, _ in check.QUICK_CHECKS])

    def test_an_image_no_falsifier_round_names_fails(self):
        self.put(self.SHOT, png())
        found = check.unnamed_image_findings(self.repo, self.base, "## Round 1\nI opened other.png")
        self.assertEqual([f[2] for f in found], [self.SHOT])
        self.assertEqual(check.unnamed_image_findings(self.repo, self.base, "I opened throttle.png: no name"), [])


class SamplesTest(CtxCase):
    DAILY = "resources/samples/garmin/metrics/summary/2026-01-02.json"

    def put(self, payload, path=DAILY):
        """Write a sample file holding a JSON payload."""
        self.write(path, json.dumps(payload))

    def findings_of(self, payload):
        """The findings of the samples check for one daily payload."""
        self.put(payload)
        found = check.check_samples(self.ctx())
        self.assertEqual({f[0] for f in found}, {"samples"} if found else set())
        return found

    def assert_flagged(self, payload, rule, secret):
        """The payload fails with the rule named in a message that never holds the secret."""
        found = self.findings_of(payload)
        self.assertEqual(len(found), 1, found)
        self.assertIn(rule, found[0][4])
        self.assertNotIn(secret, found[0][4] + found[0][2])

    def test_clean_sample_passes(self):
        self.put({"totalSteps": 5, "userProfileId": "90000001", "ownerDisplayName": "Sample name",
                  "startLatitude": None, "activityUUID": "00000000-0000-4000-8000-000000000001",
                  "serialNumber": "9000000001", "birthDate": "1990-01-01", "ownerProfileImageUrlLarge": None,
                  "deviceTypePk": 12, "ids": {"9000000002": {"deviceId": 9000000002}}})
        self.assertEqual(check.check_samples(self.ctx()), [])

    def test_absent_directory_passes(self):
        self.assertEqual(check.check_samples(self.ctx()), [])

    def test_gps_number_fails(self):
        for key in ("startLatitude", "endLongitude", "lat", "LON", "lng"):
            self.assert_flagged({key: 52.5}, "gps", "52.5")

    def test_gps_text_fails(self):
        self.assert_flagged({"startLatitude": "52.5"}, "gps", "52.5")

    def test_a_key_that_is_a_name_is_not_shown_in_the_path(self):
        found = self.findings_of({REAL_NAME: {"deviceId": int(REAL_ID)}})
        self.assertEqual(len(found), 1)
        self.assertNotIn(REAL_NAME, found[0][4] + found[0][2])
        self.assertIn("<key>.deviceId", found[0][4])

    def test_a_one_word_key_matching_a_redact_rule_is_not_shown(self):
        self.write("resources/redact.json", json.dumps([["Zorbel", "a name"]]))
        for payload in ({"Zorbel": {"deviceId": int(REAL_ID)}}, {"Zorbel": "x"}):
            found = self.findings_of(payload)
            self.assertTrue(found)
            self.assertNotIn("Zorbel", " ".join(f[4] + f[2] for f in found))

    def test_ds_store_is_ignored_and_other_dotfiles_are_not(self):
        root = os.path.join(self.repo, "resources", "samples")
        self.write("resources/samples/.DS_Store", "x")
        self.assertEqual(check.sample_findings(root, []), [])
        self.write("resources/samples/.hidden", "x")
        self.assertEqual(len(check.sample_findings(root, [])), 1)

    def test_a_symlink_is_refused(self):
        root = os.path.join(self.repo, "resources", "samples", "garmin", "metrics")
        self.put({"a": 1})
        os.symlink(os.path.join(root, "summary", "2026-01-02.json"), os.path.join(root, "user_profile.json"))
        found = check.sample_findings(os.path.join(self.repo, "resources", "samples"), [])
        self.assertEqual([f[0] for f in found], ["garmin/metrics/user_profile.json"])

    def test_name_key_fails(self):
        for key in ("ownerFullName", "displayName", "locationName", "postalCode", "deviceName", "description"):
            self.assert_flagged({"a": {key: REAL_NAME}}, "name", REAL_NAME)

    def test_image_url_fails(self):
        self.assert_flagged({"ownerProfileImageUrlSmall": "https://x.example.org/" + REAL_ID}, "image", REAL_ID)

    def test_id_keys_fail(self):
        for key in ("id", "pk", "userProfilePK", "deviceId", "ownerID", "userProfilePk", "activityIds", "unitId"):
            self.assert_flagged({key: int(REAL_ID)}, "id", REAL_ID)
        self.assert_flagged({"deviceId": REAL_ID}, "id", REAL_ID)

    def test_short_ids_pass(self):
        self.put({"typeId": 12, "deviceTypePk": 123456, "feedbackLong": "x" * 9})
        self.assertEqual(check.check_samples(self.ctx()), [])

    def test_digit_only_object_key_fails(self):
        self.assert_flagged({"map": {REAL_ID: {"x": 1}}}, "id", REAL_ID)

    def test_uuid_fails(self):
        self.assert_flagged({"activityUUID": "12345678-1234-4234-8234-123456789012"}, "uuid", "12345678")

    def test_serial_fails(self):
        self.assert_flagged({"serialNumber": REAL_ID}, "serial", REAL_ID)

    def test_birth_date_fails(self):
        self.assert_flagged({"userData": {"birthDate": "1985-05-05"}}, "birth", "1985")

    def test_mail_and_home_path_fail_in_values_and_keys(self):
        for payload in ({"a": MAIL}, {MAIL: 1}, {"a": "see " + HOME + "x"}, {HOME + "x": 1}):
            found = self.findings_of(payload)
            self.assertEqual(len(found), 1, payload)
            self.assertNotIn("alice", found[0][4] + found[0][2])

    def test_redact_rule_fails_in_value_and_key(self):
        self.write("resources/redact.json", json.dumps([["Secret[ ]Place", "a town"]]))
        for payload in ({"a": "we met in Secret Place"}, {"Secret Place": 1}):
            found = self.findings_of(payload)
            self.assertEqual(len(found), 1, payload)
            self.assertIn("redact", found[0][4])
            self.assertNotIn("Secret", found[0][4] + found[0][2])

    def test_invalid_json_fails(self):
        self.write(self.DAILY, "{not json")
        found = check.check_samples(self.ctx())
        self.assertEqual(len(found), 1)
        self.assertIn("JSON", found[0][4])

    def test_non_archive_files_fail(self):
        root = os.path.join(self.repo, "resources", "samples")
        for name in ("garmin/activities/9000000001.zip", "x.fit", "x.gpx", "fitindex/a.csv", "notes.txt",
                     "garmin/metrics/summary/latest.json"):
            self.write("resources/samples/" + name, "{}")
            found = check.sample_findings(root, [])
            self.assertTrue(any(f[0] == name for f in found), name)
            os.remove(os.path.join(root, name))

    def test_findings_name_the_json_path_not_the_value(self):
        found = self.findings_of({"a": [{"b": {"deviceId": int(REAL_ID)}}]})
        self.assertIn("a[0].b.deviceId", found[0][4])


class SamplesZipTest(CtxCase):
    ZIP_ID = "9000000010"
    DIR = "resources/samples/garmin/activities/"

    def setUp(self):
        """The repository and one scrubbed invented FIT."""
        super().setUp()
        self.clean = fit.scrub(invented()[0])

    def put_zip(self, members=None, meta=True, zip_id=ZIP_ID):
        """Write a zip under the samples folder (default: one clean member) and its meta file."""
        members = {zip_id + "_ACTIVITY.fit": self.clean} if members is None else members
        path = os.path.join(self.repo, self.DIR, zip_id + ".zip")
        os.makedirs(os.path.dirname(path), exist_ok=True)
        if len(members) == 1:
            with open(path, "wb") as f:
                f.write(fit.fit_zip(*next(iter(members.items()))))
        else:
            with zipfile.ZipFile(path, "w") as archive:
                for name, data in members.items():
                    archive.writestr(name, data)
        if meta:
            self.write("%s%s_meta.json" % (self.DIR, zip_id), "{}")

    def rules(self):
        """The (path, rule name) pairs of the samples check; the rule name is the text before the colon."""
        found = check.sample_findings(os.path.join(self.repo, "resources", "samples"), [])
        self.assertEqual({f[0] for f in found}, {self.DIR[len("resources/samples/"):] + self.ZIP_ID + ".zip"}
                         if found else set())
        return [(path, rule.split(":")[0]) for _, path, rule in found]

    def test_a_clean_fit_zip_passes_the_check_and_make_check(self):
        self.put_zip()
        self.assertEqual(self.rules(), [])
        self.assertEqual(check.check_samples(self.ctx()), [])

    def test_a_zip_that_is_not_a_zip_fails(self):
        self.write(self.DIR + self.ZIP_ID + ".zip", "x")
        self.assertEqual(self.rules(), [("$", "zip")])

    def test_a_member_count_other_than_one_fails(self):
        self.put_zip({})
        self.assertEqual(self.rules(), [("$", "zip")])
        self.put_zip({self.ZIP_ID + "_ACTIVITY.fit": self.clean, "b.txt": b"x"})
        self.assertIn(("$", "zip"), self.rules())

    def test_a_member_not_named_for_the_zip_fails(self):
        self.put_zip({"9000000011_ACTIVITY.fit": self.clean})
        self.assertEqual(self.rules(), [("$", "name")])
        self.put_zip({"x.fit": self.clean})
        self.assertEqual(self.rules(), [("$", "name")])

    def test_a_gpx_member_fails_by_rule_gpx(self):
        self.put_zip({self.ZIP_ID + "_UNKNOWN.gpx": b"<gpx/>"})
        self.assertIn(("$", "gpx"), self.rules())

    def test_a_real_id_in_the_member_name_fails(self):
        self.put_zip({"1234567890_ACTIVITY.fit": self.clean})
        self.assertIn(("$", "id"), self.rules())

    def test_a_zip_without_its_meta_file_fails(self):
        self.put_zip(meta=False)
        self.assertEqual(self.rules(), [("$", "meta")])

    def test_a_comment_an_extra_field_or_stray_bytes_fail_without_showing_them(self):
        path = os.path.join(self.repo, self.DIR, self.ZIP_ID + ".zip")
        secret = b"who" + b"@corp.com"
        os.makedirs(os.path.dirname(path))
        for case in ("archive comment", "member comment", "extra field", "prefix", "suffix"):
            info = zipfile.ZipInfo(self.ZIP_ID + "_ACTIVITY.fit")
            info.comment = secret if case == "member comment" else b""
            info.extra = b"\x99\x99\x04\x00abcd" if case == "extra field" else b""
            with zipfile.ZipFile(path, "w") as archive:
                archive.comment = secret if case == "archive comment" else b""
                archive.writestr(info, self.clean)
            with open(path, "rb") as f:
                raw = f.read()
            with open(path, "wb") as f:
                f.write(secret + raw if case == "prefix" else raw + secret if case == "suffix" else raw)
            self.write("%s%s_meta.json" % (self.DIR, self.ZIP_ID), "{}")
            found = check.sample_findings(os.path.join(self.repo, "resources", "samples"), [])
            self.assertEqual([(p, r.split(":")[0]) for _, p, r in found], [("$", "zip")], case)
            self.assertNotIn("corp", repr(found))

    def test_a_string_between_the_data_and_the_directory_or_in_a_local_extra_field_fails(self):
        path = os.path.join(self.repo, self.DIR, self.ZIP_ID + ".zip")
        secret = b"who" + b"@corp.com"
        self.put_zip()
        with open(path, "rb") as f:
            base = f.read()
        start = zipfile.ZipFile(path).start_dir
        name = len(self.ZIP_ID + "_ACTIVITY.fit")
        extra = struct.pack("<HH", 0xCAFE, len(secret)) + secret
        local = bytearray(base[:30])
        struct.pack_into("<H", local, 28, len(extra))
        cases = {"gap": base[:start] + secret + base[start:],
                 "local extra": bytes(local) + base[30:30 + name] + extra + base[30 + name:]}
        for case, original in cases.items():
            raw = bytearray(original)
            struct.pack_into("<I", raw, raw.rfind(b"PK\x05\x06") + 16, start + len(secret if case == "gap" else extra))
            with open(path, "wb") as f:
                f.write(raw)
            found = check.sample_findings(os.path.join(self.repo, "resources", "samples"), [])
            self.assertEqual([(p, r.split(":")[0]) for _, p, r in found], [("$", "zip")], case)
            self.assertNotIn("corp", repr(found))

    def test_bytes_after_the_deflate_stream_or_in_a_fixed_header_field_fail(self):
        path = os.path.join(self.repo, self.DIR, self.ZIP_ID + ".zip")
        secret = b"who" + b"@corp.com"
        self.put_zip()
        with open(path, "rb") as f:
            base = f.read()
        info = zipfile.ZipFile(path).infolist()[0]
        start = zipfile.ZipFile(path).start_dir
        end = 30 + len(info.filename) + info.compress_size
        grown = bytearray(base[:end] + secret + base[end:])
        struct.pack_into("<I", grown, 18, info.compress_size + len(secret))
        struct.pack_into("<I", grown, start + len(secret) + 20, info.compress_size + len(secret))
        struct.pack_into("<I", grown, grown.rfind(b"PK\x05\x06") + 16, start + len(secret))
        attributes = bytearray(base)
        struct.pack_into("<I", attributes, start + 38, int.from_bytes(secret[:4], "little"))
        local_time = bytearray(base)
        local_time[10:14] = secret[:4]
        cases = {"after the stream": grown, "external attributes": attributes, "local time": local_time}
        for case, raw in cases.items():
            with open(path, "wb") as f:
                f.write(raw)
            found = check.sample_findings(os.path.join(self.repo, "resources", "samples"), [])
            self.assertEqual([(p, r.split(":")[0]) for _, p, r in found], [("$", "zip")], case)
            self.assertNotIn("corp", repr(found))

    def test_a_zip_with_a_real_id_fails(self):
        self.put_zip(zip_id="1234567890")
        found = check.sample_findings(os.path.join(self.repo, "resources", "samples"), [])
        self.assertEqual([f[2].split(":")[0] for f in found], ["id"])

    def test_a_fit_the_walker_rejects_fails(self):
        data = self.clean
        for broken in (data[:-1] + bytes([data[-1] ^ 1]), data[:-9], b"not a fit file at all"):
            self.put_zip({self.ZIP_ID + "_ACTIVITY.fit": broken})
            self.assertEqual(self.rules(), [("$", "fit")])

    def test_a_fit_with_a_developer_field_fails(self):
        self.put_zip({self.ZIP_ID + "_ACTIVITY.fit": fit.scrub(invented(dev=True)[0])})
        self.assertEqual(self.rules(), [("$.m20.dev", "fit-developer")])

    def test_a_valid_value_outside_the_keep_list_fails_naming_message_and_field_only(self):
        self.put_zip({self.ZIP_ID + "_ACTIVITY.fit": invented()[0]})
        found = check.sample_findings(os.path.join(self.repo, "resources", "samples"), [])
        self.assertIn(("$.m23.f3", "fit-field"), [(path, rule.split(":")[0]) for _, path, rule in found])
        self.assertIn(("$.m20.f0", "fit-field"), [(path, rule.split(":")[0]) for _, path, rule in found])
        self.assertNotIn(str(SERIAL), repr(found))

    def test_one_value_outside_the_keep_list_in_an_otherwise_clean_file_fails(self):
        data, b = invented()
        clean = bytearray(fit.scrub(data))
        _, _, offset, size, _ = next(spot for spot in b.found if spot[:2] == (20, 9))
        clean[offset:offset + size] = b"\x01\x00"
        end = len(clean) - 2
        clean[end:] = fit.crc16(clean[:end]).to_bytes(2, "little")
        self.put_zip({self.ZIP_ID + "_ACTIVITY.fit": bytes(clean)})
        self.assertEqual(self.rules(), [("$.m20.f9", "fit-field")])


class AgentsSizeTest(CtxCase):
    def test_over_limit_fails_and_edit_is_noted(self):
        self.write("AGENTS.md", "x" * (check.AGENTS_LIMIT + 1))
        found = check.check_agents_size(self.ctx())
        self.assertEqual((names(found), names(found, "INFO")), (["agents-size"], ["agents-size"]))

    def test_small_file_passes(self):
        self.write("AGENTS.md", "short\n")
        self.assertEqual(names(check.check_agents_size(self.ctx())), [])


class MakeTargetsTest(CtxCase):
    def test_unknown_target_fails_and_known_passes(self):
        self.write("Makefile", "VAR := 1\ncheck: ## gate\n\t@true\nstart-task:\n\t@true\n")
        self.commit("build: make")
        self.write("doc.md", "run `make check` then `make check-tsk ID=1`\n```\nmake start-task\nmake nope\n```\n"
                             "make sure prose is ignored; `make initialize-traefik` in LetUsCook is skipped\n")
        found = check.check_make_targets(check.Ctx(self.repo, self.head(), ruff=RUFF, python=PYTHON))
        self.assertEqual([(f[3], f[4].split(":")[0]) for f in found], [(1, "make check-tsk"), (4, "make nope")])

    def test_a_makefile_change_rescans_every_doc(self):
        self.write("Makefile", "old:\n\t@true\n")
        self.write("doc.md", "`make old`\n")
        self.commit("build: make")
        ctx = check.Ctx(self.repo, self.head(), ruff=RUFF, python=PYTHON)
        self.write("Makefile", "new:\n\t@true\n")
        ctx.added = check.collect_added(self.repo, ctx.base)
        self.assertEqual(names(check.check_make_targets(ctx)), ["make-targets"])

    def test_a_makefile_change_skips_workflow_files(self):
        self.write("Makefile", "old:\n\t@true\n")
        self.write("docs/features/briefs/M0.8.md", "`make samples` arrives with this task\n")
        self.write("docs/features/reports/M0.1.md", "`make gone` existed then\n")
        self.commit("build: make")
        ctx = check.Ctx(self.repo, self.head(), ruff=RUFF, python=PYTHON)
        self.write("Makefile", "new:\n\t@true\n")
        ctx.added = check.collect_added(self.repo, ctx.base)
        self.assertEqual(names(check.check_make_targets(ctx)), [])


class SolutionTest(CtxCase):
    def setUp(self):
        super().setUp()
        self.write("Autonomics.slnx", '<Solution><Project Path="src/A/A.csproj" /></Solution>\n')
        self.write("src/A/A.csproj", "<Project />\n")
        self.write("Directory.Packages.props", '<PackageVersion Include="Pkg" Version="1.0" />\n'
                                               '<PackageVersion Include="Old" Version="2.0" />\n')
        self.commit("build: solution")
        self.base = self.head()

    def test_clean_solution_passes(self):
        self.assertEqual(check.check_solution(self.ctx()), [])

    def test_unlisted_project_inline_version_and_removed_package_fail(self):
        self.write("src/B/B.csproj", '<Project><PackageReference Include="Pkg" Version="1.0" /></Project>\n')
        self.write("Directory.Packages.props", '<PackageVersion Include="Pkg" Version="1.1" />\n')
        found = check.check_solution(self.ctx())
        self.assertEqual(len(names(found)), 3)
        self.assertEqual(len(names(found, "INFO")), 1)  # the version bump is a note


class BuildParsingTest(unittest.TestCase):
    def test_msbuild_errors_become_findings(self):
        out = "/repo/src/A/X.cs(12,5): error CS0103: The name 'y' does not exist [/repo/src/A/A.csproj]\n" * 2
        proc = subprocess.CompletedProcess([], 1, out, "")
        found = check.build_findings("dotnet-build", proc, check.BUILD_ERROR, "/repo")
        self.assertEqual([(f[2], f[3]) for f in found], [("src/A/X.cs", 12)])

    def test_failure_without_error_lines_still_fails(self):
        proc = subprocess.CompletedProcess([], 1, "restore failed\n", "")
        self.assertEqual(names(check.build_findings("dotnet-build", proc, check.BUILD_ERROR, "/repo")),
                         ["dotnet-build"])

    def test_build_inputs(self):
        self.assertTrue(check.cs_relevant("src/Autonomics/Program.cs"))
        self.assertTrue(check.cs_relevant("Directory.Build.props"))
        self.assertTrue(check.cs_relevant("src/Autonomics/appsettings.json"))
        self.assertFalse(check.cs_relevant("src/Autonomics/ClientApp/package.json"))
        self.assertFalse(check.cs_relevant("docs/API.md"))


class SpaTest(CtxCase):
    def test_skipped_without_client_changes(self):
        self.write("docs/a.md", "a\n")
        self.assertEqual(names(check.check_spa(self.ctx())), [])

    def test_missing_node_modules_fails(self):
        self.write(check.CLIENT + "/src/a.ts", "export {};\n")
        self.assertEqual(names(check.check_spa(self.ctx())), ["spa-types"])


class InertTest(RepoCase):
    def test_inert_paths(self):
        self.assertTrue(check.is_inert("docs/features/registry.yaml"))
        self.assertTrue(check.is_inert("docs/features/runs/M1.4/falsifier.md"))
        self.assertFalse(check.is_inert("docs/features/README.md"))
        self.assertFalse(check.is_code("docs/PROJECT.md"))
        self.assertTrue(check.is_code(".claude/skills/arg-implement/SKILL.md"))
        self.assertTrue(check.is_code("tools/check.py"))

    def test_dirty_paths_ignore_workflow_files(self):
        self.write("docs/features/briefs/M1.4.md", "brief\n")
        self.assertEqual(check.dirty_paths(self.repo), [])
        self.write("tools/x.py", "x = 1\n")
        self.assertEqual(check.dirty_paths(self.repo), ["tools/x.py"])

    def test_marker_allows_inert_commits_only(self):
        self.assertIn("no check-task.pass", check.marker_problem(self.repo, "check-task.pass", "run it"))
        check.write_arg(self.repo, "check-task.pass", self.head())
        self.assertIsNone(check.marker_problem(self.repo, "check-task.pass", "run it"))
        self.write("docs/features/reports/M1.4.md", "r\n")
        self.commit("task(M1.4): done")
        self.assertIsNone(check.marker_problem(self.repo, "check-task.pass", "run it"))
        self.write("tools/x.py", "x = 1\n")
        self.commit("tools: x")
        self.assertIn("changed since", check.marker_problem(self.repo, "check-task.pass", "run it"))


REGISTRY = """caps: {lanes: 1}
milestones: [{id: M1, name: one, exit: x, status: open}]
batches: []
tasks:
- {id: M1.1, milestone: M1, title: a, tier: T2, kind: feature, status: in-progress, rejections: {work: 1, tests: 0}}
- {id: M1.2, milestone: M1, title: b, tier: T1, kind: fix, status: in-progress}
- {id: M1.3, milestone: M1, title: c, tier: T1, kind: fix, status: in-progress}
- {id: M1.4, milestone: M1, title: d, tier: T0, kind: docs, status: in-progress}
"""
ROUND_GO = """# M1.1 — falsifier

## Round 1 — abc1234 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** I removed the guard; I expected a red test; the test went red.

## Round 2 — def5678 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I reverted the fix hunk again; I expected the new test to fail; it failed with 401 != 202.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | reverted the fix hunk | fix: Handler.cs:40 | caught: the new test failed, 401 != 202 |
| E2 | a cancelled request whose write throws | bug class: the other catch path | caught: tokens kept |

### Findings
none
"""


GO_TABLE = """## Round 1 — abc1234 (first pass)
**CODE:** n/a (T1)
**TASK:** GO
**Experiment:** I removed the guard; I expected a red test; the test went red.

### Findings
none

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | removed the guard | Done-when 1 | caught: red |
"""


class VisualTest(RepoCase):
    """The visual check: make visual (stubbed here, it needs docker) runs on an SPA change and in the batch."""

    def run_visual(self, always=False, docker=0, visual=0, output=""):
        """check_visual with run_cmd stubbed; returns (findings, the commands run)."""
        calls = []
        real = check.run_cmd

        def fake(cmd, cwd, env=None, timeout=None):
            if cmd[0] == "git":
                return real(cmd, cwd, env, timeout)
            calls.append(cmd)
            code = docker if cmd[0] == "docker" else visual
            return subprocess.CompletedProcess(cmd, code, output if cmd[0] != "docker" else "", "")

        with mock.patch.object(check, "run_cmd", fake):
            return check.check_visual(self.repo, self.base, always), calls

    def test_skips_without_spa_change(self):
        self.write("docs/a.md", "a\n")
        self.commit("docs: a")
        found, calls = self.run_visual()
        self.assertEqual((names(found), calls), ([], []))
        self.assertIn("skipped: no SPA change", found[0][4])

    def test_runs_make_visual_under_the_visual_lock_on_an_spa_change(self):
        self.write(check.CLIENT + "/src/a.tsx", "export {};\n")
        self.commit("spa: a")
        found, calls = self.run_visual()
        self.assertEqual(names(found), [])
        lock = ["bash", "tools/resource-lock.sh", "visual", "run", "make-visual"]
        self.assertEqual(calls[-1], lock + ["make", "visual"])

    def test_every_spa_input_triggers_it_and_other_client_files_do_not(self):
        for path in ("src/x.ts", "visual/x.spec.ts", "visual/baselines/a/b.png", "index.html", "vite.config.ts",
                     "package.json", "package-lock.json"):
            self.assertTrue(check.visual_input(check.CLIENT + "/" + path), path)
        for path in ("README.md", "node_modules/x.js", "eslint.config.js"):
            self.assertFalse(check.visual_input(check.CLIENT + "/" + path), path)

    def test_the_batch_always_runs_it(self):
        self.write("docs/a.md", "a\n")
        self.commit("docs: a")
        found, calls = self.run_visual(always=True)
        self.assertEqual((names(found), calls[-1][-2:]), ([], ["make", "visual"]))

    def test_a_diff_names_the_shots_and_the_report(self):
        self.write(check.CLIENT + "/src/a.tsx", "export {};\n")
        self.commit("spa: a")
        found, _ = self.run_visual(visual=1, output="  1) [mobile-light] > pages.spec.ts:9 > runs\n  2 failed\n")
        text = " | ".join(f[4] for f in found)
        self.assertEqual(names(found), ["visual", "visual"])
        self.assertIn("visual/report/index.html", text)
        self.assertIn("[mobile-light] > pages.spec.ts:9 > runs", text)

    def test_docker_down_fails_and_never_skips(self):
        self.write(check.CLIENT + "/src/a.tsx", "export {};\n")
        self.commit("spa: a")
        found, calls = self.run_visual(docker=1)
        self.assertIn("start Rancher Desktop", found[0][4])
        self.assertEqual(names(found), ["visual"])
        self.assertEqual(len(calls), 1)


class PythonSuiteTest(RepoCase):
    """tests-py at the task level runs only when a path outside src/ and docs/ changed (DECISIONS.md #66)."""

    def run_suite(self, always=False):
        """check_python_suite with run_cmd stubbed; returns (findings, the commands run)."""
        calls = []
        real = check.run_cmd

        def fake(cmd, cwd, env=None, timeout=None):
            if cmd[0] == "git":
                return real(cmd, cwd, env, timeout)
            calls.append(cmd)
            return subprocess.CompletedProcess(cmd, 0, "Ran 1 test\n\nOK\n", "")

        with mock.patch.object(check, "run_cmd", fake):
            return check.check_python_suite(self.repo, "py", self.base, always), calls

    def test_skips_when_only_src_and_docs_changed(self):
        self.write("src/A.cs", "class A {}\n")
        self.write("docs/a.md", "a\n")
        self.commit("api: a")
        found, calls = self.run_suite()
        self.assertEqual(calls, [])
        self.assertIn("skipped: nothing outside src/ and docs/", found[0][4])

    def test_runs_on_a_tools_or_root_change(self):
        for path in ("tools/x.py", "Makefile", ".claude/skills/a/SKILL.md", "deploy/a.yaml"):
            with self.subTest(path=path):
                self.write(path, "x\n")
                found, calls = self.run_suite()
                self.assertEqual(len(calls), 1, path)
                self.assertEqual(names(found), [])
                os.remove(os.path.join(self.repo, path))

    def test_the_batch_always_runs_it(self):
        self.write("src/A.cs", "class A {}\n")
        self.commit("api: a")
        self.assertEqual(len(self.run_suite(always=True)[1]), 1)

    def test_task_level_passes_always_false_and_batch_true(self):
        seen = []
        quiet = {name: mock.Mock(return_value=[]) for name in (
            "check_command", "check_tests_fail_at_base", "check_tests_changed", "check_deploy", "check_smoke",
            "check_visual")}
        for level in ("run_task", "run_batch"):
            with mock.patch.multiple(check, run_quick=mock.Mock(return_value=mock.Mock(python="py")),
                                     profile=mock.Mock(return_value="bootstrap"), tree_snapshot=mock.Mock(),
                                     snapshot_findings=mock.Mock(return_value=[]),
                                     check_python_suite=lambda repo, python, base, always: seen.append(always) or [],
                                     **quiet):
                getattr(check, level)(check.Report(out=io.StringIO()), "/repo", "base")
        self.assertEqual(seen, [False, True])


class VisualWiringTest(unittest.TestCase):
    """check-task runs the visual check when the SPA changed, check-batch always; make check lists visual-baselines."""

    def gate(self, level):
        """Run run_task or run_batch with every other check stubbed; the visual check's `always` argument."""
        seen = []
        quiet = {name: mock.Mock(return_value=[]) for name in (
            "check_command", "check_python_suite", "check_tests_fail_at_base",
            "check_tests_changed", "check_deploy", "check_smoke")}
        with (mock.patch.multiple(check, run_quick=mock.Mock(return_value=mock.Mock(python="py")),
                                  profile=mock.Mock(return_value="bootstrap"), tree_snapshot=mock.Mock(),
                                  snapshot_findings=mock.Mock(return_value=[]), **quiet),
              mock.patch.object(check, "check_visual", lambda repo, base, always=False: seen.append(always) or [])):
            getattr(check, level)(check.Report(out=io.StringIO()), "/repo", "base")
        return seen

    def test_task_passes_always_false_and_batch_true(self):
        self.assertEqual((self.gate("run_task"), self.gate("run_batch")), ([False], [True]))

    def test_the_quick_level_checks_baselines(self):
        self.assertIn(("visual-baselines",), [names for names, _, _ in check.QUICK_CHECKS])


class VisualBaselinesTest(CtxCase):
    PNG = check.CLIENT + "/visual/baselines/pages.spec.ts/runs-mobile-light.png"

    def setUp(self):
        super().setUp()
        self.write("docs/features/registry.yaml", REGISTRY)

    def report(self, section):
        self.write("docs/features/reports/M1.4.md", "# M1.4 — GO\n\n## Proof\nx\n" + section)

    def test_no_baseline_change_needs_no_section(self):
        self.report("")
        self.assertEqual(check.check_visual_baselines(self.ctx()), [])

    def test_unlisted_png_fails(self):
        self.write(self.PNG, "png")
        self.report("\n## Visual baselines\n- `other-desktop-light.png`: nav\n")
        found = check.check_visual_baselines(self.ctx())
        self.assertEqual([(f[0], f[2]) for f in found if f[1] == "FAIL"], [("visual-baselines", self.PNG),
                                                                          ("visual-baselines", "")])

    def test_listed_but_unchanged_png_fails(self):
        self.report("\n## Visual baselines\n- `runs-mobile-light.png`: nav wraps\n")
        found = check.check_visual_baselines(self.ctx())
        self.assertIn("did not change", found[0][4])

    def test_listed_png_passes(self):
        self.write(self.PNG, "png")
        self.report("\n## Visual baselines\n- `runs-mobile-light.png`: nav wraps under the tabs at 375 px (M1.28)\n")
        self.assertEqual(check.check_visual_baselines(self.ctx()), [])

    def test_without_a_report_it_is_only_a_note(self):
        self.write(self.PNG, "png")
        found = check.check_visual_baselines(self.ctx())
        self.assertEqual((names(found), names(found, "INFO")), ([], ["visual-baselines"]))

    def test_a_png_named_outside_the_section_does_not_count(self):  # passes-at-base: the section scope already exists
        self.write(self.PNG, "png")
        self.write("docs/features/reports/M1.4.md", "# M1.4 — GO\n\n## Proof\nruns-mobile-light.png\n\n"
                   "## Visual baselines\n- `other-desktop-light.png`: nav\n")
        found = check.check_visual_baselines(self.ctx())
        self.assertIn(self.PNG, [f[2] for f in found if f[1] == "FAIL"])

    def test_a_suffix_name_does_not_match(self):  # passes-at-base: the / boundary already exists
        self.write(self.PNG, "png")
        self.report("\n## Visual baselines\n- `light.png`: nav wraps\n")
        found = check.check_visual_baselines(self.ctx())
        self.assertIn(self.PNG, [f[2] for f in found if f[1] == "FAIL"])

    def test_a_png_named_only_in_a_reason_does_not_count(self):
        self.write(self.PNG, "png")
        self.report("\n## Visual baselines\n- `other-desktop-light.png`: same fix as runs-mobile-light.png\n")
        found = check.check_visual_baselines(self.ctx())
        self.assertIn(self.PNG, [f[2] for f in found if f[1] == "FAIL"])

    def test_a_png_named_on_a_wrapped_reason_line_does_not_count(self):
        self.write(self.PNG, "png")
        self.report("\n## Visual baselines\n- `other-desktop-light.png`: nav wraps, the same fix as in\n"
                    "  runs-mobile-light.png two tasks ago\n")
        found = check.check_visual_baselines(self.ctx())
        self.assertIn(self.PNG, [f[2] for f in found if f[1] == "FAIL"])

    def test_main_reads_only_the_landing_units_report(self):
        self.write(self.PNG, "png")
        self.write("docs/features/reports/M1.4.md", "# M1.4\n\n## Visual baselines\n- `runs-mobile-light.png`: x\n")
        self.write("docs/features/reports/M1.5.md", "# M1.5\n\n## Proof\nx\n")
        check.write_arg(self.repo, "landing", "M1.5")
        found = check.check_visual_baselines(self.ctx())
        self.assertIn(self.PNG, [f[2] for f in found if f[1] == "FAIL"])

    def test_a_deleted_baseline_counts_as_changed(self):
        self.write(self.PNG, "png")
        base = self.commit("tests: baseline")
        sh(self.repo, "rm", "-q", self.PNG)
        found = check.baseline_findings(self.repo, base, [""])
        self.assertEqual([f[2] for f in found], [self.PNG])

    DRAWER = check.CLIENT + "/visual/baselines/pages.spec.ts/drawer-mobile-light.png"
    GROUP_REGISTRY = """caps: {lanes: 2}
milestones: [{id: M1, name: one, exit: x, status: open}]
batches: []
tasks:
- {id: M1.1, milestone: M1, title: a, tier: T1, kind: fix, status: in-progress, group: 'M1.1,M1.2'}
- {id: M1.2, milestone: M1, title: b, tier: T1, kind: fix, status: in-progress, group: 'M1.1,M1.2'}
"""

    def add_detached(self, name):
        """Path of a detached linked worktree whose directory basename is name."""
        holder = tempfile.TemporaryDirectory()
        self.addCleanup(holder.cleanup)
        path = os.path.join(os.path.realpath(holder.name), name)
        sh(self.repo, "worktree", "add", "-q", "--detach", path, self.head())
        return path

    def relanded_group(self, section):
        """Set up a re-landed fix group: runs PNG in commit 1 (land_base), drawer PNG in commit 2 (HEAD)."""
        self.write("docs/features/registry.yaml", self.GROUP_REGISTRY)
        self.commit("task(M1.1,M1.2): started")
        self.write(self.PNG, "runs-v1")
        land_base = self.commit("tests: update runs baseline")
        self.write(self.DRAWER, "drawer-v1")
        self.commit("tests: update drawer baseline")
        self.write("docs/features/reports/M1.1.md", "# M1.1 — GO\n\n## Proof\nx\n")
        self.write("docs/features/reports/M1.2.md", "# M1.2 — GO\n\n## Proof\nx\n" + section)
        check.write_arg(self.repo, "landing", "M1.1,M1.2")
        return land_base

    def test_detached_scratch_worktree_scopes_to_own_unit(self):
        self.write("docs/features/reports/M1.1.md",
                   "# M1.1 — GO\n\n## Visual baselines\n- `runs-mobile-light.png`: nav\n")
        tree = self.add_detached("falsify-M1.2")
        self.assertEqual(check.started_task_ids(tree), ["M1.2"])
        self.assertEqual(check.check_visual_baselines(check.Ctx(tree, self.base, ruff=RUFF, python=PYTHON)), [])

    # passes-at-base: guards that a scratch worktree still checks its own report (base checked all tasks)
    def test_detached_scratch_worktree_checks_own_report(self):
        self.write("docs/features/reports/M1.2.md",
                   "# M1.2 — GO\n\n## Visual baselines\n- `runs-mobile-light.png`: nav\n")
        tree = self.add_detached("falsify-M1.2")
        found = check.check_visual_baselines(check.Ctx(tree, self.base, ruff=RUFF, python=PYTHON))
        self.assertEqual(names(found), ["visual-baselines"])
        self.assertIn("did not change since BASE", found[0][4])

    def test_unrelated_detached_worktree_resolves_no_task(self):
        self.write("docs/features/reports/M1.1.md",
                   "# M1.1 — GO\n\n## Visual baselines\n- `runs-mobile-light.png`: nav\n")
        tree = self.add_detached("other-detached")
        self.assertEqual(check.started_task_ids(tree), [])
        self.assertEqual(check.check_visual_baselines(check.Ctx(tree, self.base, ruff=RUFF, python=PYTHON)), [])

    def test_lane_expands_fix_group_ids(self):
        self.write("docs/features/registry.yaml", self.GROUP_REGISTRY)
        self.commit("task(M1.1,M1.2): started")
        lane = self.add_worktree("lane/M1.1")
        self.assertEqual(check.started_task_ids(lane), ["M1.1", "M1.2"])

    def test_relanded_fix_group_allows_pngs_changed_since_start(self):
        land_base = self.relanded_group(
            "\n## Visual baselines\n- `runs-mobile-light.png`: land 1\n- `drawer-mobile-light.png`: land 2\n")
        found = check.check_visual_baselines(check.Ctx(self.repo, land_base, ruff=RUFF, python=PYTHON))
        self.assertEqual(found, [])

    def test_relanded_fix_group_still_rejects_never_changed_png(self):
        land_base = self.relanded_group(
            "\n## Visual baselines\n- `runs-mobile-light.png`: land 1\n- `drawer-mobile-light.png`: land 2\n"
            "- `never-changed.png`: stale\n")
        found = check.check_visual_baselines(check.Ctx(self.repo, land_base, ruff=RUFF, python=PYTHON))
        self.assertEqual(names(found), ["visual-baselines"])
        self.assertIn("never-changed.png", found[0][4])
        self.assertIn("did not change since BASE", found[0][4])

    # passes-at-base: guards that only PNGs changed since BASE are required (fails if changed widens to listed_base)
    def test_relanded_fix_group_still_requires_pngs_changed_since_base(self):
        land_base = self.relanded_group("\n## Proof\nno baselines listed\n")
        found = check.check_visual_baselines(check.Ctx(self.repo, land_base, ruff=RUFF, python=PYTHON))
        self.assertEqual([(f[0], f[2]) for f in found if f[1] == "FAIL"], [("visual-baselines", self.DRAWER)])

    def test_check_report_allows_pngs_changed_since_group_start(self):
        land_base = self.relanded_group(
            "\n## Visual baselines\n- `runs-mobile-light.png`: land 1\n- `drawer-mobile-light.png`: land 2\n")
        head = self.head()
        quote = "I checked both baseline changes across the two lands; both matched."
        self.write("docs/features/runs/M1.1/falsifier.md",
                   "## Round 1 — %s\n**CODE:** n/a (T1)\n**TASK (M1.1):** GO\n**TASK (M1.2):** GO\n"
                   "**Experiment:** %s\n\n"
                   "### Experiments\n"
                   "| # | What I changed or ran | Target | Result |\n"
                   "| :-- | :-- | :-- | :-- |\n"
                   "| E1 | checked both baselines | fix: visual baselines | caught: matches |\n"
                   "| E2 | checked main single-lane fallback | bug class: other start paths | caught: matches |\n\n"
                   "### Baselines\n"
                   "| shot | what the defect looks like here | judgement |\n"
                   "| :-- | :-- | :-- |\n"
                   "| `pages.spec.ts/drawer-mobile-light.png` | spacing | right: fixed |\n"
                   % (head[:8], quote))
        for tid, section in (
            ("M1.1", ""),
            ("M1.2", "\n## Visual baselines\n- `runs-mobile-light.png`: land 1\n- `drawer-mobile-light.png`: land 2\n"),
        ):
            self.write("docs/features/reports/%s.md" % tid,
                       '# %s — GO\nCommit(s): %s tests: update drawer baseline (HEAD %s)\n'
                       '> **Experiment:** *"%s"*\n%s' % (tid, head[:8], head[:8], quote, section))
        check.write_arg(self.repo, "base", land_base)
        check.write_arg(self.repo, "falsifier-go", head)
        check.write_arg(self.repo, "check-task.pass", head)
        found = check.check_report(self.repo, ["M1.1", "M1.2"])
        self.assertEqual(names(found), [], found)

    def test_unit_start_commit_requires_exact_subject_and_ancestor(self):
        self.write("docs/features/registry.yaml", self.GROUP_REGISTRY)
        self.commit('Revert "task(M1.1,M1.2): started"')
        self.assertIsNone(check.unit_start_commit(self.repo, ["M1.1", "M1.2"], self.head()))
        early_base = self.head()
        sh(self.repo, "commit", "-q", "--allow-empty", "-m", "task(M1.1,M1.2): started")
        start_sha = self.head()
        self.assertIsNone(check.unit_start_commit(self.repo, ["M1.1", "M1.2"], early_base))
        self.assertEqual(check.unit_start_commit(self.repo, ["M1.1", "M1.2"], start_sha), start_sha)


class FalsifierTest(RepoCase):
    def setUp(self):
        super().setUp()
        self.write("docs/features/registry.yaml", REGISTRY)
        self.commit("task(M1.1): started")

    def test_only_the_newest_round_counts(self):
        self.assertEqual(check.verdict_problems(ROUND_GO, "T2", ["M1.1"]), [])
        older = ROUND_GO.split("## Round 2")[0]
        self.assertEqual(len(check.verdict_problems(older, "T2", ["M1.1"])), 1)

    def test_t1_needs_task_go_only_and_experiment(self):
        text = "## Round 1 — x\n**CODE:** n/a (T1)\n**TASK:** GO\n**Experiment:** I did a thing to break it.\n"
        self.assertEqual(check.verdict_problems(text, "T1", ["M1.2"]), [])
        self.assertEqual(len(check.verdict_problems(text.replace("**Experiment:**", "Notes:"), "T1", ["M1.2"])), 1)
        self.assertEqual(check.verdict_problems("", "T1", ["M1.2"]), ["falsifier.md has no '## Round <n>' section"])

    def rules(self, text, kind="feature", started="2026-12-15T10:00-08:00"):
        """verdict_problems for a T1 task of this kind started at this time (None: not started yet)."""
        row = {"id": "M1.2", "kind": kind, "tier": "T1"}
        if started:
            row["startedAt"] = started
        return check.verdict_problems(text, "T1", ["M1.2"], [row])

    def test_an_escaped_experiment_on_the_claim_is_a_no_go(self):
        # B011: M6.12's mutation D survived 38/38, M6.24's cancelled branch lost the tokens, M6.21's gate was blind;
        # each round said GO.
        self.assertEqual(self.rules(GO_TABLE), [])
        for target in ("Done-when 3: the range clause", "fix: Handler.cs:40", "bug class: the cancelled branch",
                       "gate: make visual"):
            problems = self.rules(GO_TABLE.replace("| Done-when 1 | caught: red |", "| %s | escaped: 38/38 green |"
                                                   % target))
            self.assertEqual(len(problems), 1, problems)
            self.assertIn("E1 escaped", problems[0])
        no_go = GO_TABLE.replace("**TASK:** GO", "**TASK:** NO-GO").replace("| caught: red |", "| escaped: green |")
        self.assertEqual(self.rules(no_go), ["round 1: TASK is NO-GO"])

    def test_an_escaped_experiment_outside_the_change_leaves_the_verdict(self):
        text = GO_TABLE + "| E3 | old parser, empty file | outside: Parser.cs:12, pre-existing | escaped: crash |\n"
        self.assertEqual(self.rules(text), [])

    def test_the_table_cells_and_findings(self):
        self.assertIn("no '### Experiments' table", self.rules(GO_TABLE.split("### Experiments")[0])[0])
        self.assertIn("no `| E<n> |` row", self.rules(GO_TABLE.split("| E1")[0])[0])
        self.assertIn("E1's target", self.rules(GO_TABLE.replace("| Done-when 1 |", "| the guard |"))[0])
        self.assertIn("E1's result", self.rules(GO_TABLE.replace("| caught: red |", "| red |"))[0])
        with_finding = GO_TABLE.replace("### Findings\nnone", "### Findings\n1. the range clause has no test")
        self.assertIn("GO with Findings", self.rules(with_finding)[0])

    def test_a_fix_needs_a_bug_class_experiment(self):
        problems = self.rules(GO_TABLE, kind="fix")
        self.assertEqual(len(problems), 1)
        self.assertIn("bug class", problems[0])
        text = GO_TABLE + "| E2 | a cancelled request | bug class: the other catch | caught: test red |\n"
        self.assertEqual(self.rules(text, kind="fix"), [])

    def test_tasks_started_before_the_rule_keep_the_old_checks(self):
        old = ("## Round 1 — x\n**TASK:** GO\n**Experiment:** I broke it.\n"
               "### Findings\n1. a gap, not verdict-changing\n")
        self.assertEqual(self.rules(old, started="2026-12-13T11:17-08:00"), [])
        self.assertIn("no '### Experiments' table", self.rules(old)[0])
        self.assertIn("no '### Experiments' table", self.rules(old, started=None)[0])

    def test_group_needs_a_task_verdict_per_item(self):
        text = "## Round 1 — x\n**TASK (M1.2):** GO\n**TASK (M1.3):** NO-GO\n**Experiment:** I broke it on purpose.\n"
        problems = check.verdict_problems(text, "T1", ["M1.2", "M1.3"])
        self.assertEqual(problems, ["round 1: TASK (M1.3) is NO-GO"])

    def test_stamp_writes_marker_on_go_and_refuses_otherwise(self):
        self.assertEqual(names(check.check_stamp(self.repo, ["M1.1"])), ["stamp"])
        self.assertIsNone(check.read_arg(self.repo, "falsifier-go"))
        self.write("docs/features/runs/M1.1/falsifier.md", ROUND_GO)
        self.assertEqual(names(check.check_stamp(self.repo, ["M1.1"])), [])
        self.assertEqual(check.read_arg(self.repo, "falsifier-go"), self.head())

    def test_verdict_and_stamp_refuse_a_split_code_span_and_a_missing_label(self):
        # B003: M4.24, M4.26 and M4.28 stamped, then make end-task refused the file.
        path = "docs/features/runs/M1.1/falsifier.md"
        self.write(path, ROUND_GO + "### Findings\n1. run `make\ncheck` again\n")
        found = check.check_verdict(self.repo, ["M1.1"])
        lines = len(ROUND_GO.splitlines())
        self.assertEqual([(f[0], f[2], f[3]) for f in found],
                         [("verdict", path, lines + 2), ("verdict", path, lines + 3)])
        self.assertTrue(all("odd number of backticks" in f[4] for f in found))
        self.assertEqual(set(names(check.check_stamp(self.repo, ["M1.1"]))), {"stamp"})
        self.assertIsNone(check.read_arg(self.repo, "falsifier-go"))
        self.write(path, ROUND_GO.replace("**Experiment:**", "Experiment:"))
        self.assertIn("Experiment", check.check_verdict(self.repo, ["M1.1"])[0][4])
        self.write(path, ROUND_GO)
        self.assertEqual(check.check_verdict(self.repo, ["M1.1"]), [])

    def test_stamp_refuses_dirty_code_and_t0(self):
        self.write("docs/features/runs/M1.1/falsifier.md", ROUND_GO)
        self.write("tools/x.py", "x = 1\n")
        self.assertEqual(names(check.check_stamp(self.repo, ["M1.1"])), ["stamp"])
        self.assertIn("T0", check.check_stamp(self.repo, ["M1.4"])[0][4])


TWO_NO_GOS = """## Round 1 — a (first pass)
**CODE:** NO-GO
**TASK:** NO-GO
**Experiment:** I removed the guard and the test stayed green.

## Round 2 — b (re-check)
**TASK:** NO-GO
**Experiment:** I reverted the fix and the other test stayed green.

## Round 3 — c (NEW ROUND after make land)
**TASK:** GO
**Experiment:** I reverted the fix hunk again and the test went red.
"""


class RejectionTest(FalsifierTest):
    def registry(self, rejections):
        text = self.read("docs/features/registry.yaml").replace("rejections: {work: 1, tests: 0}", rejections)
        self.write("docs/features/registry.yaml", text)

    def test_more_no_go_rounds_than_rejections_names_the_reject_command(self):
        self.write("docs/features/runs/M1.1/falsifier.md", TWO_NO_GOS)
        found = check.rejection_findings(self.repo, ["M1.1"])
        self.assertEqual(len(found), 1)
        self.assertIn("2 NO-GO round(s) in falsifier.md but 1 recorded rejection(s)", found[0][4])
        self.assertIn("tools/arg.py reject M1.1 --class work|tests", found[0][4])

    def test_recorded_rejections_pass_and_a_round_with_code_and_task_no_go_counts_once(self):
        self.write("docs/features/runs/M1.1/falsifier.md", TWO_NO_GOS)
        self.registry("rejections: {work: 1, tests: 1}")
        self.assertEqual(check.rejection_findings(self.repo, ["M1.1"]), [])

    def test_a_reopened_task_archived_counts_reconcile_its_old_no_go_rounds(self):
        # M4.90: reopen pops rejections for a fresh cap, but falsifier.md continues across the reopen; the archived
        # pre-reopen counts must count too, or the old NO-GO rounds have to be re-recorded (M4.86 recorded 5).
        self.write("docs/features/runs/M1.1/falsifier.md", TWO_NO_GOS)
        self.registry("rejections: {work: 0, tests: 0}, archivedRejections: {work: 2, tests: 0}")
        self.assertEqual(check.rejection_findings(self.repo, ["M1.1"]), [])

    def test_new_round_is_not_a_no_go(self):
        self.write("docs/features/runs/M1.1/falsifier.md", TWO_NO_GOS.split("## Round 2")[0].replace("NO-GO", "GO"))
        self.registry("rejections: {work: 0, tests: 0}")
        self.assertEqual(check.rejection_findings(self.repo, ["M1.1"]), [])

    def test_a_fix_group_counts_each_id_own_task_lines(self):
        text = ("## Round 1 — a\n**TASK (M1.2):** GO\n**TASK (M1.3):** NO-GO\n**Experiment:** I broke it on purpose.\n")
        self.write("docs/features/runs/M1.2/falsifier.md", text)
        found = check.rejection_findings(self.repo, ["M1.2", "M1.3"])
        self.assertEqual(len(found), 1)
        self.assertIn("M1.3", found[0][4])

    def test_no_falsifier_file_passes(self):
        self.assertEqual(check.rejection_findings(self.repo, ["M1.4"]), [])

    def test_check_report_includes_the_rejection_finding(self):
        self.write("docs/features/runs/M1.1/falsifier.md", TWO_NO_GOS)
        messages = " ".join(f[4] for f in check.check_report(self.repo, ["M1.1"]))
        self.assertIn("tools/arg.py reject M1.1", messages)


class ReportTest(FalsifierTest):
    def ready(self):
        """Work committed, falsifier GO, stamp and check-task markers, a report quoting the experiment."""
        self.write("tools/x.py", "x = 1\n")
        sha = self.commit("tools: x")
        self.write("docs/features/runs/M1.1/falsifier.md", ROUND_GO)
        check.write_arg(self.repo, "falsifier-go", sha)
        check.write_arg(self.repo, "check-task.pass", sha)
        quote = "I reverted the fix hunk again; I expected the new test to fail; it failed with 401 != 202."
        self.write("docs/features/reports/M1.1.md", '# M1.1 — GO\nCommit(s): %s tools: x (HEAD %s)\n'
                                                    '> **Experiment:** *"%s"*\n' % (sha[:8], sha[:8], quote))
        return sha

    def test_consistent_report_passes(self):
        self.ready()
        self.assertEqual(check.check_report(self.repo, ["M1.1"]), [])

    def test_an_added_image_the_falsifier_does_not_name_fails(self):
        self.ready()
        ImagesTest.put(self, "docs/features/runs/M1.1/sleep.png", png())
        found = check.check_report(self.repo, ["M1.1"])
        self.assertEqual([(f[0], f[2]) for f in found], [("images", "docs/features/runs/M1.1/sleep.png")])

    def test_a_commit_id_not_on_head_fails_outside_the_falsifier_quote(self):
        # M4.15: make land rebased the lane, so the report named pre-rebase commits that main does not contain.
        sha = self.ready()
        # The gate skips an all-digit token, so the commit's 7-character prefix must hold a letter: vary the message.
        for attempt in range(200):
            message = "lane: pre-rebase %d" % attempt
            lane = check.git(self.repo, "commit-tree", sha + "^{tree}", "-p", sha, "-m", message).stdout.strip()
            if not lane[:7].isdigit():
                break
        self.assertFalse(lane[:7].isdigit())
        report = self.read("docs/features/reports/M1.1.md")
        self.write("docs/features/reports/M1.1.md", report + "make check GREEN at %s; 1234567 rows.\n"
                   '> *"round 2 at %s"*\n' % (lane[:7], lane[:8]))
        found = check.check_report(self.repo, ["M1.1"])
        self.assertEqual([(f[2], f[3], f[4].split(",")[0]) for f in found],
                         [("docs/features/reports/M1.1.md", 4, "cites commit %s" % lane[:7])])

    def test_invented_quote_fails(self):
        self.ready()
        text = self.read("docs/features/reports/M1.1.md").replace("401 != 202", "all good, nothing failed")
        self.write("docs/features/reports/M1.1.md", text)
        self.assertIn("quote not found", check.check_report(self.repo, ["M1.1"])[0][4])

    def test_code_after_the_stamp_fails(self):
        self.ready()
        self.write("tools/y.py", "y = 1\n")
        self.commit("tools: y")
        messages = " ".join(f[4] for f in check.check_report(self.repo, ["M1.1"]))
        self.assertIn("changed since the falsifier stamp", messages)
        self.assertIn("check-task.pass", messages)

    def stamped_with_scope(self):
        """ready() with a brief whose Scope is tools/x.py, and check-task.pass moved to HEAD after a commit."""
        self.write("docs/features/briefs/M1.1.md", "# M1.1\n\n## Scope\nTouch: `tools/x.py`.\n")
        self.ready()

    def report_after(self, path):
        """Commit one code file after the stamp, move check-task.pass to HEAD, return the report findings."""
        self.write(path, "changed = 1\n")
        sha = self.commit("tools: after the stamp")
        check.write_arg(self.repo, "check-task.pass", sha)
        text = self.read("docs/features/reports/M1.1.md").replace("(HEAD ", "(HEAD %s, was " % sha[:8])
        self.write("docs/features/reports/M1.1.md", text)
        return check.check_report(self.repo, ["M1.1"])

    def test_code_outside_the_scope_after_the_stamp_is_carried(self):
        self.stamped_with_scope()
        found = self.report_after("tools/other.py")
        self.assertEqual([f for f in found if f[1] == "FAIL"], [])
        self.assertIn("carries over 1 code file(s) changed outside the Scope", " ".join(f[4] for f in found))

    def test_code_inside_the_scope_after_the_stamp_fails(self):
        self.stamped_with_scope()
        messages = " ".join(f[4] for f in self.report_after("tools/x.py") if f[1] == "FAIL")
        self.assertIn("changed since the falsifier stamp", messages)
        self.assertIn("inside the Scope", messages)

    def test_a_shared_file_after_the_stamp_fails(self):
        self.stamped_with_scope()
        failed = [f for f in self.report_after("Makefile") if f[1] == "FAIL"]
        self.assertIn("Makefile", [f[2] for f in failed])
        self.assertIn("an implicitly shared file", " ".join(f[4] for f in failed))
        self.assertNotIn("inside the Scope", " ".join(f[4] for f in failed))

    def test_unlisted_baseline_png_fails_the_report(self):
        self.ready()
        png = check.CLIENT + "/visual/baselines/pages.spec.ts/runs-mobile-light.png"
        self.write(png, "png")
        sha = self.commit("tests: accept visual baselines for nav")
        check.write_arg(self.repo, "check-task.pass", sha)
        self.write("docs/features/reports/M1.1.md", self.read("docs/features/reports/M1.1.md").replace(
            self.head()[:8], sha[:8]) + "\n## Visual baselines\n- `gone-desktop-dark.png`: x\n")
        messages = " ".join(f[4] for f in check.check_report(self.repo, ["M1.1"]))
        self.assertIn("does not list it", messages)
        self.assertIn("did not change", messages)

    def test_missing_head_sha_fails(self):
        self.ready()
        self.write("docs/features/reports/M1.1.md", "# M1.1 — GO\nno sha here\n")
        self.assertIn("HEAD's sha", check.check_report(self.repo, ["M1.1"])[0][4])

    def experiment_report(self, lines):
        """The ready report (call ready() first) with its Experiment replaced by the given report lines."""
        head = self.head()[:8]
        self.write("docs/features/reports/M1.1.md", "# M1.1 — GO\nCommit(s): %s tools: x (HEAD %s)\n%s\n"
                   % (head, head, "\n".join(lines)))
        return " ".join(f[4] for f in check.check_report(self.repo, ["M1.1"]))

    def two_line_round(self):
        """falsifier.md whose newest round has a two-line Experiment paragraph; returns its two lines."""
        first = "I reverted the fix hunk again; I expected the new test to fail;"
        second = 'it failed with 401 != 202, and "test_guard" went red as well.'
        self.write("docs/features/runs/M1.1/falsifier.md", ROUND_GO.replace(
            "I reverted the fix hunk again; I expected the new test to fail; it failed with 401 != 202.",
            first + "\n" + second))
        return first, second

    def test_truncated_experiment_quote_fails(self):
        self.ready()
        first, _ = self.two_line_round()
        messages = self.experiment_report(['> **Experiment:** *"%s"*' % first])
        self.assertIn("not round 2's Experiment paragraph", messages)

    def test_older_round_experiment_fails(self):
        self.ready()
        self.ready()
        old = "I removed the guard; I expected a red test; the test went red."
        messages = self.experiment_report(['> **Experiment:** *"%s"*' % old])
        self.assertIn("not round 2's Experiment paragraph", messages)

    def test_missing_experiment_fails(self):
        self.ready()
        messages = self.experiment_report(["> **Verdict:** TASK: GO (round 2)"])
        self.assertIn("has no '> **Experiment:**' line", messages)

    def test_wrapped_full_experiment_passes(self):  # passes-at-base: the new rule must keep accepting a full quote
        self.ready()
        first, second = self.two_line_round()
        self.assertEqual(self.experiment_report(['> **Verdict:** TASK: GO (round 2)', '> **Experiment:** *"' + first,
                                                 "> " + second + '"*']), "")

    def test_t0_needs_no_falsifier(self):
        self.write("docs/x.md", "x\n")
        sha = self.commit("docs: x")
        check.write_arg(self.repo, "check-task.pass", sha)
        self.write("docs/features/reports/M1.4.md", "# M1.4 — GO\nCommit(s): %s docs: x\n" % sha[:8])
        self.assertEqual(check.check_report(self.repo, ["M1.4"]), [])


class WorkRootTest(unittest.TestCase):
    def test_work_root_is_the_physical_path_so_dotnet_matches_editorconfig_sections(self):
        # macOS /tmp is a link to /private/tmp; a build from /tmp/... sees sources as /private/tmp/... and the
        # repository .editorconfig sections stop matching (CS1591 and every other severity override come back)
        self.assertEqual(check.WORK_ROOT, os.path.realpath(check.WORK_ROOT))
        self.assertTrue(check.WORK_ROOT.endswith(os.sep + "autonomics"))


class WorkflowRootTest(RepoCase):
    """A linked worktree reads workflow files in the main worktree; its stamps stay in its own arg folder."""

    def setUp(self):
        super().setUp()
        self.write(check.REGISTRY, REGISTRY.replace("M1.1", "M1.9"))  # the lane's copy never learns of M1.1
        self.commit("docs: registry")
        self.wt = self.add_worktree()
        self.write(check.REGISTRY, REGISTRY)
        self.write("docs/features/runs/M1.1/falsifier.md", ROUND_GO)

    def test_workflow_root_is_the_main_worktree_from_anywhere(self):
        for where in (self.repo, os.path.join(self.repo, "docs", "features"), self.wt,
                      os.path.join(self.wt, "docs", "features")):
            self.assertEqual(check.workflow_root(where), self.repo, where)
        self.assertEqual([t["id"] for t in check.load_registry(self.wt)["tasks"]][0], "M1.1")

    def test_a_stamp_in_a_lane_reads_main_and_writes_the_lanes_own_marker(self):
        self.assertEqual(names(check.check_stamp(self.wt, ["M1.1"])), [])
        head = sh(self.wt, "rev-parse", "HEAD").strip()
        self.assertEqual(check.read_arg(self.wt, "falsifier-go"), head)
        self.assertNotEqual(check.arg_file(self.wt, "falsifier-go"), check.arg_file(self.repo, "falsifier-go"))
        self.assertIsNone(check.read_arg(self.repo, "falsifier-go"))
        check.write_arg(self.wt, "check-task.pass", head)
        quote = "I reverted the fix hunk again; I expected the new test to fail; it failed with 401 != 202."
        self.write("docs/features/reports/M1.1.md", '# M1.1 — GO\nCommit(s): %s (HEAD)\n> **Experiment:** *"%s"*\n'
                   % (head[:8], quote))
        self.assertEqual(check.check_report(self.wt, ["M1.1"]), [])

    def test_verdict_and_stamp_in_a_lane_lint_mains_copy(self):
        self.write("docs/features/runs/M1.1/falsifier.md", ROUND_GO + "### Observations\na split `code\nspan` here\n")
        self.assertFalse(os.path.exists(os.path.join(self.wt, "docs/features/runs/M1.1/falsifier.md")))
        self.assertIn("odd number of backticks", check.check_verdict(self.wt, ["M1.1"])[0][4])
        self.assertEqual(set(names(check.check_stamp(self.wt, ["M1.1"]))), {"stamp"})
        self.assertIsNone(check.read_arg(self.wt, "falsifier-go"))
        self.write("docs/features/runs/M1.1/falsifier.md", ROUND_GO)
        self.assertEqual(check.check_verdict(self.wt, ["M1.1"]), [])

    def test_redaction_rules_and_the_work_dir_follow_the_main_worktree(self):
        self.write("resources/redact.json", json.dumps([["main-secret", "x"]]))
        self.assertEqual([p.pattern for p, _ in check.redact_rules(self.wt)], ["main-secret"])
        os.makedirs(os.path.join(self.wt, "resources"))
        with open(os.path.join(self.wt, "resources", "redact.json"), "w", encoding="utf-8") as f:
            f.write(json.dumps([["lane-secret", "y"]]))
        self.assertEqual([p.pattern for p, _ in check.redact_rules(self.wt)], ["lane-secret"])
        with tempfile.TemporaryDirectory() as work, mock.patch.object(check, "WORK_ROOT", work):
            self.assertEqual(check.work_dir(self.wt, "logs"), os.path.join(work, os.path.basename(self.repo), "logs"))


class DeployGateTest(RepoCase):
    def test_gate(self):
        self.assertEqual(names(check.check_deploy_gate(self.repo, None)), ["deploy-gate"])
        self.assertEqual(names(check.check_deploy_gate(self.repo, "hotfix approved")), [])
        check.write_arg(self.repo, "check-batch.pass", self.head())
        self.assertEqual(names(check.check_deploy_gate(self.repo, None)), [])
        self.write("src/a.cs", "class A {}\n")
        self.assertEqual(names(check.check_deploy_gate(self.repo, None)), ["deploy-gate"])


class DeployE2eSummaryTest(unittest.TestCase):
    """check_deploy judges the in-cluster end-to-end summary, never the unit-test summary earlier in deploy.log."""

    UNIT = "Test run summary: Passed!\n  total: 1451\n  failed: 0\n  succeeded: 1451\n"
    MARKER = "🔬 Running end-to-end tests in-cluster...\n"

    @staticmethod
    def e2e(total, failed=0):
        """The MTP summary lines as skaffold verify prefixes them."""
        return "".join("[autonomics-e2e] %s\n" % line for line in (
            "Test run summary: Passed! - /app/Autonomics.EndToEndTests.dll (net11.0|arm64)",
            "  total: %d" % total, "  failed: %d" % failed, "  succeeded: %d" % (total - failed)))

    def deploy(self, text, code=0):
        """check_deploy over a deploy.log holding text and a make deploy that exits with code."""
        with tempfile.TemporaryDirectory() as tmp:
            log = os.path.join(tmp, "deploy.log")
            with open(log, "w", encoding="utf-8") as f:
                f.write(text)
            with mock.patch.object(check, "run_logged", return_value=(code, log)):
                return check.check_deploy(tmp)

    def test_summary_found_reports_the_count_and_the_sync_line(self):
        found = self.deploy(self.UNIT + self.MARKER + self.e2e(31, 0) + "ok    sync run 23 succeeded (40 daily)\n")
        self.assertEqual(names(found), [])
        text = " ".join(f[-1] for f in found)
        self.assertIn("31", text)
        self.assertIn("sync run 23 succeeded", text)

    def test_missing_or_zero_summary_fails(self):
        self.assertEqual(names(self.deploy(self.UNIT + self.MARKER + "[autonomics-e2e] [e2e] exit code: 0\n")),
                         ["deploy"])
        self.assertEqual(names(self.deploy(self.UNIT + self.MARKER + self.e2e(0))), ["deploy"])

    def test_unit_summary_without_an_e2e_summary_fails(self):
        self.assertEqual(names(self.deploy(self.UNIT)), ["deploy"])
        self.assertEqual(names(self.deploy(self.UNIT + self.MARKER)), ["deploy"])


class SuiteTest(unittest.TestCase):
    def test_suite_findings(self):
        self.assertEqual(names(check.suite_findings("tests-py", 0, "Ran 3 tests in 0.1s\n\nOK\n"), "INFO"),
                         ["tests-py"])
        bad = check.suite_findings("tests-py", 1, "FAIL: test_x (m.C.test_x)\nRan 3 tests\nFAILED (failures=1)\n")
        self.assertEqual(len(names(bad)), 2)
        self.assertEqual(names(check.suite_findings("tests-py", 1, "ImportError: nope\n")), ["tests-py"] * 2)

    def test_snapshot_findings(self):
        self.assertEqual(check.snapshot_findings("t", ("", {}), ("", {}), "x"), [])
        self.assertEqual(names(check.snapshot_findings("t", ("", {}), (" M a", {"a": "1"}), "x")), ["t"])


class TreeSnapshotTest(CtxCase):
    def findings(self, action):
        """tree-unchanged findings between a snapshot now and one after action()."""
        first = check.tree_snapshot(self.repo)
        action()
        return check.snapshot_findings("tree-unchanged", first, check.tree_snapshot(self.repo), "the tests")

    def test_inert_workflow_files_are_ignored(self):
        self.write("docs/features/briefs/M9.1.md", "old\n")
        self.write("docs/features/registry.yaml", "a: 1\n")
        self.commit("docs: seed")
        self.write("docs/features/briefs/M9.1.md", "old\nmore\n")

        def touch():
            self.write("docs/features/briefs/M9.1.md", "changed\n")
            self.write("docs/features/briefs/M9.2.md", "new\n")
            self.write("docs/features/registry.yaml", "a: 2\n")

        self.assertEqual(self.findings(touch), [])

    def test_inert_commit_between_snapshots_is_ignored(self):  # passes-at-base: a commit leaves status unchanged
        def commit():
            self.write("docs/features/briefs/M9.3.md", "new\n")
            self.commit("docs: brief")

        self.assertEqual(self.findings(commit), [])

    def test_source_changes_still_fail(self):  # passes-at-base: control, source edits failed before too
        self.write("src/a.cs", "class A {}\n")
        self.commit("api: seed")

        def touch():
            self.write("src/a.cs", "class B {}\n")
            self.write("src/b.cs", "class C {}\n")

        self.assertEqual(names(self.findings(touch)), ["tree-unchanged"] * 2)


class TestsChangedTest(CtxCase):
    def test_bootstrap_notes_and_full_fails(self):
        self.write("src/Autonomics/A.cs", "class A {}\n")
        ctx = self.ctx()
        self.assertEqual(names(check.check_tests_changed(ctx, "bootstrap"), "INFO"), ["tests-changed"])
        self.assertEqual(names(check.check_tests_changed(ctx, "full")), ["tests-changed"])
        self.write("src/Autonomics.Tests/ATests.cs", "class T {}\n")
        self.assertEqual(check.check_tests_changed(self.ctx(), "full"), [])

    def committed(self, path, text):
        """A committed file; BASE is that commit."""
        self.write(path, text)
        self.commit("tools: seed")
        self.base = self.head()

    def test_a_comment_only_change_is_not_code(self):
        self.committed("src/Autonomics/A.cs", "class A\n{\n}\n")
        self.committed("tools/x.py", "VALUE = 1\n")
        self.committed("src/Autonomics/ClientApp/src/a.ts", "export const a = 1;\n")
        self.write("src/Autonomics/A.cs", "// the type\n/// <summary>A.</summary>\n/* one\n * two */\n\n"
                   "class A\n{\n}\n")
        self.write("tools/x.py", "# a note\n\nVALUE = 1\n")
        self.write("src/Autonomics/ClientApp/src/a.ts", "/** a */\n// b\nexport const a = 1;\n")
        self.assertEqual(check.check_tests_changed(self.ctx(), "full"), [])

    # passes-at-base: guard, BASE failed every code change without a test; the comment rule must not weaken it
    def test_a_code_line_next_to_a_comment_still_fails(self):
        self.committed("src/Autonomics/A.cs", "class A\n{\n}\n")
        self.committed("tools/x.py", "VALUE = 1\n")
        self.write("src/Autonomics/A.cs", "// the type\nclass A\n{\n\tint x;\n}\n")
        self.write("tools/x.py", "# a note\nVALUE = 2\n")
        found = check.check_tests_changed(self.ctx(), "full")
        self.assertEqual(names(found), ["tests-changed"])
        self.assertIn("2 code files changed", found[0][4])

    # passes-at-base: guard, BASE counted every changed file as code; pins the comment rule's edges
    def test_python_docstring_and_block_comment_code_after_it_count_as_code(self):
        self.committed("tools/x.py", "VALUE = 1\n")
        self.committed("src/Autonomics/A.cs", "class A {}\n")
        self.write("tools/x.py", '"""A docstring."""\nVALUE = 1\n')
        self.write("src/Autonomics/A.cs", "/* a\n b */ int x;\nclass A {}\n")
        self.assertEqual(names(check.check_tests_changed(self.ctx(), "full")), ["tests-changed"])
        self.assertIn("2 code files changed", check.check_tests_changed(self.ctx(), "full")[0][4])

    def test_the_repository_profile_is_full(self):
        self.assertEqual(check.profile(ROOT), "full")

    def test_profile_is_read_and_validated(self):
        self.assertEqual(check.profile(self.repo), "full")
        self.write("tools/check.toml", 'profile = "bootstrap"\n')
        self.assertEqual(check.profile(self.repo), "bootstrap")
        self.write("tools/check.toml", 'profile = "loose"\n')
        with self.assertRaises(check.UsageError):
            check.profile(self.repo)


class ScopeFindingsTest(RepoCase):
    """The Touch: line of a brief names paths the lane check can match (M4.14, M4.16, M4.34, M5.3-M5.5)."""

    def setUp(self):
        super().setUp()
        for path in ("Makefile", "docs/architecture/GARMIN.md", "src/App.Garmin/Auth/GarminResponse.cs",
                     "src/App/ClientApp/src/shell/Banner.tsx", "src/App.Models/Dto.cs", "tools/x.py"):
            self.write(path, "x\n")
        self.commit("chore: tree")

    def findings(self, touch):
        """scope_findings of a brief whose Scope is the given lines."""
        return check.scope_findings(self.repo, "# M9.1\n\n## Scope\n%s\nDo not touch: `deploy/`.\n" % touch)

    def test_each_unreadable_shape_is_named_once(self):
        for touch, expected in (
                ("Touch (2): `Makefile`, `src/App.Garmin/x.cs`", "has no `Touch:` line"),
                ("Touch: src/App.Garmin/Auth/GarminResponse.cs and `Makefile`",
                 "`src/App.Garmin/Auth/GarminResponse.cs` is not backticked"),
                ("Touch: the files above", "names no path"),
                ("Touch: `GarminResponse.cs`", "did you mean `src/App.Garmin/Auth/GarminResponse.cs`?"),
                ("Touch: `ClientApp/src/shell/Banner.tsx`", "did you mean `src/App/ClientApp/src/shell/Banner.tsx`?"),
                ("Touch: `shell/`", "did you mean `src/App/ClientApp/src/shell/`?"),
                ("Touch: `deploy/scripts/{deploy,migrate}.sh`", "is a brace set"),
                ("Touch: `src/App.Models`", "is a directory: end it with /"),
                ("Touch: `/data/x.json`", "is not a path from the repo root"),
                ("Touch: `api/new.ts`", "its first folder is not there")):
            found = self.findings(touch)
            self.assertEqual(len(found), 1, (touch, found))
            self.assertIn(expected, found[0], touch)

    def test_full_paths_new_files_and_the_legal_short_forms_pass(self):
        self.assertEqual(self.findings(
            "Touch: `src/App.Garmin/Auth/GarminResponse.cs`, `src/App.Garmin/Auth/NewFile.cs` (new),\n"
            "`tools/compose/scheduler/Dockerfile` (new), `src/App.Models/`, `src/App/ClientApp/src/shell/*.tsx`,\n"
            "`Makefile`, `GARMIN.md`, `LICENSE` (new), `wireContract.json`,\n"
            "`src/App.Garmin/Auth/GarminResponse.cs:12`"),
            [])
        self.assertEqual(check.scope_findings(self.repo, "# M9.1\nno scope section\n"), [])


class FailAtBaseTest(CtxCase):
    def test_new_test_passing_at_base_fails_and_red_one_passes(self):
        self.write("tools/tests/test_x.py", "import unittest\n\n\nclass T(unittest.TestCase):\n"
                                            "    def test_old(self):\n        pass\n")
        self.commit("tests: old")
        self.base = self.head()
        self.write("tools/x.py", "VALUE = 2\n")
        self.write("tools/tests/test_x.py", "import os\nimport sys\nimport unittest\n\n"
                   "sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))\n\n\n"
                   "class T(unittest.TestCase):\n    def test_old(self):\n        pass\n\n"
                   "    def test_vacuous(self):\n        self.assertTrue(True)\n\n"
                   "    def test_real(self):\n        import x\n        self.assertEqual(x.VALUE, 2)\n")
        found = check.check_tests_fail_at_base(self.ctx())
        self.assertEqual([(f[0], f[4].split()[0]) for f in found if f[1] == "FAIL"],
                         [("tests-fail-at-base", "test_x.T.test_vacuous")])

    def test_make_check_runs_new_python_tests_at_base(self):
        # M3.32: a process commit's Python test that passed at BASE was seen only by check-batch.
        self.old_test_file()
        self.write("tools/x.py", "VALUE = 2\n")
        self.write("tools/tests/test_x.py", "import unittest\n\n\nclass T(unittest.TestCase):\n"
                   "    def test_old(self):\n        pass\n\n"
                   "    def test_vacuous(self):\n        self.assertTrue(True)\n")
        quick = {names[0]: func for names, func, _ in check.QUICK_CHECKS}["tests-fail-at-base"]
        found = quick(self.ctx())
        self.assertEqual([(f[1], f[4].split()[0]) for f in found], [("FAIL", "test_x.T.test_vacuous")])

    def old_test_file(self):
        """A committed test file with one test; BASE is that commit."""
        self.write("tools/tests/test_x.py", "import unittest\n\n\nclass T(unittest.TestCase):\n"
                                            "    def test_old(self):\n        pass\n")
        self.commit("tests: old")
        self.base = self.head()

    def test_a_test_only_change_with_no_batch_open_is_not_judged_at_base(self):
        # M3.18: the fix lives in a test helper, so BASE with the changed tests copied in is HEAD.
        self.old_test_file()
        self.write("tools/tests/helpers.py", "def fold(text):\n    return text.strip()\n")
        self.write("tools/tests/test_x.py", "import unittest\n\nfrom helpers import fold\n\n\n"
                   "class T(unittest.TestCase):\n    def test_old(self):\n        pass\n\n"
                   "    def test_fold(self):\n        self.assertEqual(fold(' a '), 'a')\n")
        self.write("docs/features/runs/M9.1/falsifier.md", "# M9.1\n")
        found = check.check_tests_fail_at_base(self.ctx())
        self.assertEqual([f[1] for f in found], ["INFO"])
        self.assertIn("test-only change, 1 new Python tests", found[0][4])
        self.assertIn("no batch base is open", found[0][4])

    def lock_test(self, waiver=""):
        """A batch opened before tools/lock.toml existed; an earlier task added tools/x.py; this task (BASE after it)
        adds only tests: a lock of the old config and a test of the earlier task's module."""
        self.write("tools/lock.toml", "value = 1\n")
        self.commit("tools: config")
        check.write_arg(self.repo, "batch-base", self.head())
        self.write("tools/x.py", "VALUE = 2\n")
        self.old_test_file()
        self.write("tools/tests/test_x.py", "import os\nimport sys\nimport unittest\n\n"
                   "ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')\n"
                   "sys.path.insert(0, os.path.join(ROOT, 'tools'))\n\n\n"
                   "class T(unittest.TestCase):\n    def test_old(self):\n        pass\n\n%s"
                   "    def test_lock(self):\n"
                   "        with open(os.path.join(ROOT, 'tools/lock.toml'), encoding='utf-8') as f:\n"
                   "            self.assertEqual(f.read(), 'value = 1\\n')\n\n"
                   "    def test_earlier_task(self):\n        import x\n        self.assertEqual(x.VALUE, 2)\n"
                   % waiver)
        return check.check_tests_fail_at_base(self.ctx())

    def test_a_test_only_lock_that_passes_at_the_batch_base_fails_now(self):
        # M3.13, M2.31: a test-only task's lock of existing config was INFO at check-task and RED at check-batch.
        found = self.lock_test()
        self.assertEqual([(f[1], f[4].split()[0]) for f in found if f[1] == "FAIL"], [("FAIL", "test_x.T.test_lock")])
        self.assertIn("make check-batch will fail it", [f for f in found if f[1] == "FAIL"][0][4])

    def test_a_waived_test_only_lock_passes_and_is_counted_apart(self):
        found = self.lock_test("    # passes-at-base: locks the config value\n")
        self.assertEqual([f[1] for f in found], ["INFO", "INFO"])
        self.assertRegex(found[1][4], r"^1 new Python tests fail at the batch base \w{8}, 1 waived")

    def test_at_check_batch_an_all_test_only_batch_stays_unjudged(self):
        self.old_test_file()
        check.write_arg(self.repo, "batch-base", self.base)
        self.write("tools/tests/test_x.py", "import unittest\n\n\nclass T(unittest.TestCase):\n"
                   "    def test_old(self):\n        pass\n\n    def test_new(self):\n        pass\n")
        found = check.check_tests_fail_at_base(self.ctx())
        self.assertEqual([f[1] for f in found], ["INFO"])
        self.assertIn("no batch base is open", found[0][4])

    def test_a_waived_test_is_counted_apart(self):
        self.old_test_file()
        self.write("tools/x.py", "VALUE = 2\n")
        self.write("tools/tests/test_x.py", "import unittest\n\n\nclass T(unittest.TestCase):\n"
                   "    def test_old(self):\n        pass\n\n"
                   "    # passes-at-base: pure refactor of the old check\n"
                   "    def test_same(self):\n        self.assertTrue(True)\n")
        found = check.check_tests_fail_at_base(self.ctx())
        self.assertEqual([f[1] for f in found], ["INFO"])
        self.assertEqual(found[0][4], "0 new Python tests fail at BASE, 1 waived (passes-at-base)")


CS_BASE = ("namespace Demo.Tests;\n\npublic class WidgetTests\n{\n\t[Fact]\n\tpublic void Old()\n\t{\n\t}\n}\n")
CS_PROJECT = "src/Demo.Tests"
CS_FILE = CS_PROJECT + "/WidgetTests.cs"


def cs_head(*methods):
    """WidgetTests.cs at HEAD: the old test plus the given method sources (each one a tab-indented block)."""
    return "namespace Demo.Tests;\n\npublic class WidgetTests\n{\n\t[Fact]\n\tpublic void Old()\n\t{\n\t}\n" + \
        "".join("\n" + m for m in methods) + "}\n"


class CsParserTest(CtxCase):
    def test_fact_and_theory_with_many_attribute_lines_are_found(self):
        lines = ("namespace Demo.Tests;\n\npublic class WidgetTests\n{\n\t[Fact]\n\tpublic void A()\n\t{\n\t}\n\n"
                 "\t[Theory]\n\t[InlineData(1)]\n\t[InlineData(2)]\n\n\t// a note\n\t[InlineData(\n\t\t3)]\n"
                 "\t[Trait(\"Kind\", \"x\")]\n\tpublic async Task<int> B(int n)\n\t{\n\t}\n}\n").splitlines()
        found = check.cs_test_methods(lines)
        self.assertEqual(sorted(found), ["Demo.Tests.WidgetTests.A", "Demo.Tests.WidgetTests.B"])
        self.assertEqual(found["Demo.Tests.WidgetTests.B"], (10, 10, 18))
        self.assertEqual(found["Demo.Tests.WidgetTests.A"], (5, 5, 6))

    def test_a_char_literal_bracket_does_not_hide_the_tests_after_it(self):
        lines = ("namespace N;\n\npublic class C\n{\n\t[Theory]\n\t[InlineData('[')]\n\t[InlineData(\"]]\")]\n"
                 "\tpublic void A(char c)\n\t{\n\t}\n\n\t[Fact]\n\tpublic void B()\n\t{\n\t}\n}\n").splitlines()
        self.assertEqual(sorted(check.cs_test_methods(lines)), ["N.C.A", "N.C.B"])

    def test_an_expression_bodied_test_does_not_read_the_next_tests_waiver(self):
        lines = ("namespace N;\n\npublic class C\n{\n\t[Fact]\n\tpublic void A() => X();\n\n"
                 "\t// passes-at-base: for B\n\t[Fact]\n\tpublic void B()\n\t{\n\t}\n}\n").splitlines()
        found = check.cs_test_methods(lines)
        self.assertFalse(check.cs_waived(lines, found["N.C.A"][1], found["N.C.A"][2]))
        self.assertTrue(check.cs_waived(lines, found["N.C.B"][1], found["N.C.B"][2]))

    def test_new_existing_and_renamed_methods(self):
        self.write(CS_FILE, CS_BASE)
        self.commit("tests: seed")
        self.base = self.head()
        head = cs_head("\t[Fact]\n\tpublic void Added()\n\t{\n\t}\n",
                       "\t[Theory]\n\t[InlineData(1)]\n\tpublic void AlsoAdded(int n)\n\t{\n\t}\n")
        self.write(CS_FILE, head.replace("public void Old()", "public void Renamed()"))
        found = check.new_cs_methods(self.ctx(), CS_FILE)
        self.assertEqual([m[0] for m in found], ["Demo.Tests.WidgetTests.Renamed", "Demo.Tests.WidgetTests.Added",
                                                 "Demo.Tests.WidgetTests.AlsoAdded"])

    def test_a_method_whose_attribute_line_was_not_added_is_not_new(self):
        self.write(CS_FILE, CS_BASE)
        self.commit("tests: seed")
        self.base = self.head()
        self.write(CS_FILE, CS_BASE.replace("\t{\n\t}", "\t{\n\t\tvar x = 1;\n\t}"))
        self.assertEqual(check.new_cs_methods(self.ctx(), CS_FILE), [])

    def test_both_waiver_placements_waive_and_a_bare_marker_does_not(self):
        head = "namespace N;\n\npublic class C\n{\n"
        above = head + "\t// passes-at-base: pins the contract\n\t[Fact]\n\tpublic void A()\n\t{\n\t}\n}\n"
        body = head + "\t[Fact]\n\tpublic void A()\n\t{\n\t\t// passes-at-base: pins it\n\t}\n}\n"
        bare = above.replace("passes-at-base: pins the contract", "passes-at-base:")
        for text, waived in ((above, True), (body, True), (bare, False)):
            lines = text.splitlines()
            _, (_, first, decl) = next(iter(check.cs_test_methods(lines).items()))
            self.assertEqual(check.cs_waived(lines, first, decl), waived, text)


class XunitReportTest(unittest.TestCase):
    def report(self, *cases):
        """The path of an xunit report holding (type, method, result) cases."""
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        body = "".join('<test name="n" type="%s" method="%s" result="%s" />' % case for case in cases)
        path = os.path.join(tmp.name, "report.xml")
        with open(path, "w", encoding="utf-8") as f:
            f.write("<assemblies><assembly><collection>%s</collection></assembly></assemblies>" % body)
        return path

    def test_a_theory_passes_only_when_every_case_passed_and_a_skip_is_a_pass(self):
        outcome = check.xunit_passes(self.report(("N.C", "T", "Pass"), ("N.C", "T", "Fail"), ("N.C", "U", "Pass"),
                                                 ("N.C", "U", "Pass"), ("N.C", "S", "Skip")))
        self.assertEqual(outcome, {"N.C.T": False, "N.C.U": True, "N.C.S": True})

    def test_an_id_with_no_test_element_is_absent(self):
        self.assertNotIn("N.C.Missing", check.xunit_passes(self.report(("N.C", "T", "Pass"))))


class CsAtBaseTest(CtxCase):
    """The orchestration with dotnet faked: restore, build and test answer per scenario, git runs for real."""

    def setUp(self):
        super().setUp()
        self.write(CS_PROJECT + "/Demo.Tests.csproj", "<Project />\n")
        self.write(CS_FILE, CS_BASE)
        self.write("src/Demo/Widget.cs", "class Widget {}\n")
        self.commit("tests: seed")
        self.base = self.head()
        self.write("src/Demo/Widget.cs", "class Widget { int x; }\n")
        self.calls = []
        self.restore = self.build = 0
        self.results = {}
        self.write_report = True
        self.timeout = ""
        self.build_text = ""
        real = check.run_cmd

        def fake(cmd, cwd, env=None, timeout=None):
            if cmd[0] != "dotnet":
                return real(cmd, cwd, env, timeout)
            self.calls.append(cmd[1])
            if cmd[1] == self.timeout:
                raise subprocess.TimeoutExpired(cmd, 1)
            if cmd[1] == "test":
                ids = [cmd[i + 1] for i, word in enumerate(cmd) if word == "--filter-method"]
                results = cmd[cmd.index("--results-directory") + 1]
                if self.write_report:
                    os.makedirs(results, exist_ok=True)
                    body = "".join('<test type="%s" method="%s" result="%s" />' % (
                        tid.rpartition(".")[0], tid.rpartition(".")[2], self.results[tid])
                        for tid in ids if tid in self.results)
                    with open(os.path.join(results, "report.xml"), "w", encoding="utf-8") as f:
                        f.write("<assemblies><assembly>%s</assembly></assemblies>" % body)
                return subprocess.CompletedProcess(cmd, 0, "", "")
            code = self.restore if cmd[1] == "restore" else self.build
            text = self.build_text or {"restore": "error NU1101: unable to find",
                                       "build": "Foo.cs(1,1): error CS0103: nope"}[cmd[1]]
            return subprocess.CompletedProcess(cmd, code, text if code else "", "")

        patcher = mock.patch.object(check, "run_cmd", fake)
        patcher.start()
        self.addCleanup(patcher.stop)

    def run_check(self, *methods):
        """check_tests_fail_at_base over a WidgetTests.cs that adds the given methods."""
        self.write(CS_FILE, cs_head(*methods))
        return check.check_tests_fail_at_base(self.ctx())

    VACUOUS = "\t[Fact]\n\tpublic void Vacuous()\n\t{\n\t}\n"

    def test_a_vacuous_test_fails_at_its_attribute_line(self):
        self.results["Demo.Tests.WidgetTests.Vacuous"] = "Pass"
        found = self.run_check(self.VACUOUS)
        self.assertEqual([(f[0], f[1], f[2], f[3]) for f in found], [("tests-fail-at-base", "FAIL", CS_FILE, 10)])
        self.assertIn("Demo.Tests.WidgetTests.Vacuous passes at BASE", found[0][4])
        self.assertEqual(self.calls, ["restore", "build", "test"])

    def test_make_check_judges_new_csharp_tests_and_check_task_adds_no_second_run(self):
        # M3.35: M6.7 and M6.32 got falsifier GO, then check-task failed on a missing passes-at-base line.
        self.results["Demo.Tests.WidgetTests.Vacuous"] = "Pass"
        self.write(CS_FILE, cs_head(self.VACUOUS))
        quick = {names[0]: func for names, func, _ in check.QUICK_CHECKS}["tests-fail-at-base"]
        found = quick(self.ctx())
        self.assertEqual([(f[1], f[3]) for f in found], [("FAIL", 10)])
        self.assertIn("passes at BASE", found[0][4])
        with open(check.__file__, encoding="utf-8") as f:
            task_level = f.read().split("def run_task(", 1)[1].split("\ndef ", 1)[0]
        self.assertNotIn("tests-fail-at-base", task_level)

    def test_a_red_test_leaves_only_the_count_and_a_waived_one_is_counted_apart(self):
        self.results["Demo.Tests.WidgetTests.Vacuous"] = "Fail"
        found = self.run_check(self.VACUOUS)
        self.assertEqual([(f[1], f[4]) for f in found],
                         [("INFO", "1 new C# tests fail at BASE, 0 waived (passes-at-base)")])
        self.results["Demo.Tests.WidgetTests.Vacuous"] = "Pass"
        found = self.run_check("\t// passes-at-base: pins the contract\n" + self.VACUOUS)
        self.assertEqual([(f[1], f[4]) for f in found],
                         [("INFO", "0 new C# tests fail at BASE, 1 waived (passes-at-base)")])

    def test_a_project_that_does_not_compile_counts_its_tests_as_failing_and_names_itself(self):
        self.build = 1
        self.results["Demo.Tests.WidgetTests.Vacuous"] = "Pass"
        found = self.run_check(self.VACUOUS)
        self.assertEqual([f[1] for f in found], ["INFO", "INFO"])
        self.assertIn("Demo.Tests does not compile at BASE", found[0][4])
        self.assertNotIn("test", self.calls)

    def test_a_restore_error_is_a_fail_of_the_check_and_never_builds(self):
        self.restore = 1
        found = self.run_check(self.VACUOUS)
        self.assertEqual(names(found), ["tests-fail-at-base"])
        self.assertIn("dotnet restore failed at BASE", found[0][4])
        self.assertEqual(self.calls, ["restore"])

    def test_a_build_failure_without_a_compile_error_and_a_timeout_are_fails_not_red_tests(self):
        self.build = 2
        self.build_text = "MSB4018: the task failed unexpectedly"
        found = self.run_check(self.VACUOUS)
        self.assertEqual(names(found), ["tests-fail-at-base"])
        self.assertIn("without a compile error", found[0][4])
        self.build = 0
        self.timeout = "build"
        found = self.run_check(self.VACUOUS)
        self.assertEqual(names(found), ["tests-fail-at-base"])
        self.assertIn("timeout", found[0][4])
        self.timeout = "test"
        self.results["Demo.Tests.WidgetTests.Vacuous"] = "Pass"
        found = self.run_check(self.VACUOUS)
        self.assertEqual(names(found), ["tests-fail-at-base"])
        self.assertIn("timeout", found[0][4])

    def test_a_missing_report_and_an_id_absent_from_it_fail(self):
        self.write_report = False
        found = self.run_check(self.VACUOUS)
        self.assertEqual(names(found), ["tests-fail-at-base"])
        self.assertIn("no readable xunit report", found[0][4])
        self.write_report = True
        found = self.run_check(self.VACUOUS)
        self.assertEqual(names(found), ["tests-fail-at-base"])
        self.assertIn("no entry in the BASE test report", found[0][4])

    def test_a_test_only_change_is_judged_at_the_batch_base(self):
        # M2.31: a C# lock test of existing config, test-only at check-task, passes at the batch base.
        check.write_arg(self.repo, "batch-base", self.base)
        self.commit("tests: an earlier task changes Widget")
        self.base = self.head()
        self.results = {"Demo.Tests.WidgetTests.Vacuous": "Pass"}
        found = self.run_check(self.VACUOUS)
        self.assertEqual(self.calls, ["restore", "build", "test"])
        self.assertEqual([f[1] for f in found], ["INFO", "FAIL"])
        self.assertIn("passes at the batch base", found[1][4])

    def test_a_test_only_change_that_does_not_compile_at_the_batch_base_counts_as_failing(self):
        # The test uses a type an earlier task of the batch added: check-batch reads that as red, so does check-task.
        check.write_arg(self.repo, "batch-base", self.base)
        self.commit("tests: an earlier task changes Widget")
        self.base = self.head()
        self.build = 1
        found = self.run_check(self.VACUOUS)
        self.assertEqual(self.calls, ["restore", "build"])
        self.assertEqual([f[1] for f in found], ["INFO", "INFO", "INFO"])
        self.assertRegex(found[1][4], r"does not compile at the batch base \w{8}: its 1 new tests count as failing")

    def test_a_test_only_change_is_not_judged_and_end_to_end_projects_are_left_out(self):
        self.write("src/Demo/Widget.cs", "class Widget {}\n")
        found = self.run_check(self.VACUOUS)
        self.assertEqual([f[1] for f in found], ["INFO"])
        self.assertIn("test-only change, 0 new Python tests, 1 new C# tests", found[0][4])
        self.assertEqual(self.calls, [])
        self.write("src/Demo.EndToEndTests/E2eTests.cs",
                   "namespace E;\npublic class T\n{\n\t[Fact]\n\tpublic void X()\n\t{\n\t}\n}\n")
        self.assertEqual(list(check.new_cs_tests(self.ctx())), [CS_PROJECT])


class RunTaskWiringTest(unittest.TestCase):
    def test_the_gate_runs_one_tests_fail_at_base_check_and_no_stub_remains(self):
        self.assertFalse(hasattr(check, "check_cs_fail_at_base"))
        with open(check.__file__, encoding="utf-8") as f:
            self.assertNotIn("not implemented yet", f.read())


class WrapTest(RepoCase):
    """check.py wrap: only the lines the width rule flags are split, never inside a code span (item 9, 2026-12-13)."""

    SPAN = "`git -C /tmp/autonomics/Autonomics/worktrees/falsify-M6.33 diff --stat`"

    def test_a_list_item_wraps_under_its_marker_and_a_quote_keeps_its_marker(self):
        item = "- " + " ".join(["fact"] * 40)
        lines = check.wrap_line(item)
        self.assertGreater(len(lines), 1)
        self.assertTrue(all(len(line) <= 120 for line in lines))
        self.assertTrue(all(line.startswith("  fact") for line in lines[1:]))
        self.assertEqual(" ".join(line.strip(" -") for line in lines), item[2:])
        quote = "> **Experiment:** I did " + " ".join([self.SPAN] * 3) + " and it held."
        lines = check.wrap_line(quote)
        self.assertTrue(all(line.startswith("> ") and line.count("`") % 2 == 0 for line in lines))
        self.assertEqual(sum(line.count(self.SPAN) for line in lines), 3)

    def test_tables_fences_headings_front_matter_and_short_lines_stay(self):
        wide = " ".join(["cell"] * 40)
        text = "---\nname: %s\n---\n# %s\n| %s |\n```\n%s\n```\nshort line\n" % (wide, wide, wide, wide)
        self.assertEqual(check.wrap_text(text), (text, 0))
        self.assertEqual(check.wrap_line("x" * 130), ["x" * 130])  # no space: left for the lint to report

    def test_the_command_wraps_in_place_lints_the_rest_and_is_idempotent(self):
        path = os.path.join(self.repo, "docs/features/batches/B001.review.md")
        os.makedirs(os.path.dirname(path))
        with open(path, "w", encoding="utf-8") as f:
            f.write("# B001 review\n\n- %s\n%s\n" % (" ".join(["fact"] * 40), "y" * 130))
        out = io.StringIO()
        with contextlib.redirect_stdout(out), mock.patch("os.getcwd", return_value=self.repo):
            code = check.main(["wrap", "docs/features/batches/B001.review.md"])
        self.assertEqual(code, 1)
        self.assertIn("1 lines wrapped", out.getvalue())
        self.assertIn("line is 130 characters", out.getvalue())
        with open(path, encoding="utf-8") as f:
            once = f.read()
        self.assertTrue(once.endswith("y" * 130 + "\n"))
        self.assertEqual(check.wrap_text(once), (once, 0))


class RedRunTest(RepoCase):
    """A RED task or batch run keeps its report; an unchanged rerun that goes GREEN must be explained (item 10)."""

    def red_report(self, *failed):
        """A Report whose checks in failed hold one FAIL each, next to one passing check."""
        report = check.Report(out=io.StringIO())
        report.register(["dotnet-build"] + list(failed))
        for name in failed:
            report.counts[name]["FAIL"] = 1
        return report

    def test_a_red_run_is_kept_under_a_name_no_rerun_overwrites_and_read_back_by_level_and_base(self):
        # B010's fixup check-batch failed 21 component tests; its rerun's log overwrote the evidence.
        first = check.keep_red_run(self.repo, "task", self.base, self.red_report("tests-cs"),
                                   "\033[31mtests-cs FAIL\033[0m\rpartial\rtests-cs  FAIL  21\n")
        second = check.keep_red_run(self.repo, "task", self.base, self.red_report("tests-cs"), "again\n")
        self.assertNotEqual(first, second)
        self.assertEqual(os.path.dirname(first), check.red_dir(self.repo))
        with open(first, encoding="utf-8") as f:
            self.assertEqual(f.read(), "RED check-task head=%s base=%s checks=tests-cs\ntests-cs  FAIL  21\n\n"
                             % (self.head(), self.base))
        check.keep_red_run(self.repo, "batch", self.base, self.red_report("deploy"), "x\n")
        runs = check.red_runs(self.repo, "check-task", self.base)
        self.assertEqual([(r["head"], r["checks"]) for r in runs], [(self.head(), ["tests-cs"])] * 2)
        self.assertEqual(len(check.red_runs(self.repo, "check-batch", self.base)), 1)

    def test_a_red_gate_level_run_keeps_its_report_and_a_green_one_keeps_none(self):
        def failing(report, repo, base, visual_always=False):
            report.run(["tests-cs"], lambda: [check.fail("tests-cs", "", 0, "21 failed")], doing="make test")

        args = check.build_parser().parse_args(["task", "--base", self.base])
        with mock.patch.object(check, "run_task", failing), contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(check.command_levels(self.repo, args), 1)
        self.assertIn("note: kept this RED run's report at", out.getvalue())
        runs = check.red_runs(self.repo, "check-task", self.base)
        self.assertEqual([r["checks"] for r in runs], [["tests-cs"]])
        with open(runs[0]["path"], encoding="utf-8") as f:
            self.assertIn("21 failed", f.read())
        with mock.patch.object(check, "run_task", lambda *a, **k: None), contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(check.command_levels(self.repo, args), 0)
        self.assertEqual(len(check.red_runs(self.repo, "check-task", self.base)), 1)

    def test_an_unchanged_rerun_needs_a_row_for_a_test_check_and_may_cite_env_for_infrastructure(self):
        head = self.head()
        tests = {"name": "check-task.red-a.log", "head": head, "checks": ["tests-cs"]}
        infra = {"name": "check-batch.red-b.log", "head": head, "checks": ["deploy"]}
        moved = {"name": "check-task.red-c.log", "head": "0" * 40, "checks": ["tests-cs"]}
        known = {"M3.38"}

        def problems(runs, text):
            return check.gate_rerun_problems(runs, head, text, known)

        self.assertEqual(problems([moved], ""), [])  # a fix commit came between the RED and the GREEN
        self.assertIn("a registry id (a new row, or the known flake's)", problems([tests], "")[0])
        self.assertNotIn("env:", problems([tests], "")[0])
        self.assertEqual(len(problems([tests], "## Gate reruns\n- check-task.red-a.log: env: laptop asleep\n")), 1)
        self.assertEqual(len(problems([tests], "## Gate reruns\n- check-task.red-a.log: M9.9 (no such row)\n")), 1)
        self.assertEqual(len(problems([tests], "## Gate reruns\n- another.log: M3.38\n")), 1)
        self.assertEqual(problems([tests], "## Gate reruns\n- check-task.red-a.log: flake M3.38\n## Next\n"), [])
        self.assertIn("or env: <cause>", problems([infra], "")[0])
        self.assertEqual(problems([infra], "## Gate reruns\n- check-batch.red-b.log: env: Docker restarted\n"), [])

    def test_a_tracked_workflow_log_fails_make_check(self):
        self.write("docs/features/runs/M0.1/check-task.log", "note: wrote /Users/you/x\n")
        self.write("docs/features/runs/M0.1/falsifier.md", "# M0.1\n")
        sh(self.repo, "add", "-f", "docs/features/runs/M0.1/check-task.log", "docs/features/runs/M0.1/falsifier.md")
        found = check.check_tracked_logs(self.repo)
        self.assertEqual([(f[0], f[1], f[2]) for f in found],
                         [("tracked-logs", "FAIL", "docs/features/runs/M0.1/check-task.log")])
        sh(self.repo, "rm", "-q", "--cached", "docs/features/runs/M0.1/check-task.log")
        self.assertEqual(check.check_tracked_logs(self.repo), [])


class BaseEnvTest(RepoCase):
    """make check BASE=sha exports BASE: no child test run may inherit it, its temporary repos lack that commit."""

    MISSING = "0123456789" * 4

    def setUp(self):
        """A repo whose one tools test resolves the base there; BASE in this process names no commit of it."""
        super().setUp()
        self.write("tools/tests/test_inner.py", "import os\nimport sys\nimport unittest\n\n"
                   "sys.path.insert(0, %r)\nimport check  # noqa: E402 the path is set just above\n\n\n"
                   "class T(unittest.TestCase):\n    def test_resolve(self):\n"
                   "        self.assertEqual(check.resolve_base(os.getcwd())[1], 'root commit')\n" % TOOLS)
        env = mock.patch.dict(os.environ, {"BASE": self.MISSING})
        env.start()
        self.addCleanup(env.stop)

    def child_envs(self, call):
        """The environments of the non-git commands that call() hands to run_cmd (stubbed)."""
        envs = []
        real = check.run_cmd

        def fake(cmd, cwd, env=None, timeout=None):
            if cmd[0] == "git":
                return real(cmd, cwd, env, timeout)
            envs.append(env)
            return subprocess.CompletedProcess(cmd, 0, "Ran 1 test\n\nOK\nRESULT []\n", "")

        with mock.patch.object(check, "run_cmd", fake):
            call()
        return envs

    def test_base_env_is_not_passed_to_the_python_suite(self):
        envs = self.child_envs(lambda: check.check_python_suite(self.repo, "py", self.base))
        self.assertEqual(["BASE" in env for env in envs], [False])
        self.assertEqual(names(check.check_python_suite(self.repo, PYTHON, self.base)), [])

    def test_base_env_is_not_passed_to_the_run_at_base(self):
        envs = self.child_envs(lambda: check.run_tests_at("py", self.repo, ["test_inner.T.test_resolve"]))
        self.assertEqual(["BASE" in env for env in envs], [False])
        self.assertEqual(check.run_tests_at(PYTHON, self.repo, ["test_inner.T.test_resolve"]),
                         {"test_inner.T.test_resolve"})

    def test_base_env_is_dropped_when_the_test_helpers_are_imported(self):
        code = "import os\nimport helpers\nprint(helpers.check.resolve_base(os.getcwd())[1])\n"
        env = dict(os.environ, PYTHONPATH=os.path.join(ROOT, "tools", "tests"), PYTHONDONTWRITEBYTECODE="1")
        proc = subprocess.run([PYTHON, "-c", code], cwd=self.repo, env=env, capture_output=True, text=True)
        self.assertEqual((proc.returncode, proc.stdout), (0, "root commit\n"), proc.stderr)

    def test_base_env_from_a_make_command_line_is_not_passed_on_in_makeflags(self):
        with mock.patch.dict(os.environ, {"MAKEFLAGS": " -- BASE=" + self.MISSING}):
            envs = self.child_envs(lambda: check.check_python_suite(self.repo, "py", self.base))
        self.assertEqual(["MAKEFLAGS" in env for env in envs], [False])

    def test_base_env_in_makeflags_is_dropped_when_the_test_helpers_are_imported(self):
        self.write("Makefile", "probe:\n\t@echo '[$(BASE)]'\n")
        code = "import subprocess\nimport helpers  # noqa: F401\nsubprocess.run(['make', '-s', 'probe'])\n"
        env = dict(os.environ, PYTHONPATH=os.path.join(ROOT, "tools", "tests"), PYTHONDONTWRITEBYTECODE="1",
                   MAKEFLAGS=" -- BASE=" + self.MISSING)
        del env["BASE"]
        proc = subprocess.run([PYTHON, "-c", code], cwd=self.repo, env=env, capture_output=True, text=True)
        self.assertEqual((proc.returncode, proc.stdout), (0, "[]\n"), proc.stderr)


class AdoptedSinceTest(RepoCase):
    """adopted_since in tools/check.toml is the BASE of a repository older than the workflow, after --base, env BASE and
    the markers, before the root commit."""

    SOURCE = "adopted_since in tools/check.toml"

    def setUp(self):
        """Three commits after the root: the floor the key names and two later ones."""
        super().setUp()
        self.floor, self.marked, self.given = (self.empty_commit("docs: %s" % n) for n in ("floor", "a", "b"))

    def empty_commit(self, message):
        """The sha of a new empty commit."""
        sh(self.repo, "commit", "-q", "--allow-empty", "-m", message)
        return self.head()

    def set_key(self, value):
        """tools/check.toml with adopted_since set to value."""
        self.write("tools/check.toml", 'adopted_since = "%s"\n' % value)

    def resolved(self, arg=None, env=None, stored_name="base"):
        """resolve_base with only the given environment."""
        return check.resolve_base(self.repo, arg, env or {}, stored_name)

    def test_adopted_since_is_the_base_without_a_marker_or_base(self):
        self.set_key(self.floor)
        for stored_name in ("base", "batch-base"):
            self.assertEqual(self.resolved(stored_name=stored_name), (self.floor, self.SOURCE))

    def test_adopted_since_yields_to_the_option_the_environment_and_the_marker(self):
        self.set_key(self.floor)
        self.assertEqual(self.resolved(), (self.floor, self.SOURCE))
        check.write_arg(self.repo, "base", self.marked)
        self.assertEqual(self.resolved(), (self.marked, "arg/base marker"))
        self.assertEqual(self.resolved(env={"BASE": self.given}), (self.given, "env BASE"))
        self.assertEqual(self.resolved(self.given, {"BASE": self.marked}), (self.given, "--base"))
        self.assertEqual(self.resolved(stored_name="batch-base"), (self.floor, self.SOURCE))

    def test_adopted_since_naming_no_commit_is_refused_by_its_key(self):
        self.set_key("0123456789" * 4)
        with self.assertRaisesRegex(check.UsageError, "%s.* is not a commit" % self.SOURCE):
            self.resolved()

    def test_adopted_since_absent_leaves_the_root_commit(self):
        self.set_key(self.floor)
        self.assertEqual(self.resolved(), (self.floor, self.SOURCE))
        self.write("tools/check.toml", 'profile = "full"\n')
        self.assertEqual(self.resolved(), (self.base, "root commit"))


class PassesAtBaseMarkerTest(unittest.TestCase):
    def test_python_and_csharp_markers_waive_and_a_bare_one_does_not(self):
        self.assertTrue(check.passes_at_base_waived(["# passes-at-base: pure refactor", "def test_x(self):"], 2))
        self.assertTrue(check.passes_at_base_waived(["// passes-at-base: pure refactor", "public void X()"], 2))
        self.assertFalse(check.passes_at_base_waived(["// passes-at-base:", "public void X()"], 2))


class CsSuppressionsTest(CtxCase):
    def test_editorconfig_new_suppression_fails(self):
        self.write(".editorconfig", "[*.cs]\ndotnet_diagnostic.CA1068.severity = error\n")
        self.commit("build: base editorconfig")
        self.base = self.head()
        self.write(".editorconfig",
                   "[*.cs]\ndotnet_diagnostic.CA1068.severity = error\n\n"
                   "[src/Foo/Bar.cs]\ndotnet_diagnostic.CA1034.severity = none\n")
        found = check.check_cs_suppressions(self.ctx())
        self.assertEqual(names(found), ["cs-suppressions"])
        self.assertIn("ca1034", found[0][4])

    def test_editorconfig_widening_existing_section_fails_and_narrowing_passes(self):
        self.write(".editorconfig",
                   "[src/Auth/{A,B}.cs]\ndotnet_diagnostic.CA1034.severity = none\n")
        self.commit("build: existing suppression")
        self.base = self.head()
        # M2.5/M2.6 vector: widen the section header without adding a severity line.
        self.write(".editorconfig",
                   "[src/{Auth/{A,B},Connect/{C,D}}.cs]\ndotnet_diagnostic.CA1034.severity = none\n")
        found = check.check_cs_suppressions(self.ctx())
        self.assertEqual(len(found), 2)
        self.assertTrue(all(f[0] == "cs-suppressions" for f in found))
        # Narrowing or removing the existing suppression (cd0ec44 / M2.17) passes.
        self.write(".editorconfig", "[src/Auth/A.cs]\ndotnet_diagnostic.CA1034.severity = none\n")
        self.assertEqual(check.check_cs_suppressions(self.ctx()), [])
        self.write(".editorconfig", "")
        self.assertEqual(check.check_cs_suppressions(self.ctx()), [])

    def test_editorconfig_weakening_or_dropping_error_rule_fails_and_tightening_passes(self):
        self.write(".editorconfig",
                   "[*.cs]\ndotnet_diagnostic.CA1068.severity = error\n"
                   "dotnet_diagnostic.CA1848.severity = none\n"
                   "csharp_prefer_braces = true:error\n")
        self.commit("build: base rules")
        self.base = self.head()
        # Tightening none -> error and adding formatting settings pass.
        self.write(".editorconfig",
                   "[*.cs]\ndotnet_diagnostic.CA1068.severity = error\n"
                   "dotnet_diagnostic.CA1848.severity = error\n"
                   "csharp_prefer_braces = true:error\n\n[*.sql]\nindent_style = space\n")
        self.assertEqual(check.check_cs_suppressions(self.ctx()), [])
        # Weakening error -> warning, weakening style rule, and dropping an error rule all fail.
        self.write(".editorconfig",
                   "[*.cs]\ndotnet_diagnostic.CA1848.severity = none\n"
                   "csharp_prefer_braces = true:suggestion\n")
        found = check.check_cs_suppressions(self.ctx())
        self.assertEqual(names(found), ["cs-suppressions", "cs-suppressions"])

    def test_nested_editorconfig_root_or_suppression_fails(self):
        self.write("src/Sub/.editorconfig", "root = true\n[*.cs]\ndotnet_diagnostic.CA1034.severity = none\n")
        found = check.check_cs_suppressions(self.ctx())
        self.assertEqual(names(found), ["cs-suppressions", "cs-suppressions"])

    def test_csharp_pragma_and_suppress_message_fail_while_comments_pass(self):
        self.write("src/A.cs",
                   "// mentioning SuppressMessage in a comment is fine\n"
                   "#pragma warning disable CA2000\n"
                   "[System.Diagnostics.CodeAnalysis.SuppressMessage(\"Design\", \"CA1034\")]\n"
                   "public sealed class A {}\n")
        found = check.check_cs_suppressions(self.ctx())
        self.assertEqual([(f[0], f[3]) for f in found], [("cs-suppressions", 2), ("cs-suppressions", 3)])

    def test_project_file_suppressions_fail(self):
        self.write("src/A.csproj",
                   "<Project><PropertyGroup>\n"
                   "  <NoWarn>CA1034</NoWarn>\n"
                   "  <TreatWarningsAsErrors>false</TreatWarningsAsErrors>\n"
                   "</PropertyGroup></Project>\n")
        found = check.check_cs_suppressions(self.ctx())
        self.assertEqual([(f[0], f[3]) for f in found], [("cs-suppressions", 2), ("cs-suppressions", 3)])

    def test_since_floor_grandfathers_earlier_batch_commits_and_catches_new_ones(self):
        self.write(".editorconfig", "[src/Old.cs]\ndotnet_diagnostic.CA1819.severity = none\n")
        self.write("src/Old.cs", "#pragma warning disable CA2000\nclass Old {}\n")
        floor = self.commit("build: pre-rule suppression")
        self.write("tools/check.toml", 'profile = "bootstrap"\ncs_suppressions_since = "%s"\n' % floor)
        self.commit("tools: floor")
        # From batch base (self.base, before floor), grandfathered suppressions pass.
        self.assertEqual(check.check_cs_suppressions(self.ctx()), [])
        # A new suppression added after the floor fails even from batch base.
        self.write("src/New.cs", "#pragma warning disable CA1031\nclass New {}\n")
        found = check.check_cs_suppressions(self.ctx())
        self.assertEqual([(f[0], f[2], f[3]) for f in found], [("cs-suppressions", "src/New.cs", 1)])


class ReportOutputTest(unittest.TestCase):
    def test_red_run_explains_each_failure(self):
        out = io.StringIO()
        report = check.Report(out=out)
        report.run(["markdown"], lambda: [check.fail("markdown", "a.md", 3, "too wide")])
        report.run(["history"], list)
        self.assertEqual(report.finish(), 1)
        text = out.getvalue()
        self.assertIn("markdown: means:", text)
        self.assertTrue(text.rstrip().endswith("check: RED (1 failures)"))

    def test_failing_visual_checks_print_their_meaning(self):
        out = io.StringIO()
        report = check.Report(out=out)
        report.run(["visual-baselines"], lambda: [check.fail("visual-baselines", "a.png", 0, "not listed")])
        report.run(["visual"], lambda: [check.fail("visual", "", 0, "differs")])
        self.assertEqual(report.finish(), 1)
        text = out.getvalue()
        self.assertIn("visual-baselines: means:", text)
        self.assertIn("visual: means:", text)
        self.assertTrue(text.rstrip().endswith("check: RED (2 failures)"))

    def test_every_registered_check_has_a_meaning(self):
        with open(os.path.join(ROOT, "tools", "check.py"), encoding="utf-8") as handle:
            source = handle.read()
        registered = {n for group, _, _ in check.QUICK_CHECKS for n in group}
        for listed in re.findall(r"report\.run\(\[([^\]]+)\]", source):
            registered.update(re.findall(r'"([^"]+)"', listed))
        self.assertIn("visual", registered)
        self.assertEqual(sorted(registered - set(check.MEANINGS)), [])

    def test_green_run(self):
        out = io.StringIO()
        report = check.Report(out=out)
        report.run(["history"], list)
        self.assertEqual(report.finish(), 0)
        self.assertIn("check: GREEN", out.getvalue())


SCOPE_BRIEF = ("# M9.1: x\n\n## Goal\nTouch: `not/this.py` (outside Scope)\n\n## Scope\n"
               "Touch: `tools/check.py:93`, `tools/arg.py:1153-1173`, `docs/infra/LOCKS.md §2`, `Makefile`,\n"
               "`src/api/`, `src/*.cs`, `make check`, `-v`, `noext`, `a b.py`, `README.md`, `Makefile`.\n"
               "Do not touch: `AGENTS.md`, `.claude/`.\nReuse: `tools/helpers.py`.\n"
               "Existing tests on this path: `tools/tests/test_x.py`.\n\n## Contracts\n`other/file.py`\n")


class BriefScopeTest(unittest.TestCase):
    def test_touch_tokens_are_cut_and_filtered_up_to_do_not_touch(self):
        self.assertEqual(check.brief_scope(SCOPE_BRIEF),
                         ["tools/check.py", "tools/arg.py", "docs/infra/LOCKS.md", "Makefile", "src/api/", "src/*.cs",
                          "README.md"])

    def test_several_touch_lines_and_the_ends_of_the_section(self):
        text = ("## Scope\n- Touch: `a/x.py`\n- Existing tests: `t/y.py`\nTouch: `b/z.ts`\n## Next\n"
                "Touch: `c/w.py`\n")
        self.assertEqual(check.brief_scope(text), ["a/x.py", "b/z.ts"])

    def test_a_brief_without_scope_or_touch_has_an_empty_scope(self):
        self.assertEqual(check.brief_scope("# M9.1\nTouch: `a/x.py`\n"), [])
        self.assertEqual(check.brief_scope("## Scope\nReuse: `a/x.py`\n"), [])
        self.assertEqual(check.brief_scope(""), [])

    def test_patterns_cover_files_directories_and_globs(self):
        self.assertTrue(check.scope_covers("src/api/", "src/api/types.ts"))
        self.assertFalse(check.scope_covers("src/api/", "src/apix/types.ts"))
        self.assertTrue(check.scope_covers("src/*.cs", "src/A.cs"))
        self.assertTrue(check.scope_covers("tools/arg.py", "tools/arg.py"))
        self.assertFalse(check.scope_covers("tools/arg.py", "tools/arg.pyc"))
        self.assertTrue(check.patterns_overlap("src/", "src/*.cs"))
        self.assertTrue(check.patterns_overlap("src/a.cs", "src/"))
        self.assertFalse(check.patterns_overlap("src/a.cs", "src/b.cs"))

    def test_implicit_shared_files_soft_docs_and_manifests(self):
        for token in ("Makefile", "AGENTS.md", "Directory.Packages.props", "Autonomics.slnx", "wireContract.json",
                      "src/Autonomics/ClientApp/src/api/wireContract.json", "api/types.ts",
                      "src/Autonomics/ClientApp/src/api/types.ts", "src/Autonomics/ClientApp/src/api/"):
            self.assertTrue(check.is_shared(token), token)
        for token in ("tools/Makefile", "src/types.ts", "docs/AGENTS.md.bak", "tools/arg.py"):
            self.assertFalse(check.is_shared(token), token)
        self.assertTrue(check.is_soft("docs/architecture/DATA-MODEL.md"))
        self.assertFalse(check.is_soft("docs/infra/DATA.md"))
        self.assertEqual([t for t in ("package.json", "src/Autonomics/ClientApp/package-lock.json", "pyproject.toml",
                                      "package.jsonx", "tools/arg.py") if check.is_manifest(t)],
                         ["package.json", "src/Autonomics/ClientApp/package-lock.json", "pyproject.toml"])


class ResourceLockTest(unittest.TestCase):
    def test_tests_is_a_lock_resource(self):
        with tempfile.TemporaryDirectory() as root:
            env = dict(os.environ, LOCK_ROOT=root)
            script = os.path.join(ROOT, "tools", "resource-lock.sh")
            proc = subprocess.run(["bash", script, "tests", "status"], env=env, capture_output=True, text=True,
                                  check=False)
            self.assertEqual((proc.returncode, proc.stdout), (0, "tests: free\n"), proc.stderr)
            proc = subprocess.run(["bash", script, "tests", "run", "probe", "true"], env=env, capture_output=True,
                                  text=True, check=False)
            self.assertEqual(proc.returncode, 0, proc.stderr)
            proc = subprocess.run(["bash", script, "nope", "status"], env=env, capture_output=True, text=True,
                                  check=False)
            self.assertEqual(proc.returncode, 2)
            self.assertIn("tests", proc.stderr)


def read_repo(rel):
    """Text of a file in the checkout under test ('' when it is missing)."""
    path = os.path.join(ROOT, rel)
    if not os.path.isfile(path):
        return ""
    with open(path, encoding="utf-8") as f:
        return f.read()


def harness_files():
    """Every skill, agent and config file of the three harnesses (.agents/skills is a link to .claude/skills)."""
    found = []
    for top in (".claude/skills", ".claude/agents", ".agents/agents", ".omp"):
        for base, _, names in os.walk(os.path.join(ROOT, top)):
            found += [os.path.relpath(os.path.join(base, n), ROOT) for n in sorted(names)
                      if n.endswith((".md", ".yml"))]
    return found


class HarnessLaneContractTest(unittest.TestCase):
    """The lane contract (M4.12) in the skills and agents of Claude Code, Antigravity and Oh My Pi."""

    AGY_TOOLS = {"read_file", "edit_file", "write_file", "run_command", "manage_task", "invoke_subagent",
                 "manage_subagents", "send_message"}
    IMPLEMENTERS = (".claude/skills/arg-implement/SKILL.md", ".claude/agents/arg-implement.md",
                    ".agents/agents/arg-implement/agent.md", ".omp/agents/arg-implement.md")

    # passes-at-base: guards the .agents edits of this task; agy has no validator for a folder that is not a plugin
    def test_antigravity_agent_tools_stay_in_the_known_set(self):
        for name in sorted(os.listdir(os.path.join(ROOT, ".agents", "agents"))):
            text = read_repo(os.path.join(".agents", "agents", name, "agent.md"))
            block = re.search(r"^tools:\n((?:  - .+\n)+)", text, re.MULTILINE)
            tools = set(re.findall(r"^  - (\S+)$", block.group(1), re.MULTILINE)) if block else set()
            self.assertTrue(tools, name)
            self.assertEqual(tools - self.AGY_TOOLS, set(), name)

    def test_falsifier_scratch_worktrees_are_keyed_by_task(self):
        unkeyed = [(path, n) for path in harness_files() for n, line in enumerate(read_repo(path).splitlines(), 1)
                   if re.search(r"worktrees/falsify(?!-)", line)]
        self.assertEqual(unkeyed, [])
        self.assertTrue("worktrees/falsify-<ID>" in read_repo(".claude/skills/arg-falsify/SKILL.md"))

    def test_implementers_know_lanes_and_forbid_harness_worktrees(self):
        for path in self.IMPLEMENTERS:
            text = read_repo(path)
            self.assertTrue("LANE=" in text and "READY-TO-LAND" in text, path)
            lines = [line for line in text.splitlines() if ".claude/worktrees" in line]
            self.assertTrue(lines, path)
            self.assertTrue(all("never" in line.lower() for line in lines), (path, lines))

    def test_docs_name_make_land_and_retire_the_bare_rebase_rule(self):
        for path in ("AGENTS.md", "docs/features/README.md", ".claude/skills/arg-orchestrate/SKILL.md"):
            self.assertTrue("make land" in read_repo(path), path)
        agents = read_repo("AGENTS.md")
        self.assertFalse("Never amend, rebase" in agents)
        self.assertTrue("never `git rebase` by hand" in agents)
        self.assertLessEqual(len(agents.encode("utf-8")), check.AGENTS_LIMIT)
        self.assertFalse("strictly one task at a time" in read_repo(".claude/skills/arg-orchestrate/SKILL.md"))


def drop_adopted_since(toml):
    """Remove the adopted_since line from a check.toml: its sha is no commit of a copy's fresh repository."""
    with open(toml, encoding="utf-8") as f:
        kept = [line for line in f if not re.match(r"\s*adopted_since\s*=", line)]
    with open(toml, "w", encoding="utf-8") as f:
        f.writelines(kept)


class MissingRegistryCheckTest(CtxCase):
    """M5.31: quick checks and make check pass when docs/features/ and registry.yaml are absent."""

    def make_check_in_copy(self, clean, tools=TOOLS):
        """make check, run in a fresh repository at clean holding a copy of tools and no docs/features/."""
        for name in ("ruff.toml", "Makefile", "Autonomics.slnx"):
            shutil.copy2(os.path.join(ROOT, name), os.path.join(clean, name))
        os.makedirs(os.path.join(clean, "deploy"), exist_ok=True)
        shutil.copy2(os.path.join(ROOT, "deploy", "site.env"), os.path.join(clean, "deploy", "site.env"))
        shutil.copytree(tools, os.path.join(clean, "tools"),
                        ignore=shutil.ignore_patterns("__pycache__", "*.pyc"))
        drop_adopted_since(os.path.join(clean, "tools", "check.toml"))
        with open(os.path.join(clean, "Autonomics.slnx"), encoding="utf-8") as f:
            for rel in re.findall(r'Path="([^"]+\.csproj)"', f.read()):
                full = os.path.join(clean, rel)
                if not os.path.exists(full):
                    os.makedirs(os.path.dirname(full), exist_ok=True)
                    with open(full, "w", encoding="utf-8") as proj:
                        proj.write("<Project />\n")
        os.symlink(os.path.join(ROOT, ".venv"), os.path.join(clean, ".venv"))
        sh(clean, "init", "-q")
        sh(clean, "config", "user.name", "Test")
        sh(clean, "config", "user.email", "dev@example.com")
        sh(clean, "config", "commit.gpgsign", "false")
        sh(clean, "add", "-A")
        sh(clean, "commit", "-q", "-m", "chore: root")
        return subprocess.run(["make", "check"], cwd=clean, env=dict(os.environ, **GIT_ENV), capture_output=True,
                              text=True)

    # passes-at-base: locks existing check.py tolerance for missing docs/features
    def test_quick_checks_and_make_check_pass_without_docs_features(self):
        ctx = self.ctx()
        found = check.check_registry(ctx)
        self.assertEqual(names(found), [])
        self.assertEqual(names(found, "INFO"), ["registry"])
        self.assertEqual(check.check_tracked_logs(self.repo), [])
        self.assertEqual(check.check_unscoped(ctx), [])
        self.assertEqual(check.check_visual_baselines(ctx), [])
        with tempfile.TemporaryDirectory() as tmp:
            clean = os.path.realpath(tmp)
            proc = self.make_check_in_copy(clean)
            self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
            self.assertRegex(proc.stdout, r"(?m)^registry\s+INFO\b")
            buf = io.StringIO()
            report = check.Report(buf)
            base = sh(clean, "rev-parse", "HEAD").strip()
            with mock.patch.object(check, "check_command", return_value=[]), \
                    mock.patch.object(check, "check_python_suite", return_value=[]), \
                    mock.patch.object(check, "check_visual", return_value=[]):
                result = check.run_task(report, clean, base)
            self.assertIsNotNone(result, buf.getvalue())
            self.assertEqual(report.failures(), 0, buf.getvalue())

    def test_adopted_since_copy_passes_make_check(self):
        with tempfile.TemporaryDirectory() as holder:
            source = os.path.join(holder, "tools")
            shutil.copytree(TOOLS, source, ignore=shutil.ignore_patterns("__pycache__", "*.pyc"))
            drop_adopted_since(os.path.join(source, "check.toml"))  # this repository may set its own
            with open(os.path.join(source, "check.toml"), "a", encoding="utf-8") as f:
                f.write('adopted_since = "%s"\n' % ("1" * 40))
            with open(os.path.join(source, "check.toml"), encoding="utf-8") as f:
                self.write("tools/check.toml", f.read())
            # kept in a copy, the key names no commit there and stops every check
            with self.assertRaisesRegex(check.UsageError, "adopted_since"):
                check.resolve_base(self.repo, env={})
            clean = os.path.join(os.path.realpath(holder), "copy")
            os.makedirs(clean)
            proc = self.make_check_in_copy(clean, source)
            self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)


# these files are copied whole into adopting repositories, where every line is an added line, so the strict pass
# (judged on added lines here) must be clean on all of them
COPIED_WHOLE = ["tools/%s.py" % name for name in ("check", "arg", "review_facts", "pipe_guard", "falsifier_guard")] + [
    "tools/tests/%s.py" % name for name in ("helpers", "test_arg", "test_check", "test_review_rules",
                                            "test_review_facts", "test_pipe_guard", "test_falsifier_guard")]


class CopiedWorkflowTest(unittest.TestCase):
    def test_workflow_files_pass_strict_ruff_whole(self):
        if not os.path.isfile(RUFF):
            self.skipTest(".venv/bin/ruff is missing")
        proc = subprocess.run([RUFF, "check", "--config", "tools/ruff-strict.toml", "--output-format", "concise",
                               "--no-cache"] + COPIED_WHOLE, cwd=ROOT, capture_output=True, text=True)
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)


if __name__ == "__main__":
    unittest.main()
