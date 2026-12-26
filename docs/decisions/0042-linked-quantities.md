# ADR 0042: Linked quantities between estimate items

Status: accepted, December 2026. The opening rule choices are a proposal (D-17) until checked against the edition in force.

## Context

One wall gives masonry, plaster and paint. Entering the same dimensions three times invites differences between them.

## Decision

- An item may carry a link to another item of the same estimate (`DraftItem.Link`). Its linked rows are rebuilt from the
  source by `LinkedQuantities.Apply` whenever a draft is saved, and are marked with the source row (`MeasurementRow.LinkedFrom`).
- A link from a wall takes length x height; a link from a linked item copies its rows.
- Openings follow IS 1200 (Part 12) 1976, clause 3.8, as chosen for each link, or are deducted in full.
- The links are stored in the draft's JSON; the workbook schema is unchanged.
- Added 2026-12-25: a slab or floor can be the source. A linked floor or ceiling takes length x width, for one surface or two, and
  cut-outs are deducted in full (proposed rule D-18). A drawn slab row gives its plan area without the thickness.
- Added 2026-12-25: a source's linked items can be saved as a named chain in the company folder (`link-chains.json`) and added to
  another item of the same kind. A chain holds descriptions, templates and link choices, not quantities or rates.

## Consequences

Approved and priced drafts hold ordinary quantities, so reports need no change. A build without this change keeps the last
quantities but drops the links when it saves. Jambs, soffits and sills of large openings, reveal widths and door frames are
left to the person measuring. BIS lists the 1976 edition as withdrawn with a revision in draft.