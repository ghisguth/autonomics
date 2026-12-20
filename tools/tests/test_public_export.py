"""Tests for tools/public_export.py on synthetic repositories (never the real one)."""
import contextlib
import importlib
import io
import json
import os
import struct
import tempfile
import unittest
import zlib
from unittest import mock

import yaml

from helpers import RepoCase, check, sh

public_export = importlib.import_module("public_export")

FAKE_USER = "alice" + "smith"
FAKE_HOME = "/Users/" + FAKE_USER
FAKE_EMAIL = "owner@" + "private" + ".net"
FAKE_REGISTRY = "reg." + "secret" + ".lan"
FAKE_CONTEXT = "prod-" + "secret-ctx"
FAKE_HOST_A = "app." + "secret" + ".lan"
FAKE_HOST_B = "alt." + "secret" + ".lan"
FAKE_TLS_NS = "secret-" + "tls-ns"
FAKE_SECRET = "Zeta" + "Token99"
WORD_TITLE = "Om" + "en"
WORD_LOWER = "om" + "en"
WORD_UPPER = "OM" + "EN"
PROSE_SAFE = "moment women abdomen phenomenon"

TRACKED_SITE = (
    "AUTONOMICS_REGISTRY=registry.example\n"
    "AUTONOMICS_PROD_CONTEXT=production\n"
    "AUTONOMICS_LOCAL_CONTEXT=rancher-desktop\n"
    "AUTONOMICS_PROD_HOST_RULE=(Host(`autonomics.example`))\n"
    "AUTONOMICS_PROD_TLS_NAMESPACE=default\n"
    "AUTONOMICS_PROD_TLS_SECRET=tls\n"
)

LOCAL_SITE = (
    "AUTONOMICS_REGISTRY=" + FAKE_REGISTRY + "\n"
    "AUTONOMICS_PROD_CONTEXT=" + FAKE_CONTEXT + "\n"
    "AUTONOMICS_LOCAL_CONTEXT=rancher-desktop\n"
    "AUTONOMICS_PROD_HOST_RULE=(Host(`" + FAKE_HOST_A + "`) || Host(`" + FAKE_HOST_B + "`))\n"
    "AUTONOMICS_PROD_TLS_NAMESPACE=" + FAKE_TLS_NS + "\n"
    "AUTONOMICS_PROD_TLS_SECRET=tls\n"
)


def make_png(text_chunks=(), exif_data=None):
    """Return minimal valid PNG bytes carrying optional (kind, body) text chunks and eXIf bytes."""
    def chunk(kind, data):
        crc = zlib.crc32(kind + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", 1, 1, 8, 2, 0, 0, 0)
    idat = zlib.compress(b"\x00\x00\x00\x00")
    parts = [check.PNG_SIGNATURE, chunk(b"IHDR", ihdr)]
    for kind, body in text_chunks:
        parts.append(chunk(kind, body))
    if exif_data is not None:
        parts.append(chunk(b"eXIf", exif_data))
    parts.append(chunk(b"IDAT", idat))
    parts.append(chunk(b"IEND", b""))
    return b"".join(parts)


class PublicExportTest(RepoCase):
    """Synthetic-repo tests for plan, export and verify."""

    def setUp(self):
        """Create a source repo with tracked site.env, gitignored redact.json and site.local.env."""
        super().setUp()
        self.work = tempfile.TemporaryDirectory()
        self.addCleanup(self.work.cleanup)
        self.work_dir = os.path.realpath(self.work.name)
        self.write(".gitignore", "resources/redact.json\ndeploy/site.local.env\n")
        self.write("deploy/site.env", TRACKED_SITE)
        self.commit("deploy: tracked site env", ".gitignore", "deploy/site.env")
        self.write("resources/redact.json", json.dumps([[FAKE_SECRET, "<redacted>"]]))
        self.write("deploy/site.local.env", LOCAL_SITE)
        self.config_path = os.path.join(self.work_dir, "public_export.yaml")
        self.write_config()
        self.home_patch = mock.patch("os.path.expanduser", side_effect=lambda p: FAKE_HOME if p == "~" else p)
        self.home_patch.start()
        self.addCleanup(self.home_patch.stop)

    def write_config(self, drop_paths=None, strip_blobs=None, allowed_email_domains=None, rename_words=None):
        """Write a YAML config file for public_export."""
        data = {
            "drop_paths": drop_paths if drop_paths is not None else ["dropped/", "old/drop.txt"],
            "strip_blobs": strip_blobs if strip_blobs is not None else [],
            "allowed_email_domains": (allowed_email_domains if allowed_email_domains is not None
                                      else ["postgres.autonomics", "host.docker.internal"]),
            "rename_words": rename_words if rename_words is not None else {WORD_TITLE: "prodserver"},
        }
        with open(self.config_path, "w", encoding="utf-8") as f:
            yaml.safe_dump(data, f, sort_keys=False)

    def write_bytes(self, path, data):
        """Write raw bytes in the synthetic source repository."""
        full = os.path.join(self.repo, path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, "wb") as f:
            f.write(data)

    def run_cli(self, *args):
        """Run public_export.main(args) and return (exit_code, stdout, stderr)."""
        out, err = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = public_export.main(list(args))
        return code, out.getvalue(), err.getvalue()

    def target_dir(self, name="export"):
        """Return a fresh nonexistent target path inside self.work_dir."""
        return os.path.join(self.work_dir, name)

    def test_a_drop_paths_and_drop_only_commit(self):
        """(a) Dropped dir and file vanish from every commit; drop-only commit vanishes; trailing / spares sibling."""
        self.write("kept.txt", "hello world\n")
        self.write("dropped-notes.md", "keep this sibling\n")
        c_keep1 = self.commit("docs: add kept and sibling")
        env = dict(os.environ, GIT_AUTHOR_DATE="2026-01-02T10:00:00+00:00",
                   GIT_COMMITTER_DATE="2026-01-02T10:00:00+00:00")
        self.write("dropped/inside.txt", "gone soon\n")
        self.write("old/drop.txt", "also gone\n")
        sh(self.repo, "add", "dropped/inside.txt", "old/drop.txt")
        self._commit_with_date("docs: drop only", env)
        self.write("after.txt", "stays\n")
        env2 = dict(os.environ, GIT_AUTHOR_DATE="2026-01-03T12:00:00+02:00",
                    GIT_COMMITTER_DATE="2026-01-03T12:00:00+02:00")
        sh(self.repo, "add", "after.txt")
        self._commit_with_date("docs: after drop", env2)

        orig_meta = sh(self.repo, "log", "-1", "--format=%an|%ae|%aI|%s", c_keep1).strip()
        orig_after_meta = sh(self.repo, "log", "-1", "--format=%an|%ae|%aI|%s").strip()
        target = self.target_dir()
        code, out, err = self.run_cli("export", "--to", target, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 0, out + err)

        all_paths = set(filter(None, sh(target, "log", "--all", "--name-only", "--format=").splitlines()))
        self.assertNotIn("dropped/inside.txt", all_paths)
        self.assertNotIn("old/drop.txt", all_paths)
        self.assertIn("kept.txt", all_paths)
        self.assertIn("dropped-notes.md", all_paths)
        self.assertIn("after.txt", all_paths)

        subjects = sh(target, "log", "--format=%s").splitlines()
        self.assertNotIn("docs: drop only", subjects)
        self.assertIn("docs: add kept and sibling", subjects)
        self.assertIn("docs: after drop", subjects)

        kept_sha = sh(target, "log", "--grep=docs: add kept and sibling", "--format=%H").strip()
        new_meta = sh(target, "log", "-1", "--format=%an|%ae|%aI|%s", kept_sha).strip()
        self.assertEqual(new_meta, orig_meta)
        after_sha = sh(target, "log", "--grep=docs: after drop", "--format=%H").strip()
        after_meta = sh(target, "log", "-1", "--format=%an|%ae|%aI|%s", after_sha).strip()
        self.assertEqual(after_meta, orig_after_meta)
        self.assertEqual(sh(target, "remote").strip(), "")

    def _commit_with_date(self, message, env):
        """Commit staged files with fixed date env."""
        import subprocess
        git_env = dict(env, GIT_AUTHOR_NAME="Test", GIT_AUTHOR_EMAIL="dev@example.com",
                       GIT_COMMITTER_NAME="Test", GIT_COMMITTER_EMAIL="dev@example.com",
                       GIT_CONFIG_GLOBAL=os.devnull, GIT_CONFIG_NOSYSTEM="1")
        subprocess.run(["git", "-c", "commit.gpgsign=false", "commit", "-q", "-m", message],
                       cwd=self.repo, env=git_env, check=True)

    def test_b_replacements_and_rename_words(self):
        """(b) Home path, site values, redact token and rename words are replaced; substrings stay byte-identical."""
        content = (
            "home=" + FAKE_HOME + "/projects\n"
            "reg=" + FAKE_REGISTRY + "\n"
            "ctx=" + FAKE_CONTEXT + "\n"
            "host=" + FAKE_HOST_A + " and " + FAKE_HOST_B + "\n"
            "tls=" + FAKE_TLS_NS + "\n"
            "secret=" + FAKE_SECRET + "\n"
            "words=" + WORD_TITLE + " " + WORD_LOWER + " " + WORD_UPPER + "\n"
            "safe=" + PROSE_SAFE + "\n"
            "keep=line unchanged: 123\n"
        )
        expected = (
            "home=~/projects\n"
            "reg=registry.example\n"
            "ctx=production\n"
            "host=autonomics.example and autonomics.example\n"
            "tls=default\n"
            "secret=<redacted>\n"
            "words=prodserver prodserver PRODSERVER\n"
            "safe=" + PROSE_SAFE + "\n"
            "keep=line unchanged: 123\n"
        )
        self.write("notes.txt", content)
        self.commit("docs: notes")
        target = self.target_dir()
        code, out, err = self.run_cli("export", "--to", target, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 0, out + err)
        actual = sh(target, "show", "main:notes.txt")
        self.assertEqual(actual, expected)

    def test_b_site_value_beats_rename_word(self):
        """(b) Site-value literal rule runs before rename_words so <word>.home becomes the tracked host."""
        host_with_word = WORD_LOWER + ".internal.lan"
        local_site = LOCAL_SITE.replace(FAKE_HOST_A, host_with_word)
        self.write("deploy/site.local.env", local_site)
        self.write("host.txt", "url=https://" + host_with_word + "/autonomics and box=" + WORD_TITLE + "\n")
        self.commit("docs: host")
        target = self.target_dir()
        code, out, err = self.run_cli("export", "--to", target, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 0, out + err)
        self.assertEqual(sh(target, "show", "main:host.txt"),
                         "url=https://autonomics.example/autonomics and box=prodserver\n")

    def test_c_strip_blob_keeps_later_revision(self):
        """(c) Listed blob id disappears from history while the file's later revision remains."""
        self.write("sample.txt", "early bad revision\n")
        self.commit("data: early")
        bad_blob = sh(self.repo, "rev-parse", "HEAD:sample.txt").strip()
        self.write("sample.txt", "clean later revision\n")
        self.commit("data: later")
        self.write_config(strip_blobs=[bad_blob])

        target = self.target_dir()
        code, out, err = self.run_cli("export", "--to", target, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 0, out + err)

        check_proc = os.system("git -C %s cat-file -e %s 2>/dev/null" % (target, bad_blob))
        self.assertNotEqual(check_proc, 0)
        self.assertEqual(sh(target, "show", "main:sample.txt"), "clean later revision\n")

    def test_d_commit_message_rewritten(self):
        """(d) Commit message holding a site value and rename word is rewritten."""
        self.write("a.txt", "ok\n")
        self.commit("deploy: push to " + FAKE_REGISTRY + " on " + WORD_TITLE)
        target = self.target_dir()
        code, out, err = self.run_cli("export", "--to", target, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 0, out + err)
        msg = sh(target, "log", "-1", "--format=%s")
        self.assertNotIn(FAKE_REGISTRY, msg)
        self.assertNotIn(WORD_TITLE, msg)
        self.assertIn("registry.example", msg)
        self.assertIn("prodserver", msg)

    def test_e_export_is_deterministic_and_rules_sorted(self):
        """(e) Two exports of the same source produce identical main SHAs and sorted rule lists."""
        self.write("a.txt", "h=" + FAKE_HOME + " r=" + FAKE_REGISTRY + " s=" + FAKE_SECRET + "\n")
        self.commit("docs: determinism")
        t1, t2 = self.target_dir("one"), self.target_dir("two")
        c1, o1, e1 = self.run_cli("export", "--to", t1, "--source", self.repo, "--config", self.config_path)
        c2, o2, e2 = self.run_cli("export", "--to", t2, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(c1, 0, o1 + e1)
        self.assertEqual(c2, 0, o2 + e2)
        self.assertEqual(sh(t1, "rev-parse", "main").strip(), sh(t2, "rev-parse", "main").strip())

        rules = public_export.build_rules(self.repo, public_export.load_config(self.config_path))
        literals = [r for r in rules if r.startswith("literal:")]
        old_lengths = [len(r[len("literal:"):].split("==>", 1)[0]) for r in literals]
        self.assertEqual(old_lengths, sorted(old_lengths, reverse=True))
        self.assertEqual(rules, public_export.build_rules(self.repo, public_export.load_config(self.config_path)))

    def test_f_verify_catches_all_findings_and_masks_values(self):
        """(f) verify flags home path, dropped path, listed blob, second author, GPS field, email; masks values."""
        self.write("bad.txt", "home=" + FAKE_HOME + "/x mail=" + FAKE_EMAIL + "\n")
        self.write("dropped/left.txt", "still here\n")
        self.write("coords.json", json.dumps({"startLatitude": 52.5, "startLongitude": 4.25}))
        self.commit("data: bad")
        bad_blob = sh(self.repo, "rev-parse", "HEAD:bad.txt").strip()
        self.write_config(strip_blobs=[bad_blob])

        self.write("second.txt", "other author\n")
        sh(self.repo, "add", "second.txt")
        env = dict(os.environ, GIT_AUTHOR_NAME="Other", GIT_AUTHOR_EMAIL="other@example.org",
                   GIT_COMMITTER_NAME="Other", GIT_COMMITTER_EMAIL="other@example.org",
                   GIT_CONFIG_GLOBAL=os.devnull, GIT_CONFIG_NOSYSTEM="1")
        import subprocess
        subprocess.run(["git", "-c", "commit.gpgsign=false", "commit", "-q", "-m", "docs: other"],
                       cwd=self.repo, env=env, check=True)

        code, out, err = self.run_cli("verify", self.repo, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 1, out + err)
        for label in ("home-path", "email", "dropped-path", "strip-blob", "author", "gps"):
            self.assertIn(label, out, "missing finding label %s in:\n%s" % (label, out))
        self.assertNotIn(FAKE_HOME, out)
        self.assertNotIn(FAKE_EMAIL, out)

    def test_f_verify_allows_configured_email_domains(self):
        """(f) verify allows postgres.autonomics and host.docker.internal domains."""
        self.write("db.txt", "url=postgres://postgres@" + "postgres.autonomics" + ":5432/autonomics\n")
        self.write("host.txt", "url=postgres://postgres@" + "host.docker.internal" + ":5432/autonomics\n")
        self.commit("docs: db urls")
        target = self.target_dir()
        code, out, err = self.run_cli("export", "--to", target, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 0, out + err)

    def test_g_binary_blob_left_byte_identical(self):
        """(g) Binary blob containing NUL bytes and matching literal text is left byte-identical."""
        raw = b"\x89DATA\x00\x00" + FAKE_HOME.encode("utf-8") + b"\x00" + FAKE_REGISTRY.encode("utf-8") + b"\x00\xff"
        self.write_bytes("blob.bin", raw)
        self.commit("data: binary")
        target = self.target_dir()
        code, out, err = self.run_cli("export", "--to", target, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 0, out + err)
        import subprocess
        exported = subprocess.run(["git", "-C", target, "show", "main:blob.bin"],
                                  capture_output=True, check=True).stdout
        self.assertEqual(exported, raw)

    def test_h_missing_inputs_and_nonempty_target(self):
        """(h) export exits 2 when redact.json or site.local.env is missing or target is non-empty."""
        redact_path = os.path.join(self.repo, "resources", "redact.json")
        os.remove(redact_path)
        code, _, err = self.run_cli("export", "--to", self.target_dir("m1"), "--source", self.repo,
                                    "--config", self.config_path)
        self.assertEqual(code, 2)
        self.assertIn("redact.json", err)

        self.write("resources/redact.json", json.dumps([[FAKE_SECRET, "<redacted>"]]))
        os.remove(os.path.join(self.repo, "deploy", "site.local.env"))
        code, _, err = self.run_cli("export", "--to", self.target_dir("m2"), "--source", self.repo,
                                    "--config", self.config_path)
        self.assertEqual(code, 2)
        self.assertIn("site.local.env", err)

        self.write("deploy/site.local.env", LOCAL_SITE)
        nonempty = self.target_dir("nonempty")
        os.makedirs(nonempty)
        with open(os.path.join(nonempty, "keep"), "w", encoding="utf-8") as f:
            f.write("x")
        code, _, err = self.run_cli("export", "--to", nonempty, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 2)
        self.assertIn("non-empty", err.lower())

    def test_i_verify_source_checks_head_parity(self):
        """(i) verify --source exits 1 when HEAD blob differs, a path is missing, or a path is extra."""
        self.write("a.txt", "home=" + FAKE_HOME + "\n")
        self.write("b.txt", "keep\n")
        self.commit("docs: two files")
        target = self.target_dir()
        code, out, err = self.run_cli("export", "--to", target, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 0, out + err)

        # Mutate a.txt in export
        with open(os.path.join(target, "a.txt"), "w", encoding="utf-8") as f:
            f.write("home=~/tampered\n")
        sh(target, "add", "a.txt")
        sh(target, "commit", "-q", "-m", "docs: tamper")
        code, out, _ = self.run_cli("verify", target, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 1)
        self.assertIn("head-diff", out)
        self.assertIn("a.txt", out)

        # Remove b.txt in a second export
        t2 = self.target_dir("missing")
        self.assertEqual(self.run_cli("export", "--to", t2, "--source", self.repo, "--config", self.config_path)[0], 0)
        sh(t2, "rm", "-q", "b.txt")
        sh(t2, "commit", "-q", "-m", "docs: drop b")
        code, out, _ = self.run_cli("verify", t2, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 1)
        self.assertIn("head-missing", out)
        self.assertIn("b.txt", out)

        # Add extra.txt in a third export
        t3 = self.target_dir("extra")
        self.assertEqual(self.run_cli("export", "--to", t3, "--source", self.repo, "--config", self.config_path)[0], 0)
        with open(os.path.join(t3, "extra.txt"), "w", encoding="utf-8") as f:
            f.write("extra\n")
        sh(t3, "add", "extra.txt")
        sh(t3, "commit", "-q", "-m", "docs: extra")
        code, out, _ = self.run_cli("verify", t3, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 1)
        self.assertIn("head-extra", out)
        self.assertIn("extra.txt", out)

    def test_j_verify_checks_png_text_chunks(self):
        """(j) A PNG carrying a fake identifier in a tEXt/iTXt/zTXt/eXIf chunk is flagged; clean PNG passes."""
        clean_png = make_png([(b"tEXt", b"Software\x00Autonomics")])
        dirty_text = make_png([(b"tEXt", b"Comment\x00" + FAKE_SECRET.encode("utf-8"))])
        dirty_ztxt = make_png([(b"zTXt", b"Comment\x00\x00" + zlib.compress(FAKE_REGISTRY.encode("utf-8")))])
        dirty_itxt = make_png([(b"iTXt", b"Desc\x00\x00\x00\x00\x00" + FAKE_HOME.encode("utf-8"))])
        dirty_exif = make_png(exif_data=b"Exif\x00\x00" + FAKE_SECRET.encode("utf-8"))

        self.write_bytes("docs/clean.png", clean_png)
        self.commit("docs: clean png")
        target = self.target_dir("clean_png")
        code, out, err = self.run_cli("export", "--to", target, "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 0, out + err)

        for name, data in (("t.png", dirty_text), ("z.png", dirty_ztxt),
                           ("i.png", dirty_itxt), ("e.png", dirty_exif)):
            with self.subTest(name=name):
                self.write_bytes("docs/" + name, data)
                self.commit("docs: " + name)
                code, out, _ = self.run_cli("verify", self.repo, "--source", self.repo, "--config", self.config_path)
                self.assertEqual(code, 1)
                self.assertIn("png-chunk", out)
                self.assertIn("docs/" + name, out)
                self.assertNotIn(FAKE_SECRET, out)
                self.assertNotIn(FAKE_HOME, out)
                self.assertNotIn(FAKE_REGISTRY, out)
                sh(self.repo, "rm", "-q", "docs/" + name)
                sh(self.repo, "commit", "-q", "-m", "docs: remove " + name)

    def test_plan_lists_images_and_hides_rule_values(self):
        """plan lists non-baseline PNG/JPEG blobs and rule count without printing secret values."""
        self.write("dropped/only.txt", "gone\n")
        self.commit("docs: dropped only")
        self.write_bytes("docs/shot.png", make_png())
        self.write_bytes(check.BASELINES + "base.png", make_png([(b"tEXt", b"k\x00baseline")]))
        self.commit("docs: images")

        code, out, err = self.run_cli("plan", "--source", self.repo, "--config", self.config_path)
        self.assertEqual(code, 0, out + err)
        self.assertIn("docs/shot.png", out)
        shot_line = [ln.strip() for ln in out.splitlines() if "docs/shot.png" in ln][0]
        self.assertLessEqual(len(shot_line.split()[1]), 12)
        self.assertNotIn("base.png", out)
        self.assertIn("dropped-only commits: 1", out)
        self.assertNotIn(FAKE_SECRET, out)
        self.assertNotIn(FAKE_REGISTRY, out)
        self.assertNotIn(FAKE_HOME, out)

    def test_arrow_in_rule_value_exits_2_without_leaking_value(self):
        """A rule value containing ==> exits 2 naming the rule index, never its value."""
        bad_val = "bad==>val"
        self.write("resources/redact.json", json.dumps([[bad_val, "x"]]))
        code, _, err = self.run_cli("export", "--to", self.target_dir("arrow"), "--source", self.repo,
                                    "--config", self.config_path)
        self.assertEqual(code, 2)
        self.assertIn("rule", err.lower())
        self.assertNotIn(bad_val, err)

    def test_missing_filter_repo_exits_2(self):
        """Missing git-filter-repo exits 2 mentioning make bootstrap."""
        with mock.patch.object(public_export, "find_filter_repo", return_value=None):
            code, _, err = self.run_cli("export", "--to", self.target_dir("nofilter"), "--source", self.repo,
                                        "--config", self.config_path)
        self.assertEqual(code, 2)
        self.assertIn("make bootstrap", err)

    def test_read_objects_batch_large_stdin_no_deadlock(self):
        """read_objects_batch handles stdin larger than the OS pipe buffer without deadlocking."""
        import subprocess
        import sys
        self.write("tiny.txt", "x" * 200 + "\n")
        self.commit("docs: tiny")
        sha = sh(self.repo, "rev-parse", "HEAD:tiny.txt").strip()
        script = (
            "import sys; sys.path.insert(0, %r); import public_export; "
            "rows = list(public_export.read_objects_batch(%r, [%r] * 4000)); "
            "assert len(rows) == 4000 and len(rows[0][1]) == 201"
        ) % (os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), self.repo, sha)
        proc = subprocess.run([sys.executable, "-c", script], capture_output=True, text=True, timeout=10)
        self.assertEqual(proc.returncode, 0, proc.stderr)

    def test_read_objects_batch_fails_closed_on_a_missing_object(self):
        """A sha the batch reader cannot read is an error, never silently left out of the scan."""
        self.write("kept.txt", "kept\n")
        self.commit("docs: kept")
        sha = sh(self.repo, "rev-parse", "HEAD:kept.txt").strip()
        self.assertEqual([(sha, b"kept\n")], list(public_export.read_objects_batch(self.repo, [sha])))
        missing = "0" * 40
        with self.assertRaises(public_export.ExportError) as raised:
            list(public_export.read_objects_batch(self.repo, [sha, missing]))
        self.assertIn(missing, str(raised.exception))

    def fake_cat_file(self, output, code):
        """A stand-in for `git cat-file --batch` that prints `output` and exits `code`."""
        proc = mock.Mock()
        proc.stdout = io.BytesIO(output)
        proc.wait.return_value = code
        return mock.patch.object(public_export.subprocess, "Popen", return_value=proc)

    def test_read_objects_batch_fails_closed_on_a_short_read(self):
        """A header promising more bytes than the body holds is an error, not a truncated blob."""
        with self.fake_cat_file(b"aaaa blob 10\nabc", 0), self.assertRaises(public_export.ExportError) as raised:
            list(public_export.read_objects_batch(self.repo, ["aaaa"]))
        self.assertIn("short read", str(raised.exception))

    def test_read_objects_batch_fails_closed_when_git_fails(self):
        """A failed `git cat-file` is an error even when everything it printed was read."""
        with self.fake_cat_file(b"aaaa blob 3\nabc\n", 128), self.assertRaises(public_export.ExportError) as raised:
            list(public_export.read_objects_batch(self.repo, ["aaaa"]))
        self.assertIn("exited 128", str(raised.exception))


if __name__ == "__main__":
    unittest.main()
