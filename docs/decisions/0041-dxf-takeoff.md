# 0041 DXF takeoff in the app, DWG left to the CAD Kit

Date 2026-12-22. Accepted. Amends [0026](0026-esti-cad-kit-drawing-input.md) and [0027](0027-linked-cad-drawing-push.md).

Users load an ASCII DXF on an estimate and take length, area or count from selected shapes into measurement rows. PDF drawings
are not loaded, and ESTI does not open, link or store DWG files.

- The drawing is embedded in the workbook as a numbered revision, so each row keeps its evidence for approval checks. The units
  are confirmed by the user, not taken from the file.
- A takeoff row cannot be retyped; it can be removed and taken again.
- The CAD Kit link is now to the `.esti-push.csv` file the kit writes, not to the drawing. A link saved with a DWG path keeps
  reading the push file beside it.

Not covered: binary DXF, splines and ellipses (left out and counted), and linking a DXF quantity to a measured element.
