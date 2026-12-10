"""Read-only checks on deploy/: every pod declares resources, sync Jobs have a deadline above their curl timeout."""
import glob
import json
import os
import re
import unittest

import yaml

from helpers import ROOT

MANIFESTS = os.path.join(ROOT, "deploy", "manifests")
QUANTITY = re.compile(r"^(\d+)(m|Mi|Gi)?$")


def load_documents():
    """Every (path, document) under deploy/manifests."""
    found = []
    for path in sorted(glob.glob(os.path.join(MANIFESTS, "**", "*.yaml"), recursive=True)):
        with open(path, encoding="utf-8") as handle:
            found.extend((path, doc) for doc in yaml.safe_load_all(handle) if isinstance(doc, dict))
    return found


def pod_spec(doc):
    """The pod spec of a Deployment, Job or CronJob document, else None."""
    kind = doc.get("kind")
    spec = doc.get("spec") or {}
    if kind in ("Deployment", "Job"):
        return spec.get("template", {}).get("spec")
    if kind == "CronJob":
        return spec.get("jobTemplate", {}).get("spec", {}).get("template", {}).get("spec")
    return None


def to_number(quantity):
    """A CPU or memory quantity in comparable units (millicores, MiB)."""
    match = QUANTITY.match(str(quantity))
    if match is None:
        raise ValueError(f"unsupported quantity {quantity!r}")
    value, unit = int(match.group(1)), match.group(2)
    if unit == "Gi":
        return value * 1024
    return value


def resource_problems(container):
    """What is missing or inconsistent in a container's resources (empty when fine)."""
    res = container.get("resources") or {}
    requests, limits = res.get("requests") or {}, res.get("limits") or {}
    problems = [f"missing {name}" for name, section in (("requests.cpu", requests), ("requests.memory", requests),
                                                        ("limits.memory", limits))
                if name.split(".")[1] not in section]
    if not problems and to_number(requests["memory"]) > to_number(limits["memory"]):
        problems.append("requests.memory above limits.memory")
    return problems


class ManifestResourcesTest(unittest.TestCase):
    """Every container in deploy/manifests declares requests and a memory limit."""

    def test_every_container_has_resources(self):
        seen = 0
        failures = []
        for path, doc in load_documents():
            spec = pod_spec(doc)
            if spec is None:
                continue
            for container in spec.get("containers", []):
                seen += 1
                for problem in resource_problems(container):
                    failures.append(f"{os.path.relpath(path, ROOT)} {container['name']}: {problem}")
        self.assertGreaterEqual(seen, 9, "the walk must find the pod specs it checks")
        self.assertEqual([], failures)

    def test_sync_deadline_above_curl_max_time(self):
        seen = 0
        for path, doc in load_documents():
            if doc.get("kind") != "CronJob":
                continue
            args = " ".join(str(a) for c in pod_spec(doc)["containers"] for a in c.get("args", []))
            match = re.search(r"--max-time (\d+)", args)
            if match is None:
                continue
            seen += 1
            deadline = doc["spec"]["jobTemplate"]["spec"].get("activeDeadlineSeconds")
            name = os.path.relpath(path, ROOT)
            self.assertIsNotNone(deadline, f"{name}: no activeDeadlineSeconds")
            self.assertGreater(deadline, int(match.group(1)), name)
        self.assertGreaterEqual(seen, 2)

    def test_sync_cronjobs_fire_and_forget(self):
        """The Job only triggers the sync (the route answers 202 at once): a short curl timeout and deadline."""
        seen = 0
        for path, doc in load_documents():
            if doc.get("kind") != "CronJob" or not doc["metadata"]["name"].startswith("garmin-sync-"):
                continue
            seen += 1
            name = os.path.relpath(path, ROOT)
            args = " ".join(str(a) for c in pod_spec(doc)["containers"] for a in c.get("args", []))
            self.assertIn("--max-time 60 ", args + " ", name)
            self.assertIn("--write-out", args, name)
            self.assertEqual(300, doc["spec"]["jobTemplate"]["spec"]["activeDeadlineSeconds"], name)
        self.assertEqual(2, seen)

    # passes-at-base: the CronJobs already posted to the app Service, this guards the URL the proof depends on
    def test_sync_cronjobs_post_to_the_app_service(self):
        seen = 0
        for path, doc in load_documents():
            if doc.get("kind") != "CronJob" or not doc["metadata"]["name"].startswith("garmin-sync-"):
                continue
            seen += 1
            args = " ".join(str(a) for c in pod_spec(doc)["containers"] for a in c.get("args", []))
            self.assertIn("-X POST", args)
            self.assertIn(
                "http://autonomics.autonomics.svc.cluster.local/autonomics/api/internal/sync/garmin", args, path
            )
        self.assertEqual(2, seen)

    def test_limit_range_defaults_the_app_namespace_and_is_deployed(self):
        ranges = [doc for _, doc in load_documents() if doc.get("kind") == "LimitRange"]
        self.assertEqual(["default-resources"], [r["metadata"]["name"] for r in ranges])
        self.assertEqual("autonomics", ranges[0]["metadata"]["namespace"])
        item = ranges[0]["spec"]["limits"][0]
        self.assertEqual("Container", item["type"])
        self.assertEqual({"cpu", "memory"}, set(item["defaultRequest"]))
        self.assertEqual({"memory"}, set(item["default"]), "no default CPU limit: it would throttle the app")
        with open(os.path.join(ROOT, "deploy", "skaffold-autonomics.yaml"), encoding="utf-8") as handle:
            listed = yaml.safe_load(handle)["manifests"]["rawYaml"]
        self.assertIn("manifests/autonomics/limit-range.yaml", listed)
        # The prod profile replaces entries 2 and 4 by index: the LimitRange must not shift them.
        self.assertEqual("manifests/autonomics/deployment-local.yaml", listed[2])
        self.assertEqual("manifests/autonomics/ingressroute-local.yaml", listed[4])

    # passes-at-base: regression guard, the house convention (no CPU limits) already held at BASE
    def test_no_container_sets_a_cpu_limit(self):
        for path, doc in load_documents():
            for container in (pod_spec(doc) or {}).get("containers", []):
                limits = (container.get("resources") or {}).get("limits") or {}
                self.assertNotIn("cpu", limits, f"{os.path.relpath(path, ROOT)} {container['name']}")


class OverridesTest(unittest.TestCase):
    """The verify Job and the restore pod get their containers from JSON overrides; those carry resources too."""

    # passes-at-base: regression guard, BASE had no containers override; a containers list drops image and env
    def test_skaffold_verify_override_keeps_the_generated_container(self):
        with open(os.path.join(ROOT, "deploy", "skaffold-verify.yaml"), encoding="utf-8") as handle:
            config = yaml.safe_load(handle)
        overrides = json.loads(config["verify"][0]["executionMode"]["kubernetesCluster"]["overrides"])
        self.assertNotIn("containers", overrides.get("spec", {}), "an override containers list drops image and env")

    def test_restore_overrides_have_resources(self):
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            line = next(row for row in handle if row.startswith("RESTORE_OVERRIDES"))
        overrides = json.loads(line.split("=", 1)[1])
        containers = overrides["spec"]["containers"]
        self.assertEqual(["restore"], [c["name"] for c in containers])
        self.assertEqual([], resource_problems(containers[0]))


class LocalMockGarminTests(unittest.TestCase):
    """MockGarmin is deployed to Rancher Desktop only: production never builds, applies or references it."""

    ORIGIN = "http://mock-garmin.autonomics.svc.cluster.local"
    SYNC_FILES = ("garmin-sync-morning-cronjob.yaml", "garmin-sync-day-cronjob.yaml")
    PROD_FILES = ("deployment-prod.yaml", "config-map.yaml") + SYNC_FILES

    @staticmethod
    def _config(name):
        with open(os.path.join(ROOT, "deploy", name), encoding="utf-8") as handle:
            return yaml.safe_load(handle)

    @staticmethod
    def _prod(config):
        return next(p for p in config.get("profiles", []) if p["name"] == "prod")

    # passes-at-base: guard, the mock does not exist at BASE and must never enter the production file list
    def test_prod_manifests_of_the_app_name_no_mock_file(self):
        config = self._config("skaffold-autonomics.yaml")
        raw = list(config["manifests"]["rawYaml"])
        for patch in self._prod(config)["patches"]:
            self.assertEqual("replace", patch["op"])
            raw[int(patch["path"].rsplit("/", 1)[1])] = patch["value"]
        self.assertEqual([], [r for r in raw if "mock-garmin" in r])

    def test_mock_config_prod_profile_builds_and_applies_nothing(self):
        config = self._config("skaffold-mock-garmin.yaml")
        self.assertEqual("autonomics.example/autonomics-mock-garmin", config["build"]["artifacts"][0]["image"])
        patches = {p["path"]: p for p in self._prod(config)["patches"]}
        for path in ("/build/artifacts", "/manifests/rawYaml"):
            self.assertEqual("replace", patches[path]["op"], path)
            self.assertEqual([], patches[path]["value"], path)
        self.assertEqual("production", self._prod(config)["activation"][0]["kubeContext"])

    def test_root_config_routes_the_mock_profile(self):
        profile = next(p for p in self._config("../skaffold.yaml")["profiles"] if p["name"] == "mock-garmin")
        self.assertEqual("deploy/skaffold-mock-garmin.yaml", profile["patches"][0]["value"][0]["path"])

    # passes-at-base: guard, production files carry no mock wiring at BASE and must keep it that way
    def test_prod_files_carry_no_mock_wiring(self):
        for name in self.PROD_FILES:
            with open(os.path.join(MANIFESTS, "autonomics", name), encoding="utf-8") as handle:
                text = handle.read()
            for needle in ("mock-garmin", "Garmin__BaseUrls", "Sync__"):
                self.assertNotIn(needle, text, f"{name}: {needle}")

    def test_local_base_urls_equal_the_mock_service_origin(self):
        with open(os.path.join(MANIFESTS, "autonomics", "mock-garmin-service-local.yaml"), encoding="utf-8") as handle:
            service = yaml.safe_load(handle)
        self.assertEqual("mock-garmin", service["metadata"]["name"])
        self.assertEqual("autonomics", service["metadata"]["namespace"])
        self.assertEqual(80, service["spec"]["ports"][0]["port"])
        self.assertEqual(f"http://{service['metadata']['name']}.{service['metadata']['namespace']}.svc.cluster.local",
                         self.ORIGIN)
        with open(os.path.join(MANIFESTS, "autonomics", "deployment-local.yaml"), encoding="utf-8") as handle:
            env = {e["name"]: e.get("value") for e in yaml.safe_load(handle)["spec"]["template"]["spec"]
                   ["containers"][0]["env"]}
        urls = {k: v for k, v in env.items() if k.startswith("Garmin__BaseUrls__")}
        self.assertEqual({"Sso", "DiAuth", "ConnectApi"}, {k.rsplit("__", 1)[1] for k in urls})
        self.assertEqual({self.ORIGIN}, set(urls.values()))
        self.assertEqual("00:00:00.020", env["Sync__RequestDelay"])

    def test_mock_deployment_is_local_and_probed(self):
        with open(os.path.join(MANIFESTS, "autonomics", "mock-garmin-deployment-local.yaml"), encoding="utf-8") as h:
            deployment = yaml.safe_load(h)
        container = deployment["spec"]["template"]["spec"]["containers"][0]
        self.assertEqual("autonomics.example/autonomics-mock-garmin", container["image"])
        self.assertEqual("/health", container["readinessProbe"]["httpGet"]["path"])
        self.assertEqual("/health", container["livenessProbe"]["httpGet"]["path"])
        self.assertEqual(1, deployment["spec"]["replicas"])

    def test_deploy_script_builds_and_applies_the_mock_only_locally(self):
        with open(os.path.join(ROOT, "deploy", "scripts", "deploy.sh"), encoding="utf-8") as handle:
            text = handle.read()
        self.assertRegex(text, r'if \[ -z "\$PROFILE_PREFIX" \]; then\n(?:.*\n)*?.*-p mock-garmin(?:.*\n)*?fi')
        for line in text.splitlines():
            if "mock-garmin" in line and "skaffold" in line:
                self.assertNotIn("PROFILE_PREFIX}mock", line)

    def test_every_skaffold_deploy_line_passes_the_built_artifacts(self):
        with open(os.path.join(ROOT, "deploy", "scripts", "deploy.sh"), encoding="utf-8") as handle:
            lines = [row for row in handle if re.match(r"\s*skaffold deploy\b", row)]
        self.assertGreaterEqual(len(lines), 2)
        for line in lines:
            self.assertIn(' -a "$_BUILD_JSON"', line)


if __name__ == "__main__":
    unittest.main()
