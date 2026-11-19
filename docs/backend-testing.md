# Backend testing

This document records confirmed technical decisions for testing AuthService, CatalogService, and FileService.
Unresolved details remain design questions.

## Confirmed approach

Integration tests provide the primary regression checks for backend services.
Tests send HTTP requests, deserialize responses, and check the results.
The test stack uses stable xUnit v3 and Testcontainers.
Every test must use FluentAssertions.

## Test projects

Each backend application has its own integration test project under its `tests/` directory.
Test classes are grouped by operation.
Each service owns its application factory and test infrastructure.

| Application | Test project | Factory |
| --- | --- | --- |
| AuthService | `apps/AuthService/tests/AuthService.IntegrationTests` | `AuthServiceTestWebFactory` |
| CatalogService | `apps/CatalogService/tests/CatalogService.IntegrationTests` | `CatalogServiceTestWebFactory` |
| FileService | `apps/FileService/tests/FileService.IntegrationTests` | `FileServiceTestWebFactory` |

## Factory and database lifecycle

Each test class receives its own application factory through `IClassFixture<TFactory>`.
The factory derives from `WebApplicationFactory<Program>` and owns one PostgreSQL 18 Testcontainers container with one database.
It configures test database registrations through `ConfigureTestServices`.
Tests in the class run sequentially and share that container and database.

The factory starts PostgreSQL and applies the service's EF Core migrations through `MigrateAsync()` once before the class runs.
It then prepares Respawn for database resets.
Each test resets database data through Respawn before executing its Arrange phase.
Respawn preserves `__EFMigrationsHistory`.
After each reset, the factory restores mandatory reference data, such as the predefined Catalog tags.
Each test creates its own scenario data directly through a scoped DbContext during Arrange.
The factory disposes the application and its container after the class finishes.

This migration step prepares the test database inside the test process.
The [migration-container decision](adr/0014-separate-migration-containers.md) defines application deployment startup through separate migration containers.
These integration tests do not verify migration-container orchestration.

## Other microservices

Each integration suite tests one backend service with its own infrastructure.
Calls to other microservices use controllable test doubles whose responses are configured by the test.
The factory installs these test doubles through dependency injection in `ConfigureTestServices`, replacing production implementations of the dependency interfaces.
Each test can access the relevant test double and configure its responses.
These tests do not exercise the replaced dependency's production HTTP client; that client requires separate verification.

## Test class structure

Each test class explicitly implements `IClassFixture<TFactory>` and `IAsyncLifetime`.
Its constructor creates an HttpClient through the factory.
Its `InitializeAsync` method requests database reset and mandatory reference-data preparation from the factory.
Its `DisposeAsync` method disposes the HttpClient.

Tests follow Arrange, Act, Assert.
Helper methods for creating and saving scenario data live beside the tests that use them.

## Open technical decisions

- Test runner and application server selection.
- Factory configuration and application background work during tests.
- Reset of other microservices' test-double state between tests.

## Continuous integration

The [Linux CI workflow](local-development.md#continuous-integration) restores, builds, and runs Release tests for each backend solution.
It also runs the existing PostgreSQL acceptance suite in an independent job.
AuthService now includes its HTTP integration test project in `AuthService.slnx`.
CatalogService and FileService retain scaffolds without application tests.
The backend job runs AuthService tests with PostgreSQL 18 Testcontainers on the runner's Docker daemon.
Include each future test project in its service's solution so CI can discover it.
