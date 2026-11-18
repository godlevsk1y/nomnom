# Issue #31 verification

Local checks ran on macOS ARM64 on 2026-11-18.
The implementation covers repository preparation and PostgreSQL initialization for [issue #31](https://github.com/godlevsk1y/nomnom/issues/31).

## Environment

| Tool | Observed version |
| --- | --- |
| .NET SDK selected by `global.json` | 10.0.301 |
| Docker Engine | 29.8.2 |
| Docker Compose | v5.6.0 |
| Python | 3.9.6 |
| PostgreSQL image | `postgres:18` |
| Image digest | `sha256:2ea8630df176ad090ec92136dee850397c5af8781e4bcf2e4162593691c61bbc` |

## Local results

The current suite contains five PostgreSQL acceptance tests in `infra/tests/test_postgres.py`.
After removing the toolchain test, `python3 -m unittest discover -s infra/tests -v` passed all five tests in 22.924 seconds.
The initial implementation also passed a temporary .NET compilation check, which is no longer retained as an automated test.

| Check | Actual result |
| --- | --- |
| Initial shared SDK and C# compilation | Temporary library built with .NET 10, zero warnings, and zero errors. |
| Initial central NuGet versions | EF Core and the PostgreSQL provider restored without project-level versions. |
| Initial package overrides | An explicit `VersionOverride` restored and compiled with central management enabled. |
| Compose configuration | PostgreSQL 18, persistent storage, no published database port, and required health parameters passed. |
| Required settings | Every missing or empty initialization value caused a named error without revealing passwords. |
| Empty-volume initialization | Three databases and distinct login roles started successfully without product tables. |
| Own-database access | Each role created schemas and tables, altered tables, and inserted, read, updated, and deleted data. |
| Role restrictions | All privilege flags were false; actual role-creation and database-creation attempts failed. |
| Cross-microservice isolation | All six forbidden connections failed with database permission errors. |
| Authentication | Incorrect passwords failed; passwords containing quotes, backslashes, and dollars worked. |
| Configuration validation | Missing, invalid, conflicting, and administrator-overlapping identities failed without revealing passwords. |
| Persistence | Restart and container recreation retained sentinel data, databases, roles, and stored passwords. |
| Changed environment | Replacement passwords failed; changed database names were not provisioned. |
| Initialization logs | No supplied initialization password appeared in collected logs. |
| Secret-file exclusion | Git ignored `.env` and `.env.local`, but retained `.env.example`. |
| Shell syntax and whitespace | `bash -n` and `git diff --check` passed. |

Acceptance resources used unique project names, generated credentials, and isolated volumes.
The checks removed their resources after execution.
No developer database volume was used.

## Verification limits

CI was not run, and no remote publication occurred during these checks.
No persistent developer deployment was configured.
Application builds, EF Core migration containers, and Desktop execution belong to later tickets.
Initial package-override verification exercised NuGet compatibility; it did not establish LibreWPF runtime acceptance.
The retained suite checks PostgreSQL infrastructure; it does not compile .NET projects.

## Standards

An independent review compared `f13d243...4d66fed` against the repository's documented standards and the code-review smell baseline.
It found no documented-standard violations.
It identified one possible Duplicated Code smell: three tests repeated the password-disclosure assertion.
The review cleanup replaced those loops with the shared `assert_no_passwords` helper.
After that cleanup, all five PostgreSQL tests passed again in 22.944 seconds.

## Spec

An independent review compared the same diff against issue #31 and its parent specification #29.
It found no missing requirements, scope creep, or incorrect implementation.
CI and application execution remain unverified, as stated above.

Review totals: Standards had one low-priority finding, now resolved; Spec had zero findings.
