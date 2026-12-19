"""Read-only checks on the docker compose stack: it repeats the k3s manifests' schedule, migrations and image and keeps
the secrets in .env. It runs no docker."""
import glob
import hashlib
import os
import re
import subprocess
import tempfile
import unittest

import yaml

from helpers import ROOT

COMPOSE = os.path.join(ROOT, "docker-compose.yml")
SCHEDULER = os.path.join(ROOT, "tools", "compose", "scheduler")
MANIFESTS = os.path.join(ROOT, "deploy", "manifests")
VARIABLE = re.compile(r"\$\{([A-Z][A-Z0-9_]*)")
PASSWORD = "${POSTGRES_PASSWORD"
EMPTY_KEYS = ("POSTGRES_PASSWORD", "AUTONOMICS_API_TOKEN", "AUTONOMICS_TIME_ZONE", "GARMIN_EMAIL")


def read(*parts):
    """The text of a file under the repository root."""
    with open(os.path.join(ROOT, *parts), encoding="utf-8") as handle:
        return handle.read()


def load_yaml(*parts):
    """The first YAML document of a file under the repository root."""
    return yaml.safe_load(read(*parts))


def compose_files():
    """The compose files that exist (the overlay arrives with its own commit)."""
    names = ("docker-compose.yml", "docker-compose.mock.yml")
    return [name for name in names if os.path.exists(os.path.join(ROOT, name))]


def environment(service):
    """A service's environment as a dict (compose accepts a mapping or a KEY=value list)."""
    env = service.get("environment") or {}
    if isinstance(env, list):
        return dict(item.split("=", 1) for item in env)
    return {key: str(value) for key, value in env.items()}


def cronjob_schedules():
    """The spec.schedule of every garmin-sync CronJob manifest."""
    paths = sorted(glob.glob(os.path.join(MANIFESTS, "autonomics", "garmin-sync-*-cronjob.yaml")))
    return paths, [yaml.safe_load(read(os.path.relpath(path, ROOT)))["spec"]["schedule"] for path in paths]


def crontab_lines():
    """The crontab's job lines (comments and blanks dropped)."""
    with open(os.path.join(SCHEDULER, "crontab"), encoding="utf-8") as handle:
        return [line.strip() for line in handle if line.strip() and not line.startswith("#")]


def env_example():
    """The KEY=value lines of .env.example as a dict."""
    pairs = (line.split("=", 1) for line in read(".env.example").splitlines() if re.match(r"^[A-Z][A-Z0-9_]*=", line))
    return dict(pairs)


def git_ignored(path):
    """True when the .gitignore rules ignore the path (exit 0), False on exit 1; --no-index so a tracked file counts."""
    done = subprocess.run(["git", "check-ignore", "--no-index", "-q", path], cwd=ROOT, check=False)
    return done.returncode == 0


class ScheduleTests(unittest.TestCase):
    def test_crontab_schedules_equal_the_cronjob_manifests_each_once(self):
        paths, manifest = cronjob_schedules()
        self.assertEqual(2, len(paths), paths)
        schedules = [" ".join(line.split()[:5]) for line in crontab_lines()]
        self.assertEqual(sorted(manifest), sorted(schedules))

    def test_every_crontab_line_runs_trigger_sync_with_output_to_the_container_log(self):
        for line in crontab_lines():
            self.assertTrue(line.endswith("/usr/local/bin/trigger-sync >/proc/1/fd/1 2>/proc/1/fd/2"), line)

    def test_scheduler_and_app_share_the_time_zone_expression(self):
        services = load_yaml("docker-compose.yml")["services"]
        zone = environment(services["scheduler"])["TZ"]
        self.assertTrue(zone.startswith("${AUTONOMICS_TIME_ZONE"), zone)
        self.assertEqual(zone, environment(services["app"])["Calendar__TimeZone"])

    def test_trigger_sync_posts_the_internal_route_with_the_token_and_a_timeout(self):
        script = read("tools", "compose", "scheduler", "trigger-sync")
        self.assertTrue(script.startswith("#!/bin/sh\n"))
        self.assertIn("-X POST", script)
        self.assertIn("/autonomics/api/internal/sync/garmin", script)
        self.assertIn('-H "X-Autonomics-Token: ${API_TOKEN}"', script)
        self.assertIn("--max-time 60", script)
        self.assertIn("exit 2", script)


SCRIPT = os.path.join(ROOT, "tools", "compose-backup.sh")


class ComposeBackupScriptTests(unittest.TestCase):
    """tools/compose-backup.sh: dumps both compose databases into a new owner-only folder and restores such a
    folder back (date/docker stubs on PATH; no container is ever touched)."""

    DATE = '#!/bin/sh\necho "${STAMP:-20261212-030000}"\n'
    DOCKER = (
        'echo "docker $*" >> "$CALLS"\n'
        'for last; do :; done\n'
        'name="$(basename "$last")"\n'
        'case "$*" in\n'
        '*"cat > "*) case "${CORRUPT:-}" in 1) tr a z;; *) cat;; esac > "$STAGE/$name";;\n'
        '*" sha256sum "*) (cd "$STAGE" && shasum -a 256 "$name");;\n'
        '*"pg_restore --list"*) [ -z "${LIST_EMPTY:-}" ] && echo "1; 2615 2200 SCHEMA - public";'
        ' exit "${LIST_RC:-0}";;\n'
        '*" pg_dump "*) case "${EMPTY_DUMP:-}" in 1) ;; *) case "$*" in *--dbname=autonomics-blobs*)'
        ' echo "PGDMP blobs";; *) echo "PGDMP main";; esac;; esac; exit "${DUMP_RC:-0}";;\n'
        '*" psql "*) exit 0;;\n'
        '*" pg_restore "*) exit "${RESTORE_RC:-0}";;\n'
        '*" ps "*) printf "%b" "$RUNNING";;\n'
        '*" config"*) echo "name: $PROJECT";;\n'
        '*" stop "*) exit "${STOP_RC:-0}";;\n'
        '*" up -d --wait postgres"*) exit 0;;\n'
        '*" up -d --wait"*) exit "${UP_RC:-0}";;\n'
        '*) exit 0;;\n'
        'esac\n'
    )
    STRIPPED = ("MOCK", "DIR", "CONFIRM", "COMPOSE_BACKUP_DIR", "STAMP", "RUNNING", "PROJECT", "CALLS", "STAGE",
                "CORRUPT", "LIST_RC", "LIST_EMPTY", "DUMP_RC", "RESTORE_RC", "STOP_RC", "UP_RC")

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.bin = os.path.join(self.tmp.name, "bin")
        self.stage = os.path.join(self.tmp.name, "stage")
        self.calls = os.path.join(self.tmp.name, "calls.log")
        self.backups = os.path.join(self.tmp.name, "backups")
        os.makedirs(self.bin)
        os.makedirs(self.stage)
        for name, body in (("date", self.DATE), ("docker", self.DOCKER)):
            path = os.path.join(self.bin, name)
            with open(path, "w", encoding="utf-8") as handle:
                handle.write(body)
            os.chmod(path, 0o755)

    def _run(self, subcommand=None, **extra):
        env = {key: value for key, value in os.environ.items() if key not in self.STRIPPED}
        env.update(PATH=self.bin + os.pathsep + os.environ["PATH"], CALLS=self.calls, STAGE=self.stage,
                   COMPOSE_BACKUP_DIR=self.backups, PROJECT="autonomics-test", RUNNING="postgres\napp\nscheduler",
                   MOCK="", DIR="", CONFIRM="")
        env.update(extra)
        args = ["bash", SCRIPT] + ([subcommand] if subcommand else [])
        return subprocess.run(args, env=env, capture_output=True, text=True, check=False)

    def _calls(self):
        if not os.path.exists(self.calls):
            return []
        with open(self.calls, encoding="utf-8") as handle:
            return handle.read().splitlines()

    def _folder(self, stack=None, name="folder"):
        """A restore folder: one dump per database, SHA256SUMS over both, and STACK when given."""
        folder = os.path.join(self.tmp.name, name)
        os.makedirs(folder, exist_ok=True)
        sums = []
        for database in ("autonomics", "autonomics-blobs"):
            dump = f"{database}-20261209-030000.dump"
            data = f"PGDMP fake {database} 20261209-030000\n".encode()
            with open(os.path.join(folder, dump), "wb") as handle:
                handle.write(data)
            sums.append(f"{hashlib.sha256(data).hexdigest()}  {dump}\n")
        with open(os.path.join(folder, "SHA256SUMS"), "w", encoding="utf-8") as handle:
            handle.write("".join(sums))
        if stack is not None:
            with open(os.path.join(folder, "STACK"), "w", encoding="utf-8") as handle:
                handle.write(f"{stack}\n")
        return folder

    def test_backup_writes_both_dumps_sums_and_stack_into_a_new_stamp_folder(self):
        result = self._run("backup")
        self.assertEqual(0, result.returncode, result.stderr)
        project = os.path.join(self.backups, "autonomics-test")
        self.assertEqual(["20261212-030000"], os.listdir(project))
        folder = os.path.join(project, "20261212-030000")
        self.assertEqual(["SHA256SUMS", "STACK", "autonomics-20261212-030000.dump",
                          "autonomics-blobs-20261212-030000.dump"], sorted(os.listdir(folder)))
        with open(os.path.join(folder, "STACK"), encoding="utf-8") as handle:
            self.assertEqual("real\n", handle.read())
        check = subprocess.run(["shasum", "-a", "256", "-c", "SHA256SUMS"], cwd=folder, capture_output=True,
                               check=False)
        self.assertEqual(0, check.returncode, check.stdout.decode())
        dumps = [call for call in self._calls() if " pg_dump " in call]
        self.assertEqual(2, len(dumps), dumps)
        for call in dumps:
            self.assertIn("--format=custom --compress=6 --no-owner --no-acl", call, call)
        self.assertEqual([], [call for call in self._calls()
                              if " stop " in call or " psql " in call or " up -d" in call], self._calls())

    def test_backup_is_owner_only_under_a_loose_umask(self):
        old = os.umask(0o022)
        self.addCleanup(os.umask, old)
        os.makedirs(self.backups, mode=0o755)
        os.chmod(self.backups, 0o755)
        self.assertEqual(0, self._run("backup").returncode)
        project = os.path.join(self.backups, "autonomics-test")
        stamp = os.path.join(project, "20261212-030000")
        self.assertEqual(0o700, os.stat(self.backups).st_mode & 0o777)
        self.assertEqual(0o700, os.stat(project).st_mode & 0o777)
        self.assertEqual(0o700, os.stat(stamp).st_mode & 0o777)
        for name in os.listdir(stamp):
            self.assertEqual(0o600, os.stat(os.path.join(stamp, name)).st_mode & 0o777, name)

    def test_backup_with_mock_uses_the_overlay_and_marks_the_folder_mock(self):
        result = self._run("backup", MOCK="1")
        self.assertEqual(0, result.returncode, result.stderr)
        calls = self._calls()
        self.assertTrue(calls, calls)
        for call in calls:
            self.assertIn("-f docker-compose.yml -f docker-compose.mock.yml", call, call)
        with open(os.path.join(self.backups, "autonomics-test", "20261212-030000", "STACK"), encoding="utf-8") as f:
            self.assertEqual("mock\n", f.read())

    def test_backup_refuses_when_postgres_is_not_running(self):
        result = self._run("backup", RUNNING="")
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertIn("REFUSED", result.stderr)
        self.assertEqual([], [call for call in self._calls() if " pg_dump " in call], self._calls())
        self.assertFalse(os.path.exists(os.path.join(self.backups, "autonomics-test")))

    def test_backup_never_overwrites_an_existing_stamp_folder(self):
        existing = os.path.join(self.backups, "autonomics-test", "20261212-030000")
        os.makedirs(os.path.join(existing, "x"))
        result = self._run("backup")
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertIn("REFUSED", result.stderr)
        self.assertEqual(["x"], os.listdir(existing))
        self.assertEqual([], [call for call in self._calls() if " pg_dump " in call], self._calls())

    def test_a_failed_or_unreadable_dump_leaves_no_folder(self):
        for extra in ({"DUMP_RC": "1"}, {"LIST_RC": "1"}, {"LIST_EMPTY": "1"}, {"EMPTY_DUMP": "1"}):
            with self.subTest(extra):
                if os.path.exists(self.calls):
                    os.remove(self.calls)
                result = self._run("backup", **extra)
                self.assertEqual(1, result.returncode, result.stderr)
                self.assertIn("FAIL", result.stderr)
                project = os.path.join(self.backups, "autonomics-test")
                self.assertTrue(os.path.isdir(project))
                self.assertEqual([], os.listdir(project))

    def test_backup_refuses_a_folder_inside_the_repository_before_any_call(self):
        for dest in (os.path.join(ROOT, "tmp-backups"), "relative/dir",
                     os.path.join(self.tmp.name, "a", "..", "b")):
            with self.subTest(dest):
                result = self._run("backup", COMPOSE_BACKUP_DIR=dest)
                self.assertEqual(2, result.returncode, result.stderr)
                self.assertIn("REFUSED", result.stderr)
                self.assertEqual([], self._calls())
        self.assertFalse(os.path.exists(os.path.join(ROOT, "tmp-backups")))
        self.assertFalse(os.path.exists(os.path.join(self.tmp.name, "a")))

    def test_usage_without_a_subcommand_is_a_refusal(self):
        result = self._run()
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertIn("usage", result.stderr)
        self.assertEqual([], self._calls())

    def test_an_empty_project_name_fails(self):
        result = self._run("backup", PROJECT="")
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertIn("FAIL", result.stderr)

    def test_the_script_sets_umask_077_before_it_creates_anything(self):
        with open(SCRIPT, encoding="utf-8") as handle:
            text = handle.read()
        self.assertIn("\numask 077\n", text)
        self.assertLess(text.index("\numask 077\n"), text.index("mkdir"))

    def test_restore_without_or_with_a_wrong_confirm_prints_the_plan_and_changes_nothing(self):
        for confirm in ("", "autonomics"):
            with self.subTest(confirm or "none"):
                if os.path.exists(self.calls):
                    os.remove(self.calls)
                result = self._run("restore", DIR=self._folder(stack="real"), CONFIRM=confirm)
                self.assertEqual(2, result.returncode, result.stderr)
                self.assertIn("CONFIRM=autonomics-test", result.stdout + result.stderr)
                self.assertIn("20261209-030000", result.stdout, result.stdout)
                calls = self._calls()
                self.assertTrue(calls, calls)
                self.assertEqual([], [call for call in calls if not call.endswith(" config")], calls)

    def test_restore_refuses_a_damaged_or_incomplete_folder_before_any_docker_call(self):
        damaged = self._folder(stack="real", name="damaged")
        with open(os.path.join(damaged, "autonomics-20261209-030000.dump"), "ab") as handle:
            handle.write(b"!x")
        missing = self._folder(stack="real", name="missing")
        sums = os.path.join(missing, "SHA256SUMS")
        with open(sums, encoding="utf-8") as handle:
            lines = [line for line in handle if "autonomics-blobs-" not in line]
        with open(sums, "w", encoding="utf-8") as handle:
            handle.writelines(lines)
        cases = (("damaged", {"DIR": damaged}), ("no blobs line", {"DIR": missing}), ("no DIR", {}))
        for label, extra in cases:
            with self.subTest(label):
                if os.path.exists(self.calls):
                    os.remove(self.calls)
                result = self._run("restore", **extra)
                self.assertEqual(2, result.returncode, result.stderr)
                self.assertEqual([], self._calls())

    def test_restore_refuses_real_into_mock_and_mock_into_real(self):
        no_stack = self._folder(stack=None, name="nostack")
        mock_stack = self._folder(stack="mock", name="mockstack")
        cases = (("real into mock", {"DIR": no_stack, "MOCK": "1"}), ("mock into real", {"DIR": mock_stack}))
        for label, extra in cases:
            with self.subTest(label):
                if os.path.exists(self.calls):
                    os.remove(self.calls)
                result = self._run("restore", **extra)
                self.assertEqual(2, result.returncode, result.stderr)
                self.assertIn("REFUSED", result.stderr)
                self.assertEqual([], self._calls())

    def test_restore_runs_the_steps_in_order(self):
        result = self._run("restore", DIR=self._folder(stack="real"), CONFIRM="autonomics-test")
        self.assertEqual(0, result.returncode, result.stderr)
        calls = self._calls()
        markers = ["up -d --wait postgres", "cat > ", "pg_restore --list", "stop scheduler app",
                   'DROP DATABASE IF EXISTS "autonomics" WITH (FORCE)', 'CREATE DATABASE "autonomics"',
                   "--dbname=autonomics ", 'DROP DATABASE IF EXISTS "autonomics-blobs" WITH (FORCE)',
                   'CREATE DATABASE "autonomics-blobs"', "--dbname=autonomics-blobs",
                   "run --rm migrate-schema", "run --rm migrate-blobs"]
        indexes = [next(i for i, call in enumerate(calls) if marker in call) for marker in markers]
        self.assertEqual(indexes, sorted(indexes), calls)
        self.assertTrue(calls[indexes[-1] + 1].endswith("up -d --wait"), calls[indexes[-1] + 1])
        self.assertTrue(any("rm -rf /tmp/autonomics-restore" in call for call in calls), calls)
        self.assertIn("restored 20261209-030000 into autonomics-test", result.stdout)

    def test_restore_takes_a_backup_pull_folder_into_the_real_stack(self):
        result = self._run("restore", DIR=self._folder(stack=None), CONFIRM="autonomics-test")
        self.assertEqual(0, result.returncode, result.stderr)

    def test_a_staged_copy_with_other_bytes_restores_nothing(self):
        result = self._run("restore", DIR=self._folder(stack="real"), CONFIRM="autonomics-test", CORRUPT="1")
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertIn("nothing was restored", result.stderr)
        calls = self._calls()
        self.assertEqual([], [call for call in calls if " stop " in call or " psql " in call], calls)

    def test_a_dump_with_no_entries_restores_nothing(self):
        result = self._run("restore", DIR=self._folder(stack="real"), CONFIRM="autonomics-test", LIST_EMPTY="1")
        self.assertEqual(1, result.returncode, result.stderr)
        calls = self._calls()
        self.assertEqual([], [call for call in calls if " stop " in call or " psql " in call], calls)

    def test_a_failed_stop_starts_the_app_again_and_drops_nothing(self):
        result = self._run("restore", DIR=self._folder(stack="real"), CONFIRM="autonomics-test", STOP_RC="1")
        self.assertEqual(1, result.returncode, result.stderr)
        calls = self._calls()
        self.assertEqual([], [call for call in calls if " psql " in call or "DROP DATABASE" in call], calls)
        self.assertTrue(calls[-1].endswith("up -d --wait"), calls[-1])

    def test_a_failed_stop_when_the_app_was_not_running_leaves_it_down(self):
        result = self._run("restore", DIR=self._folder(stack="real"), CONFIRM="autonomics-test",
                           RUNNING="postgres\nscheduler", STOP_RC="1")
        self.assertEqual(1, result.returncode, result.stderr)
        calls = self._calls()
        self.assertEqual([], [call for call in calls if " psql " in call], calls)
        self.assertEqual([], [call for call in calls if call.endswith("up -d --wait")], calls)

    def test_a_failure_after_the_drop_exits_3_and_leaves_the_app_down(self):
        result = self._run("restore", DIR=self._folder(stack="real"), CONFIRM="autonomics-test", RESTORE_RC="1")
        self.assertEqual(3, result.returncode, result.stderr)
        self.assertIn("stays down", result.stderr)
        self.assertIn("make compose-up", result.stderr)
        calls = self._calls()
        stop = next(i for i, call in enumerate(calls) if " stop " in call)
        self.assertEqual([], [call for i, call in enumerate(calls)
                              if i > stop and ("run --rm" in call or "up -d --wait" in call)], calls)

    def test_a_failure_after_both_restores_exits_1_without_the_drop_message(self):
        result = self._run("restore", DIR=self._folder(stack="real"), CONFIRM="autonomics-test", UP_RC="1")
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertNotIn("FAILED after DROP", result.stderr)
        self.assertIn("restored, but the stack did not start: run make compose-up", result.stderr)
        calls = self._calls()
        self.assertTrue(any("run --rm migrate-blobs" in call for call in calls), calls)
        self.assertTrue(calls[-1].endswith("up -d --wait"), calls[-1])

    def test_make_targets_are_thin(self):
        with open(os.path.join(ROOT, "Makefile"), encoding="utf-8") as handle:
            text = handle.read()
        backup = text.split("\ncompose-backup:")[1].split("\n\n")[0]
        restore = text.split("\ncompose-restore:")[1].split("\n\n")[0]
        self.assertIn("bash tools/compose-backup.sh backup", backup)
        self.assertIn("bash tools/compose-backup.sh restore", restore)
        for variable in ("DIR=", "CONFIRM=", "MOCK="):
            self.assertIn(variable, restore, variable)
        self.assertRegex(text, r"(?m)^\.PHONY:.*\bcompose-backup\b")
        self.assertRegex(text, r"(?m)^\.PHONY:.*\bcompose-restore\b")


class StackTests(unittest.TestCase):
    def setUp(self):
        self.services = load_yaml("docker-compose.yml")["services"]

    def test_migration_commands_equal_the_jobs_args(self):
        schema = load_yaml("deploy", "manifests", "autonomics", "schema-migration-job.yaml")
        blobs = load_yaml("deploy", "manifests", "autonomics", "blobs-migration-job.yaml")
        schema_args = schema["spec"]["template"]["spec"]["containers"][0]["args"]
        blobs_args = blobs["spec"]["template"]["spec"]["containers"][0]["args"]
        self.assertEqual(schema_args, self.services["migrate-schema"]["command"])
        self.assertEqual(blobs_args, self.services["migrate-blobs"]["command"])

    def test_postgres_image_equals_the_local_deployment(self):
        text = read("deploy", "manifests", "storage", "postgres-deployment-local.yaml")
        self.assertEqual(re.search(r"image:\s*(\S+)", text).group(1), self.services["postgres"]["image"])

    # passes-at-base: keeps the compose private-registry image check without naming the production host
    def test_no_compose_file_names_the_private_registry_image(self):
        match = re.search(r"^AUTONOMICS_REGISTRY=(.+)$", read("deploy", "site.env"), re.MULTILINE)
        self.assertIsNotNone(match)
        registry = match.group(1).strip()
        for name in compose_files():
            for service in load_yaml(name)["services"].values():
                self.assertNotIn(registry, service.get("image", ""), name)

    def test_built_services_use_the_skaffold_contexts_and_dockerfiles(self):
        expected = {
            "app": ("src/Autonomics/Dockerfile", "."),
            "migrate-schema": ("Dockerfile", "db"),
            "migrate-blobs": ("Dockerfile", "db"),
        }
        for name, (dockerfile, context) in expected.items():
            build = self.services[name]["build"]
            self.assertEqual((dockerfile, context), (build["dockerfile"], build["context"]), name)

    def test_every_connection_value_carries_the_password_variable(self):
        for name in compose_files():
            for service in load_yaml(name)["services"].values():
                for key, value in environment(service).items():
                    if "Password=" in value or "postgres://" in value:
                        self.assertIn(PASSWORD, value, f"{name} {key}")

    def test_variables_used_equal_the_keys_of_env_example(self):
        used = set()
        for name in compose_files():
            used |= set(VARIABLE.findall(read(name)))
        self.assertEqual(used, set(env_example()))

    def test_secrets_are_empty_and_the_ports_are_filled_in_env_example(self):
        values = env_example()
        for key in EMPTY_KEYS:
            self.assertEqual("", values[key], key)
        self.assertEqual("8080", values["AUTONOMICS_HTTP_PORT"])
        self.assertEqual("5442", values["POSTGRES_HOST_PORT"])

    def test_base_app_is_production_without_mock_urls_or_cluster(self):
        env = environment(self.services["app"])
        self.assertEqual("Production", env["ASPNETCORE_ENVIRONMENT"])
        self.assertEqual([], [key for key in env if key.startswith("Garmin__BaseUrls__")])
        self.assertNotIn("CLUSTER", env)

    def test_app_healthcheck_asks_readyz(self):
        self.assertIn("/autonomics/readyz", " ".join(self.services["app"]["healthcheck"]["test"]))

    def test_depends_on_conditions_are_as_designed(self):
        def conditions(name):
            return {key: value["condition"] for key, value in self.services[name]["depends_on"].items()}

        self.assertEqual({"postgres": "service_healthy"}, conditions("migrate-schema"))
        self.assertEqual({"postgres": "service_healthy"}, conditions("migrate-blobs"))
        self.assertEqual(
            {"migrate-schema": "service_completed_successfully", "migrate-blobs": "service_completed_successfully"},
            conditions("app"),
        )
        self.assertEqual({"app": "service_healthy"}, conditions("scheduler"))

    def test_overlay_runs_development_against_the_mock_and_never_garmin_com(self):
        text = read("docker-compose.mock.yml")
        overlay = yaml.safe_load(text)
        self.assertEqual("autonomics-mock", overlay["name"])
        env = environment(overlay["services"]["app"])
        self.assertEqual("Development", env["ASPNETCORE_ENVIRONMENT"])
        self.assertEqual("dev@example.com", env["Garmin__Email"])
        urls = {key: value for key, value in env.items() if key.startswith("Garmin__BaseUrls__")}
        self.assertEqual({"Sso", "DiAuth", "ConnectApi"}, {key.rsplit("__", 1)[1] for key in urls})
        self.assertEqual({"http://mock-garmin:8080"}, set(urls.values()))
        self.assertNotIn("garmin.com", text)
        self.assertEqual({"condition": "service_started"}, overlay["services"]["app"]["depends_on"]["mock-garmin"])

    def test_overlay_builds_mock_garmin_without_a_published_port(self):
        mock = load_yaml("docker-compose.mock.yml")["services"]["mock-garmin"]
        self.assertEqual("tools/Autonomics.MockGarmin/Dockerfile", mock["build"]["dockerfile"])
        self.assertEqual(".", mock["build"]["context"])
        self.assertNotIn("ports", mock)
        self.assertNotIn("image", mock)
        self.assertNotIn("ports", load_yaml("docker-compose.mock.yml")["services"]["app"])

    def test_git_ignores_env_but_not_env_example(self):
        self.assertTrue(git_ignored(".env"))
        self.assertFalse(git_ignored(".env.example"))


if __name__ == "__main__":
    unittest.main()
