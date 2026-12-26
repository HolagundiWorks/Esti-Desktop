# 0032 · Project schedule, purchase orders and stock

## Context

The company pages show projects, tenders and documents. Work on site also needs a programme and control of materials.

## Decision

- **Tasks and schedule** belong to a project and are kept in its profile inside the `.esti` file. A task has a name, a person
  responsible, a duration in calendar days, an optional "not before" date, the tasks it follows (finish to start) and a
  percentage complete. A task of no days is a milestone. Dates and the critical path are calculated, never stored.
- **Warehouses, stock items, purchase orders and stock movements** belong to the company, because materials are shared across
  projects. They are kept in `stores.sqlite` in the company folder, with its own schema version.
- Stock is the sum of movements. A movement is never edited or deleted; a mistake is corrected by an adjustment. Stock cannot
  go below zero, and receipts cannot exceed what was ordered.
- A purchase order is edited only while it is a draft. It is then ordered, received in parts or in full, or cancelled before
  anything is received.
- Quantities and rates are decimals, amounts follow the money rounding rule, and prices are in rupees.
- These are site and purchasing activities, so only ESTI-Builder offers them. ESTI keeps estimating, tenders, agreements,
  bills and transmittals. The shared code keeps any tasks already in a project file.

## Consequences

No workbook schema change. A version of ESTI older than this drops a project's tasks if it saves project details.
Working-day calendars followed in [ADR 0049](0049-work-calendar.md). Baselines, supplier records, stock value and material requirements followed in [ADR 0050](0050-site-planning.md). Other dependency types are later work.
