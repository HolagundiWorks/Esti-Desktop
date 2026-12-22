# 0027 Linked CAD drawing and push

Date 2026-12-22. Owner ESTI project maintainers. Accepted. Amends [0026](0026-esti-cad-kit-drawing-input.md).

A project may link one Esti CAD Kit drawing. ESTI opens it on request and, unless switched off, when the project opens. The kit's `ESTIPUSH` command writes the takeoff CSV beside the drawing as `<drawing>.esti-push.csv`. ESTI reads that file when the project opens, when its window is activated and on the Estimates page.

**Review before writing.** A push never changes the workbook by itself. ESTI lists added, changed and removed marks and writes them when the user chooses **Apply changes**. The CAD kit never opens or writes the `.esti` file.

**One estimate per linked drawing.** Applying updates that estimate in one transaction. Rows are matched by CAD mark; a matched item keeps its work item and pricing, rows typed in ESTI are left alone, and a CAD row whose mark left the drawing is removed. A mark whose unit changed is replaced. If the estimate's revision is approved or the estimate no longer exists, a new one is created and linked.

**Storage.** `CadDrawing` (drawing path, open-with-project, estimate id, last applied CSV hash) is optional JSON in the project profile, so there is no schema migration. The path is absolute: after moving the drawing or the workbook to another computer, choose **Change drawing**.
