# ADR 0041: CAD Kit tools in the DXF takeoff

Status: accepted, December 2026.

## Context

The Esti CAD Kit measures inside AutoCAD, BricsCAD and ZWCAD. Users who load a DXF into ESTI need the same tools there.

## Decision

- The DXF takeoff has a menu bar with the kit's tools. The quantity rules are reimplemented in `Esti.Domain` (`CadTools`); the
  plug-in itself is not embedded because it depends on the CAD host.
- A drawing row keeps its shape and, new, the sizes that multiply it (`DrawingEvidence.Factors`, in metres). The quantity is still
  recalculated from the evidence.
- Rows go straight into the chosen work items of the draft estimate. The kit's grid, schedule, push and export commands have no
  equivalent, since the drawing is only read.

## Consequences

An ESTI build without this change cannot calculate a draft holding rows with sizes; it reports an incompatible takeoff rather than
a wrong quantity. Changes to the kit's quantity rules have to be made in both places. Junction deductions and the check that an
opening fits its wall are not done in ESTI.