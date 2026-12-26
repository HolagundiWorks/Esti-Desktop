# ADR 0053: Live drawing database shared by ARTO and ARTO CAD

Status: accepted, December 2026. Owner: the project owner.

## Problem

Project details, levels, standard sizes, specifications and drawing quantities have to be the same in ARTO and ARTO CAD while both are in use, without export and import steps.

## Decision

A project folder holds three kinds of file: ARTO CAD's DXF drawings, one drawing database (`.artodb`) that ARTO CAD makes, and ARTO's project file (`.esti`).

- The database is SQLite in write-ahead mode, application ID `0x4152544F`, `user_version` 1. Both applications read and write it while open. ARTO CAD creates it; ARTO only links to it.
- `item(section, key, payload)` holds one JSON value per shared thing: `project/<field>`, `level/<name>` (elevation in metres), `height/<key>`, `wall/<code>`, `type/<group>/<code>` (sizes in millimetres), `spec/<code>` and `takeoff/<drawing id>`. Codes follow [ADR 0052](0052-component-codes.md).
- `revision(value)` is raised by triggers on every change. Each application looks at it once a second.
- Each application remembers what both agreed on at the last sync. What one side changed since then goes to the other. Where nothing was agreed yet, ARTO's own words win in ARTO, and the database wins in ARTO CAD. When both change one value between syncs, the one syncing second takes the other's.
- A project is metric or imperial (`project/project.system`), chosen once in either application and then fixed. Databases and projects of different systems do not sync.
- Building levels belong to ARTO once it has them; until then it takes the drawing's floors.
- Takeoff rows are written by ARTO CAD only. ARTO merges them into one estimate per drawing without a review step, matching rows by mark as in [ADR 0027](0027-linked-cad-drawing-push.md). Items, rates and typed rows are kept, and an approved estimate is left alone.
- ARTO waits while a page has unsaved entries or an estimate is open; ARTO CAD waits while a command is running.

The project schema is 12: it holds the link, the standards and what was agreed. An earlier version would have dropped them on saving, so it now refuses the file. The usual backup is made on upgrade.

## Consequences

- SQLite's write-ahead mode needs a local disk. A network share is not supported.
- A change to a row's form must be made in both applications, and a change older readers would misread raises `user_version`.
- ADR 0027's CAD Kit push file, with its review step, is unchanged.
