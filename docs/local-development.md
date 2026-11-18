# Local development

This foundation implements [issue #31](https://github.com/godlevsk1y/nomnom/issues/31), part of [specification #29](https://github.com/godlevsk1y/nomnom/issues/29).
It provides shared .NET settings and PostgreSQL initialization before application projects exist.
It creates no product tables or EF Core migrations.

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

## Repository conventions

| Path | Convention |
| --- | --- |
| `apps/` | Sibling applications: AuthService, CatalogService, FileService, and Desktop. |
| `apps/<Application>/<Application>.slnx` | One separate solution per application. |
| `apps/<Application>/src/` | Production projects with PascalCase names. |
| `apps/<Application>/tests/` | Application test projects. |
| `infra/` | Compose configuration and database initialization. |
| `infra/tests/` | Executable infrastructure and shared-toolchain acceptance checks. |
| `docs/` | Requirements, architecture decisions, and developer instructions. |

The [foundation conventions](development-foundation.md) define the five backend projects and their permitted references.
AuthService retains Accounts responsibilities; FileService retains Photos responsibilities.
Desktop runs separately from Compose and follows MVVM.
Application projects, migration containers, and Desktop execution belong to later tickets.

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
| `AUTH_API_HOST`, `AUTH_API_PORT` | Reserved publication settings: `127.0.0.1:5101`. |
| `CATALOG_API_HOST`, `CATALOG_API_PORT` | Reserved publication settings: `127.0.0.1:5102`. |
| `FILE_API_HOST`, `FILE_API_PORT` | Reserved publication settings: `127.0.0.1:5103`. |

All database initialization settings are required and must be nonempty.
Missing settings produce an error naming the setting without printing its value.
The API settings reserve configurable host addresses and ports; this ticket publishes no APIs.
Future application and migration containers receive only their microservice's credentials, mapped to settings such as `Database__User` and `Database__Password`.
Administration credentials remain reserved for infrastructure initialization and explicit operator maintenance.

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
Each role will serve both its application and its migration container.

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
python3 -m unittest discover -s infra/tests -p test_toolchain.py -v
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
The toolchain check builds a temporary library using central package versions and an explicit package override.
It removes the library afterward; no application project is added.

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
