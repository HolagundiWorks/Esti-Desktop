# 0026 Esti CAD Kit is the drawing input

Date 2026-12-21. Owner ESTI project maintainers. Accepted. Amends [0012](0012-cad-kit-companion.md).

ESTI takes drawing quantities only from the Esti CAD Kit. The kit is a fork of TOQ-CAD-KIT, now kept in `cad-kit/` in this repository with its MIT licence and notices. It builds on its own and is not part of `Esti.slnx`, because it targets AutoCAD, BricsCAD and ZWCAD runtimes and needs host assemblies. ADR 0012 still holds for the contract: the drawing owns marks and geometry evidence, CSV exports carry draft quantities with an explicit basis, and ESTI never loads host assemblies or writes the CAD file.

**What changed.** The WinUI app no longer imports PDF or DXF drawings, calibrates pages or traces quantities. Its Drawings page is removed. Measured elements keep the **Saved drawing link** page, which only shows and clears a link saved by an earlier version, so a retained length or count is never stuck behind evidence ESTI can no longer renew. Workbooks keep embedded drawings, their hashes and approval checks, so approved history stays valid.

**Kit identity.** The product name is Esti CAD Kit. Ribbon tabs, dialogs, the DLL, bundle and installers use the new name and the takeoff command is `ESTITAKEOFF`. Internal namespaces (`HCW.*`), the other commands, the layer standard and the MIT copyright notice keep their names. Settings move to `%APPDATA%\Esti-CAD-Kit`; settings saved by the earlier kit are not migrated.

**Import review.** Before a CAD CSV becomes an unpriced draft, the review page compares its floors with the project's level names, refuses a file already imported by its SHA-256, and says when a known drawing identity arrives with changed content so the quantities are reviewed as a new revision. The project profile records the imported drawing identities (`CadTakeoffDrawings`). The field is optional JSON, so no schema migration is needed.

**Not removed yet.** `DrawingRenderer`, `DxfTakeoff`, their dependencies (PDFtoImage, PdfPig, SkiaSharp) and the legacy WPF host's drawing window remain because the WPF host still builds against them. Remove them with the WPF host.

**Element links (2026-12-21).** A measured element can take its length (metres) or count (nr) from a row of an Esti CAD Kit CSV. The element stores `CadRowEvidence`: drawing identity, instance mark, unit, quantity, the kit's geometry SHA-256, the CSV SHA-256 and the source handle. It is optional JSON on the element, so no schema migration is needed. The quantity must equal the element's length or count, a CAD link and an older PDF or DXF link cannot both be set, and one CAD row cannot feed two elements. The estimate draft carries the mark, drawing, source and geometry hash in its row notes. Choosing a later CSV flags a linked row whose geometry hash changed so it can be relinked. Area links remain open: elements have no single area input.
