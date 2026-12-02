# ADR 0008 · Quarterly RateCard and contractor agreements

Accepted 2026-12-02. Owner ESTI development.

The app needs an offline catalogue for financial-year quarterly rates and a separate set of accepted rates for each project's contractors. The supplied CSV files provide the bundled `2026-27-Q1` catalogue. Main versions use Q1 through Q3 and can be created from validated full-catalogue CSV changes. Existing resource library editions and pinned snapshots retain their original labels and rates.

Main versions and the office directory are local app data so a user can reuse them across projects. Schema 8 stores agreement drafts and frozen schedules in the project workbook. Each frozen schedule retains its selected work specifications, source references and accepted rates. Its suffix is unique within the project. RateCard can display the derived rates while the project is open. Carry the applicable main version files to reproduce the full derived catalogue on another installation.

Alternatives considered were publishing contractor rates as global catalogue versions or storing agreements beside the workbook. Workbook storage keeps accepted rates and contractor schedules together through backup and restore. The existing estimate resource library remains available for custom imports and legacy pins.

Verify CSV round trips, rejection of invalid versions, stale draft protection, frozen agreement immutability, independent contractor schedules, and derived rates with the bundled work fixture.

Project creation copies the selected office client and contractor details into optional fields in the existing workbook profile JSON. The project keeps this snapshot when the office directory changes, which keeps portable workbooks self-contained. A project requisition reference stays separate from the directory reference. Existing profiles and workbooks that omit these fields remain readable.

## Calendar quarters and contractor revisions

New main versions use `YYYY-Q1` through `YYYY-Q4`. The five supplied PWD PDFs populate the local `2026-Q1` catalogue. Older financial-year IDs remain readable for existing workbook references.

A workbook assigns a project-local contractor code, starting at `C01`, when it first saves that contractor's agreement. Freezing creates a version such as `2026-Q1-C01-A`. Starting a revision copies the last frozen rates into a draft. Freezing the draft advances the suffix for that contractor and quarter while keeping the prior frozen schedules available in RateCard. The code and history are optional additions to the existing schema 8 agreement JSON. Older frozen IDs stay with their original snapshots.
