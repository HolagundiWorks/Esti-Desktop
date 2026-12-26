# ADR 0052: Component codes across the apps

Status: accepted, December 2026. Owner: the project owner.

## Problem

Drawings, schedules, specifications and estimates have to name the same door or window in the same way.

## Decision

Every app uses these names.

- **Type code:** a letter and a number, such as `D1` or `W1`, shared by all items of one size and design. `D` is a door and `W` a window.
- **Instance number:** floor, letter and a two-digit count, such as `GF-D03`, for one physical item. Floors are `GF`, `FF`, `SF`, `TF`, `4F`, `5F` and `B` for a basement.
- A code or number is kept once given. It changes only when the user changes it, or renumbers to close gaps.
- Specifications, schedules and estimates refer to the type code.

ARTO CAD assigns these codes now and keeps them in the DXF. Codes for steps, furniture, cabinets, fixtures and flooring are to be decided when each is built.

## Consequences

Other apps must read and show these codes as written and must not derive their own for the same item.
