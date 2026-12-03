# ADR 0014 · Versioned element family selection

The WinUI checklist uses the bundled `Catalogues/esti-elements-v1.json` pack. The bounded JSON reader validates the schema version, pack identity, version, source, licence and unique family IDs. New versions must preserve existing family IDs and remain available to projects pinned to them before an upgrade is offered.

The optional project profile extension stores the pack ID and version, family applicability, and references to saved project specifications. Disabling a family retains its assignment. An unavailable pack or specification is surfaced explicitly. Existing SQLite profile writes, transactions and optimistic concurrency apply without a schema migration.

This slice establishes project-level defaults. Scoped inheritance and measured element types and instances follow in separate slices. The checklist records configuration and creates no quantities or estimate lines.
