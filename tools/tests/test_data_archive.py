"""Tests for tools/data_archive.py: the source-file filter, import and export, each refusal next to its clean path."""
import contextlib
import hashlib
import io
import json
import os
import tempfile
import unittest

from helpers import RepoCase, data_archive, sh

SOURCES = {
    "garmin/metrics/sleep/2026-01-02.json": '{"a": 1}',
    "garmin/metrics/hrv/2026-01-03.json": '{"b": 2}',
    "garmin/metrics/user_profile.json": '{"p": 1}',
    "garmin/metrics/devices.json": "[]",
    "garmin/activities/123.zip": "zipbytes",
    "garmin/activities/123_meta.json": '{"id": 123}',
    "fitindex/FITINDEX-Test.csv": "date,weight\n2026-01-01,70\n",
}
OTHERS = {
    "garmin/activities/123.csv": "derived",
    "garmin/tokens/oauth.json": "secret",
    "garmin/metrics/sleep/.DS_Store": "x",
    "garmin/metrics/sleep/notes.txt": "x",
    "summary.csv": "derived",
    "reports/index.md": "derived",
    ".DS_Store": "x",
}


def put(root, files):
    """Write the files (relative path -> text) under root."""
    for rel, text in files.items():
        path = os.path.join(root, rel)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as f:
            f.write(text)


def get(root, rel):
    """Text of a file under root."""
    with open(os.path.join(root, rel), encoding="utf-8") as f:
        return f.read()


def tree(root):
    """Every relative file path under root, sorted."""
    return sorted(os.path.relpath(os.path.join(d, n), root).replace(os.sep, "/")
                  for d, _, names in os.walk(root) for n in names)


def run(*argv):
    """Run data_archive.main; returns (exit code, stdout, stderr)."""
    out, err = io.StringIO(), io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
        code = data_archive.main(list(argv))
    return code, out.getvalue(), err.getvalue()


class ImportTest(unittest.TestCase):
    """data_archive.py import."""

    def setUp(self):
        """An archive with sources and derived files, and an absent data/."""
        self.tmp = tempfile.TemporaryDirectory()
        self.archive = os.path.join(self.tmp.name, "archive")
        self.data = os.path.join(self.tmp.name, "data")
        put(self.archive, SOURCES)
        put(self.archive, OTHERS)

    def tearDown(self):
        """Remove the temp dirs."""
        self.tmp.cleanup()

    def do_import(self, *extra):
        """Run import from the archive into data."""
        return run("import", "--from", self.archive, "--data", self.data, *extra)

    def test_copies_only_source_kinds(self):
        """The filter keeps every source kind and drops derived files, tokens, root files and .DS_Store."""
        code, out, _ = self.do_import()
        self.assertEqual(0, code)
        self.assertEqual(sorted(list(SOURCES) + [data_archive.MANIFEST]), tree(self.data))
        self.assertIn("daily payloads", out)
        self.assertIn("skipped", out)
        self.assertNotIn("FITINDEX", out)

    def test_counts_per_kind(self):
        """The table has one count per kind."""
        _, out, _ = self.do_import()
        rows = {line.rsplit(None, 1)[0].strip(): int(line.rsplit(None, 1)[1]) for line in out.splitlines()
                if line[:1] == " " and line.rsplit(None, 1)[-1].isdigit()}
        self.assertEqual({"daily payloads": 2, "profiles": 2, "activity meta": 1, "activity zips": 1,
                          "FitIndex CSVs": 1, "skipped (derived or other)": len(OTHERS)}, rows)

    def test_manifest_has_sha256_of_each_copied_file(self):
        """The manifest maps each copied relative path to the sha256 of its bytes."""
        self.do_import()
        manifest = json.loads(get(self.data, data_archive.MANIFEST))
        self.assertEqual(sorted(SOURCES), sorted(manifest))
        self.assertEqual(hashlib.sha256(b"zipbytes").hexdigest(), manifest["garmin/activities/123.zip"])

    def test_force_keeps_manifest_entries_of_files_not_in_source(self):
        """A forced import adds to the manifest; entries of earlier imports stay."""
        self.do_import()
        os.remove(os.path.join(self.archive, "garmin/activities/123.zip"))
        self.assertEqual(0, self.do_import("--force")[0])
        manifest = json.loads(get(self.data, data_archive.MANIFEST))
        self.assertIn("garmin/activities/123.zip", manifest)

    def test_symlinks_are_not_followed(self):
        """A symlink with a source file name is skipped, not copied."""
        os.symlink(os.path.join(self.archive, "summary.csv"), os.path.join(self.archive, "garmin/activities/9.zip"))
        self.do_import()
        self.assertFalse(os.path.lexists(os.path.join(self.data, "garmin/activities/9.zip")))

    def test_refuses_non_empty_data(self):
        """A non-empty data/ is refused (exit 2, one error line) and left unchanged."""
        put(self.data, {"garmin/metrics/devices.json": "mine"})
        code, out, err = self.do_import()
        self.assertEqual(2, code)
        self.assertEqual("", out)
        self.assertEqual("error: data/ is not empty (pass FORCE=1 to overwrite)\n", err)
        self.assertEqual(["garmin/metrics/devices.json"], tree(self.data))
        self.assertEqual("mine", get(self.data, "garmin/metrics/devices.json"))

    def test_ds_store_only_counts_as_empty(self):
        """A data/ holding only .DS_Store files is empty."""
        put(self.data, {".DS_Store": "x", "garmin/.DS_Store": "x"})
        code, _, _ = self.do_import()
        self.assertEqual(0, code)

    def test_force_overlays_deletes_nothing_and_counts_missing(self):
        """FORCE=1 overwrites, keeps files absent from the source and prints how many there are."""
        put(self.data, {"garmin/metrics/devices.json": "old", "garmin/metrics/sleep/2020-01-01.json": "{}",
                        "garmin/activities/999.zip": "old"})
        code, out, _ = self.do_import("--force")
        self.assertEqual(0, code)
        self.assertEqual("[]", get(self.data, "garmin/metrics/devices.json"))
        self.assertEqual("old", get(self.data, "garmin/activities/999.zip"))
        self.assertIn("not in source: 2", out)

    def test_dry_run_writes_nothing(self):
        """DRY_RUN prints the counts and creates nothing."""
        code, out, _ = self.do_import("--dry-run")
        self.assertEqual(0, code)
        self.assertIn("daily payloads", out)
        self.assertFalse(os.path.exists(self.data))

    def test_dry_run_force_leaves_existing_files(self):
        """A forced dry run over a non-empty data/ changes no file."""
        put(self.data, {"garmin/metrics/devices.json": "old"})
        code, _, _ = self.do_import("--force", "--dry-run")
        self.assertEqual(0, code)
        self.assertEqual(["garmin/metrics/devices.json"], tree(self.data))
        self.assertEqual("old", get(self.data, "garmin/metrics/devices.json"))

    def test_bad_from_is_a_one_line_error(self):
        """A missing, absent or non-directory FROM is exit 2 with one error line."""
        for argv in (["import", "--data", self.data], ["import", "--from", os.path.join(self.tmp.name, "none"),
                                                       "--data", self.data],
                     ["import", "--from", os.path.join(self.archive, "summary.csv"), "--data", self.data]):
            code, out, err = run(*argv)
            self.assertEqual(2, code)
            self.assertEqual("", out)
            self.assertTrue(err.startswith("error: "))
            self.assertEqual(1, len(err.splitlines()))
        code, _, err = run("import", "--data", self.data)
        self.assertIn("FROM=<archive dir>", err)
        self.assertNotIn("../", err)


class ExportTest(RepoCase):
    """data_archive.py export into a throwaway git repository."""

    def setUp(self):
        """A data/ imported from an archive, and a destination committed in a git repository."""
        super().setUp()
        self.tmp2 = tempfile.TemporaryDirectory()
        self.data = os.path.join(self.tmp2.name, "data")
        archive = os.path.join(self.tmp2.name, "archive")
        put(archive, SOURCES)
        self.dest = os.path.join(self.repo, "poc")
        put(self.dest, dict(SOURCES, **OTHERS))
        self.commit("chore: poc archive")
        code, _, _ = run("import", "--from", archive, "--data", self.data)
        self.assertEqual(0, code)

    def tearDown(self):
        """Remove the temp dirs."""
        self.tmp2.cleanup()
        super().tearDown()

    def do_export(self, *extra):
        """Run export from data into the destination."""
        return run("export", "--to", self.dest, "--data", self.data, *extra)

    def test_missing_to_names_the_variable_without_a_sibling_path(self):
        """A missing TO is exit 2 with a hint that names TO=<archive dir> and no relative path."""
        code, out, err = run("export", "--data", self.data)
        self.assertEqual((2, ""), (code, out))
        self.assertIn("TO=<archive dir>", err)
        self.assertNotIn("../", err)
        self.assertEqual(1, len(err.splitlines()))

    def test_clean_export_copies_changes_and_skips_identical(self):
        """A changed file is copied, identical ones are counted unchanged, nothing else is touched."""
        put(self.data, {"garmin/activities/123.zip": "newzip", "garmin/metrics/sleep/2026-01-04.json": "{}"})
        code, out, _ = self.do_export()
        self.assertEqual(0, code)
        self.assertEqual("newzip", get(self.dest, "garmin/activities/123.zip"))
        self.assertEqual("{}", get(self.dest, "garmin/metrics/sleep/2026-01-04.json"))
        self.assertIn("unchanged", out)
        self.assertEqual("secret", get(self.dest, "garmin/tokens/oauth.json"))
        self.assertEqual("derived", get(self.dest, "garmin/activities/123.csv"))
        status = sh(self.repo, "status", "--porcelain", "--", "poc").splitlines()
        self.assertEqual(2, len(status))

    def test_identical_export_changes_nothing(self):
        """An export of an unchanged data/ leaves the destination repository clean."""
        code, _, _ = self.do_export()
        self.assertEqual(0, code)
        self.assertEqual("", sh(self.repo, "status", "--porcelain"))

    def test_data_files_outside_the_filter_are_not_exported(self):
        """Derived files and tokens placed in data/ never reach the destination."""
        put(self.data, {"garmin/tokens/new.json": "t", "garmin/activities/5.csv": "d", "summary.csv": "d"})
        code, _, _ = self.do_export()
        self.assertEqual(0, code)
        self.assertFalse(os.path.exists(os.path.join(self.dest, "garmin", "tokens", "new.json")))
        self.assertFalse(os.path.exists(os.path.join(self.dest, "garmin", "activities", "5.csv")))
        self.assertEqual("derived", get(self.dest, "summary.csv"))

    def test_changed_destination_is_a_conflict(self):
        """A destination file changed since import is refused (exit 1) and nothing is written."""
        put(self.dest, {"garmin/metrics/devices.json": '["poc edit"]'})
        self.commit("poc: edit")
        put(self.data, {"garmin/activities/123.zip": "newzip"})
        code, _, err = self.do_export()
        self.assertEqual(1, code)
        self.assertIn("garmin/metrics/devices.json", err)
        self.assertEqual("zipbytes", get(self.dest, "garmin/activities/123.zip"))
        self.assertEqual('["poc edit"]', get(self.dest, "garmin/metrics/devices.json"))

    def test_conflict_hides_fitindex_names(self):
        """A FitIndex conflict is listed without the file name."""
        put(self.dest, {"fitindex/FITINDEX-Test.csv": "poc edit"})
        self.commit("poc: edit")
        code, _, err = self.do_export()
        self.assertEqual(1, code)
        self.assertNotIn("FITINDEX-Test", err)
        self.assertIn("fitindex/", err)

    def test_force_overrides_conflicts(self):
        """FORCE=1 writes over a conflicting destination file."""
        put(self.dest, {"garmin/metrics/devices.json": '["poc edit"]'})
        self.commit("poc: edit")
        code, _, _ = self.do_export("--force")
        self.assertEqual(0, code)
        self.assertEqual("[]", get(self.dest, "garmin/metrics/devices.json"))

    def test_unknown_differing_destination_file_is_a_conflict(self):
        """A destination file the manifest never saw, with other content, is not clobbered."""
        put(self.data, {"garmin/metrics/hrv/2026-02-01.json": '{"mine": 1}'})
        put(self.dest, {"garmin/metrics/hrv/2026-02-01.json": '{"theirs": 1}'})
        self.commit("poc: new day")
        code, _, err = self.do_export()
        self.assertEqual(1, code)
        self.assertIn("garmin/metrics/hrv/2026-02-01.json", err)
        self.assertEqual('{"theirs": 1}', get(self.dest, "garmin/metrics/hrv/2026-02-01.json"))

    def test_new_file_is_not_a_conflict(self):
        """A file absent from the manifest and from the destination is simply copied."""
        put(self.data, {"garmin/metrics/hrv/2026-02-01.json": '{"mine": 1}'})
        code, _, _ = self.do_export()
        self.assertEqual(0, code)
        self.assertEqual('{"mine": 1}', get(self.dest, "garmin/metrics/hrv/2026-02-01.json"))

    def test_dirty_destination_is_refused(self):
        """Uncommitted changes under the destination refuse the export (exit 1), even with FORCE."""
        put(self.dest, {"summary.csv": "uncommitted"})
        put(self.data, {"garmin/activities/123.zip": "newzip"})
        for extra in ((), ("--force",)):
            code, _, err = self.do_export(*extra)
            self.assertEqual(1, code)
            self.assertIn("git", err)
        self.assertEqual("zipbytes", get(self.dest, "garmin/activities/123.zip"))

    def test_destination_outside_git_is_an_error(self):
        """A destination that is not in a git repository is exit 2."""
        with tempfile.TemporaryDirectory() as plain:
            code, _, err = run("export", "--to", plain, "--data", self.data)
        self.assertEqual(2, code)
        self.assertTrue(err.startswith("error: "))

    def test_json_with_equal_content_is_skipped(self):
        """A data/ JSON rewritten canonically (same parsed content) is not exported; other files compare by bytes."""
        put(self.data, {"garmin/metrics/sleep/2026-01-02.json": '{\n  "a": 1\n}\n'})
        code, _, _ = self.do_export()
        self.assertEqual(0, code)
        self.assertEqual('{"a": 1}', get(self.dest, "garmin/metrics/sleep/2026-01-02.json"))
        self.assertEqual("", sh(self.repo, "status", "--porcelain"))

    def test_manifest_follows_the_destination_for_unchanged_files(self):
        """A file skipped as equal JSON gets the destination's current sha256 in the manifest."""
        pretty = '{\n  "a": 1\n}\n'
        put(self.dest, {"garmin/metrics/sleep/2026-01-02.json": pretty})
        self.commit("poc: reformat")
        self.assertEqual(0, self.do_export()[0])
        manifest = json.loads(get(self.data, data_archive.MANIFEST))
        self.assertEqual(hashlib.sha256(pretty.encode()).hexdigest(), manifest["garmin/metrics/sleep/2026-01-02.json"])

    def test_json_with_different_types_is_exported(self):
        """JSON values of another type (true vs 1, 1 vs 1.0) are different content."""
        put(self.data, {"garmin/metrics/sleep/2026-01-02.json": '{"a": true}',
                        "garmin/metrics/hrv/2026-01-03.json": '{"b": 2.0}'})
        code, _, _ = self.do_export()
        self.assertEqual(0, code)
        self.assertEqual('{"a": true}', get(self.dest, "garmin/metrics/sleep/2026-01-02.json"))
        self.assertEqual('{"b": 2.0}', get(self.dest, "garmin/metrics/hrv/2026-01-03.json"))

    def test_json_with_different_content_is_exported(self):
        """A JSON whose parsed content differs is copied."""
        put(self.data, {"garmin/metrics/sleep/2026-01-02.json": '{"a": 2}'})
        code, _, _ = self.do_export()
        self.assertEqual(0, code)
        self.assertEqual('{"a": 2}', get(self.dest, "garmin/metrics/sleep/2026-01-02.json"))

    def test_second_export_is_not_a_conflict(self):
        """After an export the manifest follows the destination, so exporting again succeeds."""
        put(self.data, {"garmin/activities/123.zip": "newzip"})
        self.assertEqual(0, self.do_export()[0])
        self.commit("poc: export", "poc")
        put(self.data, {"garmin/activities/123.zip": "newer"})
        self.assertEqual(0, self.do_export()[0])
        self.assertEqual("newer", get(self.dest, "garmin/activities/123.zip"))

    def test_dry_run_writes_nothing(self):
        """DRY_RUN prints the counts; neither the destination nor the manifest changes."""
        put(self.data, {"garmin/activities/123.zip": "newzip"})
        before = get(self.data, data_archive.MANIFEST)
        code, out, _ = self.do_export("--dry-run")
        self.assertEqual(0, code)
        self.assertIn("unchanged", out)
        self.assertEqual("zipbytes", get(self.dest, "garmin/activities/123.zip"))
        self.assertEqual(before, get(self.data, data_archive.MANIFEST))

    def test_dry_run_still_reports_conflicts(self):
        """A dry run refuses a conflicting destination like the real run."""
        put(self.dest, {"garmin/metrics/devices.json": '["poc edit"]'})
        self.commit("poc: edit")
        self.assertEqual(1, self.do_export("--dry-run")[0])

    def test_bad_to_is_a_one_line_error(self):
        """A missing or absent TO is exit 2 with one error line."""
        for argv in (["export", "--data", self.data], ["export", "--to", os.path.join(self.repo, "none"),
                                                       "--data", self.data]):
            code, _, err = run(*argv)
            self.assertEqual(2, code)
            self.assertTrue(err.startswith("error: "))
            self.assertEqual(1, len(err.splitlines()))


if __name__ == "__main__":
    unittest.main()
