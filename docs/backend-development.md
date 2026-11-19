# Backend feature development

These owner-confirmed requirements apply to features in AuthService, CatalogService, and FileService.
The [development foundation](development-foundation.md) defines project boundaries; the [CQRS decision](adr/0017-cqrs-and-direct-sql-queries.md) records the read/write approach.
The rules below describe required implementation work, not functionality already present in the scaffolds.

## CQRS and Shared abstractions

Implement features using CQRS: separate commands that change state from queries that read state.
Use `Godleback.Shared.Core` for command, query, and handler abstractions.
Use the existing Shared abstractions rather than introducing another command/query framework.
Commands and queries use their owning microservice's PostgreSQL database.

The inspected Shared source provides `ICommand`, `ICommandHandler`, `IQuery`, and `IQueryHandler` under `Godleback.Shared.Core.Abstractions`.
Command handlers return `Result<TResponse, Error>` or `UnitResult<Error>` through the Shared interfaces.
For a query with expected business errors, use `Result<TDto, Error>` as its handler's response type.
`IQueryHandler` permits that response type through its generic parameter.

Commands coordinate domain rules and transactional changes through Core and Infrastructure.Postgres.
Keep business invariants in the owning service's domain model.
EF Core retains responsibility for schema migrations and transactional command persistence.

## GET requests and read queries

Implement GET/read queries with Dapper and explicit SQL against the owning microservice's database.
Map SQL results directly into the response DTOs.
Do not load domain entities through EF Core and then map those entities for these read operations.
Command-side reads needed to enforce domain rules remain part of command processing.

Place query handlers and their DTO types within the existing project dependency rules.
Infrastructure.Postgres owns database connection and transaction infrastructure.
Any required change to project references needs an explicit architecture decision rather than an implicit dependency in a feature.
Contracts retains no reference to Core, Domain, or Infrastructure.Postgres.

Use SQL parameters for request values.
List the required columns and align their names with DTO properties through explicit aliases where needed.
Pass cancellation through Dapper commands.
Preserve required consistency, authorization, filtering, and transaction outcomes when writing SQL projections.
Direct SQL does not permit reading another microservice's database.

## Result Pattern

Use the Result Pattern for every expected business failure.
Return typed Shared errors through `Result<T, Error>` or `UnitResult<Error>` as appropriate.
Examples include invalid input, missing records, conflicting logins, forbidden operations, expired sessions, and violated domain rules.
Do not throw exceptions to represent these expected outcomes.

Preserve stable error codes and useful messages across application and HTTP boundaries.
Handle unexpected infrastructure exceptions through centralized logging and error translation.
Do not expose exception details, credentials, or tokens in responses or logs.
Caller-requested cancellation remains cancellation rather than a business error or remote-service timeout.

## Endpoint results and Envelope

Endpoints must use Shared's `EndpointResults` factory and return ASP.NET Core `IResult`.
This is the library API for the owner's `EndpointResult` convention; NomNom must not define a competing `EndpointResult` wrapper.
Use Shared's response construction and error mapping rather than defining competing response wrappers in NomNom.
Every API success and error response must carry a Shared `Envelope` or `Envelope<T>` body.
Middleware-generated responses, validation errors, authorization failures, rate-limit rejections, and unexpected application errors follow the same format.

Operations without business data return a successful Envelope with an acknowledgement DTO or an empty result supported by the shared client.
Do not return HTTP 204 for these API operations because HTTP 204 cannot carry an Envelope body.
Preserve meaningful HTTP status codes and headers, including `WWW-Authenticate` and `Retry-After` where required.
Transport status and Envelope error classification must agree.

### Shared API compatibility

The central pin, `Godleback.Shared.Framework` 1.0.1, does not satisfy the shared response and client requirements.
Its package metadata identifies source commit `373b4d4c67260bd8a0c7219693aec32bd6875b71` in godleback-shared.
The following API details describe that version, rather than guarantees about future releases.

| Boundary | Version 1.0.1 behavior | Required support |
| --- | --- | --- |
| Endpoint results | `EndpointResults.Ok<T>` and `Created<T>` return `IResult` with an Envelope. No concrete `EndpointResult` type exists. | Keep the factory convention; no NomNom wrapper is needed. |
| Error statuses | `EndpointResults.Error` maps validation, bad-request, and domain errors to 400; not-found to 404; conflict to 409; other errors to 500. | Shared-supported error classifications and mappings for 401, 403, 429, and 503, preserving 400 and 409. |
| Required headers | ASP.NET Core callers can set response headers; the factory has no challenge or retry-delay parameters. | Verify that the mapped responses preserve `WWW-Authenticate` for challenges and `Retry-After` for rate limits. A new header API is not required. |
| Acknowledgement | `Ok<T>(acknowledgementDto)` produces HTTP 200 with a non-null result that the helper can unwrap. `NoContent()` produces bodyless HTTP 204. | Use an explicit acknowledgement DTO with `Ok<T>`; do not use `NoContent()` for application operations. |
| Client dependencies | Both Envelope types and `UnwrapEnvelopeAsync<T>` belong to Framework, which references `Microsoft.AspNetCore.App`. | Publish one client-neutral Envelope contract and HTTP helper usable by Contracts and Desktop. |
| HTTP unwrapping | The helper preserves deserialized remote errors and rethrows cancellation. It translates malformed bodies, absent results, and other exceptions to an internal error. | Distinguish invalid responses from remote business errors and body transport failures, while preserving caller cancellation. |

Sources: [endpoint factory](https://github.com/godlevsk1y/godleback-shared/blob/373b4d4c67260bd8a0c7219693aec32bd6875b71/Godleback.Shared.Framework/Results/EndpointResults.cs),
[error classifications](https://github.com/godlevsk1y/godleback-shared/blob/373b4d4c67260bd8a0c7219693aec32bd6875b71/Godleback.Shared.Kernel/Errors/ErrorType.cs),
[Envelope types](https://github.com/godlevsk1y/godleback-shared/blob/373b4d4c67260bd8a0c7219693aec32bd6875b71/Godleback.Shared.Framework/Results/Envelope.cs),
[HTTP helper](https://github.com/godlevsk1y/godleback-shared/blob/373b4d4c67260bd8a0c7219693aec32bd6875b71/Godleback.Shared.Framework/Extensions/HttpResponseMessageExtensions.cs),
and [Framework dependencies](https://github.com/godlevsk1y/godleback-shared/blob/373b4d4c67260bd8a0c7219693aec32bd6875b71/Godleback.Shared.Framework/Godleback.Shared.Framework.csproj).

The Shared library owner must supply the missing error mappings and client-neutral response boundary.
The client-neutral helper must expose decoding failures distinctly, or accept the caller's invalid-response error.
It must leave network failures and timeouts distinguishable to the typed adapter, including failures during body reading.
The adapter then supplies service-specific communication errors under the existing typed HTTP pattern.
Moving Envelope and its helper must retain one contract shared with backend response construction.
Do not copy these types into NomNom or add Framework to Contracts or Desktop.

Keep [prerequisite #54](https://github.com/godlevsk1y/nomnom/issues/54) open until a compatible package is available and adopted.
Do not implement authentication features to demonstrate compatibility or change the Shared source in this repository.
Shared library changes belong to the library owner under the [existing package rules](development-foundation.md#shared-libraries).

When the owner supplies a candidate release, inspect its package metadata and public API against every row above.
Pin the compatible package versions centrally and add references only where their layer needs them.
Keep Contracts independent of Domain, Core, Infrastructure.Postgres, and ASP.NET Core.
Verify that Desktop's resolved dependency graph has no `Microsoft.AspNetCore.App` requirement.
Build AuthService, CatalogService, FileService, and Desktop after adoption.
Record the selected versions, actual build results, header checks, transport checks, and remaining limitations in the implementation PR.
Build success alone does not establish response or transport behavior.

## Contracts/Communication

Add each service's typed HTTP communication interface under its Contracts project's `Communication/` directory when synchronous communication is implemented.
Keep HTTP implementation details under `Communication/Http/` in that same Contracts project.
Use the owner's [communication examples](examples/http-communication/README.md) as the structural reference.

| File | Required responsibility |
| --- | --- |
| `I<Service>Communication.cs` | Public typed operations returning DTOs through Result and accepting `CancellationToken`. |
| `CommunicationErrors.cs` | Stable service-specific errors for invalid responses, timeouts, and unavailable services. |
| `Http/HttpCommunicationService.cs` | Internal typed HttpClient implementation of the public communication interface. |
| `Http/<Service>Options.cs` | Required base address and request timeout. |
| `Http/<Service>Extensions.cs` | Configuration binding, startup validation, and typed HttpClient registration. |

Validate the base address as an absolute HTTP(S) URI and validate a positive timeout supported by HttpClient.
Apply the deployment's TLS rules when selecting the configured address.
Validate options at application startup.
Register the implementation through `AddHttpClient<I<Service>Communication, HttpCommunicationService>`.

Unwrap successful and failed Envelope responses into typed Results.
Preserve a remote business error when the response contains a valid error Envelope.
Translate malformed, missing, or incompatible response bodies into the service-specific invalid-response error.
Represent service unavailability and request timeouts as distinct communication errors.
Pass caller cancellation through without translating it into a timeout.
Dispose HTTP responses and pass cancellation to request execution and body deserialization.

Keep known HTTP access failures distinct from network failures.
In particular, an unavailable Accounts service must not become an invalid-session error.
Do not copy the example's `Error.Internal` classification if it would produce the wrong required HTTP status.
Do not automatically retry writes whose outcome may already have been committed.

### Client compatibility

Contracts interfaces, DTOs, and transport dependencies must remain usable by Desktop.
The examples reference historical `Shared.*` namespaces; adapt them to the selected `Godleback.Shared.*` packages.
The examples' `UnwrapEnvelopeAsync` helper currently belongs to `Godleback.Shared.Framework`, which depends on ASP.NET Core.
Do not introduce that backend-only dependency into Desktop through a Contracts reference.
Resolve reusable client-neutral Envelope types and HTTP helpers in Shared before sharing that implementation with Desktop.
Avoid duplicate Envelope definitions or an ASP.NET Core dependency in Desktop as a workaround.

## Implementation verification

Follow the [backend testing rules](backend-testing.md).
Verify business failures as Results and HTTP error Envelopes with the required status codes.
Verify direct SQL projections, filtering, and data consistency against PostgreSQL.
Verify HTTP communication with valid responses, remote business errors, invalid bodies, timeouts, unavailability, and caller cancellation.
Dependency doubles do not verify the production HTTP adapter; verify that adapter separately.
Existing scaffold responses require implementation work before they satisfy this document's complete response convention.
