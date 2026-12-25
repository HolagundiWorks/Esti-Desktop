# 0043 Esti Takeoff measures into the project over a referenced drawing

Date 2026-12-25. Owner ESTI project maintainers. Accepted. Replaces the CSV handoff and the CAD Kit tools of [ADR 0042](0042-esti-takeoff-app.md).

Esti Takeoff opens the ESTI project (`.esti`). The estimator chooses an estimate and one of its items; the item's template and unit decide the pick tool (line, area or count), and every other size is typed or picked off the drawing. Each shape drawn becomes a measurement row of that item.

**The drawing is an external reference.** It is shown underneath, is not editable and is not stored in the workbook. Only the drawn points are stored.

**Row metadata.** `DrawingEvidence` gains `Xref` (the drawing's path below the project folder, or its file name alone) and `Parameter` (the measurement field the shape supplies). The existing fields hold the points, the scale, the typed sizes as factors and the SHA-256 of the drawing as measured, which flags rows taken from an earlier version. Such rows are not checked against the drawing register, and Nos may be other than one.

**Storage.** No schema change: the two fields are part of the draft payload. A build without them refuses to save a draft that holds such rows (it looks for a registered drawing), so nothing is lost silently. Saves reuse the draft version check, so neither app overwrites the other's newer draft.

**Limits.** Lump-sum, weight, steel and assembly items are not measured on a drawing. ESTI shows a drawn row's quantity and Nos but leaves its dimension columns empty; change the row in Esti Takeoff.
