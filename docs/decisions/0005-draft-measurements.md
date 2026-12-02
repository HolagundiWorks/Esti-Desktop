# ADR 0005 Draft measurements and units

**Status** Implemented for Phase 2.

Schema 5 adds one working revision per estimate. The draft payload stores package and chapter labels, stable item and row IDs, pinned resource references, template version, original input text, deductions, formulas and notes. SQLite saves the draft with an optimistic version check in one transaction. Calculations are derived from the saved inputs. Undo and redo write a complete prior or next state through the same version check and are available while the measurement window is open.

Manual inputs default to the canonical unit shown in the column. Explicit compatible suffixes override that input default. Length uses metres, area square metres, volume cubic metres and mass kilograms. Exact decimal factors convert supported units. Automatic quantity calculation applies no display or pricing rounding. Explicit ROUND expressions use midpoint-to-even. D-03 retains the remaining currency, price rounding and project defaults decisions for Phase 3.

Version 1 expressions operate on the current row's inputs and stable row references within the same item. References use the signed quantity of the target row. Formula evaluation is bounded by 512 characters, 32 levels of nesting and 64 active row dependencies. Results retain dimensions and report invalid, incomplete and negative-net states. Future revision approval must use these diagnostics as a gate.
