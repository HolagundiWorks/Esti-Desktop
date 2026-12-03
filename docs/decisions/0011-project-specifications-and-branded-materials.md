# ADR 0011 · Project specifications and branded materials

Accepted 2026-12-03. Owner ESTI development.

Engineers build a project specification list by selecting work from a quarterly RateCard or the local custom work library. The workbook keeps a copy of each selected specification, its unit, category and source. This list is the default scope for new contractor schedules. Existing agreement drafts, frozen schedules and certified bills retain their own snapshots. Older projects with no selected specifications retain the existing agreement picker.

Engineers can publish additional work to the local custom library and include it in the project list. Contractor requests contain only the selected agreement lines and leave quotation prices blank. The completed CSV is returned through the user's existing communication channel and can be applied to the selected draft. Contractor quotes are agreement overrides. They do not change the quarterly catalogue.

The local branded catalogues let users select an existing material or work and copy its description and unit, or use manual entry for an uncatalogued item. The brand, supplier reference and INR rate are entered separately. The record retains both the supplier reference and selected catalogue provenance. Branded materials can be pinned for rate analysis, and branded works can be pinned to price estimates or selected for project specifications. Brand is kept in the definition edition. Rates and specifications remain offline.

Project selections are optional fields in the existing profile payload. This keeps the SQLite schema unchanged. Writes use the workbook's existing optimistic edit version. Catalogue publication and project selection are separate operations, so an item published to the library remains available if a project save must be retried.

The WinUI specification wizard adds a review and freeze step before a new estimate. A frozen list is immutable. Creating an estimate from it checks the project edit version and saves the estimate, seeded work items and resource pins in a single transaction. Catalogue-backed selections retain the selected work definition and rate. Older selections without that snapshot seed unpriced work with the saved source and description. Existing estimates remain accessible for ongoing work. The WPF release baseline can seed from a list already frozen in WinUI.
