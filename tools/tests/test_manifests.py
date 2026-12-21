"""Read-only checks on deploy/: every pod declares resources, sync Jobs have a deadline above their curl timeout."""
import glob
import json
import os
import re
import shutil
import signal
import subprocess
import tempfile
import time
import unittest
import urllib.parse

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
        # deploy/kustomize/prod lists the same files, in this order, with the prod variants: the LimitRange stays last.
        self.assertEqual("manifests/autonomics/limit-range.yaml", listed[-1])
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

    def test_only_the_local_verify_profile_sets_the_local_e2e_gate(self):
        with open(os.path.join(ROOT, "deploy", "skaffold-verify.yaml"), encoding="utf-8") as handle:
            config = yaml.safe_load(handle)
        gate = "AUTONOMICS_E2E_LOCAL"
        base_env = [e["name"] for e in config["verify"][0]["container"]["env"]]
        self.assertNotIn(gate, base_env, "the base env is what production runs")
        setting = {p["name"] for p in config["profiles"] if gate in json.dumps(p.get("patches", []))}
        self.assertEqual({"local"}, setting)
        local = next(p for p in config["profiles"] if p["name"] == "local")
        self.assertNotIn("activation", local, "nothing turns the gate on by context: the scripts pass `verify,local`")
        self.assertEqual([{"op": "add", "path": "/verify/0/container/env/-", "value": {"name": gate, "value": "1"}}],
                         local["patches"])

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
        self.assertEqual([], [r for r in config["manifests"]["rawYaml"] if "mock-garmin" in r])
        patches = {p["path"]: p for p in self._prod(config)["patches"]}
        self.assertEqual([], patches["/manifests/rawYaml"]["value"])
        with open(KUSTOMIZATION, encoding="utf-8") as handle:
            resources = yaml.safe_load(handle)["resources"]
        self.assertEqual([], [r for r in resources if "mock-garmin" in r])

    def test_mock_config_prod_profile_builds_and_applies_nothing(self):
        config = self._config("skaffold-mock-garmin.yaml")
        self.assertEqual("autonomics-mock-garmin", config["build"]["artifacts"][0]["image"])
        patches = {p["path"]: p for p in self._prod(config)["patches"]}
        for path in ("/build/artifacts", "/manifests/rawYaml"):
            self.assertEqual("replace", patches[path]["op"], path)
            self.assertEqual([], patches[path]["value"], path)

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
        self.assertEqual("autonomics-mock-garmin", container["image"])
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


class BackupSafetyTests(unittest.TestCase):
    """The backup CronJob never deletes a younger partial; `make db-backup` refuses while a backup Job runs."""

    GUARD = os.path.join(ROOT, "deploy", "scripts", "backup-guard.sh")

    def test_backup_script_deletes_only_partials_older_than_an_hour(self):
        script = next(c["command"][-1] for _, d in load_documents() if d.get("kind") == "CronJob"
                      and d["metadata"]["name"] == "postgres-backup" for c in pod_spec(d)["containers"])
        self.assertRegex(script, r"find \"\$\{BACKUP_DIR\}\"[^\n]*-name '\*\.dump\.partial' -mmin \+60 [^\n]*-delete")

    def test_backup_script_sweeps_staged_restore_leftovers_older_than_an_hour(self):
        script = next(c["command"][-1] for _, d in load_documents() if d.get("kind") == "CronJob"
                      and d["metadata"]["name"] == "postgres-backup" for c in pod_spec(d)["containers"])
        self.assertRegex(script, r"find \"\$\{BACKUP_DIR\}\" -maxdepth 1 -name 'restore-from-\*' -mmin \+60 -type f "
                         r"-print -delete \|\| true")

    def _guard(self, jobs):
        with tempfile.TemporaryDirectory() as tmp:
            stub = os.path.join(tmp, "kubectl")
            with open(stub, "w", encoding="utf-8") as handle:
                handle.write("#!/bin/sh\nprintf %s \"$FIXTURE_JOBS\"\n")
            os.chmod(stub, 0o755)
            env = dict(os.environ, PATH=tmp + os.pathsep + os.environ["PATH"], FIXTURE_JOBS=jobs)
            return subprocess.run(["bash", self.GUARD, "ctx"], env=env, capture_output=True, text=True, check=False)

    def test_guard_refuses_while_a_backup_job_is_active(self):
        result = self._guard("postgres-backup-29123 1\npostgres-backup-29100 \n")
        self.assertEqual(result.returncode, 1)
        self.assertIn("postgres-backup-29123", result.stderr)

    def test_guard_passes_when_no_backup_job_is_active(self):
        self.assertEqual(self._guard("postgres-backup-29100 \nother 1\n").returncode, 0)
        self.assertEqual(self._guard("").returncode, 0)

    def test_make_db_backup_runs_the_guard_before_creating_the_job(self):
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            text = handle.read()
        target = text.split("\ndb-backup:")[1].split("\n\n")[0]
        self.assertIn("bash deploy/scripts/backup-guard.sh $(CTX_PROD) && \\", target)
        self.assertLess(target.index("backup-guard.sh"), target.index("create job"))


class SyncE2EScriptTests(unittest.TestCase):
    """deploy/scripts/sync-e2e.sh: refuses every context but the local one, and judges the run it triggered."""

    LOG = '{"id":7,"trigger":"schedule","status":"running"}\nsync triggered\n'

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.bin = os.path.join(self.tmp.name, "bin")
        os.makedirs(self.bin)
        self.calls = os.path.join(self.tmp.name, "calls.log")
        # A throwaway tree with its own site files (the ProdModeFromContextTests pattern): the script sources
        # site.sh from its own directory, so the real checkout's gitignored deploy/site.local.env would otherwise
        # reach it and change its context (M5.36).
        scripts = os.path.join(self.tmp.name, "tree", "deploy", "scripts")
        os.makedirs(scripts)
        for name in ("sync-e2e.sh", "site.sh"):
            shutil.copy(os.path.join(ROOT, "deploy", "scripts", name), scripts)
        with open(os.path.join(self.tmp.name, "tree", "deploy", "site.env"), "w", encoding="utf-8") as handle:
            handle.write("AUTONOMICS_REGISTRY=registry.example\nAUTONOMICS_PROD_CONTEXT=production\n"
                         "AUTONOMICS_LOCAL_CONTEXT=rancher-desktop\nAUTONOMICS_PROD_HOST_RULE=(Host(`x.test`))\n")
        self.script = os.path.join(scripts, "sync-e2e.sh")
        for name in ("kubectl", "curl", "skaffold"):
            self._stub(name, f'echo "{name} $*" >> "{self.calls}"\n' + self._body(name))

    def _body(self, name):
        if name == "kubectl":
            return ('case "$*" in *" logs "*) printf %s "$FIXTURE_LOG";; *" wait "*) exit "${WAIT_RC:-0}";; '
                    '*" exec "*) exit "${EXEC_RC:-0}";; *" rollout restart "*) exit "${ROLLOUT_RC:-0}";; esac\n')
        if name == "curl":
            return (
                'case "$*" in\n'
                '*auth/garmin/status*) printf %s "${FIXTURE_STATUS:-}";;\n'
                '*auth/garmin/login*)\n'
                '  if [ -n "${FIXTURE_LOGIN_FILE:-}" ]; then\n'
                '    if [ ! -s "$FIXTURE_LOGIN_FILE" ]; then exit 28; fi\n'
                '    IFS= read -r line < "$FIXTURE_LOGIN_FILE"\n'
                '    tail -n +2 "$FIXTURE_LOGIN_FILE" > "${FIXTURE_LOGIN_FILE}.tmp"'
                ' && mv "${FIXTURE_LOGIN_FILE}.tmp" "$FIXTURE_LOGIN_FILE"\n'
                '    if [ -z "$line" ]; then exit 28; fi\n'
                '    printf "%s\\n" "$line"\n'
                '  else\n'
                '    echo \'{"status":"connected"}\'\n'
                '  fi;;\n'
                '*sync/runs*) printf %s "$FIXTURE_RUNS";;\n'
                'esac\n'
            )
        return ""

    def _stub(self, name, body):
        path = os.path.join(self.bin, name)
        with open(path, "w", encoding="utf-8") as handle:
            handle.write("#!/bin/sh\n" + body)
        os.chmod(path, 0o755)

    def _run(self, *args, runs="[]", log=LOG, wait_rc="0", login_answers=None, exec_rc="0", rollout_rc="0", status=""):
        env = dict(os.environ, PATH=self.bin + os.pathsep + os.environ["PATH"], AUT_LOCK_local_cluster="1",
                   SYNC_E2E_STEP="0", SYNC_E2E_DEADLINE="0", FIXTURE_RUNS=runs, FIXTURE_LOG=log, WAIT_RC=wait_rc,
                   EXEC_RC=exec_rc, ROLLOUT_RC=rollout_rc, FIXTURE_STATUS=status)
        if login_answers is not None:
            login_file = os.path.join(self.tmp.name, "login.txt")
            with open(login_file, "w", encoding="utf-8") as handle:
                handle.write("\n".join(login_answers) + "\n")
            env["FIXTURE_LOGIN_FILE"] = login_file
        return subprocess.run(["bash", self.script, *args], env=env, capture_output=True, text=True, check=False)

    def _calls(self):
        if not os.path.exists(self.calls):
            return []
        with open(self.calls, encoding="utf-8") as handle:
            return handle.read().splitlines()

    def _resets(self):
        """The kubectl postgres session-reset calls, in call order."""
        return [c for c in self._calls() if "autonomics-storage exec deploy/postgres" in c
                and "UPDATE garmin_auth_state SET status = 'Expired'" in c]

    def test_deploy_and_e2e_call_it_in_the_local_branch_only(self):
        for name in ("deploy.sh", "e2e.sh"):
            with open(os.path.join(ROOT, "deploy", "scripts", name), encoding="utf-8") as handle:
                text = handle.read()
            self.assertRegex(text, r'if \[ -z "\$PROFILE_PREFIX" \]; then\n[^\n]*\n\s*bash deploy/scripts/sync-e2e\.sh '
                                   r'"\$\{KUBE_CONTEXT\}"\nfi\n', name)

    def test_refuses_production_and_a_missing_context_before_any_call(self):
        for args in ((read_site(SITE_ENV)["AUTONOMICS_PROD_CONTEXT"],), ()):
            result = self._run(*args)
            self.assertEqual(2, result.returncode, args)
            self.assertEqual([], self._calls(), args)

    def test_passes_when_the_triggered_run_succeeded(self):
        runs = '[{"id":8,"status":"failed"},{"id":7,"status":"succeeded","dailyUpserts":3,"activitiesAdded":1}]'
        result = self._run("rancher-desktop", runs=runs)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("ok    sync run 7 succeeded (3 daily, 1 activities)", result.stdout)
        self.assertTrue(any("create job garmin-sync-e2e --from=cronjob/garmin-sync-day" in c for c in self._calls()))

    def test_fails_when_the_run_did_not_succeed(self):
        result = self._run("rancher-desktop", runs='[{"id":7,"status":"failed","dailyUpserts":0,"activitiesAdded":0}]')
        self.assertEqual(1, result.returncode)
        self.assertIn("FAIL", result.stderr)
        self.assertNotIn("ok    sync run", result.stdout)

    def test_fails_when_the_trigger_did_not_start_a_scheduled_run(self):
        result = self._run("rancher-desktop", log='{"id":7,"trigger":"schedule","status":"skipped"}\n')
        self.assertEqual(1, result.returncode)
        self.assertIn("FAIL", result.stderr)

    def test_fails_when_the_triggered_run_is_not_a_scheduled_one(self):
        result = self._run("rancher-desktop", log='{"id":7,"trigger":"catchUp","status":"running"}\n',
                           runs='[{"id":7,"status":"succeeded","dailyUpserts":1,"activitiesAdded":0}]')
        self.assertEqual(1, result.returncode)
        self.assertIn("did not start a scheduled run", result.stderr)

    def test_fails_when_the_job_does_not_complete(self):
        result = self._run("rancher-desktop", wait_rc="1")
        self.assertEqual(1, result.returncode)
        self.assertIn("did not complete", result.stderr)

    def test_retries_transient_login_timeout_until_connected(self):
        runs = '[{"id":7,"status":"succeeded","dailyUpserts":3,"activitiesAdded":1}]'
        result = self._run("rancher-desktop", runs=runs, login_answers=("", '{"status":"connected"}'))
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("ok    sync run 7 succeeded (3 daily, 1 activities)", result.stdout)
        login_calls = [c for c in self._calls() if "auth/garmin/login" in c]
        self.assertEqual(2, len(login_calls))
        self.assertTrue(all("--max-time 15" in c for c in login_calls), login_calls)

    def test_fails_after_five_transient_login_attempts(self):
        result = self._run("rancher-desktop", login_answers=("",))
        self.assertEqual(1, result.returncode)
        self.assertIn("login answered 'nothing' (not connected)", result.stderr)
        self.assertIn("make garmin-secret-upload", result.stderr)
        login_calls = [c for c in self._calls() if "auth/garmin/login" in c]
        self.assertEqual(5, len(login_calls))

    # passes-at-base: BASE only attempted login once; this guards that retry logic still fails fast on notConfigured
    def test_fails_fast_on_not_configured_without_retrying(self):
        result = self._run("rancher-desktop", login_answers=('{"status":"notConfigured"}', '{"status":"connected"}'))
        self.assertEqual(1, result.returncode)
        self.assertIn("login answered 'notConfigured' (not connected)", result.stderr)
        self.assertIn("make garmin-secret-upload", result.stderr)
        login_calls = [c for c in self._calls() if "auth/garmin/login" in c]
        self.assertEqual(1, len(login_calls))

    # passes-at-base: BASE only attempted login once; this guards that retry logic still fails fast on ProblemDetails
    def test_fails_fast_on_not_configured_problem_without_retrying(self):
        problem = '{"type":"urn:autonomics:problem:garmin-not-configured","status":409}'
        result = self._run("rancher-desktop", login_answers=(problem, '{"status":"connected"}'))
        self.assertEqual(1, result.returncode)
        self.assertIn("login answered '409' (not connected)", result.stderr)
        self.assertIn("make garmin-secret-upload", result.stderr)
        login_calls = [c for c in self._calls() if "auth/garmin/login" in c]
        self.assertEqual(1, len(login_calls))

    def test_resets_already_connected_state_and_retries_login(self):
        problem = '{"type":"urn:autonomics:problem:garmin-already-connected","status":409}'
        runs = '[{"id":7,"status":"succeeded","dailyUpserts":3,"activitiesAdded":1}]'
        result = self._run("rancher-desktop", runs=runs, login_answers=(problem, '{"status":"connected"}'))
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("ok    sync run 7 succeeded (3 daily, 1 activities)", result.stdout)
        calls = self._calls()
        login_calls = [c for c in calls if "auth/garmin/login" in c]
        self.assertEqual(2, len(login_calls))
        resets = self._resets()
        self.assertEqual(2, len(resets), calls)
        self.assertEqual(resets[-1], calls[-1])

    def test_expires_the_session_after_a_passing_check(self):
        runs = '[{"id":7,"status":"succeeded","dailyUpserts":3,"activitiesAdded":1}]'
        result = self._run("rancher-desktop", runs=runs, status='{"status":"connected"}')
        self.assertEqual(0, result.returncode, result.stderr)
        resets = self._resets()
        self.assertEqual(1, len(resets), resets)
        self.assertEqual(resets[-1], self._calls()[-1])
        self.assertIn("restored  Garmin session expired (found 'connected')", result.stdout)

    def test_expires_the_session_when_the_check_fails_after_login(self):
        result = self._run("rancher-desktop", runs='[{"id":7,"status":"failed","dailyUpserts":0,"activitiesAdded":0}]',
                           status='{"status":"connected"}')
        self.assertEqual(1, result.returncode)
        self.assertIn("FAIL", result.stderr)
        resets = self._resets()
        self.assertEqual(1, len(resets), resets)
        self.assertEqual(resets[-1], self._calls()[-1])

    def test_a_failed_reset_fails_a_passing_check(self):
        runs = '[{"id":7,"status":"succeeded","dailyUpserts":3,"activitiesAdded":1}]'
        result = self._run("rancher-desktop", runs=runs, exec_rc="1")
        self.assertEqual(1, result.returncode)
        self.assertIn("could not expire the Garmin session", result.stderr)
        self.assertIn("ok    sync run 7 succeeded", result.stdout)

    def test_a_failed_reset_keeps_a_failed_check_at_exit_1(self):
        result = self._run("rancher-desktop", runs='[{"id":7,"status":"failed","dailyUpserts":0,"activitiesAdded":0}]',
                           exec_rc="1")
        self.assertEqual(1, result.returncode)
        self.assertIn("sync run 7 ended 'failed'", result.stderr)
        self.assertIn("could not expire", result.stderr)

    # passes-at-base: guards that the exit trap only resets after a login was attempted
    def test_does_not_touch_the_session_when_the_mock_restart_fails(self):
        result = self._run("rancher-desktop", rollout_rc="1")
        self.assertEqual(1, result.returncode)
        self.assertEqual([], self._resets())
        self.assertFalse(any("auth/garmin/login" in c for c in self._calls()))


class PgRestoreScriptTests(unittest.TestCase):
    """deploy/scripts/pg-restore.sh: an unlistable or empty dump is refused before anything is dropped."""

    SCRIPT = os.path.join(ROOT, "deploy", "scripts", "pg-restore.sh")
    GOOD_TOC = (";\n; Archive created at 2026-12-09\n217; 1259 16401 TABLE public activities owner\n"
                "218; 1259 16402 TABLE public days owner\n")
    HEADER_ONLY = ";\n; Archive created at 2026-12-09\n;     dbname: autonomics\n"

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.bin = os.path.join(self.tmp.name, "bin")
        self.backups = os.path.join(self.tmp.name, "backups")
        os.makedirs(self.bin)
        os.makedirs(self.backups)
        with open(os.path.join(self.backups, "x.dump"), "w", encoding="utf-8") as handle:
            handle.write("not empty")
        self.calls = os.path.join(self.tmp.name, "calls.log")
        with open(self.SCRIPT, encoding="utf-8") as handle:
            text = handle.read()
        self.assertIn("/backups", text)
        self.script = os.path.join(self.tmp.name, "pg-restore.sh")
        with open(self.script, "w", encoding="utf-8") as handle:
            handle.write(text.replace("/backups", self.backups))
        self._stub("pg_restore", f'echo "pg_restore $*" >> "{self.calls}"\n'
                   'case "$*" in *--list*)\n'
                   '  printf %s "$FIXTURE_TOC"\n'
                   '  if [ "${LIST_RC:-0}" != 0 ]; then echo "not a valid archive" >&2; exit "$LIST_RC"; fi;;\n'
                   '*--no-owner*) exit "${RESTORE_RC:-0}";;\n'
                   'esac\n')
        self._stub("psql", f'echo "psql $*" >> "{self.calls}"\n'
                   'case "$*" in\n*"DROP DATABASE"*) exit "${DROP_RC:-0}";;\n'
                   '*"CREATE DATABASE"*) exit "${CREATE_RC:-0}";;\nesac\n')

    def _stub(self, name, body):
        path = os.path.join(self.bin, name)
        with open(path, "w", encoding="utf-8") as handle:
            handle.write("#!/bin/sh\n" + body)
        os.chmod(path, 0o755)

    def _run(self, toc, list_rc="0", **extra):
        env = dict(os.environ, PATH=self.bin + os.pathsep + os.environ["PATH"], FIXTURE_TOC=toc, LIST_RC=list_rc,
                   **extra)
        result = subprocess.run(["bash", self.script, "x.dump", "scratch-db", "0"], env=env, capture_output=True,
                                text=True, check=False)
        calls = []
        if os.path.exists(self.calls):
            with open(self.calls, encoding="utf-8") as handle:
                calls = handle.read().splitlines()
        return result, calls

    def _assert_refused_untouched(self, result, calls):
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn("nothing was dropped", result.stderr)
        self.assertTrue(any("--list" in call for call in calls), calls)
        self.assertEqual([], [call for call in calls if call.startswith("psql")], calls)

    def test_unreadable_dump_is_refused_before_any_psql(self):
        result, calls = self._run(self.GOOD_TOC, list_rc="1")
        self._assert_refused_untouched(result, calls)
        self.assertIn("cannot read", result.stderr)

    def test_header_only_toc_is_refused_before_any_psql(self):
        result, calls = self._run(self.HEADER_ONLY)
        self._assert_refused_untouched(result, calls)

    # passes-at-base: the guard for the unchanged happy path (list, drop, create, restore)
    def test_good_toc_lists_then_drops_creates_and_restores(self):
        result, calls = self._run(self.GOOD_TOC)
        self.assertEqual(result.returncode, 0, result.stderr)
        positions = [next(i for i, call in enumerate(calls) if marker in call)
                     for marker in ("--list", "DROP DATABASE", "CREATE DATABASE", "--no-owner")]
        self.assertEqual(positions, sorted(positions), calls)
        self.assertIn("--dbname=scratch-db", calls[positions[-1]])

    def test_a_failure_after_the_drop_exits_3_naming_the_empty_target(self):
        for name in ("DROP_RC", "CREATE_RC", "RESTORE_RC"):
            with self.subTest(name):
                result, calls = self._run(self.GOOD_TOC, **{name: "1"})
                self.assertEqual(result.returncode, 3, result.stderr)
                self.assertIn("'scratch-db' is empty or partial", result.stderr)
                self.assertTrue(any("DROP DATABASE" in call for call in calls), calls)
                os.remove(self.calls)

    def test_entry_count_ignores_comment_lines(self):
        result, _ = self._run(self.GOOD_TOC)
        self.assertIn("table of contents entries: 2\n", result.stdout)


class DbRestoreScriptTests(unittest.TestCase):
    """deploy/scripts/db-restore.sh: locked, guarded and fail-fast, and a live restore stops the app around it."""

    SCRIPT = os.path.join(ROOT, "deploy", "scripts", "db-restore.sh")

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.bin = os.path.join(self.tmp.name, "bin")
        os.makedirs(self.bin)
        self.calls = os.path.join(self.tmp.name, "calls.log")
        body = (
            f'echo "${{AUT_LOCK_prod:-}}|$*" >> "{self.calls}"\n'
            'case "$*" in\n'
            '*" get deploy"*) [ -z "${DEPLOY_MISSING:-}" ] || { echo "NotFound: autonomics" >&2; exit 1; };;\n'
            '*" get jobs "*) printf %s "${FIXTURE_JOBS:-}";;\n'
            '*" get pods "*) printf %s "${PODS_LEFT:-}";;\n'
            '*" get cronjob "*) printf %s "${CRON_SUSPENDED:-false}";;\n'
            '*" run "*) exit "${RUN_RC:-0}";;\n'
            '*sha256sum*) printf "%s  /backups/x\\n" "${FIXTURE_SHA:-}";;\n'
            '*"wait --for=condition=ready"*) exit "${WAIT_RC:-0}";;\n'
            '*"wait --for=delete"*) exit "${DELETE_WAIT_RC:-0}";;\n'
            '*"bash -s"*) cat > /dev/null; exit "${EXEC_RC:-0}";;\n'
            '*" exec -i "*) cat > /dev/null;;\n'
            'esac\n'
        )
        path = os.path.join(self.bin, "kubectl")
        with open(path, "w", encoding="utf-8") as handle:
            handle.write("#!/bin/sh\n" + body)
        os.chmod(path, 0o755)

    def _run(self, dump="", target="autonomics-restore-check", live="0", **extra):
        env = {key: value for key, value in os.environ.items() if not key.startswith("AUT_LOCK_") and key != "FROM"}
        env.update(PATH=self.bin + os.pathsep + os.environ["PATH"], LOCK_ROOT=os.path.join(self.tmp.name, "locks"),
                   KUBECONFIG=os.path.join(self.tmp.name, "missing-kubeconfig"), DUMP=dump, TARGET_DB=target,
                   ALLOW_LIVE_RESTORE=live, RESTORE_OVERRIDES="{}")
        env.update(extra)
        result = subprocess.run(["bash", self.SCRIPT, "ctx"], env=env, capture_output=True, text=True, check=False)
        calls = []
        if os.path.exists(self.calls):
            with open(self.calls, encoding="utf-8") as handle:
                calls = handle.read().splitlines()
        return result, calls

    @staticmethod
    def _index(calls, *needles):
        return next(i for i, call in enumerate(calls) if all(needle in call for needle in needles))

    @staticmethod
    def _manifest_replicas():
        path = os.path.join(MANIFESTS, "autonomics", "deployment-prod.yaml")
        with open(path, encoding="utf-8") as handle:
            deployment = next(d for d in yaml.safe_load_all(handle) if d and d.get("kind") == "Deployment")
        return deployment["spec"]["replicas"]

    def test_listing_is_unlocked_unguarded_and_never_scales(self):
        result, calls = self._run()
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertTrue(any("ls -lht /backups" in call for call in calls), calls)
        self.assertFalse(any(" get jobs" in call or " scale " in call for call in calls), calls)
        self.assertTrue(all(call.startswith("|") for call in calls), calls)

    def test_restore_holds_the_prod_lock_and_checks_the_guard_before_the_pod(self):
        result, calls = self._run(dump="x.dump")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertTrue(calls and all(not call.startswith("|") for call in calls), calls)
        self.assertLess(self._index(calls, " get jobs"), self._index(calls, " run "))

    def test_active_backup_job_refuses_before_any_pod(self):
        result, calls = self._run(dump="x.dump", FIXTURE_JOBS="postgres-backup-29123 1\n")
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertFalse(any(" run " in call for call in calls), calls)

    def test_a_failing_step_ends_the_run_before_the_exec(self):
        for name in ("RUN_RC", "WAIT_RC"):
            with self.subTest(name):
                if os.path.exists(self.calls):
                    os.remove(self.calls)
                result, calls = self._run(dump="x.dump", **{name: "1"})
                self.assertNotEqual(result.returncode, 0)
                self.assertTrue(any(" run " in call for call in calls), calls)
                waited = any("wait --for=condition=ready" in call for call in calls)
                self.assertEqual(name == "WAIT_RC", waited, calls)
                self.assertFalse(any(" exec " in call for call in calls), calls)

    def test_missing_context_or_overrides_is_a_usage_error(self):
        base = {key: value for key, value in os.environ.items() if key != "RESTORE_OVERRIDES"}
        for args, extra in ((["ctx"], {}), ([], {"RESTORE_OVERRIDES": "{}"})):
            with self.subTest(args=args, extra=extra):
                result = subprocess.run(["bash", self.SCRIPT, *args], env={**base, **extra}, capture_output=True,
                                        text=True, check=False)
                self.assertEqual(result.returncode, 2, result.stderr)
                self.assertIn("usage:", result.stderr)

    def test_scratch_target_never_scales_even_with_allow_live(self):
        result, calls = self._run(dump="x.dump", live="1")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertFalse(any(" scale " in call for call in calls), calls)

    def _assert_live_sequence(self, target):
        replicas = self._manifest_replicas()
        result, calls = self._run(dump="x.dump", target=target, live="1")
        self.assertEqual(result.returncode, 0, result.stderr)
        order = [self._index(calls, "scale", "--replicas=0"), self._index(calls, "wait --for=delete"),
                 self._index(calls, "exec -i"), self._index(calls, "scale", f"--replicas={replicas}"),
                 self._index(calls, "rollout status"), self._index(calls, "delete pod", "--ignore-not-found")]
        self.assertEqual(order, sorted(order), calls)

    def test_live_autonomics_restore_stops_the_app_and_starts_it_again(self):
        self._assert_live_sequence("autonomics")

    def test_live_blobs_restore_stops_the_app_too(self):
        self._assert_live_sequence("autonomics-blobs")

    # passes-at-base: the renamed guard for a failure before DROP, which keeps scaling the app back up
    def test_a_live_restore_failure_before_drop_still_starts_the_app_again(self):
        result, calls = self._run(dump="x.dump", target="autonomics", live="1", EXEC_RC="1")
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertGreater(self._index(calls, "scale", "--replicas=1"), self._index(calls, "exec -i"))
        self.assertGreater(self._index(calls, "rollout status"), self._index(calls, "exec -i"))

    def test_a_live_restore_without_the_app_deployment_skips_the_scale(self):
        result, calls = self._run(dump="x.dump", target="autonomics", live="1", DEPLOY_MISSING="1")
        self.assertEqual(result.returncode, 0, result.stderr)
        self._index(calls, "exec -i")
        self.assertFalse(any(" scale " in call or "rollout status" in call or "wait --for=delete" in call
                             for call in calls), calls)
        self.assertIn("deploy/autonomics does not exist", result.stdout + result.stderr)

    def test_a_live_restore_that_fails_after_drop_leaves_the_app_down(self):
        for target in ("autonomics", "autonomics-blobs"):
            with self.subTest(target):
                if os.path.exists(self.calls):
                    os.remove(self.calls)
                result, calls = self._run(dump="x.dump", target=target, live="1", EXEC_RC="3")
                self.assertEqual(result.returncode, 3, result.stderr)
                exec_at = self._index(calls, "exec -i")
                self.assertFalse(any("--replicas=1" in call or "rollout status" in call for call in calls), calls)
                self.assertIn(target, result.stderr)
                self.assertIn("stays down", result.stderr)
                self.assertIn("scale deploy/autonomics --replicas=1", result.stderr)
                patches = self._patches(calls)
                self.assertEqual(['"suspend":true' in call for _, call in patches], [True, False], calls)
                self.assertGreater(patches[1][0], exec_at)
                self.assertTrue(any("delete pod" in call for call in calls), calls)

    def test_a_live_restore_that_fails_after_drop_removes_the_staged_file(self):
        with tempfile.TemporaryDirectory() as tmp:
            dump = os.path.join(tmp, "x.dump")
            with open(dump, "w", encoding="utf-8") as handle:
                handle.write("data")
            with open(os.path.join(tmp, "SHA256SUMS"), "w", encoding="utf-8") as handle:
                handle.write("abc  x.dump\n")
            result, calls = self._run(target="autonomics", live="1", EXEC_RC="3", FROM=dump, FIXTURE_SHA="abc")
        self.assertEqual(result.returncode, 3, result.stderr)
        self.assertTrue(any("rm -f /backups/restore-from-" in call for call in calls), calls)
        self.assertFalse(any("--replicas=1" in call for call in calls), calls)

    def test_app_pods_that_do_not_go_away_fail_before_the_exec_and_scale_back_up(self):
        result, calls = self._run(dump="x.dump", target="autonomics", live="1", DELETE_WAIT_RC="1",
                                  PODS_LEFT="pod/autonomics-1\n")
        self.assertNotEqual(result.returncode, 0)
        self.assertFalse(any("exec -i" in call for call in calls), calls)
        self.assertTrue(any("scale" in call and "--replicas=1" in call for call in calls), calls)

    @staticmethod
    def _patches(calls):
        return [(i, call) for i, call in enumerate(calls) if " patch cronjob" in call and "postgres-backup" in call]

    def test_restore_suspends_the_backup_cronjob_before_any_restore_call_and_resumes_it_last(self):
        result, calls = self._run(dump="x.dump")
        self.assertEqual(result.returncode, 0, result.stderr)
        patches = self._patches(calls)
        self.assertEqual(['"suspend":true' in call for _, call in patches], [True, False], calls)
        self.assertIn("-n autonomics-storage", patches[0][1])
        self.assertLess(patches[0][0], self._index(calls, " run "))
        self.assertLess(patches[0][0], self._index(calls, " get jobs"))
        self.assertGreater(patches[1][0], self._index(calls, "exec -i"))
        self.assertEqual(patches[1][0], len(calls) - 1, calls)

    # passes-at-base: the guard for the unchanged listing
    def test_listing_never_touches_the_backup_cronjob(self):
        _, calls = self._run()
        self.assertEqual(self._patches(calls), [])

    def test_the_cronjob_is_resumed_after_a_failing_restore(self):
        result, calls = self._run(dump="x.dump", EXEC_RC="1")
        self.assertEqual(result.returncode, 1, result.stderr)
        patches = self._patches(calls)
        self.assertEqual(['"suspend":true' in call for _, call in patches], [True, False], calls)
        self.assertGreater(patches[1][0], self._index(calls, "exec -i"))

    def test_the_cronjob_is_resumed_after_a_refusal_that_follows_the_suspend(self):
        result, calls = self._run(dump="x.dump", FIXTURE_JOBS="postgres-backup-29123 1\n")
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertEqual(['"suspend":true' in call for _, call in self._patches(calls)], [True, False], calls)
        self.assertFalse(any(" run " in call for call in calls), calls)

    # passes-at-base: the guard against the resume undoing a suspend the operator made
    def test_a_cronjob_that_was_already_suspended_stays_suspended(self):
        for extra in ({}, {"EXEC_RC": "1"}):
            with self.subTest(extra):
                if os.path.exists(self.calls):
                    os.remove(self.calls)
                _, calls = self._run(dump="x.dump", CRON_SUSPENDED="true", **extra)
                self.assertFalse(any('"suspend":false' in call for _, call in self._patches(calls)), calls)

    def test_an_interrupt_resumes_the_cronjob(self):
        hang = os.path.join(self.bin, "kubectl")
        with open(hang, encoding="utf-8") as handle:
            stub = handle.read()
        with open(hang, "w", encoding="utf-8") as handle:
            handle.write(stub.replace("case", 'case "$*" in *" exec -i "*) cat > /dev/null; sleep 30;; esac\ncase', 1))
        env = {key: value for key, value in os.environ.items() if not key.startswith("AUT_LOCK_") and key != "FROM"}
        env.update(PATH=self.bin + os.pathsep + os.environ["PATH"], LOCK_ROOT=os.path.join(self.tmp.name, "locks"),
                   DUMP="x.dump", TARGET_DB="autonomics-restore-check", ALLOW_LIVE_RESTORE="0",
                   RESTORE_OVERRIDES="{}")
        with subprocess.Popen(["bash", self.SCRIPT, "ctx"], env=env, stdout=subprocess.DEVNULL,
                              stderr=subprocess.DEVNULL, start_new_session=True) as proc:
            deadline = time.monotonic() + 20
            while time.monotonic() < deadline:
                if os.path.exists(self.calls):
                    with open(self.calls, encoding="utf-8") as handle:
                        if "exec -i" in handle.read():
                            break
                time.sleep(0.1)
            os.killpg(proc.pid, signal.SIGTERM)
            proc.wait(timeout=30)
        with open(self.calls, encoding="utf-8") as handle:
            calls = handle.read().splitlines()
        self.assertEqual(['"suspend":true' in call for _, call in self._patches(calls)], [True, False], calls)

    def test_make_db_restore_is_one_call_to_the_script(self):
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            text = handle.read()
        recipe = text.split("\ndb-restore:")[1].split("\n\n")[0]
        self.assertIn("bash deploy/scripts/db-restore.sh $(CTX_PROD)", recipe)
        self.assertIn("RESTORE_OVERRIDES='$(RESTORE_OVERRIDES)'", recipe)
        self.assertNotIn("kubectl", recipe)

    def _from_fixture(self, sums=True, entry=True, name="mac.dump"):
        folder = os.path.join(self.tmp.name, "mac")
        os.makedirs(folder, exist_ok=True)
        path = os.path.join(folder, name)
        with open(path, "wb") as handle:
            handle.write(b"dump-bytes")
        if sums:
            with open(os.path.join(folder, "SHA256SUMS"), "w", encoding="utf-8") as handle:
                handle.write(f"{self.SHA}  {name if entry else 'other.dump'}\n")
        return path

    SHA = "ab" * 32

    def test_from_refuses_before_any_call(self):
        good = self._from_fixture()
        folder = os.path.join(self.tmp.name, "other")
        os.makedirs(folder)
        with open(os.path.join(folder, "a.dump"), "wb") as handle:
            handle.write(b"x")
        with open(os.path.join(folder, "SHA256SUMS"), "w", encoding="utf-8") as handle:
            handle.write(f"{self.SHA}  b.dump\n")
        missing = os.path.join(self.tmp.name, "missing.dump")
        nosums = self._from_fixture(sums=False, name="nosums.dump")
        cases = {
            "both from and dump": ({"FROM": good, "dump": "x.dump"}, "FROM and DUMP are both set"),
            "not a file": ({"FROM": missing}, f"FROM={missing} is not a readable file"),
            "directory": ({"FROM": self.tmp.name}, f"FROM={self.tmp.name} is not a readable file"),
            "no SHA256SUMS": ({"FROM": nosums}, "is missing or has no entry for nosums.dump"),
            "no entry": ({"FROM": os.path.join(folder, "a.dump")}, "is missing or has no entry for a.dump"),
        }
        for label, (extra, refusal) in cases.items():
            with self.subTest(label):
                if os.path.exists(self.calls):
                    os.remove(self.calls)
                result, calls = self._run(**extra)
                self.assertEqual(result.returncode, 2, f"{label}: {result.stderr}")
                self.assertIn("REFUSED: ", result.stderr, label)
                self.assertIn(refusal, result.stderr, label)
                self.assertEqual([], calls, label)

    def test_from_stages_checks_restores_and_removes_the_staged_file(self):
        result, calls = self._run(FROM=self._from_fixture(), FIXTURE_SHA=self.SHA)
        self.assertEqual(result.returncode, 0, result.stderr)
        stage = re.search(r"restore-from-\d+-mac\.dump", "\n".join(calls)).group(0)
        order = [self._index(calls, " get jobs"), self._index(calls, " run "),
                 self._index(calls, "exec -i", f"/backups/{stage}.partial"), self._index(calls, "sha256sum"),
                 self._index(calls, " mv ", f"/backups/{stage}.partial", f"/backups/{stage}"),
                 self._index(calls, "exec -i", "bash -s", stage), self._index(calls, "rm -f", stage),
                 self._index(calls, "delete pod")]
        self.assertEqual(order, sorted(order), calls)
        self.assertTrue(all(not call.startswith("|") for call in calls), calls)

    def test_from_checksum_mismatch_never_restores_and_still_removes_the_stage(self):
        result, calls = self._run(FROM=self._from_fixture(), FIXTURE_SHA="cd" * 32)
        self.assertNotEqual(result.returncode, 0)
        self.assertFalse(any("bash -s" in call for call in calls), calls)
        self.assertFalse(any(" mv " in call for call in calls), calls)
        self.assertTrue(any("rm -f" in call and "restore-from-" in call for call in calls), calls)

    def test_make_db_restore_passes_from_and_the_pod_may_create_the_folder(self):
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            text = handle.read()
        self.assertIn("FROM='$(FROM)'", text.split("\ndb-restore:")[1].split("\n\n")[0])
        line = next(row for row in text.splitlines() if row.startswith("RESTORE_OVERRIDES"))
        volume = json.loads(line.split("=", 1)[1])["spec"]["volumes"][0]
        self.assertEqual("DirectoryOrCreate", volume["hostPath"]["type"])


class BackupPullScriptTests(unittest.TestCase):
    """deploy/scripts/backup-pull.sh: copies the newest complete dump pair off the production host and prunes."""

    SCRIPT = os.path.join(ROOT, "deploy", "scripts", "backup-pull.sh")
    KUBECTL = (
        'echo "$*" >> "$CALLS"\n'
        'case "$*" in *" exec "*) ;; *) exit 0;; esac\n'
        'while [ "$1" != "--" ]; do shift; done; shift\n'
        'for last; do :; done\n'
        'name="$(basename "$last")"\n'
        'case "$1" in\n'
        'printenv) echo "autonomics autonomics-blobs";;\n'
        'ls) ls -1 "$REMOTE";;\n'
        'stat) wc -c < "$REMOTE/$name" | tr -d " ";;\n'
        'sha256sum) (cd "$REMOTE" && shasum -a 256 "$name");;\n'
        'cat) case "${CORRUPT:-}" in\n'
        '  flip) tr a z < "$REMOTE/$name";; short) head -c 3 "$REMOTE/$name";; *) cat "$REMOTE/$name";; esac;;\n'
        'esac\n'
    )
    DOCKER = (
        'echo "docker $*" >> "$CALLS"\n'
        'case "${DOCKER_RC:-0}" in 0) echo "; 1 entry";; esac\n'
        'exit "${DOCKER_RC:-0}"\n'
    )

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.bin = os.path.join(self.tmp.name, "bin")
        self.remote = os.path.join(self.tmp.name, "remote")
        self.dest = os.path.join(self.tmp.name, "mac", "autonomics")
        self.calls = os.path.join(self.tmp.name, "calls.log")
        os.makedirs(self.bin)
        os.makedirs(self.remote)
        for name, body in (("kubectl", self.KUBECTL), ("docker", self.DOCKER)):
            path = os.path.join(self.bin, name)
            with open(path, "w", encoding="utf-8") as handle:
                handle.write("#!/bin/sh\n" + body)
            os.chmod(path, 0o755)
        for stamp in ("20261208-030000", "20261209-030000"):
            self._dump("autonomics", stamp)
            self._dump("autonomics-blobs", stamp)

    def _dump(self, database, stamp, suffix=".dump"):
        with open(os.path.join(self.remote, f"{database}-{stamp}{suffix}"), "w", encoding="utf-8") as handle:
            handle.write(f"abcdef {database} {stamp}\n")

    def _run(self, dest=None, **extra):
        env = dict(os.environ, PATH=self.bin + os.pathsep + os.environ["PATH"], AUT_LOCK_prod="1", CALLS=self.calls,
                   REMOTE=self.remote, BACKUP_PULL_DIR=self.dest if dest is None else dest)
        env.update(extra)
        return subprocess.run(["bash", self.SCRIPT, "ctx"], env=env, capture_output=True, text=True, check=False)

    def _calls(self):
        if not os.path.exists(self.calls):
            return []
        with open(self.calls, encoding="utf-8") as handle:
            return handle.read().splitlines()

    def _folders(self):
        return sorted(os.listdir(self.dest)) if os.path.isdir(self.dest) else []

    def test_pulls_the_newest_complete_pair_and_ignores_a_newer_lone_dump_and_a_partial(self):
        self._dump("autonomics", "20261210-030000")
        self._dump("autonomics-blobs", "20261210-030000", ".dump.partial")
        self._dump("autonomics", "20261211-030000", ".dump.partial")
        result = self._run()
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["20261209-030000"], self._folders())
        folder = os.path.join(self.dest, "20261209-030000")
        self.assertEqual(["SHA256SUMS", "autonomics-20261209-030000.dump", "autonomics-blobs-20261209-030000.dump"],
                         sorted(os.listdir(folder)))
        self.assertIn("autonomics-blobs-20261209-030000.dump", result.stdout)
        check = subprocess.run(["shasum", "-a", "256", "-c", "SHA256SUMS"], cwd=folder, capture_output=True,
                               check=False)
        self.assertEqual(0, check.returncode)
        self.assertTrue(any("pg_restore --list" in call and ":/d:ro" in call for call in self._calls()))

    def test_the_folder_and_the_dumps_are_owner_only_even_under_a_loose_umask(self):
        old = os.umask(0o022)
        self.addCleanup(os.umask, old)
        os.makedirs(self.dest, mode=0o755)
        os.chmod(self.dest, 0o755)
        self.assertEqual(0, self._run().returncode)
        folder = os.path.join(self.dest, "20261209-030000")
        self.assertEqual(0o700, os.stat(self.dest).st_mode & 0o777)
        self.assertEqual(0o700, os.stat(folder).st_mode & 0o777)
        for name in os.listdir(folder):
            self.assertEqual(0o600, os.stat(os.path.join(folder, name)).st_mode & 0o777, name)

    def test_the_script_sets_umask_077_before_it_creates_anything(self):
        with open(self.SCRIPT, encoding="utf-8") as handle:
            text = handle.read()
        self.assertIn("\numask 077\n", text)
        self.assertLess(text.index("\numask 077\n"), text.index("mkdir"))
        self.assertIn('chmod 700 "${dir}"', text)

    def test_a_second_run_is_up_to_date_and_copies_nothing(self):
        self.assertEqual(0, self._run().returncode)
        os.remove(self.calls)
        result = self._run()
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("up to date 20261209-030000", result.stdout)
        self.assertFalse(any(" cat " in call or "docker" in call for call in self._calls()), self._calls())

    def test_a_damaged_local_folder_is_pulled_again(self):
        self.assertEqual(0, self._run().returncode)
        victim = os.path.join(self.dest, "20261209-030000", "autonomics-20261209-030000.dump")
        with open(victim, "w", encoding="utf-8") as handle:
            handle.write("damaged")
        result = self._run()
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertNotIn("up to date", result.stdout)
        with open(victim, encoding="utf-8") as handle:
            self.assertTrue(handle.read().startswith("abcdef"))

    def test_wrong_bytes_or_a_short_copy_fail_and_leave_no_folder(self):
        for mode, reason in (("flip", "sha256"), ("short", "bytes copied")):
            with self.subTest(mode):
                result = self._run(CORRUPT=mode)
                self.assertNotEqual(0, result.returncode)
                self.assertIn("FAIL", result.stderr)
                self.assertIn(reason, result.stderr)
                self.assertEqual([], self._folders())

    def test_an_unreadable_archive_fails_and_leaves_no_folder(self):
        result = self._run(DOCKER_RC="1")
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertIn("pg_restore --list cannot read the copy", result.stderr)
        self.assertEqual([], self._folders())

    def test_prune_keeps_the_newest_and_removes_stale_partials(self):
        os.makedirs(self.dest)
        for stamp in ("20261101-030000", "20261102-030000", "20261103-030000", "20261104-030000.partial"):
            os.makedirs(os.path.join(self.dest, stamp))
        result = self._run(BACKUP_PULL_KEEP="2")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["20261103-030000", "20261209-030000"], self._folders())
        self.assertIn("pruned 20261101-030000", result.stdout)

    def test_prune_never_removes_the_folder_just_pulled(self):
        os.makedirs(os.path.join(self.dest, "20261230-030000"))
        result = self._run(BACKUP_PULL_KEEP="1")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["20261209-030000", "20261230-030000"], self._folders())

    def test_a_folder_inside_the_repository_is_refused_before_any_call(self):
        link = os.path.join(self.tmp.name, "link")
        os.symlink(os.path.join(ROOT, "docs"), link)
        escape = os.path.join(self.tmp.name, "nx", "..", os.path.relpath(ROOT, "/"), "tmp-escape")
        for dest in (os.path.join(ROOT, "tmp-backups"), os.path.join(link, "x"), "relative/dir", "/" + escape,
                     self.dest + "/../x", self.dest + ":x"):
            with self.subTest(dest):
                result = self._run(dest=dest)
                self.assertNotEqual(0, result.returncode)
                self.assertIn("REFUSED", result.stderr)
                self.assertEqual([], self._calls())
        self.assertFalse(os.path.exists(os.path.join(ROOT, "tmp-backups")))
        self.assertFalse(os.path.exists(os.path.join(ROOT, "tmp-escape")))
        self.assertFalse(os.path.exists(os.path.join(self.tmp.name, "nx")))

    def test_the_pull_pod_mounts_the_backups_read_only_with_resources(self):
        self.assertEqual(0, self._run().returncode)
        run = next(call for call in self._calls() if " run " in call)
        spec = json.loads(run.split("--overrides=", 1)[1])["spec"]
        container = spec["containers"][0]
        self.assertTrue(all(mount["readOnly"] is True for mount in container["volumeMounts"]), container)
        self.assertEqual([], resource_problems(container))
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            line = next(row for row in handle if row.startswith("RESTORE_OVERRIDES"))
        restore = json.loads(line.split("=", 1)[1])["spec"]["volumes"][0]["hostPath"]["path"]
        self.assertEqual(restore, spec["volumes"][0]["hostPath"]["path"])

    def test_the_pod_is_deleted_also_after_a_failure(self):
        self._run(CORRUPT="flip")
        self.assertTrue(any("delete pod" in call for call in self._calls()), self._calls())

    def test_the_script_takes_the_prod_lock(self):
        with open(self.SCRIPT, encoding="utf-8") as handle:
            text = handle.read()
        self.assertIn("AUT_LOCK_prod", text)
        self.assertIn("resource-lock.sh", text)

    def test_nothing_runs_it_automatically(self):
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            head, rest = handle.read().split("\nbackup-pull:", 1)
        others = head.splitlines() + rest.split("\n\n", 1)[1].splitlines()
        mentions = [line for line in others if "backup-pull" in line]
        self.assertTrue(all(line.startswith(".PHONY:") for line in mentions), mentions)
        for path in glob.glob(os.path.join(ROOT, "deploy", "**", "*"), recursive=True):
            if os.path.isfile(path) and os.path.basename(path) != "backup-pull.sh":
                with open(path, encoding="utf-8", errors="replace") as handle:
                    self.assertNotIn("backup-pull", handle.read(), path)

    def test_make_backup_pull_runs_the_script_against_production(self):
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            text = handle.read()
        recipe = text.split("\nbackup-pull:")[1].split("\n\n")[0]
        self.assertIn("bash deploy/scripts/backup-pull.sh $(CTX_PROD)", recipe)
        self.assertRegex(text, r"(?m)^\.PHONY:.*\bbackup-pull\b")


KUSTOMIZATION = os.path.join(ROOT, "deploy", "kustomize", "prod", "kustomization.yaml")
PROD_LOCAL_KUSTOMIZATION = os.path.join(ROOT, "deploy", "kustomize", "prod-local", "kustomization.yaml")
SITE_ENV = os.path.join(ROOT, "deploy", "site.env")
SITE_EXAMPLE = os.path.join(ROOT, "deploy", "site.example.env")
SITE_FILES = ("site.env", "site.local.env")

# The six neutral RFC 2606 defaults deploy/site.env carries (the old deploy/site.example.env values).
NEUTRAL_SITE = {"AUTONOMICS_REGISTRY": "registry.example", "AUTONOMICS_PROD_CONTEXT": "production",
                "AUTONOMICS_LOCAL_CONTEXT": "rancher-desktop",
                "AUTONOMICS_PROD_HOST_RULE": "(Host(`autonomics.example`))",
                "AUTONOMICS_PROD_TLS_NAMESPACE": "default", "AUTONOMICS_PROD_TLS_SECRET": "tls"}


def read_site(path):
    """The KEY=VALUE lines of a site file (comments and blank lines skipped, values taken verbatim)."""
    values = {}
    with open(path, encoding="utf-8") as handle:
        for row in handle.read().splitlines():
            if row and not row.startswith("#"):
                key, _, value = row.partition("=")
                values[key] = value
    return values


class SiteSettingsTests(unittest.TestCase):
    """deploy/site.env holds the neutral RFC 2606 defaults; this deployment's real values live in the gitignored
    deploy/site.local.env (docs/infra/DEPLOY.md, "Site settings")."""

    KEYS = {"AUTONOMICS_REGISTRY", "AUTONOMICS_PROD_CONTEXT", "AUTONOMICS_LOCAL_CONTEXT", "AUTONOMICS_PROD_HOST_RULE",
            "AUTONOMICS_PROD_TLS_NAMESPACE", "AUTONOMICS_PROD_TLS_SECRET"}

    def test_site_env_holds_the_six_neutral_values(self):
        site = read_site(SITE_ENV)
        self.assertEqual(self.KEYS, set(site))
        self.assertEqual(NEUTRAL_SITE, site)
        for key, value in site.items():
            self.assertNotRegex(value, r"[\"'$ ]" if key != "AUTONOMICS_PROD_HOST_RULE" else r"[\"'$]", key)

    def test_the_example_file_is_retired_and_the_override_is_ignored(self):
        self.assertFalse(os.path.exists(SITE_EXAMPLE),
                         "deploy/site.example.env is retired: deploy/site.env is the one tracked site file")
        with open(os.path.join(ROOT, ".gitignore"), encoding="utf-8") as handle:
            self.assertIn("deploy/site.local.env", handle.read())

    def test_site_env_header_names_the_copy_command(self):
        with open(SITE_ENV, encoding="utf-8") as handle:
            self.assertIn("cp deploy/site.env deploy/site.local.env", handle.read())


def tracked_deploy_files():
    """Every file under deploy/ plus skaffold.yaml and the Makefile, except the site files: site.local.env is the
    developer's untracked override and must never fail a scan of the tracked tree."""
    found = [os.path.join(ROOT, "skaffold.yaml"), os.path.join(ROOT, "Makefile")]
    for folder, _, names in os.walk(os.path.join(ROOT, "deploy")):
        found.extend(os.path.join(folder, n) for n in names if n not in SITE_FILES)
    return sorted(found)


class SiteNamesTests(unittest.TestCase):
    """The tracked tree holds no site file: the neutral defaults live in site.env, the real values in the gitignored
    site.local.env."""

    def test_no_deploy_file_is_a_site_file(self):  # passes-at-base: site.env was already excluded from the walk
        names = [os.path.basename(path) for path in tracked_deploy_files()]
        self.assertEqual([], [name for name in names if name in SITE_FILES])

    def test_prod_local_kustomization_merges_both_site_files(self):
        """prod-local is built from the same base as prod with both env files: kustomize rejects one key from two envs
        files, so the overlay merges the override into the site ConfigMap key by key (a key the override lacks fails
        the build) and the two real replacements then read the merged ConfigMap."""
        self.assertTrue(os.path.exists(PROD_LOCAL_KUSTOMIZATION),
                        "deploy/kustomize/prod-local/kustomization.yaml is missing")
        with open(PROD_LOCAL_KUSTOMIZATION, encoding="utf-8") as handle:
            overlay = yaml.safe_load(handle)
        with open(KUSTOMIZATION, encoding="utf-8") as handle:
            prod = yaml.safe_load(handle)
        self.assertEqual(prod["resources"], overlay["resources"], "the same base as prod")
        self.assertEqual(prod["sortOptions"], overlay["sortOptions"])
        self.assertEqual({"site": ["../../site.env"], "site-local": ["../../site.local.env"]},
                         {g["name"]: g["envs"] for g in overlay["configMapGenerator"] if "envs" in g})
        for generator in [g for g in overlay["configMapGenerator"] if "envs" in g]:
            self.assertTrue(generator["options"]["disableNameSuffixHash"])
            self.assertEqual("true", generator["options"]["annotations"]["config.kubernetes.io/local-config"])
        sources = [r["source"]["name"] for r in overlay["replacements"]]
        self.assertEqual(["site-local"] * 6 + ["site"] * 2, sources, "the merge runs before the real replacements")
        self.assertEqual({key: f"data.{key}" for key in NEUTRAL_SITE},
                         {r["source"]["fieldPath"].split(".", 1)[1]: r["targets"][0]["fieldPaths"][0]
                          for r in overlay["replacements"][:6]})
        self.assertEqual(prod["replacements"], overlay["replacements"][6:])
        with open(os.path.join(ROOT, "deploy", "skaffold-autonomics.yaml"), encoding="utf-8") as handle:
            config = yaml.safe_load(handle)
        profile = next(p for p in config["profiles"] if p["name"] == "prod-local")
        patch = next(p for p in profile["patches"] if p["path"] == "/manifests/kustomize/paths")
        self.assertEqual(["kustomize/prod-local"], patch["value"])

    def test_prod_kustomization_mirrors_the_local_list_and_reads_the_site(self):
        with open(os.path.join(ROOT, "deploy", "skaffold-autonomics.yaml"), encoding="utf-8") as handle:
            config = yaml.safe_load(handle)
        local = config["manifests"]["rawYaml"]
        with open(KUSTOMIZATION, encoding="utf-8") as handle:
            kustomization = yaml.safe_load(handle)
        expected = ["../../" + path.replace("-local.yaml", "-prod.yaml") for path in local]
        self.assertEqual(expected, kustomization["resources"])
        for resource in kustomization["resources"]:
            self.assertTrue(os.path.exists(os.path.normpath(os.path.join(os.path.dirname(KUSTOMIZATION), resource))))
        self.assertEqual({"order": "fifo"}, kustomization["sortOptions"], "the output order is the list order")
        generator = kustomization["configMapGenerator"][0]
        self.assertEqual(["../../site.env"], generator["envs"])
        self.assertTrue(generator["options"]["disableNameSuffixHash"])
        self.assertEqual("true", generator["options"]["annotations"]["config.kubernetes.io/local-config"])
        fields = {r["source"]["fieldPath"]: [(t["select"]["kind"], *t["fieldPaths"]) for t in r["targets"]]
                  for r in kustomization["replacements"]}
        self.assertEqual({"data.AUTONOMICS_PROD_HOST_RULE": [("IngressRoute", "spec.routes.0.match")],
                          "data.AUTONOMICS_PROD_CONTEXT": [("Deployment", "spec.template.spec.containers."
                                                            "[name=autonomics].env.[name=CLUSTER].value")]}, fields)
        prod = next(p for p in config["profiles"] if p["name"] == "prod")
        patches = {p["path"]: p for p in prod["patches"]}
        self.assertEqual([], patches["/manifests/rawYaml"]["value"])
        self.assertEqual(["kustomize/prod"], patches["/manifests/kustomize"]["value"]["paths"])
        build_args = patches["/manifests/kustomize"]["value"]["buildArgs"]
        self.assertEqual(["--load-restrictor", "LoadRestrictionsNone"], build_args)
        placeholders = {"ingressroute-prod.yaml": "site.invalid", "deployment-prod.yaml": "set-from-deploy-site-env"}
        for name, placeholder in placeholders.items():
            with open(os.path.join(MANIFESTS, "autonomics", name), encoding="utf-8") as handle:
                self.assertIn(placeholder, handle.read(), name)


DASHBOARD = os.path.join(ROOT, "deploy", "grafana", "autonomics.json")
ALERTING = os.path.join(ROOT, "deploy", "grafana", "alerting", "autonomics.yaml")


def dashboard_targets(node):
    """Every target of every panel (rows included) of a dashboard JSON, with the datasource uid it queries."""
    for panel in node["panels"]:
        yield from dashboard_targets(panel) if "panels" in panel else ()
        for target in panel.get("targets", []):
            yield panel, target, (target.get("datasource") or panel.get("datasource"))["uid"]


class GrafanaDashboardTests(unittest.TestCase):
    """The Autonomics dashboard is a real file under deploy/grafana, shipped by both prod overlays as a ConfigMap."""

    @classmethod
    def setUpClass(cls):
        with open(DASHBOARD, encoding="utf-8") as handle:
            cls.dashboard = json.load(handle)

    def test_both_overlays_generate_the_dashboard_configmap_from_the_file(self):
        for path in (KUSTOMIZATION, PROD_LOCAL_KUSTOMIZATION):
            with open(path, encoding="utf-8") as handle:
                generators = yaml.safe_load(handle)["configMapGenerator"]
            generator = next((g for g in generators if g["name"] == "grafana-dashboards-autonomics"), None)
            self.assertIsNotNone(generator, path)
            self.assertEqual("observability", generator["namespace"])
            self.assertEqual(["autonomics.json=../../grafana/autonomics.json"], generator["files"])
            self.assertTrue(generator["options"]["disableNameSuffixHash"])
            self.assertNotIn("annotations", generator["options"], "the ConfigMap is applied, not local-config")
            self.assertTrue(os.path.exists(os.path.normpath(os.path.join(os.path.dirname(path), "../../grafana",
                                                                         "autonomics.json"))))

    def test_dashboard_has_its_uid_and_only_the_known_datasources(self):
        self.assertEqual("autonomics", self.dashboard["uid"])
        # Grafana refuses to save a dashboard titled like its folder ("Dashboard name cannot be the same as folder"),
        # and the provider in the observability stack puts this file in the folder "Autonomics".
        self.assertNotEqual("autonomics", self.dashboard["title"].strip().lower())
        self.assertFalse(self.dashboard["editable"])
        uids = {uid for _, _, uid in dashboard_targets(self.dashboard)}
        self.assertTrue(uids, "the dashboard has no queries")
        self.assertLessEqual(uids, {"prometheus", "loki", "tempo"})

    def test_every_prometheus_expression_filters_on_the_job_variable(self):
        expressions = [(panel["title"], target["expr"]) for panel, target, uid in dashboard_targets(self.dashboard)
                       if uid == "prometheus"]
        self.assertTrue(expressions)
        for title, expr in expressions:
            selectors = re.findall(r"\w+\{[^}]*\}", expr)
            self.assertTrue(selectors, title)
            for selector in selectors:
                self.assertRegex(selector, r'(?<!\w)job=~?"\$job"', f"{title}: {selector}")

    def test_rate_panels_use_a_min_interval_of_four_minutes(self):
        """The apps export metrics every 60 s and $__rate_interval is max(interval + 15 s scrape, 4 x scrape): only a
        min interval of 4 m makes the window span several exports, so rates do not zigzag."""
        checked = 0
        for panel, target, uid in dashboard_targets(self.dashboard):
            if uid == "prometheus" and re.search(r"\b(rate|increase)\(", target["expr"]):
                checked += 1
                match = re.fullmatch(r"(\d+)([mh])", panel.get("interval", ""))
                self.assertIsNotNone(match, panel["title"])
                minutes = int(match.group(1)) * (60 if match.group(2) == "h" else 1)
                self.assertGreaterEqual(minutes, 4, panel["title"])
        self.assertGreater(checked, 0)

    def test_log_rate_panel_counts_per_minute_at_any_range(self):
        panel = next(p for p in self.dashboard["panels"] if p["title"].startswith("Log lines per minute"))
        self.assertEqual("1m", panel["interval"])
        self.assertRegex(panel["targets"][0]["expr"], r"rate\(\{.*\}\[\$__interval\]\)\) \* 60$")

    def test_routes_table_names_the_empty_route(self):
        panel = next(p for p in self.dashboard["panels"] if p["title"] == "Routes (selected range)")
        route = next(o for o in panel["fieldConfig"]["overrides"] if o["matcher"]["options"] == "Route")
        props = {p["id"]: p["value"] for p in route["properties"]}
        self.assertEqual("(SPA and static files)", props["noValue"])
        self.assertEqual("(SPA and static files)", props["mappings"][0]["options"][""]["text"])

    def test_routes_table_summarises_the_selected_range(self):
        panel = next(p for p in self.dashboard["panels"] if p["title"] == "Routes (selected range)")
        self.assertGreaterEqual(len(panel["targets"]), 4)
        for target in panel["targets"]:
            self.assertTrue(target["instant"], target["refId"])
            self.assertIn("[$__range]", target["expr"], target["refId"])
            self.assertNotIn("$__rate_interval", target["expr"], target["refId"])
        ids = [t["id"] for t in panel["transformations"]]
        self.assertIn("filterByValue", ids, "routes without requests are hidden")

    def test_job_variable_defaults_to_the_autonomics_job(self):
        job = next(v for v in self.dashboard["templating"]["list"] if v["name"] == "job")
        self.assertEqual("autonomics/autonomics", job["current"]["value"])

    def test_dashboard_has_a_sync_row_with_the_three_sync_panels(self):
        """The Sync row shows the app's own Garmin-sync instruments (M4.8) on their Prometheus names: the counter's
        `_total`, the histogram's `_milliseconds` unit suffix — the OTel names silently show nothing (M3.5)."""
        self.assertIn("Sync", [p["title"] for p in self.dashboard["panels"]])
        stat = next(p for p in self.dashboard["panels"] if p["title"] == "Last successful sync")
        self.assertEqual('time() - max(autonomics_sync_last_success_timestamp_seconds'
                         '{job="$job", instance=~"$instance"})',
                         stat["targets"][0]["expr"])
        runs = next(p for p in self.dashboard["panels"] if p["title"] == "Sync runs by status")
        self.assertEqual("4m", runs.get("interval"))
        self.assertEqual('sum by (sync_status) (increase(autonomics_sync_runs_total'
                         '{job="$job", instance=~"$instance"}[$__rate_interval]))',
                         runs["targets"][0]["expr"])
        p95 = next(p for p in self.dashboard["panels"] if p["title"] == "Sync run p95 duration")
        self.assertEqual("4m", p95.get("interval"))
        self.assertEqual('histogram_quantile(0.95, sum by (le) (rate(autonomics_sync_run_duration_milliseconds_bucket'
                         '{job="$job", instance=~"$instance"}[$__rate_interval])))',
                         p95["targets"][0]["expr"])


class GrafanaAlertRuleTests(unittest.TestCase):
    """The sync alerts ship from this repo as Grafana-managed, file-provisioned rules (M4.8): no Alertmanager and no
    contact point — the channels are deferred (2026-12-09), so the alerts surface in the Grafana UI only."""

    @classmethod
    def setUpClass(cls):
        with open(ALERTING, encoding="utf-8") as handle:
            cls.rules = yaml.safe_load(handle)

    def test_both_overlays_generate_the_alerting_configmap_from_the_file(self):
        for path in (KUSTOMIZATION, PROD_LOCAL_KUSTOMIZATION):
            with open(path, encoding="utf-8") as handle:
                generators = yaml.safe_load(handle)["configMapGenerator"]
            generator = next((g for g in generators if g["name"] == "grafana-alerting-autonomics"), None)
            self.assertIsNotNone(generator, path)
            self.assertEqual("observability", generator["namespace"])
            self.assertEqual(["autonomics.yaml=../../grafana/alerting/autonomics.yaml"], generator["files"])
            self.assertTrue(generator["options"]["disableNameSuffixHash"])
            self.assertNotIn("annotations", generator["options"], "the ConfigMap is applied, not local-config")
            self.assertTrue(os.path.exists(os.path.normpath(os.path.join(os.path.dirname(path),
                                                                         "../../grafana/alerting/autonomics.yaml"))))

    def test_the_rule_file_is_a_v1_provisioning_file_with_one_group(self):
        self.assertEqual(1, self.rules["apiVersion"])
        self.assertNotIn("contactPoints", self.rules, "no Alertmanager: the channels are deferred (2026-12-09)")
        self.assertEqual(1, len(self.rules["groups"]))
        group = self.rules["groups"][0]
        self.assertEqual("autonomics-sync", group["name"])
        self.assertEqual("Autonomics", group["folder"])
        self.assertEqual("1m", group["interval"])

    def test_every_rule_has_a_prefixed_uid_a_for_and_a_no_data_state_and_filters_on_the_job(self):
        for rule in self.rules["groups"][0]["rules"]:
            self.assertTrue(rule["uid"].startswith("autonomics-"), rule["uid"])
            self.assertIn("for", rule, rule["uid"])
            # A dead app drops the series entirely (M3.5): Alerting here would fire the alert on every deploy.
            self.assertEqual("OK", rule["noDataState"], rule["uid"])
            exprs = [query["model"]["expr"] for query in rule["data"] if "expr" in query["model"]]
            self.assertTrue(exprs, rule["uid"])
            for expr in exprs:
                self.assertIn('job="autonomics/autonomics"', expr, rule["uid"])

    def test_the_two_sync_alerts(self):
        by_uid = {rule["uid"]: rule for rule in self.rules["groups"][0]["rules"]}
        self.assertEqual({"autonomics-sync-stale", "autonomics-sync-failing"}, set(by_uid))
        # 26 h survives the overnight gap: the crons run 5:30/6:30/7:30 and 9-23 h apart.
        stale = by_uid["autonomics-sync-stale"]["data"][0]["model"]["expr"]
        self.assertRegex(stale, r"time\(\) - max\(autonomics_sync_last_success_timestamp_seconds"
                                r"\{job=\"autonomics/autonomics\"\}\) > 26 \* 3600"
                                r" and max\(autonomics_sync_last_success_timestamp_seconds"
                                r"\{job=\"autonomics/autonomics\"\}\) > 0")
        self.assertEqual("10m", by_uid["autonomics-sync-stale"]["for"])
        # Auth-expired and rate-limit outcomes are `skipped`, not `failed`, so `failed` means a real fault.
        failing = by_uid["autonomics-sync-failing"]["data"][0]["model"]["expr"]
        self.assertRegex(failing, r"sum\(increase\(autonomics_sync_runs_total"
                                  r"\{job=\"autonomics/autonomics\", sync_status=\"failed\"\}\[2h\]\)\) > 2")
        self.assertEqual("5m", by_uid["autonomics-sync-failing"]["for"])

    def test_every_rule_condition_is_a_threshold_with_one_parameter(self):
        """Grafana 10.2.0 fails a threshold evaluator with `params: []` ('incorrect number of arguments: got 0 but
        need 1', M4.87): every rule's condition must be a threshold step whose evaluator takes exactly one numeric
        param. The PromQL holds the real threshold, so the sync rules' param is 0: `B` only turns a non-empty
        result into 1."""
        for rule in self.rules["groups"][0]["rules"]:
            ref_ids = [query["refId"] for query in rule["data"]]
            condition = next(query for query in rule["data"] if query["refId"] == rule["condition"])
            model = condition["model"]
            self.assertEqual("threshold", model["type"], rule["uid"])
            self.assertIn(model["expression"], ref_ids, rule["uid"])
            self.assertNotEqual(model["expression"], rule["condition"], rule["uid"])
            for step in model["conditions"]:
                evaluator = step["evaluator"]
                self.assertIn(evaluator["type"], ("gt", "lt"), rule["uid"])
                self.assertEqual(1, len(evaluator["params"]), rule["uid"])
                self.assertIsInstance(evaluator["params"][0], (int, float), rule["uid"])
                if rule["uid"] in ("autonomics-sync-stale", "autonomics-sync-failing"):
                    self.assertEqual(0, evaluator["params"][0], rule["uid"])


class SiteScriptTests(unittest.TestCase):
    """deploy/scripts/site.sh reads deploy/site.env and then deploy/site.local.env when it exists: the override wins
    key by key and a key it lacks still reads from site.env."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        scripts = os.path.join(self.tmp.name, "deploy", "scripts")
        os.makedirs(scripts)
        shutil.copy(os.path.join(ROOT, "deploy", "scripts", "site.sh"), scripts)
        self._write("deploy/site.env", "AUTONOMICS_REGISTRY=registry.example\n"
                                       "AUTONOMICS_PROD_CONTEXT=production\n"
                                       "AUTONOMICS_LOCAL_CONTEXT=rancher-desktop\n")

    def _write(self, relative, text):
        with open(os.path.join(self.tmp.name, relative), "w", encoding="utf-8") as handle:
            handle.write(text)

    def _value(self, key):
        return subprocess.run(["bash", "-c", f". deploy/scripts/site.sh && site_value {key}"],
                              cwd=self.tmp.name, capture_output=True, text=True, check=False)

    def test_a_key_reads_from_site_env_without_the_override(self):  # passes-at-base: the single-file read stays
        result = self._value("AUTONOMICS_PROD_CONTEXT")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("production\n", result.stdout)

    def test_the_local_file_overrides_key_by_key(self):
        self._write("deploy/site.local.env", "AUTONOMICS_PROD_CONTEXT=override.test\n")
        result = self._value("AUTONOMICS_PROD_CONTEXT")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("override.test\n", result.stdout)
        # A key the override lacks still reads from site.env.
        result = self._value("AUTONOMICS_LOCAL_CONTEXT")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("rancher-desktop\n", result.stdout)

    def test_a_key_missing_everywhere_still_fails(self):  # passes-at-base: the missing-key refusal stays
        result = self._value("AUTONOMICS_MISSING")
        self.assertEqual(2, result.returncode)
        self.assertIn("AUTONOMICS_MISSING", result.stderr)


class SiteProfileTests(unittest.TestCase):
    """The profiles are chosen by the scripts and the Makefile, never by the kube context."""

    def test_no_skaffold_profile_activates_by_context(self):
        configs = glob.glob(os.path.join(ROOT, "deploy", "skaffold-*.yaml")) + [os.path.join(ROOT, "skaffold.yaml")]
        for path in sorted(configs):
            with open(path, encoding="utf-8") as handle:
                config = yaml.safe_load(handle)
            for profile in config.get("profiles", []):
                name = f"{os.path.basename(path)} {profile['name']}"
                self.assertNotIn("activation", profile, name)
                self.assertNotIn("kubeContext", profile.get("deploy") or {}, name)
            if os.path.basename(path) != "skaffold.yaml":
                self.assertIn("prod", [p["name"] for p in config["profiles"]], path)

    def test_prod_profile_drops_the_default_namespace_and_every_prod_object_names_its_own(self):
        """A default namespace makes kubectl refuse the Grafana ConfigMap that lives in observability (M4.83)."""
        with open(os.path.join(ROOT, "deploy", "skaffold-autonomics.yaml"), encoding="utf-8") as handle:
            config = yaml.safe_load(handle)
        prod = next(p for p in config["profiles"] if p["name"] == "prod")
        removes = [p for p in prod["patches"] if p["op"] == "remove"]
        self.assertEqual(["/deploy/kubectl/defaultNamespace"], [p["path"] for p in removes])
        rendered = subprocess.run(
            ["kubectl", "kustomize", "--load-restrictor", "LoadRestrictionsNone",
             os.path.join(ROOT, "deploy", "kustomize", "prod")],
            capture_output=True, text=True, check=True).stdout
        documents = [d for d in yaml.safe_load_all(rendered) if d]
        self.assertIn("ConfigMap", [d["kind"] for d in documents])
        unnamed = [f"{d['kind']}/{d['metadata']['name']}" for d in documents
                   if d["kind"] != "Namespace" and not d["metadata"].get("namespace")]
        self.assertEqual([], unnamed, "with no default namespace every prod object must name its own")


class SiteMakefileTests(unittest.TestCase):
    """The Makefile takes both kube contexts from deploy/site.env (overridden by the gitignored deploy/site.local.env)
    and runs nothing under `make -n`."""

    TARGETS = ("deploy", "deploy-prod", "migrate-prod", "initialize-storage-prod", "db-backup")

    # Every target that reaches the production kube context, the *-prod names included (Amendment 1, 2026-12-17).
    PRODUCTION_TARGETS = ("infra-check-prod", "skaffold-config-prod", "prod-tls-copy", "initialize-storage-prod",
                          "migrate-prod", "deploy-prod", "e2e-prod", "sync-run-prod", "db-backup", "db-restore",
                          "backup-pull", "prod-pf-check", "postgres-secret-upload-prod", "postgres-secret-update-prod",
                          "api-token-secret-upload-prod", "api-token-secret-update-prod",
                          "garmin-secret-upload-prod", "garmin-secret-update-prod")

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        os.makedirs(os.path.join(self.tmp.name, "deploy"))
        shutil.copy(os.path.join(ROOT, "Makefile"), self.tmp.name)

    def _site(self, prod="test-prod", local="test-local", tls=None):
        with open(os.path.join(self.tmp.name, "deploy", "site.env"), "w", encoding="utf-8") as handle:
            handle.write(f"AUTONOMICS_REGISTRY=registry.test\nAUTONOMICS_PROD_CONTEXT={prod}\n"
                         f"AUTONOMICS_LOCAL_CONTEXT={local}\nAUTONOMICS_PROD_HOST_RULE=(Host(`x.test`))\n")
            if tls:
                handle.write(f"AUTONOMICS_PROD_TLS_NAMESPACE={tls[0]}\nAUTONOMICS_PROD_TLS_SECRET={tls[1]}\n")

    def _site_local(self):
        with open(os.path.join(self.tmp.name, "deploy", "site.local.env"), "w", encoding="utf-8") as handle:
            handle.write("AUTONOMICS_REGISTRY=registry.test\nAUTONOMICS_PROD_CONTEXT=test-prod\n"
                         "AUTONOMICS_LOCAL_CONTEXT=test-local\nAUTONOMICS_PROD_HOST_RULE=(Host(`x.test`))\n"
                         "AUTONOMICS_PROD_TLS_NAMESPACE=tls-source-test\nAUTONOMICS_PROD_TLS_SECRET=cert-test\n")

    def _make(self, *targets):
        env = {key: value for key, value in os.environ.items() if key not in ("MAKELEVEL", "MAKEFLAGS")}
        return subprocess.run(["make", "--no-print-directory", "-n", *targets], cwd=self.tmp.name, env=env,
                              capture_output=True, text=True, check=False)

    def test_makefile_includes_the_local_file_after_the_site_file(self):
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            text = handle.read()
        self.assertIn("-include deploy/site.local.env\n", text)
        self.assertLess(text.index("include deploy/site.env\n"), text.index("-include deploy/site.local.env\n"))

    def test_the_local_file_overrides_the_makefile_variables(self):
        self._site()
        with open(os.path.join(self.tmp.name, "deploy", "site.local.env"), "w", encoding="utf-8") as handle:
            handle.write("AUTONOMICS_PROD_CONTEXT=override-prod\n")
        result = self._make("deploy-prod")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("deploy/scripts/deploy.sh override-prod prod\n", result.stdout)

    def test_production_targets_refuse_without_the_local_file(self):
        self._site()
        for target in self.PRODUCTION_TARGETS:
            with self.subTest(target=target):
                result = self._make(target)
                self.assertEqual(2, result.returncode, result.stdout)
                self.assertIn("deploy/site.local.env", result.stderr)
                self.assertEqual("", result.stdout)

    def test_production_targets_run_with_the_local_file(self):
        self._site()
        self._site_local()
        for target in self.PRODUCTION_TARGETS:
            with self.subTest(target=target):
                self.assertEqual(0, self._make(target).returncode)

    def test_local_targets_do_not_need_the_local_file(self):  # passes-at-base: local targets never refused
        self._site()
        for target in ("deploy", "migrate", "e2e", "infra-check", "db-seed"):
            with self.subTest(target=target):
                self.assertEqual(0, self._make(target).returncode)

    def test_make_dry_run_takes_contexts_from_the_site(self):
        self._site()
        self._site_local()
        result = self._make(*self.TARGETS)
        self.assertEqual(0, result.returncode, result.stderr)
        out = result.stdout
        self.assertIn("deploy/scripts/deploy.sh test-local\n", out)
        self.assertIn("deploy/scripts/deploy.sh test-prod prod\n", out)
        self.assertIn("deploy/scripts/migrate.sh test-prod\n", out)
        self.assertIn("--profile prod,storage-volume --kube-context=test-prod", out)
        self.assertIn("--profile prod,storage --kube-context=test-prod", out)
        self.assertIn("backup-guard.sh test-prod", out)
        self.assertNotIn("--profile storage-volume", out, "the volume profile is always chosen together with prod")

    def test_an_empty_context_stops_make_before_any_recipe(self):
        for key, args in (("AUTONOMICS_PROD_CONTEXT", {"prod": ""}), ("AUTONOMICS_LOCAL_CONTEXT", {"local": ""})):
            with self.subTest(key=key):
                self._site(**args)
                result = self._make("deploy")
                self.assertEqual(2, result.returncode, result.stdout)
                self.assertIn(key, result.stderr)
                self.assertEqual("", result.stdout)

    def test_prod_tls_copy_takes_its_source_from_the_site(self):
        self._site(tls=("tls-source-test", "cert-test"))
        self._site_local()
        result = self._make("prod-tls-copy")
        self.assertEqual(0, result.returncode, result.stderr)
        out = result.stdout
        self.assertIn("kubectl --context=test-prod -n tls-source-test get secret cert-test -o json", out)
        self.assertIn('.metadata.name = "tls"', out)
        self.assertIn("kubectl --context=test-prod -n autonomics apply -f -", out)
        self.assertNotIn("default", out)

    def test_prod_tls_copy_stops_without_its_site_keys(self):
        self._site()
        with open(os.path.join(self.tmp.name, "deploy", "site.local.env"), "w", encoding="utf-8") as handle:
            handle.write("AUTONOMICS_REGISTRY=registry.test\nAUTONOMICS_PROD_CONTEXT=test-prod\n"
                         "AUTONOMICS_LOCAL_CONTEXT=test-local\nAUTONOMICS_PROD_HOST_RULE=(Host(`x.test`))\n")
        result = self._make("prod-tls-copy")
        self.assertEqual(2, result.returncode, result.stdout)
        self.assertIn("AUTONOMICS_PROD_TLS_NAMESPACE", result.stderr)
        self.assertEqual("", result.stdout)
        with open(os.path.join(self.tmp.name, "deploy", "site.local.env"), "a", encoding="utf-8") as handle:
            handle.write("AUTONOMICS_PROD_TLS_NAMESPACE=tls-source-test\n")
        result = self._make("prod-tls-copy")
        self.assertEqual(2, result.returncode, result.stdout)
        self.assertIn("AUTONOMICS_PROD_TLS_SECRET", result.stderr)
        self.assertEqual("", result.stdout)


class InfraCheckTests(unittest.TestCase):
    """infra-check and infra-check-prod name this deployment's own prerequisites, never another repository's targets."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        os.makedirs(os.path.join(self.tmp.name, "deploy"))
        shutil.copy(os.path.join(ROOT, "Makefile"), self.tmp.name)
        with open(os.path.join(self.tmp.name, "deploy", "site.env"), "w", encoding="utf-8") as handle:
            handle.write("AUTONOMICS_REGISTRY=registry.test\nAUTONOMICS_PROD_CONTEXT=test-prod\n"
                         "AUTONOMICS_LOCAL_CONTEXT=test-local\nAUTONOMICS_PROD_HOST_RULE=(Host(`x.test`))\n")
        # The production guard needs the gitignored override to exist (docs/infra/DEPLOY.md, "Site settings").
        shutil.copy(os.path.join(self.tmp.name, "deploy", "site.env"),
                    os.path.join(self.tmp.name, "deploy", "site.local.env"))
        # A fake kubectl stands in for the cluster: only the real binary is never reached. FAIL_ON makes one call
        # fail; an empty FAIL_ON must match nothing (an empty pattern would).
        self.bin = os.path.join(self.tmp.name, "bin")
        os.makedirs(self.bin)
        kubectl = os.path.join(self.bin, "kubectl")
        with open(kubectl, "w", encoding="utf-8") as handle:
            handle.write("#!/bin/bash\n"
                         'case "$*" in *"get --raw"*) exit 0;; esac\n'
                         '[ -n "${FAIL_ON:-}" ] && case "$*" in *"$FAIL_ON"*) exit 1;; esac\n'
                         "exit 0\n")
        os.chmod(kubectl, 0o755)

    def _check(self, target, fail_on):
        env = {k: v for k, v in os.environ.items() if k != "FAIL_ON"}
        env["PATH"] = self.bin + os.pathsep + env["PATH"]
        env["FAIL_ON"] = fail_on
        result = subprocess.run(["make", target], cwd=self.tmp.name, env=env, capture_output=True, text=True,
                                check=False)
        self.assertNotIn("LetUsCook", result.stdout)
        self.assertNotIn("../", result.stdout)
        return result

    def test_infra_check_reports_missing_traefik(self):
        result = self._check("infra-check", "get deploy traefik")
        self.assertEqual(2, result.returncode, result.stdout)
        self.assertIn("Traefik", result.stdout)
        self.assertIn("Rancher Desktop", result.stdout)

    def test_infra_check_reports_missing_crds(self):
        result = self._check("infra-check", "get crd ingressroutes.traefik.io")
        self.assertEqual(2, result.returncode, result.stdout)
        self.assertIn("ingressroutes.traefik.io", result.stdout)

    def test_infra_check_warns_about_observability_without_failing(self):
        result = self._check("infra-check", "get namespace observability")
        self.assertEqual(0, result.returncode, result.stdout)
        self.assertIn("observability", result.stdout)

    def test_infra_check_prod_reports_missing_prerequisites(self):
        result = self._check("infra-check-prod", "get crd ingressroutes.traefik.io")
        self.assertEqual(2, result.returncode, result.stdout)
        result = self._check("infra-check-prod", "get namespace registry")
        self.assertEqual(2, result.returncode, result.stdout)
        self.assertIn("registry.test", result.stdout)

    def test_both_checks_pass_when_everything_is_present(self):  # passes-at-base: locks the all-present exit-0 path
        for target in ("infra-check", "infra-check-prod"):
            with self.subTest(target=target):
                result = self._check(target, "")
                self.assertEqual(0, result.returncode, result.stdout)


class ProdModeFromContextTests(unittest.TestCase):
    """deploy.sh and e2e.sh derive production from the kube context and refuse a disagreeing second argument."""

    PROD, LOCAL, REGISTRY = "test-prod", "test-local", "registry.test"

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.bin = os.path.join(self.tmp.name, "bin")
        os.makedirs(self.bin)
        self.calls = os.path.join(self.tmp.name, "calls.log")
        # The scripts run from a temp tree next to a fake site file: they read their contexts and registry from it.
        scripts = os.path.join(self.tmp.name, "tree", "deploy", "scripts")
        os.makedirs(scripts)
        for name in ("deploy.sh", "e2e.sh", "migrate.sh", "site.sh", "db-secret.sh"):
            shutil.copy(os.path.join(ROOT, "deploy", "scripts", name), scripts)
        with open(os.path.join(self.tmp.name, "tree", "deploy", "site.env"), "w", encoding="utf-8") as handle:
            handle.write(f"AUTONOMICS_REGISTRY={self.REGISTRY}\nAUTONOMICS_PROD_CONTEXT={self.PROD}\n"
                         f"AUTONOMICS_LOCAL_CONTEXT={self.LOCAL}\nAUTONOMICS_PROD_HOST_RULE=(Host(`x.test`))\n")
        # The production guard: deploy.sh refuses the production context without the gitignored override file.
        shutil.copy(os.path.join(self.tmp.name, "tree", "deploy", "site.env"),
                    os.path.join(self.tmp.name, "tree", "deploy", "site.local.env"))
        self.scripts = scripts
        # Every external command only logs; skaffold fails on the first call that names the verify profile, so a run
        # builds the app image and stops at the end-to-end image.
        for name in ("skaffold", "kubectl", "jq", "dotnet", "mktemp", "git"):
            path = os.path.join(self.bin, name)
            with open(path, "w", encoding="utf-8") as handle:
                handle.write(f'#!/bin/sh\necho "{name} $*" >> "{self.calls}"\n')
                if name == "skaffold":
                    handle.write(f'echo "repo ${{SKAFFOLD_DEFAULT_REPO-unset}}" >> "{self.calls}"\n'
                                 'case "$*" in *verify*) exit 7;; esac\n')
                if name == "kubectl":
                    # The postgres-credentials query: the same value in both namespaces unless SECRET_VALUE is set.
                    handle.write('case "$*" in *"get secret"*) printf %s "${SECRET_VALUE-test-pw-123}";; esac\n')
                if name == "mktemp":
                    handle.write(f'echo "{self.tmp.name}/tmpfile"\n')
                if name == "git":
                    handle.write("echo 0123456789abcdef\n")
            os.chmod(path, 0o755)

    def _run(self, script, *args, env=None):
        # The lock variables are preset so resource-lock.sh is never reached (no real lock on either cluster).
        base = {k: v for k, v in os.environ.items() if k != "SKAFFOLD_DEFAULT_REPO"}
        env = dict(base, PATH=self.bin + os.pathsep + os.environ["PATH"], AUT_LOCK_prod="1",
                   AUT_LOCK_local_cluster="1", **(env or {}))
        result = subprocess.run(["bash", os.path.join(self.scripts, script), *args], env=env,
                                capture_output=True, text=True, check=False)
        calls = []
        if os.path.exists(self.calls):
            with open(self.calls, encoding="utf-8") as handle:
                calls = handle.read().splitlines()
        return result, calls

    def test_prod_context_alone_selects_the_prod_profiles(self):
        for script in ("deploy.sh", "e2e.sh"):
            with self.subTest(script=script):
                result, calls = self._run(script, self.PROD)
                self.assertEqual(7, result.returncode, result.stderr)
                self.assertTrue(any("-p prod," in call for call in calls), calls)

    def test_local_context_stays_local_and_the_make_targets_pass_accepted_forms(self):
        for script in ("deploy.sh", "e2e.sh"):
            with self.subTest(script=script):
                result, calls = self._run(script, self.LOCAL)
                self.assertEqual(7, result.returncode, result.stderr)
                self.assertTrue(any(call.startswith("skaffold") for call in calls), calls)
                self.assertFalse(any("prod," in call for call in calls), calls)
                # The refusal must exist for the accepted forms below to mean anything.
                refused, _ = self._run(script, self.LOCAL, "prod")
                self.assertEqual(2, refused.returncode, refused.stderr)
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            makefile = handle.read()
        self.assertIn("deploy/scripts/deploy.sh $(CTX_LOCAL)\n", makefile)
        self.assertIn("deploy/scripts/deploy.sh $(CTX_PROD) prod\n", makefile)
        self.assertIn("deploy/scripts/e2e.sh $(CTX_LOCAL)\n", makefile)
        self.assertIn("deploy/scripts/e2e.sh $(CTX_PROD) prod\n", makefile)

    def _verify_profiles(self, script, context):
        """The `-p` values of the skaffold build and verify calls for the verify config."""
        if os.path.exists(self.calls):
            os.remove(self.calls)
        _, calls = self._run(script, context)
        return [m.group(1) for call in calls for m in [re.search(r" -p (\S*verify\S*)", call)] if m]

    def test_only_the_configured_local_context_sets_the_local_e2e_gate(self):
        # deploy.sh selects the prod-local overlay only for the app config (autonomics); the verify config takes
        # prod,verify in both scripts.
        for script in ("deploy.sh", "e2e.sh"):
            with self.subTest(script=script):
                self.assertEqual(["verify,local"], self._verify_profiles(script, self.LOCAL))
                self.assertEqual(["prod,verify"], self._verify_profiles(script, self.PROD))
                self.assertEqual(["verify"], self._verify_profiles(script, "other-context"))

    def test_production_refuses_without_the_local_override(self):
        os.remove(os.path.join(self.tmp.name, "tree", "deploy", "site.local.env"))
        result, calls = self._run("deploy.sh", self.PROD)
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertIn("deploy/site.local.env", result.stderr)
        self.assertEqual([], calls)

    def test_production_selects_the_prod_local_profile_with_the_override(self):
        result, calls = self._run("deploy.sh", self.PROD)
        self.assertEqual(7, result.returncode, result.stderr)
        self.assertTrue(any("-p prod,prod-local,autonomics" in call for call in calls), calls)

    def test_the_guard_follows_the_configured_prod_context(self):
        # The literal names of the real site must mean nothing here: only the fake site file decides.
        real = read_site(SITE_ENV)["AUTONOMICS_PROD_CONTEXT"]
        for script in ("deploy.sh", "e2e.sh"):
            with self.subTest(script=script):
                result, calls = self._run(script, real, "prod")
                self.assertEqual(2, result.returncode, result.stderr)
                self.assertIn(self.PROD, result.stderr)
                self.assertEqual([], calls)

    def test_the_guard_runs_before_the_lock_lines(self):
        for script in ("deploy.sh", "e2e.sh"):
            with self.subTest(script=script):
                with open(os.path.join(ROOT, "deploy", "scripts", script), encoding="utf-8") as handle:
                    text = handle.read()
                self.assertIn("exit 2", text)
                self.assertLess(text.index("exit 2"), text.index("resource-lock.sh"))

    def test_prod_argument_with_a_local_context_is_refused_before_any_call(self):
        for script in ("deploy.sh", "e2e.sh"):
            with self.subTest(script=script):
                result, calls = self._run(script, self.LOCAL, "prod")
                self.assertEqual(2, result.returncode, result.stderr)
                self.assertIn("prod", result.stderr)
                self.assertEqual([], calls)

    def test_non_prod_argument_with_the_prod_context_is_refused_before_any_call(self):
        for script in ("deploy.sh", "e2e.sh"):
            with self.subTest(script=script):
                result, calls = self._run(script, self.PROD, "local")
                self.assertEqual(2, result.returncode, result.stderr)
                self.assertIn(self.PROD, result.stderr)
                self.assertEqual([], calls)

    def test_scripts_hand_skaffold_the_site_registry(self):
        for script in ("deploy.sh", "e2e.sh"):
            for context in (self.PROD, self.LOCAL):
                # Unset: the script must export it. A registry already in the environment must not win over the site.
                for inherited in (None, "elsewhere.test"):
                    with self.subTest(script=script, context=context, inherited=inherited):
                        if os.path.exists(self.calls):
                            os.remove(self.calls)
                        extra = {"SKAFFOLD_DEFAULT_REPO": inherited} if inherited else None
                        result, calls = self._run(script, context, env=extra)
                        self.assertEqual(7, result.returncode, result.stderr)
                        self.assertIn(f"repo {self.REGISTRY}", calls)
                        self.assertNotIn("repo elsewhere.test", calls)
                        self.assertNotIn("repo unset", calls)

    def test_migrate_selects_prod_by_context_and_exports_the_site_registry(self):
        for context, profile in ((self.PROD, "prod,migration"), (self.LOCAL, "migration")):
            for inherited in (None, "elsewhere.test"):
                with self.subTest(context=context, inherited=inherited):
                    if os.path.exists(self.calls):
                        os.remove(self.calls)
                    extra = {"SKAFFOLD_DEFAULT_REPO": inherited} if inherited else None
                    result, calls = self._run("migrate.sh", context, env=extra)
                    self.assertEqual(0, result.returncode, result.stderr)
                    self.assertIn(f"skaffold run --profile {profile} --kube-context={context}", calls)
                    self.assertIn(f"repo {self.REGISTRY}", calls)
                    self.assertNotIn("repo elsewhere.test", calls)

    def test_deploy_and_migrate_check_the_secret_before_any_build_or_apply(self):
        for script, first in (("deploy.sh", "skaffold"), ("migrate.sh", "delete job")):
            for context in (self.PROD, self.LOCAL):
                with self.subTest(script=script, context=context):
                    if os.path.exists(self.calls):
                        os.remove(self.calls)
                    refused, calls = self._run(script, context, env={"SECRET_VALUE": ""})
                    self.assertEqual(1, refused.returncode, refused.stderr)
                    self.assertIn("postgres-secret-upload" + ("-prod" if context == self.PROD else ""), refused.stderr)
                    self.assertTrue(calls and all("get secret" in call for call in calls), calls)
                    self.assertFalse(any(first in call for call in calls), calls)
                    # With the Secret in place the same run reaches the work, and the check came first.
                    os.remove(self.calls)
                    _, calls = self._run(script, context)
                    self.assertLess(next(i for i, call in enumerate(calls) if "get secret" in call),
                                    next(i for i, call in enumerate(calls) if first in call), calls)

    def test_an_empty_registry_stops_every_script_before_any_call(self):
        os.remove(os.path.join(self.tmp.name, "tree", "deploy", "site.local.env"))
        site = os.path.join(self.tmp.name, "tree", "deploy", "site.env")
        with open(site, encoding="utf-8") as handle:
            text = handle.read().replace(f"AUTONOMICS_REGISTRY={self.REGISTRY}", "AUTONOMICS_REGISTRY=")
        with open(site, "w", encoding="utf-8") as handle:
            handle.write(text)
        for script in ("deploy.sh", "e2e.sh"):
            with self.subTest(script=script):
                result, calls = self._run(script, self.LOCAL)
                self.assertEqual(2, result.returncode, result.stderr)
                self.assertIn("AUTONOMICS_REGISTRY", result.stderr)
                self.assertEqual([], calls)

    def _skaffold_profiles(self):
        """The profile names of every skaffold config (by path relative to ROOT) and the root config's router
        profiles: each name it defines and the deploy configs it activates."""
        paths = [os.path.join(ROOT, "skaffold.yaml")]
        paths += sorted(glob.glob(os.path.join(ROOT, "deploy", "skaffold-*.yaml")))
        found, routers, root = {}, {}, None
        for path in paths:
            with open(path, encoding="utf-8") as handle:
                config = yaml.safe_load(handle)
            found[os.path.relpath(path, ROOT)] = {profile["name"] for profile in config.get("profiles") or []}
            if root is None:
                root = config
        for profile in root.get("profiles") or []:
            for patch in profile.get("patches") or []:
                if patch.get("path") == "/requires":
                    routers[profile["name"]] = [required["path"] for required in patch.get("value") or []]
        return found, routers

    # passes-at-base: 051e5f6 already carries the fix this pins; reverting its VERIFY_PROFILE line turns it red.
    def test_every_profile_string_the_scripts_pass_resolves_offline(self):
        # M5.36 item 1: the fake skaffold records the `-p` strings without checking them, so a string naming a
        # profile the activated config does not define (`prod,prod-local,verify` before 051e5f6) passed every gate.
        # Each comma-separated name resolves against the root config plus the deploy configs the string's own
        # router profiles activate -- never against all eight configs.
        profiles, routers = self._skaffold_profiles()
        for script in ("deploy.sh", "e2e.sh", "migrate.sh"):
            for context in (self.PROD, self.LOCAL):
                with self.subTest(script=script, context=context):
                    if os.path.exists(self.calls):
                        os.remove(self.calls)
                    _, calls = self._run(script, context)
                    strings = [match.group(1) for call in calls if call.startswith("skaffold")
                               for match in [re.search(r"(?:-p|--profile) (\S+)", call)] if match]
                    self.assertTrue(strings, f"{script} passed skaffold no profile on context {context}")
                    for string in strings:
                        active = set(profiles["skaffold.yaml"])
                        for name in string.split(","):
                            for required in routers.get(name, ()):
                                active |= profiles[required]
                        for name in string.split(","):
                            self.assertIn(name, active, f"{script} on {context} passes '{string}': the config(s) "
                                                       f"it activates define no profile '{name}'")


SECRET_REF = {"secretKeyRef": {"name": "postgres-credentials", "key": "password"}}
LITERAL_PASSWORDS = (
    re.compile(r"Password=(?![$\s;\"'])\S"),
    re.compile(r"postgres(?:ql)?://[^:@/\s]+:(?![$\s])[^@\s]+@"),
    re.compile(r"(?<![{$])\b(?:PGPASSWORD|POSTGRES_PASSWORD)[ \t]*[:=][ \t]*(?![$\s\"'])\S"),
    re.compile(r"name:\s*(?:PGPASSWORD|POSTGRES_PASSWORD)\s*\n\s*value:"),
)


def tracked_files(*patterns):
    """Tracked files of the repository that match one of the glob patterns (relative to ROOT)."""
    listed = subprocess.run(["git", "-C", ROOT, "ls-files", "-z"], capture_output=True, text=True, check=True).stdout
    names = [name for name in listed.split("\0") if name]
    return [name for name in names if any(glob.fnmatch.fnmatch(name, pattern) for pattern in patterns)]


def literal_password_lines(text):
    """The matches of a literal database password in a text; `${...}`, `$(...)` and `$VAR` references are fine."""
    return [match.group(0) for pattern in LITERAL_PASSWORDS for match in pattern.finditer(text)]


def secret_env(container, name):
    """The env entry of a container by name, or None."""
    return next((entry for entry in container.get("env", []) if entry.get("name") == name), None)


class DatabaseSecretTests(unittest.TestCase):
    """No tracked file holds a database password: every consumer reads postgres-credentials."""

    # _plan's default: the throwaway tree's gitignored override is a copy of the neutral site.env.
    _COPY_SITE_ENV = object()

    def _plan(self, *args, local=_COPY_SITE_ENV):
        """`make -n` in a throwaway tree: the real Makefile and site files plus the gitignored override the
        production targets refuse to run without (docs/infra/DEPLOY.md, "Site settings"). `local` is the override's
        content as a KEY=value dict, or None for no override file; the real checkout's site.local.env is never read."""
        with tempfile.TemporaryDirectory() as tmp:
            os.makedirs(os.path.join(tmp, "deploy"))
            shutil.copy(os.path.join(ROOT, "Makefile"), tmp)
            shutil.copy(SITE_ENV, os.path.join(tmp, "deploy", "site.env"))
            override = os.path.join(tmp, "deploy", "site.local.env")
            if local is self._COPY_SITE_ENV:
                shutil.copy(SITE_ENV, override)
            elif local is not None:
                with open(override, "w", encoding="utf-8") as handle:
                    handle.write("".join(f"{key}={value}\n" for key, value in local.items()))
            result = subprocess.run(["make", "-n", *args], cwd=tmp, capture_output=True, text=True, check=False)
            self.assertEqual(0, result.returncode, result.stderr)
            return result.stdout

    def _document(self, relative, kind):
        with open(os.path.join(MANIFESTS, relative), encoding="utf-8") as handle:
            return next(doc for doc in yaml.safe_load_all(handle) if doc and doc.get("kind") == kind)

    def _container(self, relative, kind, name):
        return next(c for c in pod_spec(self._document(relative, kind))["containers"] if c["name"] == name)

    def test_initialize_targets_create_the_secret_and_check_it_before_storage(self):
        site = read_site(SITE_ENV)
        for target, context, flag in (("initialize-storage", site["AUTONOMICS_LOCAL_CONTEXT"], " --no-server"),
                                      ("initialize-storage-prod", site["AUTONOMICS_PROD_CONTEXT"], "")):
            with self.subTest(target):
                plan = self._plan(target)
                check = f"db-secret.sh check {context}{flag}\n"
                self.assertIn(check, plan + "\n")
                self.assertLess(plan.index("db-secret.sh check"), plan.index("skaffold run"))
        for target, upload in (("initialize-rancher", "upload generate"), ("initialize-prod", "upload prompt")):
            with self.subTest(target):
                plan = self._plan(target)
                self.assertLess(plan.index(f"db-secret.sh {upload}"), plan.index("db-secret.sh check"))

    def test_the_literal_scan_can_fail(self):  # passes-at-base: self-test of the scan helper in this file
        for seeded in ("Host=h;Password=" + "pw", "postgres://postgres:" + "pw@host/db", "PGPASSWORD: " + "pw",
                       "PGPASSWORD=postgres make x", "- name: POSTGRES_PASSWORD\n  value: postgres"):
            with self.subTest(seeded=seeded):
                self.assertNotEqual([], literal_password_lines(seeded))
        for fine in ("Password=${POSTGRES_PASSWORD}", "Password=$$POSTGRES_PASSWORD", "postgres://postgres@h/db",
                     "postgres://postgres:${POSTGRES_PASSWORD}@h/db", "postgres://postgres:$(PGPASSWORD)@h/db",
                     'pw="$${PGPASSWORD:-}"', "POSTGRES_PASSWORD="):
            with self.subTest(fine=fine):
                self.assertEqual([], literal_password_lines(fine))

    def test_every_consumer_reads_the_secret(self):
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            line = next(row for row in handle if row.startswith("RESTORE_OVERRIDES"))
        restore = json.loads(line.split("=", 1)[1])["spec"]["containers"][0]
        consumers = {
            "postgres local": (self._container("storage/postgres-deployment-local.yaml", "Deployment", "postgres"),
                               "POSTGRES_PASSWORD"),
            "postgres prod": (self._container("storage/postgres-deployment-prod.yaml", "Deployment", "postgres"),
                              "POSTGRES_PASSWORD"),
            "app local": (self._container("autonomics/deployment-local.yaml", "Deployment", "autonomics"),
                          "PGPASSWORD"),
            "app prod": (self._container("autonomics/deployment-prod.yaml", "Deployment", "autonomics"),
                         "PGPASSWORD"),
            "schema job": (self._container("autonomics/schema-migration-job.yaml", "Job", "dbmate"), "PGPASSWORD"),
            "blobs job": (self._container("autonomics/blobs-migration-job.yaml", "Job", "dbmate"), "PGPASSWORD"),
            "backup": (self._container("storage/postgres-backup-cronjob.yaml", "CronJob", "pg-dump"), "PGPASSWORD"),
            "restore": (restore, "PGPASSWORD"),
        }
        for label, (container, variable) in consumers.items():
            with self.subTest(label):
                entry = secret_env(container, variable)
                self.assertIsNotNone(entry, f"{label} has no {variable}")
                # Equality also proves there is no `optional` and no literal `value` next to the reference.
                self.assertEqual({"name": variable, "valueFrom": SECRET_REF}, entry)
        for path, doc in load_documents():
            if doc.get("kind") == "ConfigMap":
                with self.subTest(os.path.relpath(path, ROOT)):
                    self.assertNotIn("PGPASSWORD", doc.get("data", {}))
                    self.assertNotIn("Password=", json.dumps(doc))

    def test_the_migration_jobs_carry_no_password_in_the_url(self):
        for name in ("schema-migration-job.yaml", "blobs-migration-job.yaml"):
            with self.subTest(name):
                container = self._container(f"autonomics/{name}", "Job", "dbmate")
                url = secret_env(container, "DATABASE_URL")["value"]
                parts = urllib.parse.urlsplit(url)
                self.assertEqual(("postgres", None), (parts.username, parts.password), url)
                self.assertEqual("postgres.autonomics-storage.svc.cluster.local", parts.hostname)

    def test_no_tracked_config_holds_a_literal_database_password(self):
        files = tracked_files("deploy/*", "Makefile", "src/*appsettings*.json", "tools/Autonomics.Seeder/*.cs",
                              "docker-compose*.yml", ".env.example")
        self.assertIn("Makefile", files)
        self.assertTrue(any(name.endswith("config-map.yaml") for name in files), files)
        findings = []
        for name in files:
            with open(os.path.join(ROOT, name), encoding="utf-8") as handle:
                findings.extend(f"{name}: {hit}" for hit in literal_password_lines(handle.read()))
        self.assertEqual([], findings)

    # passes-at-base: hermetic by design; the real-checkout form it replaces was red on main (M5.36 item 2).
    def test_data_targets_and_dev_server_take_pgpassword_from_the_secret(self):
        # The throwaway tree only (like _plan): the real checkout may hold the owner's gitignored
        # deploy/site.local.env, which overrides the neutral site this test reads -- that is why the real-checkout
        # form was red on main. With and without an override; the override wins (Makefile include and site.sh).
        site = read_site(SITE_ENV)
        override = {"AUTONOMICS_PROD_CONTEXT": "override-prod", "AUTONOMICS_LOCAL_CONTEXT": "override-local"}
        targets = (("db-seed", [], False), ("blob-seed", [], False), ("db-sync", [], False), ("blob-sync", [], False),
                   ("mock-clean", [], False), ("dev-server", [], False), ("db-seed", ["TARGET=prod"], True))
        for local in (None, override):
            contexts = override if local else site
            for target, extra, prod in targets:
                with self.subTest(override=local is not None, target=target, extra=extra):
                    plan = self._plan(target, *extra, local=local)
                    context = contexts["AUTONOMICS_PROD_CONTEXT" if prod else "AUTONOMICS_LOCAL_CONTEXT"]
                    capture = f"bash deploy/scripts/db-secret.sh password {context})"
                    self.assertIn(capture, plan)
                    verb = {"db-seed": "seed", "blob-seed": "blobs-seed", "db-sync": "sync",
                            "blob-sync": "blobs-sync", "mock-clean": "mock-clean"}.get(target)
                    if verb:
                        self.assertIn(f"-- {verb} --connection '", plan)
                    self.assertIn("|| exit 1", plan.split(capture, 1)[1].split("export", 1)[0])
                    self.assertIn('PGPASSWORD="$pw"', plan)
                    # The password is exported before the command that needs it runs.
                    self.assertLess(plan.index(capture), plan.index("dotnet run"))
                    self.assertNotIn("Password=", plan)

    def test_an_existing_pgpassword_wins_over_the_cluster_secret(self):
        plan = self._plan("db-seed")
        self.assertIn('pw="${PGPASSWORD:-}"; [ -n "$pw" ] ||', plan)


class DbSecretScriptTests(unittest.TestCase):
    """deploy/scripts/db-secret.sh against a stub kubectl: checks, prompts, rotation order, nothing in argv."""

    PROD, LOCAL, PASSWORD = "test-prod", "test-local", "test-pw-123"

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.bin = os.path.join(self.tmp.name, "bin")
        os.makedirs(self.bin)
        self.calls = os.path.join(self.tmp.name, "calls.log")
        self.stdin = os.path.join(self.tmp.name, "stdin.log")
        self.written = os.path.join(self.tmp.name, "written.log")
        scripts = os.path.join(self.tmp.name, "tree", "deploy", "scripts")
        os.makedirs(scripts)
        for name in ("db-secret.sh", "site.sh"):
            shutil.copy(os.path.join(ROOT, "deploy", "scripts", name), scripts)
        with open(os.path.join(self.tmp.name, "tree", "deploy", "site.env"), "w", encoding="utf-8") as handle:
            handle.write(f"AUTONOMICS_REGISTRY=registry.test\nAUTONOMICS_PROD_CONTEXT={self.PROD}\n"
                         f"AUTONOMICS_LOCAL_CONTEXT={self.LOCAL}\nAUTONOMICS_PROD_HOST_RULE=(Host(`x.test`))\n")
        self.script = os.path.join(scripts, "db-secret.sh")
        body = (
            f'echo "$*" >> "{self.calls}"\n'
            'case "$*" in\n'
            '*"-n autonomics get secret"*) printf %s "${SECRET_MAIN-}";;\n'
            '*"-n autonomics-storage get secret"*) printf %s "${SECRET_STORAGE-}";;\n'
            '*"get pods"*) printf %s "${POD_IP-}";;\n'
            f'*" exec -i "*) cat >> "{self.stdin}"; exit "${{EXEC_RC:-0}}";;\n'
            f'*"create secret"*) cat >> "{self.written}";;\n'
            '*" apply "*) cat > /dev/null;;\n'
            'esac\n'
        )
        path = os.path.join(self.bin, "kubectl")
        with open(path, "w", encoding="utf-8") as handle:
            handle.write("#!/bin/sh\n" + body)
        os.chmod(path, 0o755)

    def _run(self, *args, stdin="", **extra):
        for log in (self.calls, self.stdin, self.written):
            if os.path.exists(log):
                os.remove(log)
        env = {key: value for key, value in os.environ.items() if not key.startswith("AUT_LOCK_")}
        env.update(PATH=self.bin + os.pathsep + os.environ["PATH"], AUT_LOCK_prod="1", AUT_LOCK_local_cluster="1",
                   LOCK_ROOT=os.path.join(self.tmp.name, "locks"))
        env.update(extra)
        result = subprocess.run(["bash", self.script, *args], env=env, input=stdin, capture_output=True, text=True,
                                check=False)
        calls = []
        if os.path.exists(self.calls):
            with open(self.calls, encoding="utf-8") as handle:
                calls = handle.read().splitlines()
        return result, calls

    def _writes(self, calls):
        return [call for call in calls if "create secret" in call]

    def test_check_fails_and_names_the_target_when_the_secret_is_missing_or_differs(self):
        cases = (("missing", {}, "make postgres-secret-upload"),
                 ("one namespace", {"SECRET_MAIN": self.PASSWORD}, "make postgres-secret-upload"),
                 ("other namespace", {"SECRET_STORAGE": self.PASSWORD}, "make postgres-secret-upload"),
                 ("different", {"SECRET_MAIN": self.PASSWORD, "SECRET_STORAGE": "other-pw-456"},
                  "make postgres-secret-update"))
        for label, env, target in cases:
            with self.subTest(label):
                result, _ = self._run("check", self.LOCAL, **env)
                self.assertEqual(1, result.returncode, result.stderr)
                self.assertIn(target, result.stderr)
                self.assertNotIn("-prod", result.stderr)
                self.assertNotIn(self.PASSWORD, result.stdout + result.stderr)
        result, _ = self._run("check", self.PROD)
        self.assertIn("make postgres-secret-upload-prod", result.stderr)

    def test_check_passes_without_a_running_server_and_opens_the_server_over_the_pod_ip(self):
        both = {"SECRET_MAIN": self.PASSWORD, "SECRET_STORAGE": self.PASSWORD}
        result, calls = self._run("check", self.LOCAL, **both)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertFalse(any(" exec " in call for call in calls), calls)
        result, calls = self._run("check", self.LOCAL, POD_IP="10.1.2.3", **both)
        self.assertEqual(0, result.returncode, result.stderr)
        exec_call = next(call for call in calls if " exec -i " in call)
        self.assertTrue(exec_call.endswith(" 10.1.2.3"), exec_call)
        # The inner psql dials that argument (the pod IP), never loopback, which is trust in the image.
        self.assertIn('psql -h "$1"', exec_call)
        self.assertNotIn("127.0.0.1", exec_call)
        self.assertNotIn("localhost", exec_call)
        self.assertNotIn(self.PASSWORD, exec_call)
        with open(self.stdin, encoding="utf-8") as handle:
            self.assertEqual(self.PASSWORD + "\n", handle.read())

    def test_check_refuses_a_value_the_server_rejects_but_not_when_told_to_skip_the_server(self):
        both = {"SECRET_MAIN": self.PASSWORD, "SECRET_STORAGE": self.PASSWORD, "POD_IP": "10.1.2.3", "EXEC_RC": "2"}
        result, _ = self._run("check", self.LOCAL, **both)
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertIn("rejects", result.stderr)
        self.assertIn("make postgres-secret-update", result.stderr)
        result, calls = self._run("check", self.LOCAL, "--no-server", **both)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertFalse(any(" exec " in call for call in calls), calls)

    def test_password_prints_the_value_and_fails_when_it_is_missing(self):
        result, _ = self._run("password", self.LOCAL, SECRET_STORAGE=self.PASSWORD)
        self.assertEqual((0, self.PASSWORD + "\n"), (result.returncode, result.stdout))
        result, _ = self._run("password", self.LOCAL)
        self.assertEqual(1, result.returncode)
        self.assertEqual("", result.stdout)
        self.assertIn("PGPASSWORD", result.stderr)

    def test_generate_refuses_the_prod_context_and_writes_a_random_value_locally(self):
        result, calls = self._run("upload", "generate", self.PROD)
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertEqual([], self._writes(calls))
        result, calls = self._run("upload", "generate", self.LOCAL)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(2, len(self._writes(calls)), calls)
        self.assertIn("make initialize-storage", result.stdout)
        with open(self.written, encoding="utf-8") as handle:
            written = handle.read()
        self.assertRegex(written, r"^[0-9a-f]{96}$", "the same 48 hex characters went into both namespaces")
        self.assertEqual(written[:48], written[48:])
        self.assertNotIn(written[:48], result.stdout + result.stderr + "".join(calls))

    def test_upload_skips_when_both_secrets_exist(self):
        for mode in ("generate", "prompt"):
            with self.subTest(mode):
                result, calls = self._run("upload", mode, self.LOCAL, stdin="x\nx\n",
                                          SECRET_MAIN=self.PASSWORD, SECRET_STORAGE=self.PASSWORD)
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertEqual([], self._writes(calls))

    def test_prompt_refuses_a_bad_value_before_any_write(self):
        for label, stdin in (("short", "abc\nabc\n"), ("symbol", "test pw 123!\ntest pw 123!\n"),
                             ("mismatch", f"{self.PASSWORD}\nother-pw-456\n"), ("empty", "")):
            with self.subTest(label):
                result, calls = self._run("upload", "prompt", self.PROD, stdin=stdin)
                self.assertEqual(1, result.returncode, result.stderr)
                self.assertEqual([], self._writes(calls))
                self.assertFalse(any(" apply " in call for call in calls), calls)

    def test_prompt_refuses_a_value_the_server_rejects_before_any_write(self):
        result, calls = self._run("upload", "prompt", self.PROD, stdin=f"{self.PASSWORD}\n{self.PASSWORD}\n",
                                  POD_IP="10.1.2.3", EXEC_RC="2")
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertIn("rejects", result.stderr)
        self.assertTrue(any(" exec -i " in call for call in calls), calls)
        self.assertEqual([], self._writes(calls))
        self.assertFalse(any(" apply " in call for call in calls), calls)

    def test_prompt_writes_both_namespaces_through_stdin_never_argv(self):
        result, calls = self._run("upload", "prompt", self.PROD, stdin=f"{self.PASSWORD}\n{self.PASSWORD}\n",
                                  POD_IP="10.1.2.3")
        self.assertEqual(0, result.returncode, result.stderr)
        writes = self._writes(calls)
        self.assertEqual(2, len(writes), calls)
        self.assertTrue(all("--from-file=password=/dev/stdin" in call for call in writes), writes)
        self.assertEqual({"autonomics", "autonomics-storage"},
                         {call.split(" -n ")[1].split()[0] for call in writes}, writes)
        self.assertFalse(any(self.PASSWORD in call for call in calls), calls)
        self.assertNotIn(self.PASSWORD, result.stdout + result.stderr)
        with open(self.written, encoding="utf-8") as handle:
            self.assertEqual(self.PASSWORD * 2, handle.read())

    def test_update_writes_nothing_until_the_server_accepts_then_restarts_the_app_last(self):
        stdin = f"{self.PASSWORD}\n{self.PASSWORD}\n"
        result, calls = self._run("update", self.LOCAL, stdin=stdin)
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertIn("No ready Postgres pod", result.stderr)
        self.assertEqual([], self._writes(calls))
        self.assertFalse(any("rollout" in call for call in calls), calls)
        result, calls = self._run("update", self.LOCAL, stdin=stdin, POD_IP="10.1.2.3", EXEC_RC="2")
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertIn("rotation runbook", result.stderr)
        self.assertEqual([], self._writes(calls))
        self.assertFalse(any("rollout" in call for call in calls), calls)
        result, calls = self._run("update", self.LOCAL, stdin=stdin, POD_IP="10.1.2.3")
        self.assertEqual(0, result.returncode, result.stderr)
        last_write = max(i for i, call in enumerate(calls) if "create secret" in call or " apply " in call)
        restart = next(i for i, call in enumerate(calls) if "rollout restart deploy/autonomics" in call)
        status = next(i for i, call in enumerate(calls) if "rollout status deploy/autonomics" in call)
        self.assertEqual(2, len(self._writes(calls)), calls)
        self.assertLess(last_write, restart)
        self.assertLess(restart, status)
        self.assertEqual(len(calls) - 1, status, "the rollout wait is the last call")

    def test_update_takes_the_cluster_lock(self):
        tools = os.path.join(self.tmp.name, "tree", "tools")
        os.makedirs(tools)
        shutil.copy(os.path.join(ROOT, "tools", "resource-lock.sh"), tools)
        for context, resource in ((self.PROD, "prod"), (self.LOCAL, "local-cluster")):
            with self.subTest(context):
                env = {key: value for key, value in os.environ.items() if not key.startswith("AUT_LOCK_")}
                env.update(PATH=self.bin + os.pathsep + os.environ["PATH"],
                           LOCK_ROOT=os.path.join(self.tmp.name, "locks"))
                result = subprocess.run(["bash", self.script, "update", context], env=env, input="x\nx\n",
                                        capture_output=True, text=True, check=False)
                # The lock wrapper ran the script: the password is too short, so it refused, but inside the lock.
                self.assertEqual(1, result.returncode, result.stderr)
                self.assertIn("lock", result.stdout + result.stderr)
                self.assertIn(resource, result.stdout + result.stderr)


class SimpleDeployTests(unittest.TestCase):
    """M4.76: skaffold run defaults to local (app + MockGarmin + before-deploy hooks); -p prod activates prod-local;
    context-guard.sh refuses the wrong context before migrate/apply; skaffold-config-prod sets the prod registry;
    deploy.sh drops its explicit migrate call while keeping the full pipeline."""

    PROD, LOCAL, REGISTRY = "test-prod", "test-local", "registry.test"

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        scripts = os.path.join(self.tmp.name, "deploy", "scripts")
        os.makedirs(scripts)
        shutil.copy(os.path.join(ROOT, "deploy", "scripts", "site.sh"), scripts)
        self.guard = os.path.join(scripts, "context-guard.sh")
        src_guard = os.path.join(ROOT, "deploy", "scripts", "context-guard.sh")
        if os.path.exists(src_guard):
            shutil.copy(src_guard, self.guard)
        with open(os.path.join(self.tmp.name, "deploy", "site.env"), "w", encoding="utf-8") as handle:
            handle.write(f"AUTONOMICS_REGISTRY={self.REGISTRY}\nAUTONOMICS_PROD_CONTEXT={self.PROD}\n"
                         f"AUTONOMICS_LOCAL_CONTEXT={self.LOCAL}\nAUTONOMICS_PROD_HOST_RULE=(Host(`x.test`))\n")
        self.site_local = os.path.join(self.tmp.name, "deploy", "site.local.env")
        shutil.copy(os.path.join(self.tmp.name, "deploy", "site.env"), self.site_local)

    def _run_guard(self, mode, context):
        env = {k: v for k, v in os.environ.items() if k != "SKAFFOLD_KUBE_CONTEXT"}
        if context is not None:
            env["SKAFFOLD_KUBE_CONTEXT"] = context
        return subprocess.run(["bash", self.guard, *([mode] if mode is not None else [])], env=env,
                              capture_output=True, text=True, check=False)

    def test_context_guard_accepts_matching_context_and_refuses_others(self):
        self.assertTrue(os.path.exists(self.guard), "deploy/scripts/context-guard.sh is missing")
        for mode, good, wrong in (("local", self.LOCAL, self.PROD), ("prod", self.PROD, self.LOCAL)):
            with self.subTest(mode=mode, case="matching"):
                ok = self._run_guard(mode, good)
                self.assertEqual(0, ok.returncode, ok.stderr)
            for bad in (wrong, "other-context", "", None):
                with self.subTest(mode=mode, case=repr(bad)):
                    res = self._run_guard(mode, bad)
                    self.assertEqual(2, res.returncode, res.stderr)
                    self.assertIn(self.LOCAL, res.stderr)
                    self.assertIn(self.PROD, res.stderr)
                    self.assertIn("skaffold run", res.stderr)
        os.remove(self.site_local)
        res = self._run_guard("prod", self.PROD)
        self.assertEqual(2, res.returncode, res.stderr)
        self.assertIn("deploy/site.local.env", res.stderr)
        self.assertIn(self.LOCAL, res.stderr)
        self.assertIn(self.PROD, res.stderr)
        self.assertEqual(0, self._run_guard("local", self.LOCAL).returncode)
        self.assertEqual(2, self._run_guard("bogus", self.LOCAL).returncode)
        self.assertEqual(2, self._run_guard(None, self.LOCAL).returncode)

    def test_app_config_before_deploy_hooks_run_guard_before_migrate_and_prod_patches_guard(self):
        with open(os.path.join(ROOT, "deploy", "skaffold-autonomics.yaml"), encoding="utf-8") as handle:
            config = yaml.safe_load(handle)
        before = config["deploy"]["kubectl"]["hooks"]["before"]
        self.assertEqual(2, len(before), before)
        guard_cmd = before[0]["host"]["command"]
        migrate_cmd = before[1]["host"]["command"]
        self.assertEqual(["bash", "deploy/scripts/context-guard.sh", "local"], guard_cmd)
        self.assertEqual("bash", migrate_cmd[0])
        self.assertEqual("-c", migrate_cmd[1])
        self.assertIn("deploy/scripts/migrate.sh", migrate_cmd[2])
        self.assertIn("$SKAFFOLD_KUBE_CONTEXT", migrate_cmd[2])
        prod = next(p for p in config["profiles"] if p["name"] == "prod")
        patch = next((p for p in prod["patches"] if p["path"] == "/deploy/kubectl/hooks/before/0/host/command/2"), None)
        self.assertIsNotNone(patch, prod["patches"])
        self.assertEqual("replace", patch["op"])
        self.assertEqual("prod", patch["value"])

    def test_root_config_requires_app_and_mock_and_activates_prod_and_prod_local_by_prod(self):
        with open(os.path.join(ROOT, "skaffold.yaml"), encoding="utf-8") as handle:
            root = yaml.safe_load(handle)
        paths = [entry["path"] for entry in root["requires"]]
        self.assertEqual(["deploy/skaffold-autonomics.yaml", "deploy/skaffold-mock-garmin.yaml"], paths)
        app = root["requires"][0]
        self.assertEqual([{"name": "prod", "activatedBy": ["prod"]},
                          {"name": "prod-local", "activatedBy": ["prod"]}], app.get("activeProfiles"))
        profile_names = [p["name"] for p in root.get("profiles", [])]
        self.assertIn("prod", profile_names)

    def test_skaffold_config_prod_target_sets_default_repo_and_runs_in_initialize_prod(self):
        shutil.copy(os.path.join(ROOT, "Makefile"), self.tmp.name)
        env = {k: v for k, v in os.environ.items() if k not in ("MAKELEVEL", "MAKEFLAGS")}
        result = subprocess.run(["make", "--no-print-directory", "-n", "skaffold-config-prod"],
                                cwd=self.tmp.name, env=env, capture_output=True, text=True, check=False)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn(f"skaffold config set --kube-context={self.PROD} default-repo", result.stdout)
        self.assertIn("site_value AUTONOMICS_REGISTRY", result.stdout)
        os.remove(self.site_local)
        refused = subprocess.run(["make", "--no-print-directory", "-n", "skaffold-config-prod"],
                                 cwd=self.tmp.name, env=env, capture_output=True, text=True, check=False)
        self.assertEqual(2, refused.returncode, refused.stdout)
        self.assertIn("deploy/site.local.env", refused.stderr)
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            text = handle.read()
        init_line = next(line for line in text.splitlines() if line.startswith("initialize-prod:"))
        self.assertIn("skaffold-config-prod", init_line.split("##")[0].split())

    def test_skaffold_config_prod_refuses_empty_registry_without_calling_skaffold(self):
        shutil.copy(os.path.join(ROOT, "Makefile"), self.tmp.name)
        fake_bin = os.path.join(self.tmp.name, "bin")
        os.makedirs(fake_bin)
        calls = os.path.join(self.tmp.name, "skaffold.calls")
        stub = os.path.join(fake_bin, "skaffold")
        with open(stub, "w", encoding="utf-8") as handle:
            handle.write(f'#!/bin/sh\nprintf "%s\\n" "$*" >> "{calls}"\n')
        os.chmod(stub, 0o755)
        env = {k: v for k, v in os.environ.items() if k not in ("MAKELEVEL", "MAKEFLAGS")}
        env["PATH"] = fake_bin + os.pathsep + env["PATH"]
        for name in ("deploy/site.env", "deploy/site.local.env"):
            path = os.path.join(self.tmp.name, name)
            with open(path, encoding="utf-8") as handle:
                content = handle.read().replace(f"AUTONOMICS_REGISTRY={self.REGISTRY}", "AUTONOMICS_REGISTRY=")
            with open(path, "w", encoding="utf-8") as handle:
                handle.write(content)
        result = subprocess.run(["make", "--no-print-directory", "skaffold-config-prod"],
                                cwd=self.tmp.name, env=env, capture_output=True, text=True, check=False)
        self.assertNotEqual(0, result.returncode, result.stdout)
        self.assertIn("AUTONOMICS_REGISTRY", result.stderr)
        self.assertFalse(os.path.exists(calls), f"skaffold was called: {calls}")

    def test_deploy_script_drops_explicit_migrate_call_and_keeps_full_pipeline(self):
        with open(os.path.join(ROOT, "deploy", "scripts", "deploy.sh"), encoding="utf-8") as handle:
            text = handle.read()
        self.assertNotIn("migrate.sh", text)
        for needle in ("dotnet test Autonomics.slnx", "skaffold deploy", "rollout status deploy/autonomics",
                       "skaffold verify", "sync-e2e.sh"):
            self.assertIn(needle, text)


if __name__ == "__main__":
    unittest.main()
