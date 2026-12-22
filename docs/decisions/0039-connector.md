# ADR 0039: Connector to Supabase

Withdrawn in December 2026: the code was removed. See [ADR 0040](0040-connector-app-and-storage-modes.md). The record below is historical.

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
- Row security enforces four roles: administrator (named by the setup script), manager, estimator and viewer. Staff share
  projects, managers exchange documents, and a contractor reads and adds only their own.
- A shared project is one file, checked out by one holder. A database trigger refuses a change by anyone else, or from an
  earlier revision, and keeps the previous version.
- An application may save several connections.
- Company records (profile, engineers, logos, clients, contractors) are one shared row with a revision. A PC syncs by three-way
  merge against what it last agreed with that database; where both sides changed a record, the shared one wins.

## Consequences

The office runs the setup script and manages database users. A self-hosted database needs Docker, its own secrets and its own
backups. No live co-editing. Neon and other providers would need their own connector.

## Verification

`scripts/Check-ConnectorRoles.sql` checks the roles and the check-in rules inside a database. The role checks, including those for company records, passed on a hosted
Supabase test project in December 2026, where ESTI also signed in, added a staff member, and shared, checked out and checked
in a project. Company record sync from the app, ESTI-Builder, contractor sign-in and document exchange have not been tried
against a real database.
