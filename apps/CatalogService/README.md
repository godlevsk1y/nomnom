# CatalogService

CatalogService owns the Product, Dish, and Recipe APIs and their PostgreSQL data.
Writes use EF Core, and reads use Dapper.

## Product API

Send an AuthService session token in the `Authorization: Bearer` header.
CatalogService checks the current session and role through the published `AuthService.Contracts` package.
A valid Chef session receives HTTP 403 on Product API requests.

| Request | Allowed roles | Success |
| --- | --- | --- |
| `POST /products` | Administrator, Manager | 201 with the product and a `Location` header |
| `GET /products/{id}` | Administrator, Manager | 200 with the product |
| `GET /products?search={text}` | Administrator, Manager | 200 with a list of active products |
| `PUT /products/{id}` | Administrator, Manager | 200 with the saved product |
| `DELETE /products/{id}` | Administrator, Manager | 200 with a deletion acknowledgement |

Create and update require `name`, `protein`, `fat`, and `carbohydrates`.
Nutrients use grams per 100 g of product.
The list matches a literal, case-insensitive name fragment after trimming the search text.
The list sorts by name without regard to case.

Deletion returns 409 while any retained ingredient references the product.
Dish writes lock each referenced product row and check product availability within the same transaction.
Products marked for deletion stay in PostgreSQL and are hidden from the API.

## Dish API

Dish requests use the same bearer token as product requests.

| Request | Allowed roles | Success |
| --- | --- | --- |
| `POST /dishes` | Administrator, Manager | 201 with the dish summary and a `Location` header |
| `GET /dishes/{id}` | Administrator, Manager, Chef | 200 with the dish, ingredients, and current nutrition |
| `GET /dishes` | Administrator, Manager, Chef | 200 with a list of active dishes |
| `GET /dishes/tags` | Administrator, Manager, Chef | 200 with predefined categories and bases |
| `PUT /dishes/{id}` | Administrator, Manager | 200 with the saved dish summary |
| `DELETE /dishes/{id}` | Administrator, Manager | 200 with a deletion acknowledgement |

The list accepts a literal name fragment in `search` and repeated `categoryIds` parameters.
If the request omits `categoryIds`, the list includes all categories.

Create and update save `name`, `categoryId`, `baseId`, `yieldGrams`, `photoId`, and the complete `ingredients` list.
Each ingredient contains `productId` and `weightGrams`.
An update keeps the current photo when `photoId` is null or omitted.
To replace the photo, send the new ID. To clear it, send `removePhoto: true` without an ID.
The client uses `photoId` to load the photo.

Deletion marks the dish and all active recipes as deleted in one transaction.
Later reads and writes treat the dish and its recipes as missing.

## Recipe API

Recipe requests use the same bearer token as product requests.

| Request | Allowed roles | Success |
| --- | --- | --- |
| `POST /recipes` | Administrator, Chef | 201 with the recipe and a `Location` header |
| `GET /recipes/{id}` | Administrator, Manager, Chef | 200 with the recipe and its dish's current ingredients and yield |
| `GET /recipes?search={text}` | Administrator, Manager, Chef | 200 with a list of active recipes and their linked dishes |
| `PUT /recipes/{id}` | Administrator, Chef | 200 with the saved recipe |
| `DELETE /recipes/{id}` | Administrator, Chef | 200 with a deletion acknowledgement |

Create requires `name`, `preparationText`, and an active `dishId`.
Update accepts `name` and `preparationText` and keeps the original dish link.
Each dish can have multiple recipes with the same name and text.
Administrators and Chefs can edit and delete any active recipe.

The list matches a literal, case-insensitive recipe name fragment after trimming the search text.
It sorts by name without regard to case and uses the recipe ID to break ties.

Each recipe write locks its dish in PostgreSQL.
Dish deletion uses that lock to serialize with recipe writes.
Each recipe keeps its first deletion time.
CatalogService checks for expired recipes at startup and every hour.
It permanently removes recipes after at least 336 hours.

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

The bundle applies the catalog schema, including soft deletion for products, dishes, and recipes.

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
