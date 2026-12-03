# ADR 0016 · Approved-input reinforcement schedule

Footings, rectangular columns and beams may carry an optional reinforcement schedule in the existing measured-element profile. Each schedule records one approved drawing or BBS revision. Bar IDs stay stable across edits. Each row stores a unique mark, grade, diameter, shape reference, approved cutting length, count per member and approved unit mass.

Total count is the bar count per member multiplied by the saved count of identical members. Total cutting length is total count multiplied by approved cutting length. Total mass is total cutting length multiplied by approved unit mass. Calculations use decimal quantities and keep the source revision. This slice uses approved inputs only. It introduces no detailing rules, default grades, bar-mass tables or assumed bend, hook or lap allowances.

The schedule stores raw inputs and recalculates from them. The profile transaction rejects invalid schedules and duplicate marks. Existing workbooks open with no reinforcement until entered. A bounded CSV import previews an approved replacement schedule and preserves IDs for matching marks. Approval of priced quantities follows the estimate workflow.
