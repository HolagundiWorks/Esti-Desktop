# ADR 0008 · Quarterly RateCard and contractor agreements

Accepted 2026-12-02. Owner ESTI development.

The app needs an offline catalogue for financial-year quarterly rates and a separate set of accepted rates for each project's contractors. The supplied CSV files provide the bundled `2026-27-Q1` catalogue. Main versions use Q1 through Q3 and can be created from validated full-catalogue CSV changes. Existing resource library editions and pinned snapshots retain their original labels and rates.

Main versions and the office directory are local app data so a user can reuse them across projects. Schema 8 stores agreement drafts and frozen schedules in the project workbook. Each frozen schedule retains its selected work specifications, source references and accepted rates. Its suffix is unique within the project. RateCard can display the derived rates while the project is open. Carry the applicable main version files to reproduce the full derived catalogue on another installation.

Alternatives considered were publishing contractor rates as global catalogue versions or storing agreements beside the workbook. Workbook storage keeps accepted rates and contractor schedules together through backup and restore. The existing estimate resource library remains available for custom imports and legacy pins.

Verify CSV round trips, rejection of invalid versions, stale draft protection, frozen agreement immutability, independent contractor schedules, and derived rates with the bundled work fixture.
