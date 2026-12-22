# ADR 0034: Additional work is approved before it is billed

Status: accepted, December 2026.

## Context

Work added to or omitted from a contractor's agreement needs the engineer's check and the client's approval before it
appears on a running bill. The two offices work offline in separate apps.

## Decision

- A request moves through Draft, Submitted, Checked, then Approved or Rejected. The contractor raises it, the office checks
  quantities and rates with remarks, and the office records the client's name, date and reference.
- A `.estiwork` file carries one request to the office and its decision back. A file for another project code is refused.
- More or less of an agreed item keeps the agreed rate. Omissions are negative quantities against an agreed item.
- Requests are stored in the project profile, like transmittals, so the workbook schema does not change.
- Approved work is added to the frozen agreement only when a bill is read or priced; the frozen version is never altered.
- Bills no longer accept a free-form additional item. Items added that way earlier are still carried.

## Consequences

An older ESTI that saves the project profile would drop these requests. Measurements are recorded as a note on each
item, not as a measurement sheet.
