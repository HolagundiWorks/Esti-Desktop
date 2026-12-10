# ADR 0018 · Element quantities and CAD takeoff drafts

New building-item drafts copy geometric inputs into their unit-compatible measurement templates when the inputs are available. A positioned opening remains a separate deduction row. Documented net quantities and contract quantity overrides keep a direct quantity template. The draft owns its copied measurements and previous revisions remain reproducible.

Wall finish assignments identify a face, layer, saved area-based specification, measurement reference and explicit geometric deduction basis. A layer can use its gross face or deduct all measured openings. The assignment does not encode a departmental deduction rule. Stairs use measured inclined waist dimensions. Fabricated members use approved mass per length. Rectangular glazing and ACP use measured panel dimensions.

Creating an estimate from measured elements snapshots quantities and source evidence in new measurement rows. The workbook transaction checks the project edit version and pins only the explicitly selected, dimensionally compatible catalogue work. Other rates require review. The estimator reviews contract quantities and composite rate coverage through the existing draft and pricing workflow. Later geometry edits leave previously created estimates and approved revisions reproducible.

The WinUI estimate register starts new estimates from building items by default. The building-item path reads saved specifications at their effective assignment scope and stores the building and level as the estimate grouping. It accepts an unfrozen project library. Manual and frozen-specification estimates remain explicit alternate entry points.

Estimate review accepts a documented specification override for an individual generated activity. The item must be saved in the project and dimensionally compatible. The draft retains the original measurement and assignment trace alongside the override and pins its rate version when available. Related SOR work alone does not generate additional charges.

The CAD companion CSV adapter previews one drawing's declared quantities. It preserves the source handle, geometry fingerprint, inputs and basis, plus a hash of the exact CSV bytes. The import creates a separate unpriced draft and records its file hash in the project. Duplicate marks in a batch and repeat imports of the same file are rejected. A revised export remains a separate draft for comparison. This adapter consumes quantities already measured in CAD and performs no scale inference.
