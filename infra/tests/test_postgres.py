"""Acceptance checks through Docker Compose and real PostgreSQL connections."""

from __future__ import annotations

from collections.abc import Mapping
import json
import os
from pathlib import Path
import secrets
import subprocess
import tempfile
from typing import ClassVar, Optional
import unittest
import uuid


ROOT: Path = Path(__file__).resolve().parents[2]
PREFIXES: tuple[str, ...] = ("POSTGRES_", "AUTH_", "CATALOG_", "FILE_", "ConnectionStrings__")
SERVICES: tuple[str, ...] = ("AUTH", "CATALOG", "FILE")


def assert_no_passwords(
    test_case: unittest.TestCase,
    values: Mapping[str, str],
    output: str,
) -> None:
    for name, secret in values.items():
        if name.endswith("PASSWORD"):
            test_case.assertNotIn(secret, output)


class ComposeEnvironment:
    def __init__(self) -> None:
        self.directory: tempfile.TemporaryDirectory[str] = tempfile.TemporaryDirectory(
            prefix="nomnom-acceptance-",
        )
        self.project: str = "nomnom-acceptance-" + uuid.uuid4().hex[:12]
        self.values: dict[str, str] = {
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
        self.environment: dict[str, str] = {
            key: value for key, value in os.environ.items()
            if not key.startswith(PREFIXES) and key != "COMPOSE_FILE"
        }

    def compose(
        self,
        *arguments: str,
        values: Optional[Mapping[str, str]] = None,
        input_text: Optional[str] = None,
        timeout: int = 180,
        compose_file: Path = ROOT / "infra/compose.yaml",
    ) -> subprocess.CompletedProcess[str]:
        env_file = Path(self.directory.name) / "acceptance.env"
        # Compose single quotes preserve dollars; escape embedded quotes.
        env_file.write_text("".join(
            f"{key}='" + value.replace("'", "\\'") + "'\n"
            for key, value in (self.values if values is None else values).items()
        ))
        env_file.chmod(0o600)
        return subprocess.run(
            ["docker", "compose", "--project-name", self.project,
             "--env-file", str(env_file), "-f", str(compose_file),
             *arguments],
            cwd=ROOT, env=self.environment, capture_output=True, text=True,
            timeout=timeout, input=input_text,
        )

    def close(self) -> None:
        self.directory.cleanup()


class ComposeConfigurationTests(unittest.TestCase):
    deployment: ComposeEnvironment

    def setUp(self) -> None:
        self.deployment = ComposeEnvironment()
        self.addCleanup(self.deployment.close)

    def test_compose_describes_private_postgres_with_persistent_storage(self) -> None:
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

    def test_backends_receive_connection_strings_from_compose(self) -> None:
        for service in SERVICES:
            self.deployment.values[f"{service}_DB_PASSWORD"] += ';# = \n'
        override = Path(self.deployment.directory.name) / "probe-images.yaml"
        override.write_text("services:\n" + "".join(
            f"  {name}:\n    image: postgres:18\n    pull_policy: never\n"
            for service in SERVICES
            for name in (service.lower() + "-service", service.lower() + "-migrations")
        ))

        def cleanup() -> None:
            result = self.deployment.compose(
                "-f", str(override), "down", "--volumes", "--remove-orphans",
            )
            self.assertEqual(result.returncode, 0, "Could not remove connection-string probe resources")

        self.addCleanup(cleanup)
        for filename in ("compose.yaml", "compose-dev.yaml"):
            with self.subTest(compose_file=filename):
                result = self.deployment.compose(
                    "config", "--format", "json", compose_file=ROOT / "infra" / filename,
                )
                self.assertEqual(result.returncode, 0, result.stderr)
                config = json.loads(result.stdout)
                self.assertEqual(set(config["services"]), {
                    "postgres", "seq", "nginx",
                    "auth-service", "auth-migrations",
                    "catalog-service", "catalog-migrations",
                    "file-service", "file-migrations",
                })
                for service in SERVICES:
                    key = f"ConnectionStrings__{service.title()}ServiceDbContext"
                    password = self.deployment.values[f"{service}_DB_PASSWORD"]
                    expected = (
                        f"Host=postgres;Database={self.deployment.values[f'{service}_DB_NAME']};"
                        f"Username={self.deployment.values[f'{service}_DB_USER']};Password=\"{password}\""
                    )
                    for name in (service.lower() + "-service", service.lower() + "-migrations"):
                        environment = config["services"][name]["environment"]
                        self.assertIn(key, environment)
                        self.assertNotIn("DATABASE_CONNECTION_STRING_KEY", environment)
                        self.assertFalse(any(
                            setting.startswith(("POSTGRES_", "AUTH_", "CATALOG_", "FILE_", "Database__"))
                            for setting in environment
                        ), name)
                        result = self.deployment.compose(
                            "-f", str(override), "run", "--no-deps", "--rm", "--entrypoint", "printenv", name,
                            key, compose_file=ROOT / "infra" / filename,
                        )
                        self.assertEqual(result.returncode, 0, f"{name}: connection-string probe failed")
                        self.assertTrue(
                            result.stdout.removesuffix("\n") == expected,
                            f"{filename}/{name}: missing or modified connection string",
                        )

    def test_missing_initialization_values_fail_without_disclosing_secrets(self) -> None:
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
                    assert_no_passwords(self, self.deployment.values, result.stdout + result.stderr)


class PostgresAcceptanceTests(unittest.TestCase):
    deployment: ClassVar[ComposeEnvironment]

    @classmethod
    def setUpClass(cls) -> None:
        cls.deployment = ComposeEnvironment()
        cls.addClassCleanup(cls.deployment.close)
        cls.addClassCleanup(cls.cleanup_deployment)
        result = cls.deployment.compose("up", "-d", "--wait", "--wait-timeout", "120", "postgres")
        if result.returncode:
            raise AssertionError("Isolated PostgreSQL startup failed: " + result.stderr)

    @classmethod
    def cleanup_deployment(cls) -> None:
        result = cls.deployment.compose("down", "--volumes", "--remove-orphans")
        if result.returncode:
            raise AssertionError("Could not remove isolated acceptance resources: " + result.stderr)

    def sql(
        self,
        service: str,
        sql: str,
        database: Optional[str] = None,
        password: Optional[str] = None,
    ) -> subprocess.CompletedProcess[str]:
        values = self.deployment.values
        return self.deployment.compose(
            "exec", "-T", "--env",
            "PGPASSWORD=" + (values[f"{service}_DB_PASSWORD"] if password is None else password),
            "postgres", "psql", "-X", "--no-password", "-h", "postgres",
            "-U", values[f"{service}_DB_USER"],
            "-d", database or values[f"{service}_DB_NAME"],
            "-v", "ON_ERROR_STOP=1", "-Atq", input_text=sql,
        )

    def assert_sql(self, service: str, sql: str, expected: str) -> None:
        result = self.sql(service, sql)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(result.stdout.strip(), expected)

    def test_each_role_can_manage_its_schema_but_cannot_enter_other_databases(self) -> None:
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
        assert_no_passwords(self, self.deployment.values, logs.stdout + logs.stderr)

    def test_restart_and_recreation_preserve_data_and_stored_credentials(self) -> None:
        for service in SERVICES:
            self.assert_sql(service, """
                CREATE TABLE public.acceptance_sentinel (message text NOT NULL);
                INSERT INTO public.acceptance_sentinel VALUES ('retained across restarts');
            """, "")

        result = self.deployment.compose("restart", "postgres")
        self.assertEqual(result.returncode, 0, result.stderr)
        result = self.deployment.compose("up", "-d", "--wait", "--wait-timeout", "120", "postgres")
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
            "up", "-d", "--wait", "--wait-timeout", "120", "postgres", values=changed,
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

    def test_initialization_rejects_invalid_settings_without_disclosing_secrets(self) -> None:
        invalid_settings: tuple[tuple[str, str, str], ...] = (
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
                assert_no_passwords(self, self.deployment.values, result.stdout + result.stderr)


if __name__ == "__main__":
    unittest.main()
