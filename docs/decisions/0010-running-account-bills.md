# ADR 0010 · Running account bills and estimate rate versions

Accepted 2026-12-02. Owner ESTI development.

A contractor's frozen agreement fixes the work specifications and rates that the contractor is paid at. An estimate is priced from an SOR rate version. ESTI needs to bill executed work against the agreement, keep earlier bills unchanged, and state which version prices each document.

## Decision

Schema 9 adds an `ra_bill` table to the project workbook. Each row holds one running account bill for a contractor as JSON, with its number, a final flag and an optimistic version. `UNIQUE(contractor, number)` keeps bill numbers sequential per contractor. A partial unique index allows only one draft per contractor.

- **Version:** a bill records the frozen agreement version current when it was started, such as `2026-Q1-C01-A`. It is priced at that version's agreed rates, falling back to the base SOR rate where no override was agreed. A later agreement revision prices later bills only.
- **Measurements:** each bill item is an agreement item with measurement-book rows. Items use the same templates and calculator as estimates, so the unit sets the dimensions.
- **Finalising:** this stores the priced lines with the certifying name and time. Final bills cannot be edited. Later bills take their previous quantities and amounts from those stored lines, not by repricing, so a certified bill never changes.
- **Drafts:** a draft can be saved or discarded. Finalising requires every measured item to have a valid quantity and rate.

An estimate's SOR rate version is an optional `RateVersion` property in its existing draft pricing-policy JSON. New work items are pinned from that version. Older estimates without it fall back to the edition of their pinned works. This needs no schema change.

The agreement can be filled from an approved estimate. Each pinned SOR work, identified by the row ID recorded in its pinned source, becomes an agreement item at the agreement's base version, with no override.

## Alternatives considered

- **Bills in agreement JSON:** storing bills inside the agreement JSON would make each bill save rewrite the agreement and tie bill history to agreement revisions.
- **Recomputing earlier bills:** this would change certified amounts when an agreement is revised or a template changes.
- **Separate files beside the workbook:** this would break the self-contained project and its backup.

## Consequences

Opening a schema 8 workbook for writing makes the usual sibling `.schema8.<id>.estibak` backup, then adds the table and index in one transaction. Schema 8 workbooks still open read-only. Older ESTI builds reject schema 9 workbooks, as for any later schema.

The WinUI preview exports running account bills to Excel and PDF. Deductions such as security deposit, tax and recoveries remain outside the current workflow.

## Verification

`RaBillTests` covers:

- previous, this-bill and up-to-date quantities and amounts at agreed rates
- one draft per contractor and final-bill immutability
- invalid items, units, dates and incomplete rows
- discarding drafts
- pricing later bills at a revised agreement while earlier bills keep their rates
- upgrading a schema 8 workbook with its backup

`MeasurementTemplateTests` covers choosing dimensions from the unit.
