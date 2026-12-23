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

## Running bills

The same mapped items measure executed work in a running account bill. The bill keeps its own copy of the definition
and the executed dimensions, and saving writes them as measurement rows of the agreement items. An output matches an
agreement item by PWD work, by market code and rate type, or for an own description by the same words. An output that
matches none is shown as not billed, because it has no agreed rate. A build without this feature keeps the rows but
drops the dimension table if it saves such a draft bill.

## Consequences

Reports and pricing need no change. A related item deleted from the estimate stays deleted. To take a later definition
into an estimate, remove the mapped item and add it again.