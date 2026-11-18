"""Compile an ephemeral library using the repository's public build contract."""

from pathlib import Path
import subprocess
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]


class ToolchainAcceptanceTests(unittest.TestCase):
    def test_dotnet_10_builds_with_central_versions_and_package_overrides(self):
        sdk = subprocess.run(
            ["dotnet", "--version"], cwd=ROOT, capture_output=True, text=True, timeout=30,
        )
        self.assertEqual(sdk.returncode, 0, sdk.stderr)
        self.assertTrue(sdk.stdout.startswith("10.0."), sdk.stdout)
        with tempfile.TemporaryDirectory(prefix=".acceptance-dotnet-", dir=ROOT) as directory:
            project = Path(directory)
            (project / "ToolchainProbe.csproj").write_text('''<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <PackageReference Include="Microsoft.EntityFrameworkCore" />
    <PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" />
    <PackageReference Include="Microsoft.Extensions.DependencyInjection.Abstractions" VersionOverride="10.0.0" />
  </ItemGroup>
</Project>
''')
            (project / "Probe.cs").write_text('''public static class Probe
{
    public static string Framework => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
    public static List<string?> Values => [null];
}
''')
            result = subprocess.run(
                ["dotnet", "build", "--nologo"], cwd=project,
                capture_output=True, text=True, timeout=180,
            )
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            self.assertIn("0 Warning(s)", result.stdout)


if __name__ == "__main__":
    unittest.main()
