# ADR 0035: Optional company sign-in

Status: accepted, December 2026. Users are now managed in Esti Admin ([ADR 0040](0040-connector-app-and-storage-modes.md)), and the same users sign in over the office network.

## Context

A company folder holds client data that not everyone using the computer should open. ESTI works without accounts by default
([ADR 0001](0001-native-offline-and-workbooks.md)).

## Decision

- Sign-in is off until a company creates its first administrator, and works offline.
- Users are kept in `company.db`, the company's SQLite database, with salted PBKDF2-SHA256 password hashes (600,000 iterations).
- Each user is a viewer, estimator, manager or administrator; ESTI checks the role before the command it guards.
- Administrators add and remove users and set roles. Anyone signed in can change their password or lock the company.

## Consequences

This controls who may use a company in ESTI. It does not encrypt project files, and someone who can write to the folder can
remove `company.db`. Removing that file is also the way back in if every password is lost; it loses the users, not the projects. Encryption needs a separate decision.
