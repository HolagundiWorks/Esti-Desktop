# ADR 0035: Optional company sign-in

Status: accepted, December 2026.

## Context

A company folder holds client data that not everyone using the computer should open. ESTI works without accounts by default
([ADR 0001](0001-native-offline-and-workbooks.md)).

## Decision

- Sign-in is off until a company creates its first administrator, and works offline.
- Users are kept in `users.json` in the company folder with salted PBKDF2-SHA256 password hashes (600,000 iterations).
- Administrators add and remove users. Anyone signed in can change their password or lock the company.

## Consequences

This controls who may use a company in ESTI. It does not encrypt project files, and someone who can write to the folder can
remove `users.json`. That file is also the way back in if every password is lost. Encryption needs a separate decision.
