# Product and workflows

ESTI is a native Windows workspace for architects, civil engineers, quantity surveyors and contractors. It brings spreadsheet-style measurement, departmental or custom rates, auditable calculations and drawing evidence into independent offline projects. A complete traditional estimate works with manually entered measurements. Drawing takeoff and parametric assemblies extend that workflow. The scope covers estimates, quantities, pricing and reporting. CAD authoring, structural design, accounting, ERP, scheduling and site management sit outside the product scope. AORMS can integrate through documented interfaces as an option.

## Ownership and navigation

| Area | Owns | Examples |
| --- | --- | --- |
| Projects | Project-specific inputs, evidence and history | Parties, buildings, drawings, estimates, revisions and pinned resources |
| Resources | Reusable, versioned construction knowledge | SOR catalogues, work definitions, materials, labour, equipment, specifications, templates, formulas and rules |
| Settings | Local application preferences and defaults | Organisation profile, recent projects, appearance, units, currencies, precision, storage, backup and reporting |
| Engines | Derived values and diagnostics | Quantity, unit conversions, rate, amount, subtotals, adjustments and provenance |
| Reports and views | Presentation of a selected consistent result | Abstracts, BOQ, measurement sheets and evidence reports |

A project may contain multiple estimate scopes. Preliminary, detailed, civil, services, interior, tender, revised, supplementary and comparative are estimate types. A **revision** is an editable working version or frozen issue of one estimate. An **estimate item** is a revision-specific use of a reusable work definition or a custom item. A **measurement** is one signed contribution to an estimate item. A **construction element** is a logical object that can generate quantities for several work items. An **abstract** is the priced summary. A **BOQ** is the issue schedule.

## Project lifecycle

1. Create a project with a name and save location. Offer optional code, description, address, client, consultant, registration, currency, units, rounding and SOR edition. Keep a simple path for small projects.
2. Reopen with format, integrity and compatibility checks. When recent-project support lands, register only successful opens and let users locate missing files, remove entries from active view or duplicate a project. Archive should preserve the workbook and its history. Duplication creates an independent project identity with intentional dependency handling. Concurrent sessions use optimistic record versions and short write transactions. Explicit read-only inspection is available.
3. Add optional buildings, floors, rooms, zones and work packages. Use locations for grouping and filtering. Measurements retain a single authoritative home under their estimate item. Project overview totals require an explicit selection of contributing scopes, especially where estimates represent alternatives.
4. Create an estimate and a draft revision. Organize work by customizable packages and chapters. Add a custom item or pin a work definition and rate from Resources. Add manual measurements first, then use drawings and relationships as those features become available.
5. Review quantities, missing rates and other diagnostics. Inspect rate sources, calculate the abstract and prepare priced or unpriced BOQs. Preview or export from a consistent snapshot.
6. Validate and approve a revision when approval is available. Later changes start a new draft with lineage. Keep the issued result reproducible and show quantity, scope and price changes in comparisons.
7. Back up or export portable copies using the permission and integrity rules for attachments and resource definitions.

Each project should travel with the definitions and versions needed for its estimates. External drawing references retain identity and a visible missing or stale state when unavailable. Licence and rights metadata travels with reusable content. The [current user guide](user-guide.md) lists the subset available today.
