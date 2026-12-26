# 0050 · Baselines, suppliers, stock value and material requirements

Date 2026-12-25. Owner ARTO project maintainers. Accepted. Extends [ADR 0032](0032-schedule-and-stores.md).

## Context

COBIT planned work and recorded stock, but could not show slip against an agreed programme, keep supplier details, value
stock, or say what an estimate needs to be bought.

## Decision

- A **baseline** is a named copy of the calculated start and finish of every task, kept in the project profile, at most 20
  for a project. It is never changed; it can be deleted. Slip is the later finish less the baseline finish, in calendar days.
- **Suppliers** are company records in `stores.sqlite`. An order keeps the supplier's name as text and also points to the
  supplier. Order PDFs and workbooks print the address, GSTIN and contact.
- **Stock value** is the moving weighted average of receipts and of adjustments that state a rate, for the whole company. Stock
  received without a rate takes the first known rate. It is a planning figure, not an account.
- **Material requirements** come from the rate analysis of an estimate's priced items: quantity × output for each material.
  Items without an analysis are listed, not guessed. A material is matched to a stock item by a saved link, or by equal
  code; units are converted only where a conversion exists.
- **Still to order** is what is required, less what was issued to the project, is on open orders for it, or is in stock.
  Draft orders count, so the same shortage is not ordered twice. Stock is shared, so two projects can each count it.
- `stores.sqlite` moves to its schema version 2. The first open copies it to `stores.sqlite.v1.<id>.bak` beside it, then upgrades.

## Consequences

The workbook schema is unchanged. An earlier COBIT refuses the upgraded stores file, and drops baselines if it saves the
project. Reserving stock for a project, supplier rate lists and purchase returns are later work.