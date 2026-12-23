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

## Consequences

Reports and pricing need no change. Projects saved by this version cannot be opened by earlier ones. DXF inputs, wall, slab
and opening nodes, and saved groups are not built.