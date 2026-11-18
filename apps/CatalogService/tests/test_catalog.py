"""Real Compose lifecycle and public health acceptance."""
import sys
from pathlib import Path
import json
import unittest
import urllib.request
import urllib.error

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "infra/tests"))
from test_postgres import ComposeEnvironment, assert_no_passwords


class CatalogAcceptance(unittest.TestCase):
    def test_catalog_lifecycle(self):
        deployment = ComposeEnvironment()
        self.addCleanup(deployment.close)
        self.addCleanup(lambda: deployment.compose("down", "--volumes", "--remove-orphans"))
        deployment.values["CATALOG_API_PORT"] = "0"
        result = deployment.compose("up", "-d", "--build", "--wait", "--wait-timeout", "120", "catalog")
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        port = deployment.compose("port", "catalog", "8080").stdout.strip().rsplit(":", 1)[1]

        def status(endpoint):
            try:
                with urllib.request.urlopen("http://127.0.0.1:" + port + "/health/" + endpoint, timeout=5) as response:
                    return response.status
            except urllib.error.HTTPError as error:
                return error.code

        self.assertEqual(status("live"), 200)
        self.assertEqual(status("ready"), 200)
        history = 'SELECT count(*) FROM "__EFMigrationsHistory";'
        def sql(statement):
            result = deployment.compose("exec", "-T", "--env",
                "PGPASSWORD=" + deployment.values["CATALOG_DB_PASSWORD"],
                "postgres", "psql", "-X", "-h", "postgres", "-U",
                deployment.values["CATALOG_DB_USER"], "-d",
                deployment.values["CATALOG_DB_NAME"], "-Atq", "-c", statement)
            self.assertEqual(result.returncode, 0, result.stderr)
            return result.stdout.strip()
        self.assertEqual(sql(history), "1")
        self.assertEqual(sql("SELECT count(*) FROM information_schema.tables WHERE table_schema='public';"), "1")
        result = deployment.compose("run", "--rm", "catalog-migrate")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(sql(history), "1")
        ids = deployment.compose("ps", "-aq", "catalog", "catalog-migrate").stdout.split()
        import subprocess
        containers = json.loads(subprocess.check_output(["docker", "inspect", *ids], text=True))
        app = next(c for c in containers if c["Config"]["Labels"]["com.docker.compose.service"] == "catalog")
        migration = next(c for c in containers if c["Config"]["Labels"]["com.docker.compose.service"] == "catalog-migrate")
        self.assertEqual(migration["State"]["ExitCode"], 0)
        self.assertLess(migration["State"]["FinishedAt"], app["State"]["StartedAt"])
        deployment.compose("stop", "postgres")
        self.assertEqual(status("live"), 200)
        self.assertEqual(status("ready"), 503)
        result = deployment.compose("up", "-d", "--wait", "postgres")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(status("ready"), 200)
        self.assertEqual(sql(history), "1")
        logs = deployment.compose("logs", "catalog", "catalog-migrate")
        assert_no_passwords(self, deployment.values, logs.stdout + logs.stderr)

        for service in ("catalog", "catalog-migrate"):
            for setting in ("Host", "Name", "User", "Password"):
                result = deployment.compose("run", "--rm", "--no-deps", "--env",
                    "Database__" + setting + "=", service)
                self.assertNotEqual(result.returncode, 0)
                self.assertIn("Database:" + setting, result.stdout + result.stderr)
                assert_no_passwords(self, deployment.values, result.stdout + result.stderr)
        deployment.compose("rm", "--stop", "--force", "catalog", "catalog-migrate")
        incorrect = deployment.values.copy()
        incorrect["CATALOG_DB_PASSWORD"] = "deliberately-incorrect"
        result = deployment.compose("up", "-d", "--wait", "catalog", values=incorrect)
        self.assertNotEqual(result.returncode, 0)
        running = deployment.compose("ps", "--status", "running", "--services").stdout.split()
        self.assertNotIn("catalog", running)
