# ADR 0007 Assemblies, interchange and local release

**Status** Implemented for the Phase 5–7 milestone.

Assembly version 1 uses explicit typed input and arithmetic ports for scalar, length, area and volume. An item owns its graph and one generated measurement row. The dependency view and node form edit the same candidate graph. The evaluator validates dependencies before publishing, reuses unchanged calculations during editing, and preserves the generated row ID on updates. Deleting an assembly removes its generated row after confirmation. Undo and redo apply to the entire change. Existing schema 6 draft payloads remain compatible because older items have no assembly and older rows use a false generated flag.

Approved issues compare by stable item ID within an estimate and currency. Tender rates match against the selected frozen issue, in its currency and each item's pricing unit. Tender returns are held in the review window. Export the review to retain it. Approval history reads the existing immutable issue snapshots. Formal review roles and extended override audit are deferred.

Portable project packages use two ZIP entries with a versioned manifest, project ID, byte length and SHA-256. Resource and assembly exchange use a typed JSON envelope with version and SHA-256. Checksums detect corruption. Resource import preserves rights, source and immutable versions and rolls back conflicts. Assembly templates are self-contained graphs. Portable packages preserve embedded drawing evidence, original source paths and the workbook's project identity.

The installer is self-contained for Windows x64. Separate RID lockfiles pin packaged app dependencies. The installer produces a CycloneDX inventory and includes notices available in the restored packages. Local testing covers Windows 11 x64. Public distribution requires separate sign-off on supported Windows versions, signing and redistribution rights.
