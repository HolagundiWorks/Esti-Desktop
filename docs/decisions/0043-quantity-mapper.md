# ADR 0043: Quantity mapper

Status: accepted, December 2026.

## Context

Estimators want to wire sizes to items the way node tools such as Grasshopper and Dynamo do, once the specifications are chosen.

## Decision

- ESTI draws its own canvas in WinUI; no node editor library or scripting engine is added.
- The graph is stored per estimate in a new table, `estimate_mapper` (workbook schema 11, backed up before upgrade).
- The calculation is in the domain (`QuantityMapper`). Values carry units and are decimal; nothing is rounded before the row.
- Each wired item node writes one row, marked `MeasurementRow.MappedFrom`, whenever the draft or the mapper is saved.
  A wired node without a value leaves a row that reports itself, so the estimate cannot be approved with it.
- Tender copies keep the quantity and drop the mapper marks.

- Wall, slab, column, opening and deduction nodes are part of the same domain calculation. Masonry loses openings in full;
  plaster deductions follow the choice on the node (decision D-17).
- A drawing node stores the drawing, its hash, the layer and the figure measured there; saving checks the drawing still exists.
- Groups are kept in the company folder (`mapper-groups.json`) without item or drawing references.
- A graph that uses these nodes is marked version 2, which the first mapper build refuses rather than misreads.

## Consequences

Reports and pricing need no change. Projects saved by this version cannot be opened by earlier ones. An item's
assembly opens as a copy of its nodes that fills no item, because the assembly still gives that item its quantity.