# ADR 0015 · Geometric quantities for measured footings and walls

The first measured-element slice stores metric measurements and stable element IDs as optional project profile fields. It uses the existing workbook transaction and edit version. The evaluator derives one activity per measurement record through the dimensional assembly graph. Derived quantities remain rebuildable from the measurements, level elevations and formula version. Level edits recalculate dependent walls when quantities are opened.

A rectangular footing uses approved or measured dimensions and the count of identical footings. A masonry wall uses measured length, thickness, the difference between two saved elevations and the user's verified total non-overlapping opening area. The calculation reports gross, deductions and net separately. The wall fixture in the architecture brief resolves to 3.0153 m³. These quantities are geometric. Contract deductions, reinforcement, pricing and issuance belong to their later workflow stages.

The activity identity uses the element ID and activity kind. The trace contains the source reference, effective specification scope, graph values and formula version. Disabling a family hides its quantities from active review while retaining the input. Older projects open without the optional element list or a schema change.
