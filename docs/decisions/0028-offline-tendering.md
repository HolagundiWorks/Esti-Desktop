# ADR 0028: Offline tendering with bid files

Status: accepted (bid entry in ESTI and price-plus-criteria scoring chosen by the owner). The evaluation rules are proposals (D-16).

## Context

An engineer's office estimates from its own rates, invites several contractors to price the same work, and compares rates, remarks and proposed changes. ESTI has no accounts or server.

## Decision

- A tender is made from an approved estimate revision. The tender file (`.estitender`, JSON) holds items, specifications, billing quantities and measurement sheets, and no rates, resources or drawing links.
- A contractor opens it in ESTI, adds rates, remarks, specification proposals, omissions, added items and measurement changes, and returns a bid file (`.estibid`, JSON) that carries its tender.
- Import treats a bid as untrusted: it must answer the same tender, keep issued units and measurement kinds, and pass size and value limits. Quantities and amounts are recalculated from the engineer's own tender; none are read from the bid.
- Tenders, bids and scoring are stored in the project (schema 10, table `tender`, one row per tender with a version check). Older projects are backed up before upgrade.
- Scoring (D-16): the price score uses tender quantities so bids compare like with like. The lowest complete bid gets the full price weight and others pro rata. A bid with any unpriced item is listed but not ranked. Criteria are marked out of 100 and weighted; all weights total 100. The bidder's own quantities, omissions and added items are totalled separately as "as proposed" and not scored.

## Consequences

Files are not sealed, signed or encrypted: the office sees a bid as soon as it is imported and ESTI cannot prove who made it or when. Formal sealed tendering needs those controls outside ESTI. Bidders need ESTI installed.
