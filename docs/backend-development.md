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
Command handlers return response DTOs from Contracts directly; Web adds the HTTP status and Shared Envelope.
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
ASP.NET transport rejections preserve HTTP 405, 413, and 415 and use the generic `BadRequest` classification.
Typed adapters accept these combinations; malformed JSON remains HTTP 400 with `Validation`.
HTTP 405 retains the `Allow` header.

### Shared 1.1.0 usage

The owner published Shared 1.1.0 with the required authentication, authorization, rate-limit, and service-unavailability errors.
The inspected `v1.1.0` tag points to commit `caacb91ce1bcc3ab4b85efe59dbfe010f5654048` in godleback-shared.
Use the following factories when returning expected failures through `EndpointResults.Error`.

| Error factory | HTTP status |
| --- | --- |
| `Error.Validation`, `Error.BadRequest`, `Error.Domain` | 400 |
| `Error.Unauthorized` | 401 |
| `Error.Forbidden` | 403 |
| `Error.NotFound` | 404 |
| `Error.Conflict` | 409 |
| `Error.TooManyRequests` | 429 |
| `Error.Internal`, `Error.Failure` | 500 |
| `Error.ServiceUnavailable` | 503 |

The four new factories have matching `ErrorType` values and preserve the existing Envelope response format.
Use `Error.Unauthorized` for invalid credentials or sessions and `Error.Forbidden` for insufficient permissions.
Use `Error.TooManyRequests` for rate-limit rejections and `Error.ServiceUnavailable` when a required service cannot be reached.
Keep service-specific error codes and messages in the owning service.

`EndpointResults.Ok<T>` and `Created<T>` still return `IResult` with an Envelope; no concrete `EndpointResult` type exists.
Use `Ok<T>(acknowledgementDto)` for successful operations without business data.
`NoContent()` still produces bodyless HTTP 204 and does not satisfy the application response convention.
Set `WWW-Authenticate` for authentication challenges and `Retry-After` for rate-limit rejections in the ASP.NET Core caller.
The error factory maps status codes but does not add these headers.

Sources at the inspected release commit: [error factories](https://github.com/godlevsk1y/godleback-shared/blob/caacb91ce1bcc3ab4b85efe59dbfe010f5654048/Godleback.Shared.Kernel/Errors/Error.cs),
[error classifications](https://github.com/godlevsk1y/godleback-shared/blob/caacb91ce1bcc3ab4b85efe59dbfe010f5654048/Godleback.Shared.Kernel/Errors/ErrorType.cs),
and [endpoint factory](https://github.com/godlevsk1y/godleback-shared/blob/caacb91ce1bcc3ab4b85efe59dbfe010f5654048/Godleback.Shared.Framework/Results/EndpointResults.cs).

### Remaining client compatibility requirements

Version 1.1.0 supplies the missing error mappings, but its response types and HTTP helper still require further library work.
Both [Envelope types](https://github.com/godlevsk1y/godleback-shared/blob/caacb91ce1bcc3ab4b85efe59dbfe010f5654048/Godleback.Shared.Framework/Results/Envelope.cs)
and [UnwrapEnvelopeAsync](https://github.com/godlevsk1y/godleback-shared/blob/caacb91ce1bcc3ab4b85efe59dbfe010f5654048/Godleback.Shared.Framework/Extensions/HttpResponseMessageExtensions.cs)
remain in Framework, which [references ASP.NET Core](https://github.com/godlevsk1y/godleback-shared/blob/caacb91ce1bcc3ab4b85efe59dbfe010f5654048/Godleback.Shared.Framework/Godleback.Shared.Framework.csproj).
The helper preserves deserialized remote errors and rethrows cancellation.
It still translates malformed bodies, absent results, and other exceptions into an internal error.
These outcomes do not distinguish invalid responses from failures during body transport.

The owner now permits Shared references from any NomNom project, including Framework in Contracts.
AuthService.Contracts uses the existing Shared Envelope directly and decodes it inside its typed adapter.
This preserves service-specific invalid-response errors and distinguishes transport failures, timeouts, and caller cancellation.
It does not copy Envelope definitions or change Shared source.
Desktop integration remains deferred.

### Package adoption

NomNom pins Shared Framework, Core, and Kernel 1.1.0 centrally in `Directory.Packages.props`.
The release API description above comes from source inspection, not a restored-package or application-runtime check.
The [dependency-adoption specification](https://github.com/godlevsk1y/nomnom/issues/54) defines the required consumer checks.

Inspect candidate package metadata and public APIs before adopting a release.
Pin exact versions centrally and add references only where their layer needs them.
Keep Contracts independent of the owning service’s Domain, Core, and Infrastructure.Postgres projects.
The owner permits Contracts to reference Shared Framework despite its ASP.NET Core dependency.
Verify that Desktop's resolved dependency graph has no `Microsoft.AspNetCore.App` requirement.
Build AuthService, CatalogService, FileService, and Desktop after adoption.
Verify error status codes, acknowledgement bodies, required headers, and transport behavior.
Record selected versions, actual build results, behavior checks, and remaining limitations in the implementation PR.
Do not add authentication features solely to demonstrate package compatibility.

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

AuthService.Contracts currently targets backend consumers; Desktop integration remains deferred.
The examples reference historical `Shared.*` namespaces; adapt them to the selected `Godleback.Shared.*` packages.
In Shared 1.1.0, the examples' `UnwrapEnvelopeAsync` helper still belongs to `Godleback.Shared.Framework`, which depends on ASP.NET Core.
The owner explicitly permits Framework in Contracts for this feature.
Do not duplicate Envelope definitions.
Verify the Desktop runtime dependency graph when Desktop integration is implemented.

## Implementation verification

Follow the [backend testing rules](backend-testing.md).
Verify business failures as Results and HTTP error Envelopes with the required status codes.
Verify direct SQL projections, filtering, and data consistency against PostgreSQL.
Verify HTTP communication with valid responses, remote business errors, invalid bodies, timeouts, unavailability, and caller cancellation.
Dependency doubles do not verify the production HTTP adapter; verify that adapter separately.
Existing scaffold responses require implementation work before they satisfy this document's complete response convention.
