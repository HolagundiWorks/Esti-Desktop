# ADR 0039: Connector to Supabase

Status: accepted, December 2026. Supersedes ADR 0036, 0037 and 0038.

## Context

Office staff share projects and the office exchanges documents with contractors. A separate server application and a separate
connector application made this hard to set up and follow.

## Decision

- No server or connector application. ESTI and ESTI-Builder have one optional **Connector** page that uses Supabase's web API.
- Supabase is the database server, hosted online or self-hosted in the office. Plain HTTP is accepted only for this PC, a
  machine name or a private network address.
- Each person signs in with their own database user and the publishable key; secret keys are refused and passwords are not
  written to disk.
- Row security separates the office, its listed staff and contractors. Staff share projects; a contractor reads and adds only
  their own documents.
- A shared project is one file, checked out by one holder. A database trigger refuses a change by anyone else and keeps the
  previous version.

## Consequences

The office runs the setup script and manages database users. A self-hosted database needs Docker, its own secrets and its own
backups. No live co-editing. Neon and other providers would need their own connector.