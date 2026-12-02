# ADR 0004 Resource library and pinned work definitions

**Status** Implemented for P1.4.

Store reusable work definitions in a separate per-user SQLite database at `%LOCALAPPDATA%/ESTI/resources.sqlite`. This library has its own format identifier and schema version 1. It can evolve independently of preferences and portable projects.

Publishing assigns a stable definition ID and a sequential version under a write transaction. To revise a definition, the caller must supply its latest version. Every published version keeps its own name, unit, catalogue, edition, source, rights and UTC publication timestamp. For custom definitions, catalogue and edition are descriptive metadata. SOR catalogue ingestion is scheduled for P1.5.

Pinning copies a version into the project's schema 3 snapshot table, keyed by definition ID and version. Repeated pinning of the same version is idempotent. Opening a project, restoring its backup and duplicating it do not require the originating library. Existing pins remain available when later library versions are published.
