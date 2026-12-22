# ADR 0037: Online link through Supabase

Status: superseded by [ADR 0039](0039-connector.md) before release.

## Context

The office and its contractors exchange documents and are not on one network. ESTI stays usable offline and without accounts.

## Decision

- Optional. The DB Manager (office) and ESTI Connector (contractors and remote staff) use a Supabase project the office owns, over its web API.
- Only documents a person chooses to send go online, up to 20 MB each, in one table. Projects, rates and users stay local.
- Each side signs in with its own online user and the publishable key. Row security lets a contractor read and add only their own
  documents; the office user, marked in the database, reads all and removes. The application refuses a secret key.
- The application never creates the Supabase project or its users. The office runs the setup script the DB Manager saves.
- The online password is not written to disk.

## Consequences

Documents are stored online readable by whoever administers the Supabase project. Other providers (Neon and others) need their
own connector. A received file is checked like any file opened from disk.