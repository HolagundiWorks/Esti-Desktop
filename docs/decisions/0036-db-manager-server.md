# ADR 0036: DB Manager and server for several PCs

Status: superseded by [ADR 0039](0039-connector.md) before release.

## Context

Several people in an office work on the same company's projects. A project is an SQLite file, which can be damaged when two
PCs write to it over a network folder. The office also wants to connect an online database (Supabase, Neon or another).

## Decision

- One PC runs **ESTI DB Manager**, a separate application built from the same program (as ESTI-Builder is). It alone writes the
  company's database and shared projects.
- ESTI apps connect over TCP with TLS. The server makes its own certificate; clients are given its code and refuse any other.
  Each request carries the user's name and password.
- A user checks a project out, works on a local copy and checks it in. One holder at a time; the previous file is backed up.
- ESTI-Builder does not connect to an engineer's office server, which would give a contractor the office's projects.
- The office connects to an online database only from the DB Manager ([ADR 0037](0037-online-link.md)).

## Consequences

No live co-editing, and new projects reach the server only when added there. The server works while the DB Manager is open.
The certificate is stored in the company folder without a password; anyone who can read that folder can impersonate the server.
Without the online database, nothing leaves the office network.