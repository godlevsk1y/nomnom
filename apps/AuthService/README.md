# AuthService

AuthService contains five .NET 10 projects with the references defined in the [foundation conventions](../../docs/development-foundation.md).
Domain and Contracts are empty; Core provides dependency registration and `IDbConnectionFactory`.
Infrastructure.Postgres provides an empty `AuthServiceDbContext`, a shared `NpgsqlDataSource`, and `NpgsqlConnectionFactory`.
Web mirrors CatalogService’s `Program`, `AddProgramDependencies`, and `Configure` structure with Minimal API health endpoints.

AuthService retains ownership of Accounts, Profiles, credentials, roles, and sessions.
This scaffold implements no product behavior, controllers, migrations, entity configurations, or application tests.

## Build

Configure [GitHub Packages credentials](../../docs/local-development.md#nuget-packages), then build from the repository root.

```sh
dotnet build apps/AuthService/AuthService.slnx
```

## Start with Compose

Complete the [local environment setup](../../docs/local-development.md#initial-setup) before startup.
Configure the [backend connection string override](../../docs/local-development.md#backend-connection-strings) for this service.
The checked-in Compose files supply `Database__*` settings, but the application reads only its named connection string.
Export `NuGetPackageSourceCredentials_github` in the shell that runs Compose.
Docker uses this variable through a BuildKit secret during package restoration and bundle creation.
The Dockerfile does not copy credentials into image layers or runtime containers.

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml -f "$BACKEND_COMPOSE_OVERRIDE" --profile auth config --quiet
docker compose -p nomnom --env-file .env -f infra/compose.yaml -f "$BACKEND_COMPOSE_OVERRIDE" --profile auth up -d --build --wait --wait-timeout 180
```

Alternatively, select `auth` explicitly; Compose starts its dependencies automatically.

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml -f "$BACKEND_COMPOSE_OVERRIDE" up -d --build --wait --wait-timeout 180 auth
docker compose -p nomnom --env-file .env -f infra/compose.yaml -f "$BACKEND_COMPOSE_OVERRIDE" --profile auth ps -a
docker compose -p nomnom --env-file .env -f infra/compose.yaml -f "$BACKEND_COMPOSE_OVERRIDE" --profile auth logs auth-migrations auth
```

Without a backend profile or explicit service selection, Compose starts PostgreSQL only.
Select `--profile auth --profile catalog` to start both backends with the same PostgreSQL and Seq instances.
This preserves the existing infrastructure checks and standalone PostgreSQL workflow.
API publication defaults to `127.0.0.1:5101`; `AUTH_API_HOST` and `AUTH_API_PORT` override these values.

Seq publishes its UI and HTTP ingestion endpoint at `http://127.0.0.1:5341`, with authentication disabled for this local environment.
`SEQ_HOST` and `SEQ_PORT` override the published address and port; containers use `http://seq:80`.
AuthService, CatalogService, and FileService must send logs to this one shared Seq instance.
Use each service's `ServiceName` property to filter its logs.
PostgreSQL and Seq use persistent volumes.

## Configuration and startup order

The PostgreSQL registration reads `ConnectionStrings:AuthServiceDbContext` and passes its value to `NpgsqlDataSourceBuilder`.
Use `ConnectionStrings__AuthServiceDbContext` for the equivalent environment variable.
The code does not construct a connection string from `Database__Host`, `Database__Name`, `Database__User`, or `Database__Password`.
It has no fallback for a missing or empty connection string and no application validation naming individual database settings.

Compose passes `AUTH_DB_NAME`, `AUTH_DB_USER`, and `AUTH_DB_PASSWORD` as `Database__*` settings, with `Database__Host=postgres`.
These settings do not configure the current PostgreSQL registration.
The local override must pass the named connection string to both `auth` and `auth-migrations`.
Use only this service's database credentials in that string.
Compose validates required `AUTH_DB_*` values before container creation, but does not validate the application connection string.
Compose runs Web with an init process so an unhandled startup exception terminates its container.

For execution outside Compose, supply `ConnectionStrings__AuthServiceDbContext` through your secret manager or shell environment.
Use a prepared PostgreSQL database reachable from the application host.
The checked-in Compose files do not publish PostgreSQL to the host.
Set `Seq__ServerUrl` to a reachable Seq address.
Set `Serilog__WriteTo__1__Args__serverUrl` to the same address.

The Dockerfile builds separate `final` and `migrator` images from a shared `runtime-base`, without another application project.
`auth-migrations` waits for healthy PostgreSQL; `auth` waits for successful bundle completion.
A failed bundle prevents application startup.
The application does not apply migrations during startup.

Issue [#33](https://github.com/godlevsk1y/nomnom/issues/33) excludes migration classes and entity configurations, matching CatalogService’s empty bundle.
The bundle therefore contains no migrations and establishes no baseline migration record.
EF Core can create its empty migration-history table; repeated execution applies no schema migrations.
Add real migrations only when a later task requires them.

To execute the bundle again against the existing database:

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml -f "$BACKEND_COMPOSE_OVERRIDE" --profile auth run --rm auth-migrations
```

## Health checks and logging

```sh
curl --fail http://127.0.0.1:5101/health/live
curl --fail http://127.0.0.1:5101/health/ready
```

Liveness returns HTTP 200 while Web responds, independently of PostgreSQL and Seq.
Readiness executes `SELECT 1` against the AuthService database and requests Seq's `/health`, matching the supplied health-check example.
Both dependencies must succeed for readiness to return HTTP 200.
A dependency failure returns HTTP 503; a later successful check restores HTTP 200 without restarting Web.
Responses contain health status without dependency exception details.
Docker probes readiness every 10 seconds, with a 5-second timeout, three failures, and a 30-second startup grace period.

Serilog creates a bootstrap console logger, then registers the host logger with configured console and Seq sinks.
Logs include `SourceName`, `ServiceName`, exception details, and the request's `TraceId`.
Successful health requests use Debug level; failed requests use Error level.
OpenAPI and Scalar are available only outside Production, matching CatalogService.
The development launch profile opens `http://localhost:5101/scalar/`.

For the Development Compose environment, substitute `infra/compose-dev.yaml` and retain the same local override.
For execution outside Compose, supply the configuration above and run:

```sh
dotnet run --project apps/AuthService/src/AuthService.Web
```

## Stop

```sh
docker compose -p nomnom --env-file .env -f infra/compose.yaml -f "$BACKEND_COMPOSE_OVERRIDE" --profile auth down
```

This command retains database and Seq volumes.
Follow the [local environment instructions](../../docs/local-development.md) for credential changes and intentional volume removal.
