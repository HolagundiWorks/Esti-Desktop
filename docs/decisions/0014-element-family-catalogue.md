# ADR 0014 · Versioned element family selection

The WinUI checklist uses the bundled `Catalogues/esti-elements-v1.json` pack. The bounded JSON reader validates the schema version, pack identity, version, source, licence and unique family IDs. New versions must preserve existing family IDs and remain available to projects pinned to them before an upgrade is offered.

The optional project profile extension stores the pack ID and version, family applicability, and references to saved project specifications. Disabling a family retains its assignment. An unavailable pack or specification is surfaced explicitly. Existing SQLite profile writes, transactions and optimistic concurrency apply without a schema migration.

Specification selection resolves from project to building, level, measured type and measured instance using stable IDs. A missing override inherits its parent. A saved override with a null work reference explicitly clears that scope. Saving validates family and level ownership and rejects duplicate scopes. Missing work references remain visible so they can be replaced deliberately.

## Family specification choices

Save applicability before editing a family's specification list. Persist the optional list of allowed project specification IDs alongside the existing project default in the project profile. An absent list retains legacy selection behaviour. An empty list offers no new specification assignments. Existing level, building, type and instance assignments continue to resolve until edited, preserving saved quantity and pricing provenance.
