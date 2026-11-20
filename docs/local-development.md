# Local development

The local environment provides shared .NET settings, PostgreSQL initialization, and a shared Seq service.
Infrastructure scripts prepare databases and roles; EF Core migrations manage application schemas.
The [AuthService instructions](../apps/AuthService/README.md) and [CatalogService instructions](../apps/CatalogService/README.md) cover startup, logging, and health checks.
The [FileService instructions](../apps/FileService/README.md) cover equivalent startup for Photos through the `file` profile.
All three services currently have empty DbContexts without migration classes, as requested by the owner.

## Prerequisites

- Install a stable .NET 10 SDK.
- Install Docker Engine with Docker Compose v2 or later, or Docker Desktop.
- Start the Docker daemon.
- Install Python 3.9 or later to run acceptance checks.
- For Desktop builds on macOS, install a C compiler through Xcode Command Line Tools.

Run all commands from the repository root.

```sh
dotnet --version
docker version
docker compose version
python3 --version
```

`global.json` selects stable .NET 10 SDKs, starting at 10.0.100 and allowing newer 10.0 feature bands.
`Directory.Build.props` supplies `net10.0`, nullable reference types, implicit usings, and warnings as errors.
Application projects can override these defaults, including Desktop's `net10.0-windows` target.
`Directory.Packages.props` centralizes EF Core and PostgreSQL provider versions.
It enables package version overrides for the `LibreWPF.Sdk/0.1.0-preview.69` Desktop project.
SDK-injected versions remain controlled by that SDK pin.

## NuGet packages

The root `NuGet.Config` applies to all applications beneath this repository.
It defines nuget.org and the `godlevsk1y` GitHub Packages feed.
Package source mapping sends `Godleback.Shared.*` exclusively to GitHub Packages and other packages to nuget.org.
The shared libraries currently include `Godleback.Shared.Core`, `Godleback.Shared.Framework`, and `Godleback.Shared.Kernel`.
Their source repository is [godleback-shared](https://github.com/godlevsk1y/godleback-shared).

Create a GitHub personal access token (classic) with `read:packages`.
The token's account must have read access to the required packages.
GitHub requires authentication even for public NuGet packages.
Fine-grained tokens do not support this registry.

In Bash or Zsh, enter the token at the hidden prompt.
Replace `godlevsk1y` with your GitHub username if you use another account.

```sh
printf 'GitHub Packages token: '
read -r -s GITHUB_PACKAGES_TOKEN
printf '\n'
export NuGetPackageSourceCredentials_github="Username=godlevsk1y;Password=${GITHUB_PACKAGES_TOKEN};ValidAuthenticationTypes=Basic"
unset GITHUB_PACKAGES_TOKEN
```

NuGet reads `NuGetPackageSourceCredentials_github` because its suffix matches the source key `github`.
The token stays in the current shell's environment and its child processes.
Repeat this setup in each new shell, or inject the variable through your secret manager.
Launch your IDE from that shell if it needs the same credentials.
The Compose `.env` file does not configure NuGet credentials.
Keep tokens out of tracked files and shell command history.

Inspect the configured sources.

```sh
dotnet nuget list source
```

When application solutions exist, restore the required solution with `dotnet restore apps/<Application>/<Application>.slnx`.
Keep shared-library versions in `Directory.Packages.props` when adding package references.
If shared-library restore returns HTTP 401 or 403, check the token's expiration, `read:packages` scope, and package access.

GitHub Actions uses `GITHUB_TOKEN` through `NuGetPackageSourceCredentials_github` with `packages: read`.
The [CI prerequisites](#continuous-integration) describe the required package access.

## Continuous integration

[The CI workflow](../.github/workflows/ci.yml) runs on pull requests targeting `main`, including updates, and pushes to `main`.
It has no path filters.
Two independent jobs run on GitHub-hosted Linux runners:

| Job | Checks |
| --- | --- |
| Backend build and tests | Restore, Release build, and Release tests for AuthService, CatalogService, and FileService, processed sequentially. |
| PostgreSQL acceptance tests | Only `infra/tests/test_postgres.py`, using Python 3.13, Docker, and Docker Compose. |

The backend job installs the SDK selected by `global.json`, including its stable SDK and roll-forward policy.
It preserves `NuGet.Config` package source mapping and the shared warnings-as-errors setting.
Builds use `--no-restore`; tests use `--no-build --no-restore` against the Release output.
Each command failure fails its job, and either failed job fails the workflow.

### Package access prerequisites

Before expecting backend restore to succeed, grant `godlevsk1y/nomnom` Actions read access to each required `Godleback.Shared.*` package.
For each package on GitHub, open **Package settings**, then **Manage Actions access**.
Add `nomnom` with the **Read** role.
Required packages currently include `Godleback.Shared.Framework`, `Godleback.Shared.Core`, and `Godleback.Shared.Kernel`, including transitive dependencies.
See [GitHub's package access instructions](https://docs.github.com/en/packages/learn-github-packages/configuring-a-packages-access-control-and-visibility#ensuring-workflow-access).

The backend job grants `contents: read` for checkout and `packages: read` for restore.
It passes `GITHUB_TOKEN` through the existing NuGet credential environment variable without writing credentials to tracked configuration.
CI does not use a developer's token or local package cache.
If restore returns HTTP 401 or 403, verify package Actions access and workflow permissions.

### Test scope and limitations

The backend solutions currently contain no .NET test projects.
Successful `dotnet test` commands therefore do not verify application behavior.
Test projects added later must be included in their service's solution to run in this job.

The PostgreSQL job pulls `postgres:18` before running the suite because connection-string probes disable image pulls.
The suite generates credentials and temporary settings, uses unique Compose projects, and removes its containers, networks, and volumes.
It does not need a developer's `.env` file.
These checks cover PostgreSQL infrastructure and backend connection-string interpolation; they do not verify backend startup or HTTP endpoints.

Desktop CI remains deferred.
The workflow does not deploy applications or publish packages.
Verify the push-to-`main` trigger after the owner manually merges an approved PR.

## Repository conventions

| Path | Convention |
| --- | --- |
| `apps/` | Sibling applications: AuthService, CatalogService, FileService, and Desktop. |
| `apps/<Application>/<Application>.slnx` | One separate solution per application. |
| `apps/<Application>/src/` | Production projects with PascalCase names. |
| `apps/<Application>/tests/` | Application test projects. |
| `infra/` | Compose configuration and database initialization. |
| `infra/tests/` | Executable PostgreSQL infrastructure acceptance checks. |
| `docs/` | Requirements, architecture decisions, and developer instructions. |

The [foundation conventions](development-foundation.md) define the five backend projects and their permitted references.
AuthService retains Accounts responsibilities; FileService retains Photos responsibilities.
Desktop runs separately from Compose and follows MVVM.
See [standalone Desktop startup](../apps/Desktop/README.md) for prerequisites, build commands, and macOS and Windows launch instructions.
Desktop requires none of the backend setup below.

## Initial setup

Copy the environment template.

```sh
cp .env.example .env
chmod 600 .env
```

Set four distinct passwords in `.env`: `POSTGRES_PASSWORD`, `AUTH_DB_PASSWORD`, `CATALOG_DB_PASSWORD`, and `FILE_DB_PASSWORD`.
Compose interpolates backend connection strings directly from the database settings below.
The tracked template intentionally leaves passwords empty.
Git ignores `.env` and other local `.env.*` files, except `.env.example`.

Single-quote passwords containing `$` or `#` to preserve their literal values.
Within single quotes, write `\'` for an embedded quote.
Service database passwords must not contain double quotes because Compose does not escape connection-string values.
Do not source `.env` as a shell script.
Compose explicitly passes initialization settings to PostgreSQL; the environment file alone does not populate containers.
Exported shell settings override matching `.env` settings.

Database names and role names must contain 1–63 lowercase ASCII letters, digits, or underscores.
The first character must be a letter or underscore; names cannot start with `pg_`.
Microservice database names must differ from each other, `POSTGRES_DB`, `postgres`, `template0`, and `template1`.
Microservice roles must differ from each other and `POSTGRES_USER`.
Keep `POSTGRES_DB=postgres` unless a separate administration database is required.

## Environment contract

| Settings | Purpose and defaults |
| --- | --- |
| `POSTGRES_USER`, `POSTGRES_DB`, `POSTGRES_PASSWORD` | Initialization administrator, administration database, and administrator password. |
| `AUTH_DB_NAME`, `AUTH_DB_USER`, `AUTH_DB_PASSWORD` | AuthService database and its login credentials. |
| `CATALOG_DB_NAME`, `CATALOG_DB_USER`, `CATALOG_DB_PASSWORD` | CatalogService database and its login credentials. |
| `FILE_DB_NAME`, `FILE_DB_USER`, `FILE_DB_PASSWORD` | FileService database and its login credentials. |
| `POSTGRES_HOST`, `POSTGRES_PORT` | Development PostgreSQL publication settings: `127.0.0.1:5432`. |
| `AUTH_API_HOST`, `AUTH_API_PORT` | AuthService publication settings: `127.0.0.1:5101`. |
| `CATALOG_API_HOST`, `CATALOG_API_PORT` | CatalogService publication settings: `127.0.0.1:5102`. |
| `FILE_API_HOST`, `FILE_API_PORT` | FileService publication settings: `127.0.0.1:5103`. |
| `SEQ_HOST`, `SEQ_PORT` | Shared Seq UI and HTTP ingestion endpoint: `127.0.0.1:5341`. |

All database initialization settings are required and must be nonempty.
Missing settings produce an error naming the setting without printing its value.
The PostgreSQL and API publication settings apply only to `infra/compose-dev.yaml`.
Seq publication settings apply to both Compose files.
Application and migration containers receive only their microservice's database settings.
Compose passes the assembled connection string directly through the named `ConnectionStrings__*` environment variable.
PostgreSQL receives the initialization settings for all three databases.

Administration credentials remain reserved for infrastructure initialization and explicit operator maintenance.

## Backend connection strings

Compose assembles each backend connection string from its `*_DB_NAME`, `*_DB_USER`, and `*_DB_PASSWORD` settings.
The database host is `postgres` inside the Compose network.
The same settings initialize PostgreSQL and configure the corresponding application and migration container.
No complete connection string or local Compose override is required.

| Service | Settings in `.env` | Generated runtime variable | Compose containers |
| --- | --- | --- | --- |
| AuthService | `AUTH_DB_NAME`, `AUTH_DB_USER`, `AUTH_DB_PASSWORD` | `ConnectionStrings__AuthServiceDbContext` | `auth`, `auth-migrations` |
| CatalogService | `CATALOG_DB_NAME`, `CATALOG_DB_USER`, `CATALOG_DB_PASSWORD` | `ConnectionStrings__CatalogServiceDbContext` | `catalog`, `catalog-migrations` |
| FileService | `FILE_DB_NAME`, `FILE_DB_USER`, `FILE_DB_PASSWORD` | `ConnectionStrings__FileServiceDbContext` | `file`, `file-migrations` |

Both Compose files interpolate each connection string directly in the service environment.
The password is enclosed in double quotes for Npgsql.
This preserves semicolons, dollar signs, backslashes, whitespace, and newlines; service passwords must not contain double quotes.
The application and migration containers use their Dockerfile entrypoints without a shell wrapper.
Compose validates all required settings even when their backend profiles are disabled.

All three PostgreSQL registrations read the generated named connection strings through `NpgsqlDataSourceBuilder`.
The application code reads the complete connection string; Compose supplies it directly.
For standalone execution, missing or empty connection strings have no application fallback.

Changing `*_DB_PASSWORD` changes the connection string on the next container creation but does not rotate an existing PostgreSQL password.
Follow the password-change procedure below before recreating application containers.

For execution outside Docker, supply the named connection string with a host address reachable from the application.
The development configuration publishes PostgreSQL at `127.0.0.1:5432` by default.
`POSTGRES_HOST` and `POSTGRES_PORT` override this address and port.

## Start and inspect

`infra/compose-dev.yaml` runs ASP.NET Core services with both `ASPNETCORE_ENVIRONMENT` and `DOTNET_ENVIRONMENT` set to `Development`.
It publishes PostgreSQL, the selected APIs, and Seq to the host.
Default host endpoints are `127.0.0.1:5432` for PostgreSQL, ports `5101`–`5103` for APIs, and port `5341` for Seq.

Start all three services and their dependencies for development:

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml --profile auth --profile catalog --profile file up -d --build --wait --wait-timeout 180
```

Complete the [NuGet credentials setup](#nuget-packages) before building service images.
Select one profile to start only that service and its dependencies.
Without a profile or explicit service selection, either configuration starts PostgreSQL only.

`infra/compose.yaml` runs ASP.NET Core services in `Production` and publishes only Seq.
APIs and PostgreSQL remain reachable inside the Compose network; a reverse proxy is not configured yet.
Both files are standalone configurations; select one with `-f`.
The commands below use `infra/compose.yaml` for the private PostgreSQL workflow.

Validate configuration without printing resolved secrets.

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml config --quiet
```

Start PostgreSQL and wait for its health check.

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml up -d --wait --wait-timeout 120
```

Inspect status and initialization logs.

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml ps
docker compose -p nomnom --env-file .env -f infra/compose.yaml logs postgres
```

Compose starts one `postgres:18` container without publishing a host port.
Containers on its Compose network can reach PostgreSQL at `postgres:5432`.
The named volume `nomnom_postgres_data` mounts at `/var/lib/postgresql`, matching the PostgreSQL 18 image layout.
PostgreSQL requires SCRAM password authentication for TCP connections, including loopback connections.
The health check uses `pg_isready`, a 10-second interval, a 5-second timeout, three failures, and a 30-second startup grace.
This check reports server availability; it does not validate microservice credentials or restart an unhealthy container.

For an empty volume, the official image creates the administration database and runs `infra/postgres/init/10-service-databases.sh`.
The script validates names, creates three login roles, and creates one database owned by each role.
Each database revokes all database privileges from `PUBLIC`, which means all PostgreSQL roles.
Only its owner and the administrator can connect initially.
The owner controls schema creation, including the default `public` schema through PostgreSQL's `pg_database_owner` role.
Microservice roles have no superuser, role-creation, database-creation, replication, or row-security-bypass privileges.
Each role serves both its application and its migration container when their connection strings use that role.

## Shared logging

AuthService, CatalogService, and FileService must send logs to one shared Seq instance.
Each service sets `ServiceName` to its application name so developers can filter logs in Seq.
Containers use `http://seq:80`; the host uses `http://127.0.0.1:5341` by default.
`SEQ_HOST` and `SEQ_PORT` override the published host address and port.
Seq uses no authentication in this local environment and binds to loopback by default.

Start Seq separately, or start AuthService, CatalogService, or FileService with its dependencies.

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml up -d seq
curl --fail http://127.0.0.1:5341/health
```

Open `http://127.0.0.1:5341` to view logs.
When using a custom `SEQ_PORT`, substitute that port in host URLs.
The `auth`, `catalog`, and `file` profiles share this Seq instance.
Without a backend profile or explicit service selection, Compose starts PostgreSQL only.

## Stop and preserve data

Stop containers while retaining the volume.

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml stop
```

Alternatively, remove containers and the network while retaining the volume.

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml down
```

Run the startup command again to reuse the stored databases, roles, passwords, and data.
Editing `.env` does not rotate stored PostgreSQL passwords or rerun initialization.
Changing database names or role names also does not provision replacements in an existing volume.

Only when intentionally discarding this development environment, remove its data volume.

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml down --volumes
```

This command permanently removes the development databases.
If first initialization fails, PostgreSQL may leave a partially initialized volume.
Correct the settings before removing that disposable volume and repeating initial setup.
For a volume containing needed data, repair it explicitly instead of deleting it.

## Change an existing password

Open an interactive administration session through the container's local socket.

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml exec postgres \
  sh -c 'exec psql -X --username "$POSTGRES_USER" --dbname "$POSTGRES_DB"'
```

For the default AuthService role, enter this psql command.

```text
\password nomnom_auth
```

If `AUTH_DB_USER` differs, substitute that role name.
Enter the new password twice at the hidden prompts.
Use the same procedure for `nomnom_catalog`, `nomnom_file`, or the administrator `nomnom_admin` as required.
Exit psql with `\q`.
Update the matching password in `.env` after the database change.
When application containers exist, recreate affected containers so they receive the new password.
Do not pass passwords in SQL command arguments or print resolved Compose configuration when sharing diagnostics.

## Acceptance checks

Run one test file during development.

```sh
python3 -m unittest discover -s infra/tests -p test_postgres.py -v
```

Run the complete available suite.

```sh
python3 -m unittest discover -s infra/tests -v
```

The checks use unique Compose projects, temporary environment files, random credentials, and isolated volumes.
They remove their own containers, networks, volumes, and temporary files after execution.
They do not use the developer's `.env` or `nomnom_postgres_data` volume.

Checks cover both Compose files' backend connection strings, Compose validation, missing settings, schema operations, role restrictions, forbidden connections, and incorrect passwords.
Restart and container recreation checks preserve test-owned sentinel data and stored credentials despite changed environment settings.
Sentinel tables exist only inside acceptance volumes.
The suite checks PostgreSQL infrastructure and connection-string interpolation in all six backend containers through both Compose files.
It does not exercise backend startup or HTTP endpoints.
When application projects exist, verify shared .NET settings by building their solutions.

If execution is interrupted, inspect the remaining resources with the `nomnom-acceptance-` prefix.
Remove only the interrupted test project's resources after confirming its project name.
Do not treat unexecuted checks as successful.

## Planned continuous integration

These decisions describe the agreed CI scope; the GitHub Actions workflow is not implemented yet.
One workflow will run for pull requests targeting `main` and pushes to `main`.

The workflow will contain two independent jobs on GitHub-hosted Linux runners.

| Job | Checks |
| --- | --- |
| Backend | Restore, build in `Release`, and run .NET tests for AuthService, CatalogService, and FileService, processing their solutions sequentially. |
| PostgreSQL | Run only `python3 -m unittest discover -s infra/tests -p test_postgres.py -v`. |

The backend job will use `GITHUB_TOKEN` with `packages: read` for the GitHub Packages feed.
Each required package must grant Actions read access to the NomNom repository, as described under [NuGet packages](#nuget-packages).

Application test projects do not exist yet; their absence is acceptable during initial setup.
A successful .NET test command without test projects does not verify application behavior.

Desktop CI remains open for a separate discussion.

## References

- [Official PostgreSQL image: initialization and volume layout](https://hub.docker.com/_/postgres)
- [PostgreSQL database privileges](https://www.postgresql.org/docs/18/ddl-priv.html)
- [PostgreSQL schema ownership](https://www.postgresql.org/docs/18/ddl-schemas.html)
- [Compose environment syntax and precedence](https://docs.docker.com/compose/how-tos/environment-variables/variable-interpolation/)
- [.NET SDK selection](https://learn.microsoft.com/en-us/dotnet/core/tools/global-json)
- [NuGet central package management and overrides](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management)
- [GitHub Packages NuGet registry and authentication](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry)
- [NuGet package source mapping](https://learn.microsoft.com/en-us/nuget/consume-packages/package-source-mapping)
- [NuGet credentials through environment variables](https://learn.microsoft.com/en-us/nuget/consume-packages/consuming-packages-authenticated-feeds#credentials-in-environment-variables)
