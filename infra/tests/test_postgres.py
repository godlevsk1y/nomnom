"""Acceptance checks through Docker Compose and real PostgreSQL connections."""

import json
import os
from pathlib import Path
import secrets
import subprocess
import tempfile
import unittest
import uuid


ROOT = Path(__file__).resolve().parents[2]
PREFIXES = ("POSTGRES_", "AUTH_", "CATALOG_", "FILE_")
SERVICES = ("AUTH", "CATALOG", "FILE")


class ComposeEnvironment:
    def __init__(self):
        self.directory = tempfile.TemporaryDirectory(prefix="nomnom-acceptance-")
        self.project = "nomnom-acceptance-" + uuid.uuid4().hex[:12]
        self.values = {
            "POSTGRES_USER": "acceptance_admin",
            "POSTGRES_DB": "postgres",
            "POSTGRES_PASSWORD": secrets.token_hex(24),
        }
        for service in SERVICES:
            self.values.update({
                f"{service}_DB_NAME": service.lower() + "_acceptance",
                f"{service}_DB_USER": service.lower() + "_login",
                f"{service}_DB_PASSWORD": secrets.token_hex(24) + "'\\$",
            })
        self.environment = {
            key: value for key, value in os.environ.items()
            if not key.startswith(PREFIXES) and key != "COMPOSE_FILE"
        }

    def compose(self, *arguments, values=None, input_text=None):
        env_file = Path(self.directory.name) / "acceptance.env"
        # Compose single quotes preserve dollars; escape embedded quotes.
        env_file.write_text("".join(
            f"{key}='" + value.replace("'", "\\'") + "'\n"
            for key, value in (self.values if values is None else values).items()
        ))
        env_file.chmod(0o600)
        return subprocess.run(
            ["docker", "compose", "--project-name", self.project,
             "--env-file", str(env_file), "-f", str(ROOT / "infra/compose.yaml"),
             *arguments],
            cwd=ROOT, env=self.environment, capture_output=True, text=True,
            timeout=180, input=input_text,
        )

    def close(self):
        self.directory.cleanup()


class ComposeConfigurationTests(unittest.TestCase):
    def setUp(self):
        self.deployment = ComposeEnvironment()
        self.addCleanup(self.deployment.close)

    def test_compose_describes_private_postgres_with_persistent_storage(self):
        result = self.deployment.compose("config", "--format", "json")
        self.assertEqual(result.returncode, 0, result.stderr)
        config = json.loads(result.stdout)
        postgres = config["services"]["postgres"]
        self.assertEqual(postgres["image"], "postgres:18")
        self.assertFalse(postgres.get("ports"))
        self.assertTrue(any(
            volume["type"] == "volume"
            and volume["target"] == "/var/lib/postgresql"
            for volume in postgres["volumes"]
        ))
        self.assertEqual(postgres["healthcheck"]["interval"], "10s")
        self.assertEqual(postgres["healthcheck"]["timeout"], "5s")
        self.assertEqual(postgres["healthcheck"]["retries"], 3)
        self.assertEqual(postgres["healthcheck"]["start_period"], "30s")
        self.assertIn("pg_isready", " ".join(postgres["healthcheck"]["test"]))

    def test_missing_initialization_values_fail_without_disclosing_secrets(self):
        for key in self.deployment.values:
            for missing in (True, False):
                with self.subTest(key=key, missing=missing):
                    values = self.deployment.values.copy()
                    if missing:
                        del values[key]
                    else:
                        values[key] = ""
                    result = self.deployment.compose("config", "--quiet", values=values)
                    self.assertNotEqual(result.returncode, 0)
                    self.assertIn(key, result.stderr)
                    for name, secret in self.deployment.values.items():
                        if name.endswith("PASSWORD"):
                            self.assertNotIn(secret, result.stdout + result.stderr)


class PostgresAcceptanceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.deployment = ComposeEnvironment()
        cls.addClassCleanup(cls.deployment.close)
        cls.addClassCleanup(cls.cleanup_deployment)
        result = cls.deployment.compose("up", "-d", "--wait", "--wait-timeout", "120")
        if result.returncode:
            raise AssertionError("Isolated PostgreSQL startup failed: " + result.stderr)

    @classmethod
    def cleanup_deployment(cls):
        result = cls.deployment.compose("down", "--volumes", "--remove-orphans")
        if result.returncode:
            raise AssertionError("Could not remove isolated acceptance resources: " + result.stderr)

    def sql(self, service, sql, database=None, password=None):
        values = self.deployment.values
        return self.deployment.compose(
            "exec", "-T", "--env",
            "PGPASSWORD=" + (values[f"{service}_DB_PASSWORD"] if password is None else password),
            "postgres", "psql", "-X", "--no-password", "-h", "postgres",
            "-U", values[f"{service}_DB_USER"],
            "-d", database or values[f"{service}_DB_NAME"],
            "-v", "ON_ERROR_STOP=1", "-Atq", input_text=sql,
        )

    def assert_sql(self, service, sql, expected):
        result = self.sql(service, sql)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(result.stdout.strip(), expected)

    def test_each_role_can_manage_its_schema_but_cannot_enter_other_databases(self):
        for service in SERVICES:
            with self.subTest(service=service):
                self.assert_sql(service, "SELECT current_user;", self.deployment.values[f"{service}_DB_USER"])
                self.assert_sql(service, """
                    SELECT rolsuper, rolcreaterole, rolcreatedb, rolreplication, rolbypassrls
                    FROM pg_roles WHERE rolname = current_user;
                """, "f|f|f|f|f")
                for statement in (
                    "CREATE ROLE forbidden_role;",
                    "CREATE DATABASE forbidden_database;",
                ):
                    denied = self.sql(service, statement)
                    self.assertNotEqual(denied.returncode, 0)
                    self.assertIn("permission denied", denied.stderr)
                self.assert_sql(service, """
                    SELECT count(*) FROM information_schema.tables
                    WHERE table_schema NOT IN ('pg_catalog', 'information_schema');
                """, "0")
                self.assert_sql(service, """
                    BEGIN;
                    CREATE SCHEMA acceptance_schema;
                    CREATE TABLE acceptance_schema.example (id integer PRIMARY KEY);
                    ALTER TABLE acceptance_schema.example ADD COLUMN label text;
                    INSERT INTO acceptance_schema.example VALUES (1, 'before');
                    UPDATE acceptance_schema.example SET label = 'after';
                    SELECT label FROM acceptance_schema.example;
                    DELETE FROM acceptance_schema.example;
                    DROP SCHEMA acceptance_schema CASCADE;
                    CREATE TABLE public.acceptance_example (id integer);
                    DROP TABLE public.acceptance_example;
                    ROLLBACK;
                """, "after")
                wrong_password = self.sql(service, "SELECT 1;", password="deliberately-incorrect")
                self.assertNotEqual(wrong_password.returncode, 0)
                self.assertIn("password authentication failed", wrong_password.stderr)
                for other in SERVICES:
                    if other == service:
                        continue
                    result = self.sql(service, "SELECT 1;", self.deployment.values[f"{other}_DB_NAME"])
                    self.assertNotEqual(result.returncode, 0)
                    self.assertIn("permission denied for database", result.stderr)
        logs = self.deployment.compose("logs", "postgres")
        self.assertEqual(logs.returncode, 0, logs.stderr)
        for name, secret in self.deployment.values.items():
            if name.endswith("PASSWORD"):
                self.assertNotIn(secret, logs.stdout + logs.stderr)

    def test_restart_and_recreation_preserve_data_and_stored_credentials(self):
        for service in SERVICES:
            self.assert_sql(service, """
                CREATE TABLE public.acceptance_sentinel (message text NOT NULL);
                INSERT INTO public.acceptance_sentinel VALUES ('retained across restarts');
            """, "")

        result = self.deployment.compose("restart", "postgres")
        self.assertEqual(result.returncode, 0, result.stderr)
        result = self.deployment.compose("up", "-d", "--wait", "--wait-timeout", "120")
        self.assertEqual(result.returncode, 0, result.stderr)
        for service in SERVICES:
            self.assert_sql(service, "SELECT message FROM public.acceptance_sentinel;", "retained across restarts")

        result = self.deployment.compose("down")
        self.assertEqual(result.returncode, 0, result.stderr)
        changed = self.deployment.values.copy()
        for key in changed:
            if key.endswith("PASSWORD"):
                changed[key] = secrets.token_hex(24)
        for service in SERVICES:
            changed[f"{service}_DB_NAME"] += "_changed"
            changed[f"{service}_DB_USER"] += "_changed"
        result = self.deployment.compose(
            "up", "-d", "--wait", "--wait-timeout", "120", values=changed,
        )
        self.assertEqual(result.returncode, 0, result.stderr)
        for service in SERVICES:
            with self.subTest(service=service):
                self.assert_sql(service, "SELECT message FROM public.acceptance_sentinel;", "retained across restarts")
                result = self.sql(service, "SELECT 1;", password=changed[f"{service}_DB_PASSWORD"])
                self.assertNotEqual(result.returncode, 0)
                self.assertIn("password authentication failed", result.stderr)
                result = self.sql(service, "SELECT 1;", database=changed[f"{service}_DB_NAME"])
                self.assertNotEqual(result.returncode, 0)
                self.assertIn("does not exist", result.stderr)
                self.assert_sql(service, "DROP TABLE public.acceptance_sentinel;", "")

    def test_initialization_rejects_invalid_settings_without_disclosing_secrets(self):
        invalid_settings = (
            ("AUTH_DB_PASSWORD", "", "AUTH_DB_PASSWORD"),
            ("CATALOG_DB_NAME", "", "CATALOG_DB_NAME"),
            ("FILE_DB_USER", "invalid'role", "FILE_DB_USER"),
            ("CATALOG_DB_USER", self.deployment.values["AUTH_DB_USER"], "CATALOG_DB_USER"),
            ("FILE_DB_NAME", self.deployment.values["AUTH_DB_NAME"], "FILE_DB_NAME"),
            ("AUTH_DB_USER", self.deployment.values["POSTGRES_USER"], "AUTH_DB_USER"),
            ("AUTH_DB_NAME", self.deployment.values["POSTGRES_DB"], "AUTH_DB_NAME"),
        )
        for key, value, expected in invalid_settings:
            with self.subTest(key=key, expected=expected):
                result = self.deployment.compose(
                    "run", "--rm", "--no-deps", "--entrypoint", "bash",
                    "--env", f"{key}={value}", "postgres",
                    "/docker-entrypoint-initdb.d/10-service-databases.sh",
                )
                self.assertNotEqual(result.returncode, 0)
                self.assertIn(expected, result.stderr)
                for name, secret in self.deployment.values.items():
                    if name.endswith("PASSWORD"):
                        self.assertNotIn(secret, result.stdout + result.stderr)


if __name__ == "__main__":
    unittest.main()
