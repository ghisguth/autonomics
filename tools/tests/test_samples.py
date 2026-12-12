"""Tests for tools/samples.py on an invented archive: every value below is made up and built in pieces."""
import contextlib
import io
import json
import os
import re
import tempfile
import unittest
import zipfile
from unittest import mock

from fitdata import ANT, SERIAL_TWO, invented

from helpers import check, data_archive, fit, samples

USER = "71234" + "56781"
DEVICE = "71234" + "56782"
RUN = "71234" + "56783"
STRENGTH = "71234" + "56784"
OLD_RUN = "71234" + "56785"
GPX_RUN = "71234" + "56786"
MIXED_RUN = "71234" + "56787"
SERIAL = "55501" + "23456"
STAMP = 1767225600000
SLEEP_ID = str(STAMP)
UUID = "1b2c3d4e-" + "1111-4222-8333-" + "444455556666"
NAME = "Ali" + "ce Smith"
PLACE = "Spring" + "field"
BIRTH = "1985" + "-05-05"
SECRET = "Secret" + " Place"
RULES = [(re.compile("Secret[ ]Place"), "a town")]
DAY = "2026-01-02"
ENDPOINTS = ("summary", "sleep", "training_status")
SCRUB = fit.scrub  # kept before a test replaces fit.scrub


def write(root, rel, payload):
    """Write a JSON file under a root."""
    path = os.path.join(root, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(payload, f)


def write_zip(root, rel, names, content=None):
    """Write a zip holding the given names: an invented FIT (or content) for a .fit, a stub for the rest."""
    path = os.path.join(root, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with zipfile.ZipFile(path, "w") as z:
        for name in names:
            z.writestr(name, (content or invented()[0]) if name.endswith(".fit") else b"x")


def meta(activity_id, type_key, start, **extra):
    """An invented activity meta payload."""
    body = {"activityId": int(activity_id), "activityName": NAME + " run", "ownerFullName": NAME, "ownerId": int(USER),
            "ownerDisplayName": NAME, "ownerProfileImageUrlLarge": "https://x.example.org/" + USER,
            "activityUUID": {"uuid": UUID}, "deviceId": int(DEVICE), "locationName": PLACE,
            "startLatitude": 52.5, "startLongitude": 4.25, "endLatitude": 52.6, "endLongitude": 4.35,
            "startTimeLocal": start, "activityType": {"typeKey": type_key, "typeId": 1}, "workoutId": int(DEVICE)}
    body.update(extra)
    return body


def build(root):
    """Make the invented archive: two complete days, a partial third, five activities."""
    for endpoint in ENDPOINTS:
        for day in ("2026-01-01", DAY):
            write(root, "garmin/metrics/%s/%s.json" % (endpoint, day), payload(endpoint, day))
    write(root, "garmin/metrics/summary/2026-01-03.json", {"partial": True})
    write(root, "garmin/metrics/user_profile.json", {"id": int(USER), "userData": {
        "birthDate": BIRTH, "weatherLocation": {"latitude": 52.5, "longitude": 4.25, "locationName": PLACE}}})
    write(root, "garmin/metrics/devices.json", [{"deviceId": int(DEVICE), "serialNumber": SERIAL,
                                                 "displayName": NAME + " watch", "deviceSettingsFile": "s/" + SERIAL}])
    write(root, "garmin/metrics/personal_records.json", [{"activityId": int(RUN), "id": 1234567, "typeId": 3}])
    run = {"avgPower": 250.0, "distance": 6000.0}
    activities = (
        (MIXED_RUN, "running", "2026-01-02 09:30:00", {"avgPower": 250.0, "distance": 7777.0},
         ("g_ACTIVITY.fit", "g_UNKNOWN.gpx")),
        (RUN, "running", "2026-01-02 08:00:00", run, ("a_ACTIVITY.fit",)),
        (STRENGTH, "strength_training", "2026-01-01 08:00:00", {"summarizedExerciseSets": [{"sets": 3}]},
         ("b_ACTIVITY.fit",)),
        (OLD_RUN, "running", "2025-12-01 08:00:00", run, ("c_ACTIVITY.fit",)),
        (GPX_RUN, "running", "2026-01-02 09:00:00", run, ("d_UNKNOWN.gpx",)),
    )
    for activity_id, type_key, start, extra, names in activities:
        write(root, "garmin/activities/%s_meta.json" % activity_id, meta(activity_id, type_key, start, **extra))
        write_zip(root, "garmin/activities/%s.zip" % activity_id, names)
    write(root, "garmin/activities/%d_meta.json" % (int(RUN) + 100),
          meta(str(int(RUN) + 100), "running", "2026-01-02 10:00:00", avgPower=250.0, distance=3000.0))
    write_zip(root, "garmin/activities/%d.zip" % (int(RUN) + 100), ("e_ACTIVITY.fit",))
    write(root, "garmin/activities/%d_meta.json" % (int(RUN) + 200),
          meta(str(int(RUN) + 200), "running", "2026-01-05 10:00:00", avgPower=250.0, distance=9000.0))
    write_zip(root, "garmin/activities/%d.zip" % (int(RUN) + 200), ("f_ACTIVITY.fit",))
    write(root, "garmin/tokens/oauth.json", {"token": "never read"})


def payload(endpoint, day):
    """An invented daily payload of an endpoint."""
    if endpoint == "summary":
        return {"day": day, "userProfileId": int(USER), "userDailySummaryId": int(USER), "uuid": UUID, "steps": 100,
                "ownerDisplayName": NAME, "startLatitude": 52.5, "note": "we met in " + SECRET}
    if endpoint == "sleep":
        return {"dailySleepDTO": {"id": STAMP, "sleepStartTimestampGMT": STAMP, "userProfilePK": int(USER)},
                "sleepLevels": [[STAMP, 3], [STAMP + 60000, 2]]}
    return {"recordedDevices": [{"deviceId": int(DEVICE), "deviceName": NAME + " watch"}],
            "map": {DEVICE: {"deviceId": int(DEVICE), "trainingStatus": 7}}}


def read_tree(root):
    """{relative path: bytes} of every file under a folder."""
    found = {}
    for base, _, names in os.walk(root):
        for name in names:
            path = os.path.join(base, name)
            with open(path, "rb") as f:
                found[os.path.relpath(path, root)] = f.read()
    return found


class SamplesCase(unittest.TestCase):
    def setUp(self):
        """An invented archive, an empty repository folder for the output and the redact rules."""
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.source = os.path.join(self.tmp.name, "source")
        self.out = os.path.join(self.tmp.name, "out")
        build(self.source)

    def run_samples(self, date=None, rules=RULES):
        """The stdout lines of one generate run into self.out."""
        return samples.generate(self.source, self.out, date, rules)

    def outputs(self):
        """{relative path: bytes} of the output."""
        return read_tree(self.out)

    def text(self):
        """All JSON output bytes as one text."""
        return b"\n".join(data for rel, data in self.outputs().items() if rel.endswith(".json")).decode("utf-8")


class SelectionTest(SamplesCase):
    def test_newest_complete_day_one_file_per_endpoint_and_the_profiles(self):
        lines = self.run_samples()
        files = sorted(self.outputs())
        daily = [f for f in files if f.startswith("garmin/metrics/") and f.endswith(DAY + ".json")]
        self.assertEqual(len(daily), len(ENDPOINTS))
        self.assertFalse([f for f in files if "2026-01-01" in f or "2026-01-03" in f])
        profiles = [f for f in files if re.fullmatch(r"garmin/metrics/[^/]+\.json", f)]
        self.assertEqual(profiles, ["garmin/metrics/devices.json", "garmin/metrics/personal_records.json",
                                    "garmin/metrics/user_profile.json"])
        self.assertEqual(len(files), len(ENDPOINTS) + 3 + 2 + 2)
        self.assertEqual(len([f for f in files if f.endswith(".zip")]), 2)
        self.assertFalse([f for f in files if "tokens" in f])
        self.assertIn(DAY, lines[0])

    def test_activities_are_the_newest_qualifying_run_and_strength_with_a_fit(self):
        self.run_samples()
        metas = sorted(f for f in self.outputs() if f.endswith("_meta.json"))
        types = sorted(json.loads(self.outputs()[f])["activityType"]["typeKey"] for f in metas)
        self.assertEqual(types, ["running", "strength_training"])
        run = next(f for f in metas if "running" in self.outputs()[f].decode())
        self.assertIn("avgPower", self.outputs()[run].decode())
        self.assertIn("6000", self.outputs()[run].decode())
        self.assertNotIn("7777", self.text())

    def test_stdout_lists_day_counts_and_synthetic_activity_ids(self):
        lines = "\n".join(self.run_samples())
        counts = re.findall(r"^\s+(daily payloads|profiles|activity meta|activity zips)\s+(\d+)$", lines, re.MULTILINE)
        self.assertEqual(counts, [("daily payloads", "3"), ("profiles", "3"), ("activity meta", "2"),
                                  ("activity zips", "2")])
        self.assertEqual(len(re.findall(r"activity (\d+) (\w+)", lines)), 2)
        for real in (USER, DEVICE, RUN, STRENGTH, SERIAL, NAME, PLACE):
            self.assertNotIn(real, lines)

    def test_date_without_every_endpoint_and_other_usage_errors(self):
        for date in ("2026-01-03", "1999-01-01"):
            with self.assertRaises(data_archive.UsageError):
                self.run_samples(date)
        with self.assertRaises(data_archive.UsageError):
            samples.generate(os.path.join(self.tmp.name, "missing"), self.out, None, [])
        os.remove(os.path.join(self.source, "garmin", "activities", STRENGTH + "_meta.json"))
        with self.assertRaises(data_archive.UsageError):
            self.run_samples()


class FitZipTest(SamplesCase):
    def zips(self):
        """{relative path: bytes} of the output zips."""
        return {rel: data for rel, data in self.outputs().items() if rel.endswith(".zip")}

    def test_each_activity_gets_a_zip_with_a_synthetic_name_and_one_scrubbed_fit(self):
        self.run_samples()
        metas = sorted(rel[:-len("_meta.json")] for rel in self.outputs() if rel.endswith("_meta.json"))
        self.assertEqual(sorted(self.zips()), [rel + ".zip" for rel in metas])
        for rel in self.zips():
            synthetic = os.path.basename(rel)[:-4]
            self.assertTrue(check.SYNTHETIC_ID.fullmatch(synthetic))
            with zipfile.ZipFile(os.path.join(self.out, rel)) as z:
                self.assertEqual(z.namelist(), [synthetic + "_ACTIVITY.fit"])
                self.assertEqual(z.read(z.namelist()[0]), fit.scrub(invented()[0]))

    def test_the_zip_metadata_is_fixed(self):
        self.run_samples()
        for rel in self.zips():
            with zipfile.ZipFile(os.path.join(self.out, rel)) as z:
                info = z.infolist()[0]
                self.assertEqual(info.date_time, (1980, 1, 1, 0, 0, 0))
                self.assertEqual(info.compress_type, zipfile.ZIP_DEFLATED)
                self.assertEqual((info.external_attr, info.create_system, z.comment), (0o644 << 16, 3, b""))

    def test_the_real_id_serials_and_ant_ids_are_in_the_input_and_in_no_output_byte(self):
        source = zipfile.ZipFile(os.path.join(self.source, "garmin", "activities", RUN + ".zip"))
        original = source.read(source.namelist()[0])
        for raw in (SERIAL_TWO.to_bytes(4, "little"), ANT.to_bytes(2, "little")):
            self.assertIn(raw, original)
        self.assertIn(RUN, " ".join(read_tree(self.source)))
        lines = self.run_samples()
        everything = b"".join(self.outputs().values())
        for rel in self.zips():
            with zipfile.ZipFile(os.path.join(self.out, rel)) as archive:
                everything += archive.read(archive.namelist()[0])
        for raw in (SERIAL_TWO.to_bytes(4, "little"), RUN.encode(), STRENGTH.encode()):
            self.assertNotIn(raw, everything)
        self.assertNotIn(RUN, "\n".join(lines))

    def test_a_fit_with_developer_fields_is_not_selected(self):
        newest = invented(dev=True)[0]
        write_zip(self.source, "garmin/activities/%s.zip" % RUN, ("a_ACTIVITY.fit",), newest)
        self.run_samples()
        text = self.text()
        self.assertIn("2025-12-01 08:00:00", text)
        self.assertNotIn("2026-01-02 08:00:00", text)

    def test_a_fit_the_walker_rejects_is_not_selected(self):
        write_zip(self.source, "garmin/activities/%s.zip" % RUN, ("a_ACTIVITY.fit",), b"not a fit file")
        write_zip(self.source, "garmin/activities/%s.zip" % OLD_RUN, ("c_ACTIVITY.fit",), b"not a fit file")
        with self.assertRaises(data_archive.UsageError):
            self.run_samples()

    def test_the_two_runs_are_byte_identical_including_the_zips(self):
        self.run_samples()
        first = self.zips()
        self.run_samples()
        self.assertEqual(self.zips(), first)


class ScrubTest(SamplesCase):
    def test_inputs_hold_the_real_values_and_outputs_none_of_them(self):
        source = b"\n".join(read_tree(self.source).values()).decode("utf-8", errors="replace")
        real = (USER, DEVICE, RUN, STRENGTH, SERIAL, NAME, PLACE, BIRTH, UUID, SECRET, "52.5")
        for value in real:
            self.assertIn(value, source)
        self.run_samples()
        for value in real:
            self.assertNotIn(value, self.text())
        for rel in self.outputs():
            for value in (USER, DEVICE, RUN, STRENGTH, SERIAL):
                self.assertNotIn(value, rel)

    def test_activity_meta_elevation_is_synthetic_and_no_real_value_survives(self):
        invented = {"elevationGain": 111.25, "elevationLoss": 222.5, "minElevation": 333.75, "maxElevation": 444.125,
                    "avgElevation": 555.375, "maxVerticalSpeed": 6.8125}
        split = {"totalAscent": 71.5, "maxElevationGain": 82.25, "averageElevationGain": 93.75, "elevationLoss": 104.5,
                 "distance": 1000.0}
        write(self.source, "garmin/activities/%s_meta.json" % RUN,
              meta(RUN, "running", "2026-01-02 08:00:00", avgPower=250.0, distance=6000.0,
                   splitSummaries=[dict(split), dict(split, totalAscent=11.5)], **invented))
        self.run_samples()
        out = self.outputs()
        metas = {rel: json.loads(data) for rel, data in out.items() if rel.endswith("_meta.json")}
        run = next(m for m in metas.values() if m["activityType"]["typeKey"] == "running" and "elevationGain" in m)
        self.assertEqual((run["elevationGain"], run["elevationLoss"]), (60.0, 60.0))
        self.assertIsInstance(run["elevationGain"], float)
        for key in ("minElevation", "maxElevation", "avgElevation", "maxVerticalSpeed"):
            self.assertIsNone(run[key])
        self.assertEqual(len(run["splitSummaries"]), 2)
        for entry in run["splitSummaries"]:
            for key in ("totalAscent", "maxElevationGain", "averageElevationGain", "elevationLoss"):
                self.assertEqual(entry[key], 0.0)
            self.assertEqual(entry["distance"], 1000.0)
        for other in metas.values():
            if other["activityType"]["typeKey"] == "strength_training":
                self.assertFalse([k for k in other if "levation" in k or k == "maxVerticalSpeed"])
        text = self.text()
        for number in list(invented.values()) + [71.5, 82.25, 93.75, 104.5, 11.5]:
            self.assertNotIn(str(number), text)

    def test_one_device_id_gives_one_synthetic_id_everywhere_with_the_same_digits(self):
        self.run_samples()
        out = self.outputs()
        summary = json.loads(out["garmin/metrics/training_status/%s.json" % DAY])
        devices = json.loads(out["garmin/metrics/devices.json"])
        key = next(iter(summary["map"]))
        synthetic = devices[0]["deviceId"]
        self.assertEqual(str(synthetic), key)
        self.assertEqual(summary["map"][key]["deviceId"], synthetic)
        self.assertEqual(summary["recordedDevices"][0]["deviceId"], synthetic)
        self.assertEqual(len(key), len(DEVICE))
        self.assertGreater(synthetic, 2 ** 31)
        self.assertTrue(check.SYNTHETIC_ID.fullmatch(key))

    def test_names_gps_birth_date_uuid_serial_and_redact_rules_are_replaced(self):
        self.run_samples()
        out = self.outputs()
        profile = json.loads(out["garmin/metrics/user_profile.json"])
        self.assertEqual(profile["userData"]["birthDate"], "1990-01-01")
        self.assertIsNone(profile["userData"]["weatherLocation"]["latitude"])
        self.assertTrue(profile["userData"]["weatherLocation"]["locationName"].startswith("Sample"))
        summary = json.loads(out["garmin/metrics/summary/%s.json" % DAY])
        self.assertEqual(summary["uuid"], "00000000-0000-4000-8000-000000000001")
        self.assertEqual(summary["note"], "we met in a town")
        self.assertIsNone(summary["startLatitude"])
        devices = json.loads(out["garmin/metrics/devices.json"])
        self.assertTrue(check.SYNTHETIC_ID.fullmatch(devices[0]["serialNumber"]))
        self.assertEqual(len(devices[0]["serialNumber"]), len(SERIAL))
        self.assertNotIn(SERIAL, devices[0]["deviceSettingsFile"])

    def test_an_id_equal_to_a_timestamp_leaves_the_timestamp_intact(self):
        self.run_samples()
        sleep = json.loads(self.outputs()["garmin/metrics/sleep/%s.json" % DAY])
        self.assertEqual(sleep["dailySleepDTO"]["sleepStartTimestampGMT"], STAMP)
        self.assertEqual(sleep["sleepLevels"], [[STAMP, 3], [STAMP + 60000, 2]])
        self.assertNotEqual(sleep["dailySleepDTO"]["id"], STAMP)
        self.assertEqual(len(str(sleep["dailySleepDTO"]["id"])), len(SLEEP_ID))

    def test_files_are_written_with_four_space_indent_and_a_trailing_newline(self):
        self.run_samples()
        text = self.outputs()["garmin/metrics/user_profile.json"].decode("utf-8")
        self.assertTrue(text.startswith('{\n    "id": 90'), text[:20])
        self.assertTrue(text.endswith('\n    }\n}\n'), text[-12:])

    def test_a_serial_too_short_for_a_synthetic_id_is_refused(self):
        write(self.source, "garmin/metrics/devices.json", [{"serialNumber": "1234"}])
        with self.assertRaises(data_archive.RefusedError):
            self.run_samples()

    def test_a_number_under_a_time_key_equal_to_an_id_is_kept(self):
        write(self.source, "garmin/metrics/summary/%s.json" % DAY, {"startTimeLocal": int(DEVICE), "d": int(DEVICE)})
        self.run_samples()
        out = json.loads(self.outputs()["garmin/metrics/summary/%s.json" % DAY])
        self.assertEqual(out["startTimeLocal"], int(DEVICE))
        self.assertNotEqual(out["d"], int(DEVICE))

    def test_output_passes_the_check_and_two_runs_are_byte_identical(self):
        self.run_samples()
        self.assertEqual(check.sample_findings(self.out, RULES), [])
        first = self.outputs()
        self.assertTrue(all(b.endswith((b"}\n", b"]\n")) for rel, b in first.items() if rel.endswith(".json")))
        self.assertIn(b'\n    "', first["garmin/metrics/user_profile.json"])
        self.run_samples()
        self.assertEqual(self.outputs(), first)


class RefusalTest(SamplesCase):
    def test_a_real_id_left_in_an_object_key_is_a_leak(self):
        write(self.source, "garmin/metrics/summary/%s.json" % DAY, {"x" + DEVICE + "0": 1, "d": int(DEVICE)})
        with self.assertRaises(data_archive.RefusedError):
            self.run_samples()

    def prior(self):
        """Put a marker file in the output folder and return the tree."""
        write(self.out, "garmin/marker.json", {"a": 1})
        return self.outputs()

    def test_output_that_fails_the_check_is_refused_and_writes_nothing(self):
        write(self.source, "garmin/metrics/summary/%s.json" % DAY, {"mail": "alice" + "@" + "corp.com"})
        before = self.prior()
        with self.assertRaises(data_archive.RefusedError) as caught:
            self.run_samples()
        self.assertNotIn("corp.com", str(caught.exception))
        self.assertEqual(self.outputs(), before)

    def test_a_real_id_left_in_a_longer_digit_run_is_a_leak_and_writes_nothing(self):
        write(self.source, "garmin/metrics/summary/%s.json" % DAY, {"note": "x" + DEVICE + "0", "d": int(DEVICE)})
        before = self.prior()
        with self.assertRaises(data_archive.RefusedError) as caught:
            self.run_samples()
        self.assertNotIn(DEVICE, str(caught.exception))
        self.assertEqual(self.outputs(), before)


class FitRefusalTest(SamplesCase):
    def refused(self, scrub):
        """The RefusedError of a run whose FIT scrub is replaced by scrub (the output folder must stay untouched)."""
        write(self.out, "garmin/marker.json", {"a": 1})
        before = read_tree(self.out)
        with mock.patch.object(samples.fit, "scrub", scrub), self.assertRaises(data_archive.RefusedError) as caught:
            self.run_samples()
        self.assertEqual(read_tree(self.out), before)
        for secret in (RUN, STRENGTH, str(SERIAL_TWO)):
            self.assertNotIn(secret, str(caught.exception))
        return str(caught.exception)

    def test_a_fit_left_unclean_is_refused_and_nothing_is_written(self):
        self.assertIn("field", self.refused(lambda data: data))

    def test_a_serial_left_in_a_kept_place_is_refused(self):
        def leaky(data):
            clean = bytearray(SCRUB(data))
            clean[-3:-2] = b"x"
            return bytes(clean) + SERIAL_TWO.to_bytes(4, "little")
        self.assertIn("serial", self.refused(leaky))
        self.assertIn("unreadable", self.refused(leaky))

    def test_the_real_activity_id_left_in_the_fit_is_refused(self):
        self.assertIn("id", self.refused(lambda data: SCRUB(data) + RUN.encode() + STRENGTH.encode()))


class MainTest(SamplesCase):
    def run_main(self, *args):
        """(exit code, stdout, stderr) of samples.main."""
        out, err = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = samples.main(list(args))
        return code, out.getvalue(), err.getvalue()

    def test_main_writes_under_the_repository_samples_folder(self):
        repo = os.path.join(self.tmp.name, "repo")
        os.makedirs(repo)
        code, text, _ = self.run_main("--from", self.source, "--repo", repo)
        self.assertEqual(code, 0)
        self.assertIn(DAY, text)
        self.assertTrue(os.path.isfile(os.path.join(repo, "resources", "samples", "garmin", "metrics",
                                                    "devices.json")))

    def test_a_fit_left_unclean_exits_1_and_writes_nothing(self):
        repo = os.path.join(self.tmp.name, "repo")
        os.makedirs(repo)
        with mock.patch.object(samples.fit, "scrub", lambda data: data):
            code, text, err = self.run_main("--from", self.source, "--repo", repo)
        self.assertEqual((code, text), (1, ""))
        self.assertTrue(err.startswith("refused: "))
        self.assertEqual(os.listdir(repo), [])

    def test_usage_errors_exit_2_with_one_error_line(self):
        code, text, err = self.run_main("--repo", self.tmp.name)
        self.assertEqual((code, text), (2, ""))
        self.assertEqual(len(err.splitlines()), 1)
        self.assertTrue(err.startswith("error: "))


if __name__ == "__main__":
    unittest.main()
