# CatalogService

CatalogService owns the Product API and its PostgreSQL data.
Product writes use EF Core, and reads use Dapper.

## Product API

Send an AuthService session token in the `Authorization: Bearer` header.
CatalogService checks the current session and role through the published `AuthService.Contracts` package.

| Request | Allowed roles | Success |
| --- | --- | --- |
| `POST /products` | Administrator, Manager | 201 with the product and a `Location` header |
| `GET /products/{id}` | Administrator, Manager, Chef | 200 with the product and authorship |
| `GET /products?search={text}` | Administrator, Manager, Chef | 200 with a list of active products |
| `PUT /products/{id}` | Administrator, Manager | 200 with the saved product |
| `DELETE /products/{id}` | Administrator, Manager | 200 with a deletion acknowledgement |

Create and update require `name`, `protein`, `fat`, and `carbohydrates`.
Nutrients use grams per 100 g of product.
The list matches a literal, case-insensitive name fragment after trimming the search text.
The list sorts by name without regard to case, with older products first when names tie.

Details show the current author and last editor names from AuthService.
Each association reports `Active`, `Deleted`, or `Unavailable`.
CatalogService records a cleanup task when a detail request confirms that a stored Account no longer exists.
The background worker clears these references while preserving product timestamps.
An AuthService outage leaves authorship unavailable and preserves references.

Deletion returns 409 while any retained ingredient references the product.
Future dish writes must lock each referenced product row and check product availability within the same transaction.
The maintenance worker purges eligible products 336 hours or more after it first observes the committed deletion.

## Build

Configure [GitHub Packages credentials](../../docs/local-development.md#nuget-packages), then build from the repository root.

```sh
dotnet build apps/CatalogService/CatalogService.slnx
```

## Start with Compose

These commands use `infra/compose-dev.yaml`, which runs ASP.NET Core services in Development and publishes API and PostgreSQL ports.
Use `infra/compose.yaml` for Production. The API and PostgreSQL ports stay inside the Compose network.

Complete the [local environment setup](../../docs/local-development.md#initial-setup) before startup.
Configure `CATALOG_DB_NAME`, `CATALOG_DB_USER`, and `CATALOG_DB_PASSWORD` in `.env`.
Compose interpolates the connection string directly for both the application and its migration container.
See the [backend connection-string instructions](../../docs/local-development.md#backend-connection-strings) for details.
Export `NuGetPackageSourceCredentials_github` in the shell that runs Compose.
Docker uses this variable through a BuildKit secret during package restoration and bundle creation.
The Dockerfile does not copy credentials into image layers or runtime containers.

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml config --quiet
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml up -d --build --wait --wait-timeout 180
```

To run the Product API, start CatalogService and AuthService together.

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml up -d --build --wait --wait-timeout 180 catalog-service auth-service
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml ps -a
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml logs catalog-migrations catalog-service
```

API publication defaults to `127.0.0.1:5102`; `CATALOG_API_HOST` and `CATALOG_API_PORT` override these values.

Seq publishes its UI and HTTP ingestion endpoint at `http://127.0.0.1:5341`, with authentication disabled for this local environment.
`SEQ_HOST` and `SEQ_PORT` override the published address and port; containers use `http://seq:80`.
AuthService, CatalogService, and FileService must send logs to this one shared Seq instance.
Use each service's `ServiceName` property to filter its logs.
PostgreSQL and Seq use persistent volumes.

## Configuration and startup order

The PostgreSQL registration reads `ConnectionStrings:CatalogServiceDbContext` and passes its value to `NpgsqlDataSourceBuilder`.
Compose passes the assembled value directly through the `ConnectionStrings__CatalogServiceDbContext` environment variable.
It uses `Host=postgres`, `CATALOG_DB_NAME`, `CATALOG_DB_USER`, and `CATALOG_DB_PASSWORD`.
No complete connection string is required in `.env`.

The connection string quotes the password for Npgsql, preserving semicolons, dollar signs, whitespace, and newlines.
Service database passwords must not contain double quotes because Compose does not escape them.
Containers use the application and migration entrypoints defined in their Dockerfiles.
The application itself reads the assembled connection string and does not combine individual database settings.
Compose rejects missing or empty required database settings before container creation.
Compose runs Web with an init process so an unhandled startup exception terminates its container.

For execution outside Compose, supply `ConnectionStrings__CatalogServiceDbContext` through your secret manager or shell environment.
Use a prepared PostgreSQL database reachable from the application host.
The development configuration publishes PostgreSQL at `127.0.0.1:5432` by default.
`POSTGRES_HOST` and `POSTGRES_PORT` override this address and port.
Set `AuthServiceOptions__BaseAddress` to a reachable AuthService address.
Set `Seq__ServerUrl` to a reachable Seq address.
Set `Serilog__WriteTo__1__Args__serverUrl` to the same address.

The Dockerfile builds separate `final` and `migrator` images from a shared `runtime-base`, without another application project.
`catalog-migrations` waits for healthy PostgreSQL. `catalog-service` waits for successful bundle completion.
A failed bundle prevents application startup.
The application does not apply migrations during startup.

The bundle applies the catalog schema and Product lifecycle migrations.
Existing products keep their values. Earlier authors and timestamps remain unknown.
Subsequent edits record the editor and modification time.

To execute the bundle again against the existing database:

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml run --rm catalog-migrations
```

## Health checks and logging

```sh
curl --fail http://127.0.0.1:5102/health/live
curl --fail http://127.0.0.1:5102/health/ready
```

Liveness returns HTTP 200 while Web responds, independently of PostgreSQL and Seq.
Readiness executes `SELECT 1` against the CatalogService database and requests Seq's `/health`, matching the supplied health-check example.
Both dependencies must succeed for readiness to return HTTP 200.
A dependency failure returns HTTP 503; a later successful check restores HTTP 200 without restarting Web.
Responses contain health status without dependency exception details.
Docker probes readiness every 10 seconds, with a 5-second timeout, three failures, and a 30-second startup grace period.

Serilog creates a bootstrap console logger, then registers the host logger with configured console and Seq sinks.
Logs include `SourceName`, `ServiceName`, exception details, and the request's `TraceId`.
Successful health requests use Debug level; failed requests use Error level.
OpenAPI and Scalar are available only outside Production, as in the supplied application configuration.

## Stop

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml down
```

This command retains database and Seq volumes.
Follow the [local environment instructions](../../docs/local-development.md) for credential changes and intentional volume removal.
