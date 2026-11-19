# AuthService

AuthService contains five .NET 10 projects with the references defined in the [foundation conventions](../../docs/development-foundation.md).
AuthService owns Accounts, Profiles, credentials, roles, and sessions.
Registration is the first implemented feature; sign-in, sessions, and Administrator provisioning remain separate work.

`Core/Features/Accounts/Commands/RegisterAccount` follows the owner's [DirectoryService feature style](https://github.com/godlevsk1y/not-crm/tree/main/backend/DirectoryService).
Domain owns login, name, and password rules.
`Account.Name` contains one `Name` value object with required `FirstName` and `LastName` strings.
Core validates commands and coordinates hashing and persistence through repository and Shared transaction interfaces.
The command handler returns `AccountDto` directly; Web wraps that DTO without mapping it again.
Infrastructure.Postgres owns EF mappings, migrations, repositories, and PostgreSQL error translation.
Web maps HTTP contracts to commands through Minimal API.
Contracts contains DTOs and the five-file typed communication pattern.

## Registration

`POST /auth/register` accepts this JSON body:

```json
{
  "firstName": "Анна",
  "lastName": "Иванова",
  "login": "Chef01",
  "password": "Example1!",
  "passwordConfirmation": "Example1!",
  "role": "Chef"
}
```

Names, login, password, and password confirmation are required.
The optional `role` accepts exactly `Chef` or `Manager`; omission selects `Chef`.
Explicit null, unknown roles, numeric roles, and `Administrator` produce HTTP 400.
Registration returns no session, token, or cookie.

| Outcome | Response |
| --- | --- |
| Account created | HTTP 201 with `Envelope<AccountDto>` and stable Account identity, login, names, role, and active state |
| Invalid input or malformed JSON | HTTP 400 with an error Envelope and field messages |
| Login already reserved | HTTP 409 with `account.login.unavailable` |
| Registration limit exceeded | HTTP 429 with an error Envelope and `Retry-After` in seconds |

The Login value object trims surrounding whitespace and stores the login in invariant lowercase.
EF maps Login and Name through `ComplexProperty` into string columns.
The database stores one login column and enforces an unfiltered unique index on it.
A check constraint requires lowercase logins, including writes made outside the application.
EF Core 10 cannot configure indexes over complex properties; the migration creates this index explicitly, following DirectoryService.
Deleted Accounts therefore retain their login reservation.
The domain provides no login mutation method; EF rejects login changes after saving.
Identity `PasswordHasher<Account>` stores only salted password hashes.
The response never contains the hash or submitted credentials.
JSON property names use lowerCamelCase, including nested Envelope and validation-error properties.

`RegistrationRateLimitOptions:PermitLimit` defaults to 5; `RegistrationRateLimitOptions:Window` defaults to `00:01:00`.
Both settings require positive values and validate at startup.
The separate registration policy uses fixed windows per client IP, no queue, and runs before password hashing.
Other operations do not use this policy.
Counters reside in one process and reset after restart; clients sharing an IP share its limit.
Forwarded client-IP headers are not trusted.
Multiple Accounts instances require a shared limiter design.

## Typed communication

Backend consumers call `services.AddAuthService(configuration)` from `AuthService.Contracts.Communication.Http`.
Configure both settings:

```json
{
  "AuthServiceOptions": {
    "BaseAddress": "http://localhost:5101/",
    "Timeout": "00:00:10"
  }
}
```

Startup rejects missing settings, non-HTTP(S) absolute addresses, and timeouts outside `(0, 2147483647 ms]`.
`IAuthServiceCommunication.RegisterAccountAsync` returns `Result<AccountDto, Error>` and accepts caller cancellation.
The adapter preserves remote business errors and distinguishes `auth.invalid_response`, `auth.timeout`, and `auth.unavailable`.
It passes caller cancellation through and never retries writes automatically.
Timeout and connection errors explain that saving was not confirmed.
The adapter uses Shared's Envelope directly because the 1.1.0 helper hides body transport failures.
The owner permits Framework in Contracts; Desktop remains unchanged and does not reference this client yet.
Production deployments must protect registration credentials with TLS.

## Integration tests

Run Docker before executing the tests.
Testcontainers starts PostgreSQL 18, applies real migrations, and resets data through Respawn before each scenario.
The reset preserves `__EFMigrationsHistory`.
Tests use xUnit v3, FluentAssertions, WebApplicationFactory, and HTTP requests.
The test-only startup filter assigns distinct client IPs so limiter counters remain isolated between scenarios.
It does not enable forwarded headers in production.

```sh
dotnet test apps/AuthService/AuthService.slnx --configuration Release
```

Tests cover registration validation, public roles, reserved and concurrent logins, malformed JSON, Envelope responses, and the sixth-request limit.
They exercise the production typed adapter against AuthService for successful responses and remote conflicts.
They do not verify Desktop, deployment orchestration, or the adapter's transport-failure branches.

## Build

Configure [GitHub Packages credentials](../../docs/local-development.md#nuget-packages), then build from the repository root.

```sh
dotnet build apps/AuthService/AuthService.slnx
```

## Start with Compose

These commands use `infra/compose-dev.yaml`, which runs ASP.NET Core services in Development and publishes API and PostgreSQL ports.
Use `infra/compose.yaml` for Production; it publishes only Seq and keeps API and PostgreSQL ports inside the Compose network.

Complete the [local environment setup](../../docs/local-development.md#initial-setup) before startup.
Configure `AUTH_DB_NAME`, `AUTH_DB_USER`, and `AUTH_DB_PASSWORD` in `.env`.
Compose assembles the connection string for both the application and its migration container.
See the [backend connection-string instructions](../../docs/local-development.md#backend-connection-strings) for details.
Export `NuGetPackageSourceCredentials_github` in the shell that runs Compose.
Docker uses this variable through a BuildKit secret during package restoration and bundle creation.
The Dockerfile does not copy credentials into image layers or runtime containers.

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml --profile auth config --quiet
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml --profile auth up -d --build --wait --wait-timeout 180
```

Alternatively, select `auth` explicitly; Compose starts its dependencies automatically.

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml up -d --build --wait --wait-timeout 180 auth
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml --profile auth ps -a
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml --profile auth logs auth-migrations auth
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
The Compose entrypoint creates the equivalent `ConnectionStrings__AuthServiceDbContext` environment variable before starting the application or bundle.
It uses `Host=postgres`, `AUTH_DB_NAME`, `AUTH_DB_USER`, and `AUTH_DB_PASSWORD`.
No complete connection string is required in `.env`.

Compose maps these values to `Database__Host`, `Database__Name`, `Database__User`, and `Database__Password` inside the container.
The entrypoint quotes the password for Npgsql and doubles embedded double quotes, preserving delimiters, dollar signs, whitespace, and newlines.
It then replaces the shell with the original application or bundle command through `exec`.
The application itself reads the assembled connection string and does not combine individual database settings.
Compose rejects missing or empty required database settings before container creation.
Compose runs Web with an init process so an unhandled startup exception terminates its container.

For execution outside Compose, supply `ConnectionStrings__AuthServiceDbContext` through your secret manager or shell environment.
Use a prepared PostgreSQL database reachable from the application host.
The development configuration publishes PostgreSQL at `127.0.0.1:5432` by default.
`POSTGRES_HOST` and `POSTGRES_PORT` override this address and port.
Set `Seq__ServerUrl` to a reachable Seq address.
Set `Serilog__WriteTo__1__Args__serverUrl` to the same address.

The Dockerfile builds separate `final` and `migrator` images from a shared `runtime-base`, without another application project.
`auth-migrations` waits for healthy PostgreSQL; `auth` waits for successful bundle completion.
A failed bundle prevents application startup.
The application does not apply migrations during startup.

The single `CreateAccounts` migration creates the Account table, its primary key, and the unique index on login.
It stores Login and Name through complex-property mappings, without a separate normalized-login column.
A check constraint enforces lowercase logins.
The migration container applies it before Web starts.
This consolidated migration targets a fresh database.
Development databases containing earlier migration IDs from this branch require recreation before applying this migration.
Repeated bundle execution uses EF migration history and preserves Account data.
Rolling back this migration drops the Account table and its data.

To execute the bundle again against the existing database:

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml --profile auth run --rm auth-migrations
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

For execution outside Compose, supply the configuration above and run:

```sh
dotnet run --project apps/AuthService/src/AuthService.Web
```

## Stop

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml --profile auth down
```

This command retains database and Seq volumes.
Follow the [local environment instructions](../../docs/local-development.md) for credential changes and intentional volume removal.
