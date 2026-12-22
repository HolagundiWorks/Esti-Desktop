# ADR 0030: ESTI-Builder edition and the transmittal register

Status: accepted for the edition and register (requested by the owner). The choices below about how they are built are proposals until reviewed.

## Context

The owner asked for a contractor's application, ESTI-Builder, with company profile, bidding, rate list versions, projects, estimates, contracts, agreed rates, running-account bills and transmittals, and for a transmittal register in ESTI as well.

## Decision

- ESTI-Builder is an edition of the WinUI application, not a second code base. It starts when `builder.mode` sits beside the executable, or with `--builder`. Its installer is `Build-Installer.ps1 -Product Builder`.
- Its data is kept apart, in `%LOCALAPPDATA%\ESTI-Builder` (or the portable `Data` folder).
- Projects, estimates, the contract and agreed rates (the agreement schedule) and RA bills are the same screens and the same `.esti` format as ESTI. The company is the contractor, and its own rate list is stored under a fixed id in `contractor-rates.json`.
- A tender lives in a project. A tender package creates one under the issuer's project code, or joins the project that has it; the tender and the bid being priced are stored in the `.esti` file, and only a submitted bid leaves it as a `.estibid` file. The package also carries the client, site and scope. ESTI no longer opens tender packages itself.
- The bid register (`bid-register.json`) points at those projects and holds status and amount only. It feeds the dashboard.
- Transmittals are kept in the project profile inside the `.esti` file, so no schema change is needed. A version of ESTI older than this feature drops them if it saves project details.
- "Apply my rates" matches a tender item to a rate on work code and billing unit, and fills only empty rates.

## Shared code and versions

- The project number ESTI assigns is the project code. ESTI-Builder never changes it on a tender; a builder may add their own code, which orders their bid register and project list.
- A document reference is the code, the kind and the version (for example PRJ-00001-TDR-R1). Tender files carry the code. A bid version rises on each submission, and ESTI refuses a version older than the one already imported.

## Consequences

The two editions share fixes and file formats. A builder can open an `.esti` project an engineer's office gives them, with everything in it; the tender file remains the way to send a bill of quantities without rates.
