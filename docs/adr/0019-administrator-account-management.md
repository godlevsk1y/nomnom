# Administrator Account management

Administrators can create, list, view, edit, and delete Accounts of every role through an administrative API, including other Administrators.
The owner chose Account administration over the catalog-only boundary in [ADR-0005](0005-catalog-only-administration.md).
The [initial implementation](https://github.com/godlevsk1y/nomnom/issues/68) provided the administrative API.
Editing includes Profile data, login, and role; deletion preserves catalog content and retains Account data for at least 336 hours before background cleanup.

Login changes preserve stable Account identity, authorship, and sessions while immediately releasing the previous login for reuse.
Administrator permissions remain subject to validation and last-active-Administrator protection; deleted Accounts remain inaccessible and cannot be restored.
Administrative password replacement does not require the target's current password, and API responses never expose passwords or password hashes.

The [implementation specification](https://github.com/godlevsk1y/nomnom/issues/68) records the API contract and verification plan.
