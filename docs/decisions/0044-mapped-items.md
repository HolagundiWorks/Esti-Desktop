# ADR 0044: Mapped items

Status: accepted, December 2026.

## Context

A wall is rarely one item: brickwork brings plaster and paint with it. The estimator should set up that connection
once and afterwards type only the sizes.

## Decision

- A mapped item is a company-level definition: named dimension inputs wired through the mapper's building and maths
  nodes into outputs, each naming a PWD schedule work, a market rate item with its rate type, or an own description.
  The graph only connects; no size is entered in it. It is stored in the company folder (`mapped-items.json`).
- Adding one to an estimate copies the definition into the estimate's mapper payload and adds one estimate item per
  output, pinned to the estimate's PWD rate version or priced from the market rate of that day. Editing or deleting
  the definition changes no estimate.
- The estimate holds the dimension rows (location, number, one value per input). Each row runs through the whole flow
  and writes one measurement row, quantity for one times the number, to every related item.
- A row that lacks a value is refused at save with the location named. Nothing is rounded before the row.
- A mapper graph that holds mapped items is marked version 3, which earlier builds refuse rather than misread. The
  workbook schema stays 11.

## Consequences

Reports and pricing need no change. A related item deleted from the estimate stays deleted. To take a later definition
into an estimate, remove the mapped item and add it again.