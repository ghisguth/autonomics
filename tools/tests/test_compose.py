"""Read-only checks on the docker compose stack: it repeats the k3s manifests' schedule, migrations and image and keeps
the secrets in .env. It runs no docker."""
import glob
import os
import re
import subprocess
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

    def test_no_compose_file_names_an_omen_image(self):
        for name in compose_files():
            for service in load_yaml(name)["services"].values():
                self.assertNotIn("prodserver.", service.get("image", ""), name)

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
