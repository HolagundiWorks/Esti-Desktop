# ADR 0017 · Host-linked wall openings

A measured masonry wall may hold a schedule of positioned rough openings. Each opening retains a stable ID, unique mark, source, offset from wall start, sill height and rough dimensions in metres. The schedule checks containment against the current host length and height and excludes overlapping rectangles. Touching edges are allowed.

A wall uses either its legacy aggregate deduction or its positioned schedule. Replacing a nonzero aggregate requires explicit confirmation and saves the new basis in the same transaction. Removing the last opening leaves a solid wall. The geometric assembly exposes scheduled area and produces the same wall activity ID on recalculation.

The optional schedule uses the existing profile payload and workbook edit check. A later change to host levels may invalidate an opening. Quantity review reports the geometry error until it is resolved. Independent contract deductions and finish surfaces are subsequent work.
