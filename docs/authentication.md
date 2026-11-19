# Authentication design

This document records the authentication design published as [implementation specification #52](https://github.com/godlevsk1y/nomnom/issues/52).
The [first-version requirements](first-version.md#sessions-and-access) define the existing session behavior.

## Scope

The design covers registration, sign-in, access validation, sign-out, and session changes after password changes or Account deletion.
Profile form design remains outside this scope.

## General implementation requirements

Apply the owner-confirmed [backend feature requirements](backend-development.md) to authentication implementation.
Use CQRS through `Godleback.Shared.Core`, the Result Pattern for business errors, and Shared endpoint results with Envelope response bodies.
Implement the session GET/read query with Dapper and explicit SQL that maps directly into its response DTO.
Keep transactional session changes on the command side.

Add `IAuthServiceCommunication` under `AuthService.Contracts/Communication/` and its typed HTTP implementation under `Communication/Http/`.
Follow the [owner's communication examples](examples/http-communication/README.md) for errors, options, startup validation, DI registration, and Envelope unwrapping.
Catalog and Photos use this interface for Accounts session validation.
Use Shared 1.1.0's `Unauthorized`, `Forbidden`, `TooManyRequests`, and `ServiceUnavailable` errors through `EndpointResults.Error`.
NomNom now pins Shared Framework, Core, and Kernel 1.1.0 for registration.
The owner permits Framework in Contracts; Desktop integration remains deferred.

## Confirmed decisions

- Preserve the existing session requirements, including the fixed 720-hour lifetime and immediate access revocation.
- Use no refresh tokens; users sign in again after session expiration.
- Use ASP.NET Core Identity's `PasswordHasher<Account>` to hash and verify passwords, with application-owned Account and session storage.
- Successful registration creates an Account without creating a session; the client then displays the sign-in screen.
- Successful sign-in creates a session.
- Use server-side sessions stored in Accounts' PostgreSQL database, with an opaque random token returned to the client.
- Store the token's hash with the session; the token contains no login or role.
- Use ASP.NET Core Rate Limiter for sign-in and registration requests; reject excess requests with HTTP 429 without permanently blocking the Account.
- Catalog and Photos validate every protected request through a synchronous HTTP call to Accounts, without caching access decisions between requests.
- Accounts confirms the Account identity, session validity, and current role; each executing service enforces its own operation permissions.
- An Accounts outage temporarily prevents protected operations without ending the client's session.
- Desktop persists the token using Windows DPAPI for the current operating-system user or macOS Keychain.

## Access validation

Accounts validates its own protected operations against its database.
Catalog and Photos pass the supplied token to Accounts and use the confirmed Account identity and current role.
They never trust an Account identity or role supplied separately by Desktop.
An access decision applies to its current request only.
An operation authorized before revocation or a role change may finish under the existing requirements.

Each protected request adds a synchronous dependency on Accounts and its database.
An access-check timeout or failure returns a temporary error instead of using an earlier access decision.
This implements the [immediate access revocation decision](adr/0004-immediate-access-revocation.md).

## Desktop token storage

Windows stores DPAPI-encrypted token bytes in a per-user application file using `DataProtectionScope.CurrentUser`.
macOS stores the token in Keychain.
Desktop accesses both implementations through one token-storage interface.
Selecting the macOS Keychain mode requires verifying LibreWPF packaging and application identity during implementation.

After restarting, Desktop retrieves the token and validates the session with Accounts before opening the catalog.
Network failure preserves the saved token and allows retrying validation.
Confirmed session termination clears the saved token and returns the client to sign-in.
Successful password changes preserve the current token and its original expiration time.

## Request limits

The first version runs one Accounts instance with rate-limit counters held in memory.
An Accounts restart resets these counters.
Running multiple Accounts instances requires reconsidering counter placement to preserve the intended limits.

- Sign-in: 10 requests per minute per client IP address.
- Registration: 5 requests per minute per client IP address.
- Rejection: HTTP 429 with the retry delay.
- Configure thresholds through application settings.

Clients behind the same public IP address share that address's limit.

## Implementation details

The published specification combines the confirmed decisions above with the implementation details developed during the design discussion.

### Token and session data

Generate each token from 32 cryptographically random bytes and encode it as Base64url.
Persist only its SHA-256 hash in Accounts; return the original token only in the successful sign-in response.
Send the token in the `Authorization: Bearer <token>` header.
Exclude passwords, token values, and Authorization headers from application logs.
Token-bearing responses use `Cache-Control: no-store`.

| Session field | Purpose |
| --- | --- |
| `Id` | Stable identity for this session. |
| `AccountId` | Reference to the owning Account. |
| `TokenHash` | Unique indexed hash used to find the session. |
| `CreatedAt` | Server-side sign-in time in UTC. |
| `ExpiresAt` | Creation time plus exactly 720 hours. |

A session is valid only while its Account is active and `ExpiresAt` is later than the server's current time.
Validation reads the current Account role rather than a role snapshot stored in the session.
Revoke a session by deleting its database row.
Background cleanup may remove expired rows; delayed cleanup never extends access.
Accounts' existing login uniqueness and Account retention rules remain applicable.

### Accounts API

| Method and path | Result |
| --- | --- |
| `POST /auth/register` | Validate registration fields, create a Chef or Manager Account, and return HTTP 201 without a session. |
| `POST /auth/login` | Validate credentials, create a session, and return HTTP 200 with the token, expiration, and current Account summary. |
| `GET /auth/session` | Validate the supplied token and return HTTP 200 with the session identity, expiration, Account identity, current role, and displayed name. |
| `DELETE /auth/session` | Delete the matching session and return HTTP 200 with an acknowledgement Envelope; an already ended session returns the same result. |

Desktop, Catalog, and Photos use the same `GET /auth/session` operation.
All four endpoints return Envelope bodies through Shared endpoint results, including failures.
The session response never returns the token or its hash.
The supplied bearer token authorizes access to its own session summary.
This is an application session API, not an implementation of the OAuth introspection protocol.
Profile password changes and Account deletion invoke session changes inside Accounts' existing application operations.

| Outcome | HTTP status and client behavior |
| --- | --- |
| Invalid registration data or missing required input | HTTP 400 with field errors. |
| Login already reserved by an Account | HTTP 409 explaining that the login is unavailable. |
| Unknown login, incorrect password, or deleted Account during sign-in | HTTP 401 with the same message: «Неверный логин или пароль». |
| Missing, invalid, expired, or revoked session on a protected request | HTTP 401; Desktop clears the session and returns to sign-in. |
| Valid session with insufficient permissions | HTTP 403 with the current role; Desktop updates available actions and preserves input as required. |
| Access state cannot be checked | HTTP 503; Desktop preserves the session and form input and offers retry. |
| Request limit exceeded | HTTP 429 with `Retry-After`; Desktop explains the delay without automatically resending the request. |

Use a finite, configurable timeout for access-validation calls.
Never convert an Accounts connection failure into HTTP 401.
Use an ASP.NET Core authentication handler to validate sessions and authorization policies to enforce each service's role rules.

### Passwords and session transitions

Apply the existing registration, login normalization, and password validation requirements.
Use `PasswordHasher<Account>` for password hashing and verification, including a hash upgrade when the component requests one after successful verification.
Desktop retains the session token after sign-in rather than saving the password.

| Event | Session changes |
| --- | --- |
| Successful registration | Create no session. |
| Successful sign-in | Create one new session without affecting existing sessions. |
| Ordinary sign-out | Delete only the current session. |
| Successful Profile password change | Save the Profile and password together; delete all other sessions and preserve the current session's original expiration. |
| Successful Account soft deletion | Mark the Account deleted and delete all its sessions in the same transaction. |
| Rejected Account deletion | Preserve the Account and its sessions. |
| Role change | Preserve sessions; subsequent validation reads the new role. |

Serialize sign-in, password changes, and Account deletion for the same Account using a database row lock inside each transaction.
Verify the relevant password and Account state while holding that lock, before creating or changing sessions.
Concurrent operations therefore cannot create a new session from an obsolete password after a completed password change.
Existing last-active-Administrator protection also applies to deletion and operator-driven role changes.

Desktop clears local token storage on voluntary sign-out even when server revocation cannot be confirmed.
It reports unconfirmed server revocation under the existing requirements.
Lost write responses and responses belonging to an earlier client session follow the existing first-version rules.
Token-storage failures receive an explicit explanation; Desktop does not fall back to plaintext persistence.

### Rate limiter and transport

Use separate fixed-window policies for sign-in and registration, with a one-minute window and no request queue.
Apply the confirmed per-IP limits before credential hashing.
If deployment introduces a reverse proxy, derive the client IP only from explicitly trusted forwarding proxies.
Keep session validation outside these sign-in and registration policies.

Deployment must protect all token-carrying network hops with TLS, including service-to-Accounts calls.
The existing isolated local-development HTTP endpoints remain a development exception.
TLS configuration remains deployment work; the current Compose scaffold does not provide it.

## Implementation order

1. Add Accounts and session persistence, migrations, password hashing, and transactional session transitions.
2. Add the four Accounts authentication endpoints and their rate-limit policies.
3. Add session authentication and role policies to Accounts, Catalog, and Photos, including the production Accounts HTTP client.
4. Add Desktop sign-in, registration, protected token storage, startup validation, and sign-out.
5. Integrate Profile password changes and Account deletion with transactional session changes.
6. Add and run AuthService HTTP integration tests and record remaining verification limitations in the implementation PR.

## Planned verification

For this authentication specification, the owner requires only AuthService HTTP integration tests against real PostgreSQL.
Follow the [backend testing approach](backend-testing.md) for the shared test infrastructure.
Do not add unit tests, other services' automated tests, separate HTTP-client test suites, or Desktop test suites for this work.
Verify the following observable outcomes:

- Login comparison and uniqueness follow the existing normalization and deleted-Account reservation rules.
- Registration creates a Chef or Manager Account with a password hash and no session.
Chef is the default; the registration API rejects Administrator.
- Successful sign-in creates independent sessions and stores no raw token or plaintext password in the database.
- A session works before its deadline and fails exactly at the 720-hour boundary without activity-based extension.
- Sign-out, password changes, Account deletion, and role changes produce the transition outcomes above.
- Concurrent sign-in, password changes, and Account deletion cannot bypass password or Account-state checks.
- Accounts rejects a revoked session on its next protected request and returns the current role after a role change.
- Accounts persistence unavailability produces a temporary failure rather than an invalid-session response.
- The eleventh sign-in request or sixth registration request from one IP exceeds its respective fixed-window limit.
- Repeating sign-out does not affect another session.

AuthService integration tests do not verify Catalog or Photos enforcement, the production Accounts HTTP client, or Desktop token persistence on either operating system.
Record those coverage limitations and actual execution results in the implementation PR.
These checks remain planned; this document does not record executed application tests.

## Specification publication

At the owner's request, the discussion was published as [implementation specification #52](https://github.com/godlevsk1y/nomnom/issues/52), labelled `ready-for-agent`.
The owner limited automated testing to AuthService HTTP integration tests against PostgreSQL.
Publication records the specification; authentication implementation, application test execution, and deployment verification remain future work.

## Sources and decisions

The [server-side session decision](adr/0016-server-side-authentication-sessions.md) records the mechanism and its trade-off.

Microsoft recommends the `PasswordHasher` class for password storage in new applications.
See [Hash passwords in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/consumer-apis/password-hashing?view=aspnetcore-10.0).
Microsoft documents [DPAPI persistence](https://learn.microsoft.com/en-us/dotnet/standard/security/how-to-use-data-protection) and [per-instance rate-limit counters](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0).
Apple documents [Keychain persistence](https://developer.apple.com/documentation/security/using-the-keychain-to-manage-user-secrets) and [macOS Keychain modes and application identity](https://developer.apple.com/documentation/technotes/tn3137-on-mac-keychains).
[OWASP session guidance](https://cheatsheetseries.owasp.org/cheatsheets/Session_Management_Cheat_Sheet.html) describes random opaque tokens and one-way server-side token storage.
[RFC 6750](https://www.rfc-editor.org/rfc/rfc6750.html) defines the Bearer HTTP authorization scheme and its transport protection.
