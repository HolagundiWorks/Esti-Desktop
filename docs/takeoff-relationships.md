# Drawing takeoff and relationships

## Current drawing workflow

The takeoff and assembly workflows in this document run in the WPF baseline. The [migration roadmap](roadmap.md#winui-3-migration) tracks their WinUI port.

The [user guide](user/manual.md) covers the embedded drawing register, takeoff and replacement workflow. The ASCII DXF reader supports model-space points, lines, lightweight polylines with bulges, circles, arcs and bounded nested block transforms. Curves use one-degree chord steps. The viewport supports layer filtering, zoom, scrollbar panning and vector selection. Unsupported entities and paper-space entries are counted. Binary DXF, legacy polyline structures, tilted planes and array inserts require another adapter or a supported conversion.

PDF pages render at a bounded resolution with their aspect ratio preserved. The vector picker accepts straight-line paths on unrotated pages with an origin-aligned crop. Use manual raster tracing for rotated or offset crops, curves, scans and other pages where vector alignment cannot be confirmed. Calibrate with two visible reference points on the current page. Area requires a simple outline. Trace openings separately as deductions.

Original drawing paths are advisory. Revisions retain their embedded bytes and hashes. Selecting a linked row opens its recorded version for review. A newer registered version blocks draft approval until stale links are replaced or removed. Approved snapshots retain their original drawing evidence.

## Drawing register and takeoff

Register document identity, number, discipline and title, then immutable revisions with labels, dates, SHA-256 and attachment or external reference. Keep overlays separate from source content. Report missing or changed file references while retaining last recorded quantities and their stale status. Validate file signatures, sizes and parser workloads. Isolate native failures where practical.

- **DXF** uses a parser adapter, model space units with confirmation, layers, lines, arcs and polylines with bulges, nested block transforms and explicit unsupported-entity diagnostics. Show pan, zoom, fit, layer filters, hit testing, snapping and selection. Validate closed areas and holes, account for nonuniform scales and use spatial indexing and culling.
- **PDF** uses a page renderer and optional vector extraction, with manual tracing for raster pages. Record rotation, crop, region and page transform. Calibrate with a known real length and two selected points. The length factor is reference length divided by selected page distance. Area uses the square of the factor. Confirm the calibration before accepting a measurement and verify against a second reference where practical.
- **Workflow** previews the tool, selected geometry, quantity and unit before choosing a target item/location and confirming a link. Preserve original source hash, page/entity handle, geometry, method, calibration, raw value, unit and target. Revised drawing matches can be unchanged, changed, missing or ambiguous. Remap only after draft review. Preserve approved evidence exactly.

## Construction elements and relationships

A typed element combines parameters and geometry references. A wall can generate masonry, plaster and paint, with separate trade rules and faces. A room can generate floor, skirting and ceiling. A footing can generate excavation, PCC and RCC. Reinforcement requires explicit detailing inputs.

Support typed nodes and ports for constants, variables, measurements, geometry, arithmetic, conditions, openings, elements and work outputs. Validate types, cardinality and cycles during edge creation. Publish coherent changes from a topological evaluation and recompute dirty descendants. Pin templates by version and update by explicit review. A form workflow provides access to the same calculations as the native visual editor.

Use a unique key built from revision, graph instance, output port, target item and occurrence. Re-evaluation updates existing rows. Preview row removals and warn about potentially duplicate geometry without removing legitimate contributions to different trades. Broken sources and invalid graphs prevent final issuance.

The handbook’s synthetic wall example uses a 20 m wall, 2.75 m clear height, 3.69 m² of openings, 0.23 m masonry thickness and two finished faces. Expected masonry is 11.8013 m³. Plaster and paint each measure 102.62 m² under the example assumptions. Changing the wall length updates the same generated row IDs. See [verification fixtures](quality-release.md).
