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

Endpoints must return the Shared endpoint-result abstraction requested by the owner as `EndpointResult`.
Use Shared's response construction and error mapping rather than defining competing response wrappers in NomNom.
Every API success and error response must carry a Shared `Envelope` or `Envelope<T>` body.
Middleware-generated responses, validation errors, authorization failures, rate-limit rejections, and unexpected application errors follow the same format.

Operations without business data return a successful Envelope with an acknowledgement DTO or an empty result supported by the shared client.
Do not return HTTP 204 for these API operations because HTTP 204 cannot carry an Envelope body.
Preserve meaningful HTTP status codes and headers, including `WWW-Authenticate` and `Retry-After` where required.
Transport status and Envelope error classification must agree.

### Shared API compatibility

The inspected godleback-shared source exposes an `EndpointResults` factory returning ASP.NET Core `IResult`.
It does not currently expose a concrete `EndpointResult` return type.
Confirm the selected package API before implementing the owner's required endpoint-result convention.
If a concrete `EndpointResult` type is required, the Shared library owner must supply it.

The inspected factory does not map errors to HTTP 401, 403, 429, or 503.
Its `NoContent()` method returns HTTP 204 without an Envelope.
Implementation must supply the required Shared-supported response and status mappings instead of copying those incompatible behaviors.
Shared library changes belong to the library owner under the [existing package rules](development-foundation.md#shared-libraries).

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
