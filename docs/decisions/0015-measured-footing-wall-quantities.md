# ADR 0015 · Geometric quantities for measured footings and walls

The first measured-element slice stores metric measurements and stable element IDs as optional project profile fields. It uses the existing workbook transaction and edit version. The evaluator derives one activity per measurement record through the dimensional assembly graph. Derived quantities remain rebuildable from the measurements, level elevations and formula version. Level edits recalculate dependent walls when quantities are opened.

A rectangular footing uses approved or measured dimensions and the count of identical footings. A masonry wall uses measured length, thickness, the difference between two saved elevations and the user's verified total non-overlapping opening area. The calculation reports gross, deductions and net separately. The wall fixture in the architecture brief resolves to 3.0153 m³. These quantities are geometric. Contract deductions, reinforcement, pricing and issuance belong to their later workflow stages.

The activity identity uses the element ID and activity kind. The trace contains the source reference, effective specification scope, graph values and formula version. Disabling a family hides its quantities from active review while retaining the input. Older projects open without the optional element list or a schema change.

Project-local types give standard dimensions a stable ID. Linked instances save matching dimensions and their type ID in the same transaction. A footing type provides length, breadth and thickness. Wall types provide thickness and structural member types provide breadth and depth. Length, count, level and source remain instance inputs except for the footing type's fixed length. New dimensions can be recorded as a new named type. This keeps earlier instances reproducible.

The rectangular column and beam activities use an entered approved clear length, measured section dimensions and count. The trace records the concrete volume basis. The approved detail must account for ownership at junctions before dimensions are entered.

Rectangular foundation excavation and PCC blinding are separate measured activities using independently entered dimensions, count and source. They remain unassigned unless explicitly mapped. The RCC family default does not price them. Overlap and contractual adjustments require reviewed inputs.

Foundation formwork uses rectangular contact face area. Backfill and disposal use separately entered rectangular volume measurements. Each has its own activity identity and uses an explicit specification. The estimator supplies the separate measurement evidence and reviews contractual coverage.

Area-based wall work has a separate activity using measured rectangular face lengths and breadths with an explicit area specification. Its inputs must already account for openings and shared portions.
