# 0049 · Work calendar for the project schedule

## Context

[ADR 0032](0032-schedule-and-stores.md) counts task durations in calendar days, so work was planned on weekly days off and
holidays and finish dates came out too early.

## Decision

- Each project may have a **work calendar**: the weekdays worked and a list of holidays. A holiday is one day or a range
  of days, with an optional name.
- With a calendar, durations and float count working days. A task starts and ends on a working day; a "not before" date or
  project start on a day off moves to the next working day. A milestone falls on the first working day after the work it follows.
- A project without a calendar works every day, as before, so no saved schedule moves until the user sets one.
- No holidays are supplied. The user enters their own, because they differ by state, site and year.
- A company-wide calendar, half days, shifts and calendars for single tasks are later work.

## Consequences

The calendar is kept in the project profile beside the tasks. There is no workbook schema change. An earlier version of ARTO
or COBIT ignores the calendar and drops it if it saves the project. Dates remain calculated and are never stored.