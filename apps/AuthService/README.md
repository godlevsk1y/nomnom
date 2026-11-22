# AuthService

AuthService contains five .NET 10 projects with the references defined in the [foundation conventions](../../docs/development-foundation.md).
AuthService owns Accounts, Profiles, credentials, roles, and sessions.
Registration, sign-in, current-session validation, and sign-out are implemented.
Administrator provisioning remains separate work.

`Core/Features/Accounts/Commands/RegisterAccount` follows the owner's [DirectoryService feature style](https://github.com/godlevsk1y/not-crm/tree/main/backend/DirectoryService).
Domain owns login, name, and password rules.
`Account.Name` contains one `Name` value object with required `FirstName` and `LastName` strings.
Core validates commands and coordinates hashing and persistence through repository and Shared transaction interfaces.
The command handler returns `AccountDto` directly; Web wraps that DTO without mapping it again.
Infrastructure.Postgres owns EF mappings, migrations, repositories, and PostgreSQL error translation.
Web maps HTTP contracts to commands through Minimal API.
Contracts contains DTOs and the five-file typed communication pattern.

## Registration

`POST /register` accepts this JSON body:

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
Administrators can replace an active Account’s login through `PUT /accounts/{accountId}`. The update uses the same normalization and uniqueness rules.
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

## Sign-in

`POST /login` accepts a login and password:

```json
{
  "login": "Chef01",
  "password": "Example1!"
}
```

The `LoginAccount` vertical slice follows registration's command, validator, handler, and repository pattern.
Login normalization trims surrounding whitespace and ignores case.
Sign-in validates the password through Domain `PasswordRules` before verifying its exact value.
The password requires at least six characters, an uppercase letter, a digit, and one of `! @ # $ % ^`.
Missing or invalid input returns HTTP 400 with field errors.
Unknown login, incorrect password, and deleted Account return the same HTTP 401 error: `account.credentials.invalid`, «Неверный логин или пароль».
HTTP 401 includes `WWW-Authenticate: Bearer`.

Successful sign-in returns HTTP 200 with `Envelope<LoginResponse>` containing `token`, `expiresAt`, and `account`.
The Account summary contains its stable identity, normalized login, first and last names, current role, and active state.
All three roles can sign in.
The response uses `Cache-Control: no-store` and creates no cookie.

Each successful sign-in creates an independent PostgreSQL session without ending existing sessions.
The token encodes 32 cryptographically random bytes as Base64url without padding.
The database stores only its SHA-256 hash behind a unique index.
Each session stores its stable identity, Account reference, UTC creation time, and expiration exactly 720 hours later.
Server time comes from `TimeProvider`; activity does not update stored deadlines.
The raw token appears only in the successful sign-in response.
Application logs exclude passwords, tokens, and Authorization headers.

The sign-in transaction locks the Account row before checking its state and password.
It saves any password-hash upgrade together with the new session and returns the token only after commit.
Future password changes and Account deletion must acquire the same row lock before checking credentials or changing sessions.
Temporary PostgreSQL failures return HTTP 503 without a token; unexpected failures retain HTTP 500.
Clients must not automatically repeat sign-in when its outcome is unknown.

`LoginRateLimitOptions:PermitLimit` defaults to 10; `LoginRateLimitOptions:Window` defaults to `00:01:00`.
Both settings require positive values and validate at startup.
The per-IP fixed-window policy has no queue and runs before password verification.
Its counters are independent of registration; HTTP 429 includes an error Envelope and `Retry-After` in seconds.
Counters reside in one process, reset after restart, and share the existing trusted-IP rules described above.

Production deployments must protect credentials and token-bearing responses with TLS.

## Current session and sign-out

`GET /session` accepts the opaque token through `Authorization: Bearer <token>`.
Successful validation returns HTTP 200 with `Envelope<SessionResponse>`.
The response contains `sessionId`, `expiresAt`, `accountId`, `login`, `firstName`, `lastName`, and the current `role`.
It contains neither the token nor its hash; the name fields form the displayed name.
The response uses `Cache-Control: no-store`.

The Shared query handler uses Dapper and parameterized SQL through `IDbConnectionFactory`.
One query checks the session, active Account, current role, and expiration against server UTC time.
Expiration must be strictly later than the current time; reads never extend the deadline.
Missing, malformed, unknown, expired, and deleted-Account tokens return HTTP 401 with `session.invalid` and `WWW-Authenticate: Bearer`.
Database failures and timeouts return HTTP 503 with `session.unavailable`, preserving the session.
Validation does not use the registration or sign-in rate-limit policies.

AuthService's session authentication scheme protects `GET /session` and supplies current Account and role claims for protected operations.
It reads access state for each request without caching across requests.
The endpoint returns the response already checked during authentication.

`DELETE /session` accepts the same Bearer header and returns HTTP 200 with `Envelope<LogoutResponse>` containing `signedOut: true`.
The Shared command handler deletes only the matching token hash through EF Core inside a transaction.
Repeated sign-out and unknown or expired well-formed tokens return the same acknowledgement.
Missing or malformed Bearer headers return HTTP 401; temporary persistence failures return HTTP 503 without confirming sign-out.
Sign-out deliberately accepts an ended session so callers can repeat it safely.
Desktop remains unchanged.

### Account name lookup

CatalogService calls `GET /internal/account-names/{accountId}` with the current session token.
AuthService accepts any signed-in role for this internal lookup.
The gateway blocks access to the internal route.
The result includes the Account ID, state, and display name.
A deleted or missing Account has no display name.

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
`IAuthServiceCommunication.LoginAccountAsync` returns `Result<LoginResponse, Error>` with the same cancellation and transport behavior.
`GetCurrentSessionAsync(token, cancellationToken)` returns `Result<SessionResponse, Error>`.
`LogoutSessionAsync(token, cancellationToken)` returns `Result<LogoutResponse, Error>`.
Both operations set the Bearer header on each request without storing it in shared client headers.
Sign-in accepts Administrator responses; registration still accepts only Chef or Manager responses.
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
Sign-in tests cover normalization, mandatory input, credential errors, deleted Accounts, fixed expiration, independent tokens, current roles, and older password hashes.
They also cover failed session persistence, the eleventh-request limit, independent rate-limit policies, and the typed sign-in operation.
Session tests cover strict expiration, unchanged deadlines, current Account data, invalid tokens, sign-out isolation, repeated sign-out, database outages, and failed deletion commits.
The controlled server clock resets before each test.
They exercise the production typed adapter against AuthService for successful responses and remote conflicts.
Typed session tests also check timeout classification, caller cancellation, malformed responses, and simulated transport failures.
They do not verify Desktop, deployment orchestration, or real network failures in the typed adapter.

## Publish the contracts package

GitHub Actions publishes `AuthService.Contracts` to the private GitHub Packages feed for this repository.
Set `Version` in `AuthService.Contracts.csproj` before release.
Push a tag named `authservice-contracts/v<version>` for that commit.
The [release workflow](../../.github/workflows/publish-auth-service-contracts.yml) checks the tag against the project version before publishing.
FileService pins the version it consumes in `Directory.Packages.props`.

## Build

Configure [GitHub Packages credentials](../../docs/local-development.md#nuget-packages), then build from the repository root.

```sh
dotnet build apps/AuthService/AuthService.slnx
```

## Start with Compose

These commands use `infra/compose-dev.yaml`, which runs ASP.NET Core services in Development and publishes API and PostgreSQL ports.
Use `infra/compose.yaml` for Production. The API and PostgreSQL ports stay inside the Compose network.

Complete the [local environment setup](../../docs/local-development.md#initial-setup) before startup.
Configure `AUTH_DB_NAME`, `AUTH_DB_USER`, and `AUTH_DB_PASSWORD` in `.env`.
Compose interpolates the connection string directly for both the application and its migration container.
See the [backend connection-string instructions](../../docs/local-development.md#backend-connection-strings) for details.
Export `NuGetPackageSourceCredentials_github` in the shell that runs Compose.
Docker uses this variable through a BuildKit secret during package restoration and bundle creation.
The Dockerfile does not copy credentials into image layers or runtime containers.

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml config --quiet
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml up -d --build --wait --wait-timeout 180
```

To start only `auth-service` and its dependencies, select the service by name.

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml up -d --build --wait --wait-timeout 180 auth-service
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml ps -a
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml logs auth-migrations auth-service
```

API publication defaults to `127.0.0.1:5101`; `AUTH_API_HOST` and `AUTH_API_PORT` override these values.

Seq publishes its UI and HTTP ingestion endpoint at `http://127.0.0.1:5341`, with authentication disabled for this local environment.
`SEQ_HOST` and `SEQ_PORT` override the published address and port; containers use `http://seq:80`.
AuthService, CatalogService, and FileService must send logs to this one shared Seq instance.
Use each service's `ServiceName` property to filter its logs.
PostgreSQL and Seq use persistent volumes.

## Configuration and startup order

The PostgreSQL registration reads `ConnectionStrings:AuthServiceDbContext` and passes its value to `NpgsqlDataSourceBuilder`.
Compose passes the assembled value directly through the `ConnectionStrings__AuthServiceDbContext` environment variable.
It uses `Host=postgres`, `AUTH_DB_NAME`, `AUTH_DB_USER`, and `AUTH_DB_PASSWORD`.
No complete connection string is required in `.env`.

The connection string quotes the password for Npgsql, preserving semicolons, dollar signs, whitespace, and newlines.
Service database passwords must not contain double quotes because Compose does not escape them.
Containers use the application and migration entrypoints defined in their Dockerfiles.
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
`auth-migrations` waits for healthy PostgreSQL. `auth-service` waits for successful bundle completion.
A failed bundle prevents application startup.
The application does not apply migrations during startup.

The `CreateAccounts` migration creates the Account table, its primary key, and the unique index on login.
It stores Login and Name through complex-property mappings, without a separate normalized-login column.
A check constraint enforces lowercase logins.
The migration container applies it before Web starts.
This consolidated migration targets a fresh database.
Development databases containing earlier migration IDs from this branch require recreation before applying this migration.
Repeated bundle execution uses EF migration history and preserves Account data.
Rolling back this migration drops the Account table and its data.

The additive `CreateSessions` migration creates the sessions table, Account foreign key, and unique token-hash index.
It preserves existing Accounts.
Rolling back `CreateSessions` removes all sessions but preserves Accounts.

To execute the bundle again against the existing database:

```sh
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml run --rm auth-migrations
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
docker compose -p nomnom --env-file .env -f infra/compose-dev.yaml down
```

This command retains database and Seq volumes.
Follow the [local environment instructions](../../docs/local-development.md) for credential changes and intentional volume removal.
