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
- For future Desktop builds on macOS, install a C compiler through Xcode Command Line Tools.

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
It enables package version overrides for the future `LibreWPF.Sdk/0.1.0-preview.69` Desktop project.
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

For future GitHub Actions workflows, grant `packages: read` and pass credentials through `NuGetPackageSourceCredentials_github`.
Use `GITHUB_TOKEN` only after granting the NomNom repository read access in each package's Actions settings.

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

## Initial setup

Copy the environment template.

```sh
cp .env.example .env
chmod 600 .env
```

Set four distinct passwords in `.env`: `POSTGRES_PASSWORD`, `AUTH_DB_PASSWORD`, `CATALOG_DB_PASSWORD`, and `FILE_DB_PASSWORD`.
The tracked template intentionally leaves passwords empty.
Git ignores `.env` and other local `.env.*` files, except `.env.example`.

Single-quote passwords containing `$` or `#` to preserve their literal values.
Within single quotes, write `\'` for an embedded quote.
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
| `AUTH_API_HOST`, `AUTH_API_PORT` | AuthService publication settings: `127.0.0.1:5101`. |
| `CATALOG_API_HOST`, `CATALOG_API_PORT` | CatalogService publication settings: `127.0.0.1:5102`. |
| `FILE_API_HOST`, `FILE_API_PORT` | FileService publication settings: `127.0.0.1:5103`. |
| `SEQ_HOST`, `SEQ_PORT` | Shared Seq UI and HTTP ingestion endpoint: `127.0.0.1:5341`. |

All database initialization settings are required and must be nonempty.
Missing settings produce an error naming the setting without printing its value.
The API settings configure host addresses and ports for backend applications.
Application and migration containers receive only their microservice's credentials, mapped to settings such as `Database__User` and `Database__Password`.
The application code does not consume those `Database__*` settings; configure the named connection strings described below.
Administration credentials remain reserved for infrastructure initialization and explicit operator maintenance.

## Backend connection strings

All three PostgreSQL registrations read named connection strings and pass them directly to `NpgsqlDataSourceBuilder`.
They do not construct connection strings from `Database__*` settings or validate individual database fields.
Missing or empty connection strings have no application fallback.

| Service | Environment variable | Compose containers |
| --- | --- | --- |
| AuthService | `ConnectionStrings__AuthServiceDbContext` | `auth`, `auth-migrations` |
| CatalogService | `ConnectionStrings__CatalogServiceDbContext` | `catalog`, `catalog-migrations` |
| FileService | `ConnectionStrings__FileServiceDbContext` | `file`, `file-migrations` |

The checked-in Compose files supply `Database__*` settings but do not pass these connection strings.
Backend startup therefore requires a local Compose override that supplies the connection string to both containers.
Exporting a variable in the host shell alone does not pass it into a container.
Compose configuration validation does not detect this application configuration gap.

For FileService, supply `ConnectionStrings__FileServiceDbContext` through your secret manager or shell environment.
Use `Host=postgres`, the configured `FILE_DB_NAME`, `FILE_DB_USER`, and the database's current password in the connection string.
Use Npgsql connection-string quoting for values containing semicolons or quotation marks.

Create a local override outside the repository:

```sh
cat > /tmp/nomnom-file-connection.yaml <<'YAML'
services:
  file:
    environment:
      ConnectionStrings__FileServiceDbContext: ${ConnectionStrings__FileServiceDbContext:?Supply the FileService connection string}
  file-migrations:
    environment:
      ConnectionStrings__FileServiceDbContext: ${ConnectionStrings__FileServiceDbContext:?Supply the FileService connection string}
YAML
export BACKEND_COMPOSE_OVERRIDE=/tmp/nomnom-file-connection.yaml
: "${ConnectionStrings__FileServiceDbContext:?Supply the FileService connection string}"
export ConnectionStrings__FileServiceDbContext
```

The override references the secret without storing its value in the YAML file.
For AuthService or CatalogService, replace both container names and the connection-string variable with the matching table entries.
Set `BACKEND_COMPOSE_OVERRIDE` to the matching override path.
When enabling multiple backends, include each backend's two containers and connection-string variable in the override.
Include the override with `-f "$BACKEND_COMPOSE_OVERRIDE"` after the base Compose file in each backend command.
The same override works with `infra/compose.yaml` and `infra/compose-dev.yaml`.

For execution outside Docker, supply the named connection string with a host address reachable from the application.
The checked-in Compose files do not publish PostgreSQL to the host.

## Start and inspect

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

Checks cover Compose validation, missing settings, schema operations, role restrictions, all six forbidden connections, and incorrect passwords.
Restart and container recreation checks preserve test-owned sentinel data and stored credentials despite changed environment settings.
Sentinel tables exist only inside acceptance volumes.
The suite checks PostgreSQL infrastructure.
When application projects exist, verify shared .NET settings by building their solutions.

If execution is interrupted, inspect the remaining resources with the `nomnom-acceptance-` prefix.
Remove only the interrupted test project's resources after confirming its project name.
Do not treat unexecuted checks as successful.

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
