# Server-side authentication sessions

Accounts stores authentication sessions in PostgreSQL and issues an opaque random token after successful login and password validation.
Accounts stores only the token's hash; clients use the token for the fixed 720-hour session lifetime without refresh tokens.
The owner chose this mechanism over JWTs to simplify session revocation and current-role validation under the [immediate access revocation requirements](0004-immediate-access-revocation.md).

Catalog and Photos synchronously validate every protected request with Accounts, without caching access decisions between requests, and enforce permissions locally.
The owner accepted the extra network call and temporary loss of protected operations during Accounts outages to retain immediate access enforcement.
