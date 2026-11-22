# FileService

FileService stores and serves original photo files. It assigns a photo ID independently of the catalog record that will use it.

## Photo API

| Operation | Ingress path | Access | Success |
| --- | --- | --- | --- |
| Upload a photo | `POST /api/file/photos` | Bearer session with the current Administrator or Manager role | HTTP 201 with `result.photoId` in the Shared Envelope |
| Retrieve a photo | `GET /api/file/photos/{photoId}` | Public | HTTP 200 with the original bytes and the detected image media type |

Use `/photos` in place of `/api/file/photos` for direct requests to FileService.

Send one file in the `photo` field of a `multipart/form-data` request.
FileService accepts JPEG and PNG up to 5 MiB and 16 million pixels.
It identifies the format from the bytes, decodes the image to validate it, and stores the bytes it received.
The request body limit is 6 MiB, including multipart headers and boundaries.
Nginx returns its own HTTP 413 response if the request exceeds that limit at the ingress.

FileService checks the current session and role with AuthService for each upload.
It returns HTTP 401 for an invalid or missing session and HTTP 403 for an insufficient role.
If it cannot check access, it returns HTTP 503. A failed upload returns no photo ID.
Invalid photos return HTTP 400. Files over 5 MiB return HTTP 413.

Use the ID to construct the public photo link. An unknown ID returns HTTP 404.
A stored photo remains available by its link after a FileService restart.

## Build

Configure [GitHub Packages credentials](../../docs/local-development.md#nuget-packages), then build from the repository root.

```sh
dotnet build apps/FileService/FileService.slnx
```

## Test

Start Docker, then run the HTTP integration tests from the repository root.

```sh
dotnet test apps/FileService/FileService.slnx
```

The tests start PostgreSQL 18, apply the FileService migrations, and control AuthService responses through a test double.

## Start with Compose

These commands use `infra/compose-dev.yaml`, which runs ASP.NET Core services in Development and publishes API and PostgreSQL ports.
Use `infra/compose.yaml` for Production. The API and PostgreSQL ports stay inside the Compose network.

Complete the [local environment setup](../../docs/local-development.md#initial-setup) before startup.
Configure `FILE_DB_NAME`, `FILE_DB_USER`, and `FILE_DB_PASSWORD` in `.env`.
Compose interpolates the connection string directly for both the application and its migration container.
See the [backend connection-string instructions](../../docs/local-development.md#backend-connection-strings) for details.
Configure [GitHub Packages credentials](../../docs/local-development.md#nuget-packages).
Export the same credential string for the Compose BuildKit secret.

```sh
export GITHUB_PACKAGES_TOKEN="$NuGetPackageSourceCredentials_github"
```

Docker uses the secret during package restoration and bundle creation.
The Dockerfile does not copy credentials into image layers or runtime containers.

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml config --quiet
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml up -d --build --wait --wait-timeout 180
```

To start only `file-service` and its dependencies, select the service by name.

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml up -d --build --wait --wait-timeout 180 file-service
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml ps -a
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml logs file-migrations file-service
```

API publication defaults to `127.0.0.1:5103`; `FILE_API_HOST` and `FILE_API_PORT` override these values.

Seq publishes its UI and HTTP ingestion endpoint at `http://127.0.0.1:5341`, with authentication disabled for this local environment.
`SEQ_HOST` and `SEQ_PORT` override the published address and port; containers use `http://seq:80`.
AuthService, CatalogService, and FileService must send logs to this one shared Seq instance.
Use each service's `ServiceName` property to filter its logs.
PostgreSQL and Seq use persistent volumes.

## Configuration and startup order

The PostgreSQL registration reads `ConnectionStrings:FileServiceDbContext` and passes its value to `NpgsqlDataSourceBuilder`.
Compose passes the assembled value directly through the `ConnectionStrings__FileServiceDbContext` environment variable.
It uses `Host=postgres`, `FILE_DB_NAME`, `FILE_DB_USER`, and `FILE_DB_PASSWORD`.
No complete connection string is required in `.env`.

The connection string quotes the password for Npgsql, preserving semicolons, dollar signs, whitespace, and newlines.
Service database passwords must not contain double quotes because Compose does not escape them.
Containers use the application and migration entrypoints defined in their Dockerfiles.
The application itself reads the assembled connection string and does not combine individual database settings.
Compose rejects missing or empty required database settings before container creation.
Compose runs Web with an init process so an unhandled startup exception terminates its container.

For execution outside Compose, supply `ConnectionStrings__FileServiceDbContext` through your secret manager or shell environment.
Use a prepared PostgreSQL database reachable from the application host.
The development configuration publishes PostgreSQL at `127.0.0.1:5432` by default.
`POSTGRES_HOST` and `POSTGRES_PORT` override this address and port.
Set `AuthServiceOptions__BaseAddress` to the AuthService URL. Compose uses `http://auth-service:8080`.
For direct local startup, the default is `http://localhost:5101`.
FileService waits up to five seconds for AuthService by default. Set `AuthServiceOptions__Timeout` to change the timeout.
Set `Seq__ServerUrl` to a reachable Seq address.
Set `Serilog__WriteTo__1__Args__serverUrl` to the same address.

For standalone Development startup, supply the connection string before running these commands:

```sh
: "${ConnectionStrings__FileServiceDbContext:?Supply the FileService connection string}"
export ConnectionStrings__FileServiceDbContext
export Seq__ServerUrl=http://localhost:5341
export Serilog__WriteTo__1__Args__serverUrl="$Seq__ServerUrl"
dotnet run --project apps/FileService/src/FileService.Web
```

The launch profile opens `http://localhost:5103/scalar/`.

The Dockerfile builds separate `final` and `migrator` images from a shared `runtime-base`, without another application project.
`file-migrations` waits for healthy PostgreSQL. `file-service` waits for successful bundle completion.
A failed bundle prevents application startup.
The application does not apply migrations during startup.

The migration bundle creates the `photos` table.
Each row stores the photo ID, its image media type, and its original bytes in a `bytea` column.

To execute the bundle again against the existing database:

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml run --rm file-migrations
```

## Health checks and logging

```sh
curl --fail http://127.0.0.1:5103/health/live
curl --fail http://127.0.0.1:5103/health/ready
```

Liveness returns HTTP 200 while Web responds, independently of PostgreSQL and Seq.
Readiness executes `SELECT 1` against the FileService database and requests Seq's `/health`, matching the supplied health-check example.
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
