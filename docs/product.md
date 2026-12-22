# Product and workflows

ESTI is a native Windows workspace for architects, civil engineers, quantity surveyors and contractors. It brings spreadsheet-style measurement, departmental or custom rates, auditable calculations and drawing evidence into independent offline projects. A complete traditional estimate works with manually entered measurements. Drawing takeoff and parametric assemblies extend that workflow. The scope covers estimates, quantities, pricing and reporting. It also covers tendering, running bill checks and additional work approval. ESTI-Builder, the contractor's edition, adds project schedules, purchase orders and stock, and Esti Admin manages the company and shares its projects on the office network. CAD authoring, structural design, accounting and ERP sit outside the product scope: bills carry no taxes, deductions or payment records. AORMS can integrate through documented interfaces as an option.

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

1. Create a project with a name and a save location. Enter optional project identifiers, scope and parties. WinUI can copy party details from the office directory into the workbook.
2. Reopen with format, integrity and compatibility checks. Recent projects record successful opens when enabled. Users can locate missing files, archive entries without deleting workbooks, duplicate projects or open them read-only. Concurrent sessions use optimistic record versions and short write transactions.
3. Organize estimate items by package and chapter, and label measurements by location. A future project overview requires an explicit selection of contributing scopes before combining estimates.
4. Create an estimate and draft revision. Add a custom item or pin a work definition and rate from Resources. Enter manual measurements, or use drawing takeoff and assemblies in the WPF baseline.
5. Review quantities, missing rates and other diagnostics. Inspect rate sources, calculate the abstract and prepare priced or unpriced BOQs. Preview or export from a consistent snapshot.
6. Validate and approve a revision. Later changes start a new draft with lineage. The WPF baseline can compare approved revisions and tender returns.
7. Back up or export portable copies using the permission and integrity rules for attachments and resource definitions.

Each project should travel with the definitions and versions needed for its estimates. External drawing references retain identity and a visible missing or stale state when unavailable. Licence and rights metadata travels with reusable content. The [current user guide](user/manual.md) lists the subset available today.
