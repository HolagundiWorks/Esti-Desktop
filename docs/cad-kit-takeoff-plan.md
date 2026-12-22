# CAD takeoff implementation plan

The Esti CAD Kit (cad-kit/, forked from TOQ-CAD-KIT; see [ADR 0026](decisions/0026-esti-cad-kit-drawing-input.md)) owns the CAD geometry, instance marks and draft quantities. ESTI bundles the CAD plugin as a companion and owns workbook estimating, rates and approvals.

| Slice | Workflow | Acceptance |
| --- | --- | --- |
| Grids and identity | Define levels in `MSCHED`. Draw separate full-brick, half-brick and beam guides. Snap measured wall or beam spans to the corresponding guide. | Each grid can be switched independently. Marks stay unique by floor, category and type. Reject off-guide and duplicate overlapping members. |
| Openings and masonry | Pick the opening span on a numbered wall or enter an offset and width in the Openings tab. Select a standard door, window or vent type, or a custom type. Record height and sill. | Two openings of 0.90 × 2.10 m and 1.50 × 1.20 m in a wall 20 m long, 2.75 m high and 230 mm thick yield 11.8013 m³. Reopen the DWG and see both openings. Reject overlaps and openings outside the wall. |
| RCC members and steel | Draw or pick rectangular columns, or copy a rectangle’s size to a new placement. Measure beams on their own guides and identify uniform-depth footing/slab outlines. Enter bar marks and approved schedule dimensions against the RCC member. | A 5 m × 230 mm × 450 mm beam yields 0.5175 m³ gross concrete. Eight bars at 2 m and 1.58 kg/m yield 25.28 kg. Each steel row retains its parent and specification/revision reference. |
| Rooms and finishes | Pick a simple room boundary, select its floor, and enter the room, floor finish and ceiling finish codes. | A 12.5 m² room produces linked floor and ceiling marks with two 12.5 m² rows. Reject self-crossing or invalid polygons. |
| BOQ and packaging | Export a draft CSV with drawing ID, mark, floor, type, quantity, unit, source handle, fingerprint and calculation basis. Bundle a host-specific CAD archive alongside ESTI. | Export rejects changed or erased source geometry. The original vendor-specific kit, notices and SBOM hash travel with ESTI. |
| Review and release | Verify the pilot in CAD using the synthetic fixture. Agree on the project catalogue and measurement profile, then add net RCC junction and opening deductions, formwork and any other profile-specific quantity rules. Stage an ESTI draft import with pinned mapping, duplicate protection and source revision review. | Reconcile a full basement estimate against the independently checked drawing and bar schedule. Gate workbook import on explicit acceptance of preview and revision changes. |

## Use the pilot

1. Set explicit units in model space and define floors in `MSCHED`. Select **TakeOff → ESTI Takeoff** or run `ESTITAKEOFF`.
2. Use **Grid** for each guide set. Use **Wall** or **Beam** to select a guide and snap to start and end points. Select the existing office brick thickness or enter a project-specific thickness and code. Enter the clear wall height or beam section size.
3. Open **Schedule → Openings** and choose **Pick from CAD** or **Enter manually**. For manual entries, offsets start at the endpoint drawn first for the host wall.
4. Use **Column**, **Concrete**, **Room** and **Steel**. Use **Floor** to measure slab concrete, soffit and edge formwork and optional finishes from one floor outline and its cut-outs. Open **Schedule** to find the RCC member mark before entering its steel. Save the DWG to retain marks and records. Choose **Export** for the unpriced CSV.
5. After a geometry change, use **Remove** to retire dependent marks first, then retire and remeasure the parent. Retirement reserves the sequence and keeps the underlying CAD geometry available.

Marks follow `FLOOR-CATEGORY-TYPE-001`. For example, `B1-OP-D2-001` identifies the first occurrence of opening type D2 on floor B1. A room’s finish marks use `-FL` and `-CLG` suffixes. The convention follows the BIM distinction between instance marks and reusable types. [Autodesk sequential tags](https://help.autodesk.com/cloudhelp/2024/ENU/RevitLT-DocumentPresent/files/GUID-F9B6BB41-CC51-49C8-A17D-DE0F16340E17.htm) · [Autodesk schedule filtering](https://help.autodesk.com/cloudhelp/2026/ENU/RevitLT-DocumentPresent/files/GUID-4E74B262-0555-4FBC-B26D-3F8B4A69A6AA.htm)

## Measurement basis

The pilot uses full opening deductions for masonry, gross geometry for concrete, room plan projection for both finishes, and count × approved cut length × specified nominal mass per metre for steel. Existing office wall settings and the CAD kit opening catalogue supply the presets. Other dimensions and codes come from the project’s specifications and bar bending schedule.

Confirm contract editions and amendments before adopting an Indian standards profile. The references to review include IS 1200 Part 2 for concrete, IS 1200 Part 5 for formwork, IS 1786 for reinforcement material and IS 2502 for bar bending and fixing. Authority-specific conformance remains under decision D-05. [BIS concrete measurement](https://standards.bis.gov.in/website/standard-details?encryptedId=eyJpdiI6ImlyT3ZFWXBBaTNRNUJsMWdib0Q0bnc9PSIsInZhbHVlIjoiSE1nOFpBUHRxVnZ2TlRVTGFXRlVlZz09IiwibWFjIjoiZmY3NjdjYTY2OGZlYjhlOGEyZjg0NjU4ZDdmZGQ2MmU2NGRiNjI1YWI4NDFkMzhlYmRjNTVjYzg4NzAwYWRiZSIsInRhZyI6IiJ9) · [BIS formwork](https://www.services.bis.gov.in/tmp/SR1200_5.pdf) · [BIS reinforcement product manuals](https://www.bis.gov.in/product-certification/product-specific-information-2/product-manualsmk/?lang=en) · [BIS bar bending and fixing](https://services.bis.gov.in/tmp/SR2502.pdf)

## Package

Pass the host-specific ZIP from the CAD kit build as `-CadKitBundle` to the ESTI builder. For example, use `-CadKitBundle ./Esti-CAD-Kit-AutoCAD-1.0.0-bundle.zip` with the existing portable or installer parameters. The ZIP is in `CAD-KIT` in the installed or extracted ESTI folder. Follow the CAD kit’s host installation instructions to activate it.
