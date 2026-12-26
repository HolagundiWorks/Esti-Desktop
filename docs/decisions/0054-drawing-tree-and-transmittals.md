# ADR 0054: Drawing tree from ARTO Sheets, issued by ARTO with a transmittal

Status: Accepted by the owner, 2026-12-27.

## Context

Drawings are drafted in ARTO Draft and put on sheets, named and revised in ARTO Sheets. They are shared from ARTO, which keeps the record of what was sent to whom.

## Decision

- ARTO Sheets owns the drawing tree, name plates and revisions, and writes each issued set into the project folder. They are rows of the drawing database ([ADR 0053](0053-project-exchange-file.md)) under `sheet/` and `issue/`.
- ARTO reads those rows and never writes them. The live sync touches only the sections both ARTO and ARTO Draft keep.
- ARTO shows the tree and opens the issued PDFs where they lie. It does not copy or attach them into the project file.
- A transmittal takes drawings from the tree, with their revisions. "Send with drawings" writes the transmittal PDF and copies of those PDFs into `Transmittals\TR-0001` in the project folder. A folder already there is not written over; the next gets `(2)`.
- The transmittal register stays ARTO's log of issue. The tree shows the transmittals that carried each sheet's current revision.

## Consequences

The project folder has to be linked before the tree shows. The copies are ARTO applications' own output, so the rule against attaching outside documents is unchanged. Sending the folder itself (email or courier) is still done outside ARTO.
