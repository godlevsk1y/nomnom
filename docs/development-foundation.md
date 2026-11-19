# Development foundation

This document records confirmed decisions from the foundation design discussion.
Unresolved details remain design questions rather than implementation requirements.

## Implementation stack

All applications use C# and .NET 10.
The desktop client uses WPF through `LibreWPF.Sdk/0.1.0-preview.69`; backend applications use ASP.NET Core.
Microservices use PostgreSQL for database data.
See [the implementation stack](adr/0011-dotnet-implementation-stack.md) and [the database decision](adr/0012-postgresql-service-data.md).

## Monorepo layout

`apps/` contains the three backend applications and the desktop application as siblings.
Application project names use PascalCase: `AuthService`, `CatalogService`, `FileService`, and `Desktop`.
Each application has a `.slnx` solution file beside `src/` and `tests/` directories.
Application projects live under `src/`; test projects will live under `tests/`.
The [backend testing design](backend-testing.md) records the confirmed test stack and unresolved technical details.
`infra/` contains environment startup configuration and infrastructure setup files.
The existing `docs/` directory contains requirements, design decisions, and developer documentation.

Repository-root build settings use `global.json` for SDK selection, `Directory.Build.props` for shared build properties, and `Directory.Packages.props` for NuGet versions.

| Application project | Existing microservice responsibility |
| --- | --- |
| AuthService | Accounts: Accounts, Profiles, credentials, assigned roles, and sessions. |
| CatalogService | Catalog: products, dishes, ingredient lists, recipes, tags, nutrition, and dish-photo associations. |
| FileService | Photos: photo files, technical metadata, storage, serving, and permanent removal. |
| Desktop | WPF client for NomNom users. |

Project names preserve the [confirmed microservice responsibilities](adr/0007-initial-microservice-ownership.md).
`AuthService` includes all Accounts responsibilities, and `FileService` initially serves the existing photo requirements.

## Shared libraries

Prefer the owner's [godleback-shared libraries](https://github.com/godlevsk1y/godleback-shared) when they solve a project task.
Select packages separately for each task and architectural layer across the backend and Desktop.
The owner distributes these libraries as private NuGet packages through GitHub Packages.

Domain may reference `Godleback.Shared.Kernel` directly for shared error and result types.
Backend features must implement CQRS using `Godleback.Shared.Core` command, query, and handler abstractions.
Domain rules remain within their owning microservice.
These package references preserve the existing restrictions on references between application projects.

`Godleback.Shared.Framework` currently depends on ASP.NET Core.
Shared 1.1.0 adds `Unauthorized`, `Forbidden`, `TooManyRequests`, and `ServiceUnavailable` errors with matching HTTP statuses.
Its Envelope types and HTTP helper remain in Framework and still depend on ASP.NET Core.
The owner permits every NomNom project to reference Shared packages as needed, including Framework in Contracts.
AuthService.Contracts uses Framework 1.1.0 for the shared Envelope contract.
Desktop integration remains deferred; this feature adds no Desktop dependency.

Pin exact package versions centrally in `Directory.Packages.props`.
Update versions through separate changes and verify the affected applications.
The godleback-shared author owns library fixes; those fixes are outside NomNom's responsibility.

This discussion establishes usage rules; dependency changes belong to a separate implementation step.
That step selects packages for concrete tasks and verifies compatibility and private package access.
The [backend feature requirements](backend-development.md) define mandatory Result, endpoint-result, Envelope, Dapper, and HTTP communication conventions.

## Initial scaffold scope

The owner requested application entry points without future product functionality.
The desktop scaffold includes its entry point and an empty window.
The backend scaffold includes basic health checks and startup with the database.
Service settings use environment variables, and passwords and tokens stay outside Git.

## Backend structure

Each microservice has its own solution and five Clean Architecture projects.
The CatalogService projects establish the naming pattern for all three microservices:

| Project | Responsibility |
| --- | --- |
| CatalogService.Domain | Domain layer. |
| CatalogService.Core | Business logic layer. |
| CatalogService.Infrastructure.Postgres | PostgreSQL infrastructure. |
| CatalogService.Web | ASP.NET Core Web API and application entry point. |
| CatalogService.Contracts | DTOs and, in future, typed HTTP clients for synchronous microservice communication. |

AuthService and FileService use the same suffixes with their respective application names.
Domain contains the domain model and its validity rules; Core coordinates business use cases through that model and external-dependency interfaces.

| Project suffix | Allowed references within its microservice |
| --- | --- |
| Domain | None. |
| Core | Domain and Contracts. |
| Infrastructure.Postgres | Core and Domain. |
| Web | Core, Infrastructure.Postgres, and Contracts. |
| Contracts | None. |

Web maps transport DTOs to use-case inputs and composes application dependencies.
Command handlers return response DTOs from Contracts directly, as required by [ADR-0018](adr/0018-handlers-return-contract-dtos.md).
Other applications may reference a microservice's Contracts project rather than its internal layers.
Web uses Minimal API with endpoints grouped by functionality under `Web/Endpoints/`.
Each endpoint group provides its own registration method, called through application setup from `Program.cs`.
The initial Web scaffold registers health checks; product endpoints appear with their corresponding functionality.
See [the backend project decision](adr/0013-clean-architecture-service-projects.md).

GET/read queries use Dapper and explicit SQL, mapping results directly into response DTOs.
Query handlers and DTO types must follow the existing project dependency rules.
Endpoints use the Shared endpoint-result convention and return Envelope bodies for successes and errors.
Expected business failures use the Result Pattern.
Contracts gains service-specific HTTP interfaces and typed clients under `Communication/`, following the [owner's examples](examples/http-communication/README.md).
See the [backend feature requirements](backend-development.md) for Shared 1.1.0 usage, remaining client requirements, and package-adoption checks.
The [CQRS decision](adr/0017-cqrs-and-direct-sql-queries.md) records command and query responsibilities.

## Desktop structure

Desktop uses the Model–View–ViewModel (MVVM) pattern.
Its project uses the owner-selected `LibreWPF.Sdk/0.1.0-preview.69` to support execution on macOS while retaining WPF.
The published SDK example keeps `TargetFramework` as `net10.0-windows`, `UseWPF` enabled, and `OutputType` as `WinExe`.
The [published SDK documentation](https://www.nuget.org/packages/LibreWPF.Sdk/) describes the portable runtime and default renderer.
The scaffold uses the default `ManagedPortable` renderer.
The pinned SDK's macOS build targets invoke a C compiler (`cc`) for their compatibility library; macOS setup instructions must include this prerequisite.
Its injected package references use `VersionOverride` when central package management is enabled, so `CentralPackageVersionOverrideEnabled` must remain enabled.
SDK-injected dependency versions follow the pinned SDK rather than central package-version entries.
These details were checked against the [published version's package archive](https://api.nuget.org/v3-flatcontainer/librewpf.sdk/0.1.0-preview.69/librewpf.sdk.0.1.0-preview.69.nupkg).
See [the desktop portability decision](adr/0015-librewpf-desktop-on-macos.md).
The initial scaffold still contains only the application entry point and an empty window.
The scaffold has one Desktop project; ViewModels and an MVVM library are deferred until the first UI behavior requires them.

## Local environment

Docker Compose runs the backend and its associated infrastructure.
The desktop application is installed separately on a user's computer.
The local PostgreSQL 18 server runs in one Docker container with a persistent Docker volume.
Each microservice has an isolated database with access controlled through database roles or users.
Each microservice uses one database login role shared by its application and migration containers.
That role can change its own database schema and read and write its own application data, without access to other microservices' databases.
It has no superuser, role-creation, or database-creation privileges.
PostgreSQL administration credentials are reserved for infrastructure initialization.
The initial environment contains the backend, PostgreSQL, and Seq; the broker and photo-file storage will be added later.
This staging preserves the [required broker for photo notifications](adr/0010-photo-removal-notifications.md).

Backend APIs publish to `127.0.0.1` by default: AuthService on port 5101, CatalogService on 5102, and FileService on 5103.
Bind addresses and host ports are configurable through environment variables.
PostgreSQL is reachable inside the Docker network without a published host port by default.

## Shared logging

All backend services must send logs to one shared Seq instance: AuthService, CatalogService, and FileService.
Each service identifies its logs through the `ServiceName` property.
All three services configure their Seq sink and readiness check to use this shared instance.
Containers reach Seq at `http://seq:80`; developers access its UI and HTTP ingestion endpoint at `http://127.0.0.1:5341`.
`SEQ_HOST` and `SEQ_PORT` configure the published host address and port.

## Database migrations

EF Core migrations manage database schema changes.
Each microservice's Dockerfile builds separate images for its application and migration execution.
Docker Compose runs application containers and separate migration containers.
Additional images and containers may be introduced when required.
Infrastructure scripts create PostgreSQL databases and roles separately from EF Core schema migrations.
Each Infrastructure.Postgres project owns its DbContext, entity configurations, and migrations when needed.
Each microservice's Dockerfile produces an EF Core migration bundle for the migration image.
AuthService now owns Account configuration and the `CreateAccounts` migration.
CatalogService and FileService retain empty DbContexts and migration bundles; EF Core may create their empty history tables.

Migration containers wait for PostgreSQL availability.
Each application waits for its own migration container to exit successfully before starting.
A failed migration prevents that application from starting; other microservices retain independent startup dependencies.
Database data survives ordinary container stop and start operations.
Subsequent migration runs use the existing EF Core migration history.
See [the migration execution decision](adr/0014-separate-migration-containers.md).

## Health checks

Each backend application exposes `/health/live` and `/health/ready`.
Liveness checks whether the application can respond independently of PostgreSQL and Seq availability.
Readiness connects to the application's own database using its runtime credentials and executes `SELECT 1`.
Readiness also requests the shared Seq `/health` endpoint.
Failure of either dependency makes readiness return HTTP 503 while liveness continues returning HTTP 200.
After both dependencies recover, the next successful readiness check returns HTTP 200 without restarting Web.
Health checks do not depend on the deferred broker or photo-file storage.
Docker checks application containers through `/health/ready` and PostgreSQL through `pg_isready`.
Initial Docker health-check settings are a 10-second interval, 5-second timeout, 3 failed checks, and a 30-second startup grace period.

## Local configuration

A local `.env` file at the repository root stays outside Git; the root `.env.example` is tracked in Git.
The template contains variable names, safe settings, and empty secret values.
Each container receives only the environment variables it needs.
Compose rejects missing database initialization settings with an error identifying the variable without exposing its value.
The shared environment uses `AUTH_`, `CATALOG_`, `FILE_`, `POSTGRES_`, and `SEQ_` prefixes.
Compose passes database settings to PostgreSQL and maps each backend's values to `Database__Host`, `Database__Name`, `Database__User`, and `Database__Password`.

The current PostgreSQL registrations read only named `ConnectionStrings` entries and do not consume `Database__*` values.
They provide no fallback or application validation naming individual database settings.
A shared entrypoint in each Compose file assembles the named connection string before starting the application or migration bundle.
It quotes passwords for Npgsql, preserves special characters, and executes the original service command through `exec`.
The [local connection-string instructions](local-development.md#backend-connection-strings) describe the input settings and runtime variables.

PostgreSQL initialization scripts run only against an empty data volume.
Subsequent startup preserves existing databases and roles without automatically changing their credentials.
Editing `.env` does not change PostgreSQL passwords already stored in an existing volume.
Credential changes require a separate explicit operation, to be documented in the implementation's operator instructions.

## Scaffold acceptance checks

- Build all three backend solutions.
- Start against an empty data volume, create isolated databases, and run each empty migration bundle.
- Verify that each microservice role cannot connect to another microservice's database.
- Restart without losing data or EF Core migration history.
- Verify that migration failure prevents its corresponding application from starting.
- Stop PostgreSQL and verify HTTP 503 from readiness while liveness remains HTTP 200.
- Restore PostgreSQL and verify readiness returns HTTP 200.
- Omit a required setting and verify a clear error without secret values.
- Build and run Desktop with an empty window on macOS and Windows.

These are acceptance criteria for the implementation; the design discussion has not executed these checks.

## Specification publication

At the owner's request, the discussion was synthesized into [implementation specification #29](https://github.com/godlevsk1y/nomnom/issues/29), labelled `ready-for-agent`.
The owner confirmed the acceptance boundaries and criteria during the discussion, including macOS Desktop execution through LibreWPF.
At publication, the discussion had prepared documentation and published the specification; application scaffolding, builds, and runtime checks had not started.
