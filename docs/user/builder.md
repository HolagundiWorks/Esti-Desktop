# ESTI-Builder guide

ESTI-Builder is the contractor's edition of ESTI. It prices tenders that an engineer's office issues from ESTI, and keeps
your company details, rate lists and bids on your own computer. It works offline and needs no account.

Its data is kept apart from ESTI's, in `%LOCALAPPDATA%\ESTI-Builder`.

## Set up

1. **Company > Company profile** — enter your firm's name, address, GSTIN, PAN, registration class and validity, logo and engineers.
2. **Company > Clients** — add the engineers' offices and clients you bid to.
3. **Rates > My rate lists** — import a CSV or enter your rates, then publish version 1. **Blank template…** writes a CSV of the
   schedule of rates for you to fill in. Publishing again adds a version; earlier versions are kept.

## Price a tender

1. **Company > Open tender…** and choose the `.estitender` file you received. It becomes a project in your company. A tender with the
   same project code as a project you already have, such as a later revision, goes into that project.
2. **Project > Tenders and bids** shows the due date and instructions. Choose **Price bid**.
3. Enter your bidder name. Choose **Apply my rates** to fill empty rates from a rate list version. Rates match on work code and
   unit; items without a match stay empty for you to price.
4. For any item, open **Remarks and measurement sheet** to write remarks, propose a specification change or an omission, and
   change or add measurement rows. **Add an item** covers work the tender missed.
5. **Save draft** keeps the bid in the project. **Submit bid…** writes the `.estibid` file to send to the issuer.
## Codes and versions

The **project code** is the one ESTI gave the project, so you and the issuer mean the same job. **Our code** is yours: set it on a project (**Project details**) and the tender and project lists sort by it. File names and printed documents carry the project code and a version: tender revision (R1), bid version (V1, V2 …), bill number and transmittal number.

## Company and projects

ESTI-Builder opens your company: its profile, clients, rate lists and projects. New projects are saved in
`Documents\ESTI-Builder Projects`; **Add existing project…** brings in one from elsewhere, and **Open company…** or
**New company…** works with another company. A new project has your company as its contractor. Each project has details,
levels, scope, measured elements, room finishes, estimates, **Agreement schedule** (your agreed rates, which you can fill
from your rate list and freeze), **RA bills** priced at that contract, and **Transmittals**.
## Schedule and stores

**Project > Schedule** plans a job's tasks with start and finish dates, the critical path and a timeline; **Company > Schedule**
shows unfinished and late work across jobs. The **Stores** tab keeps stock items, warehouses, purchase orders and stock.
Both work as described in the [user manual](manual.md#schedule).

## Dashboard

**Company > Dashboard** shows tenders to price, bids awaiting a result, value won, bills and transmittals to follow up, and
each project's progress. **Company > Tenders** lists every tender with its due date, status and amount; **Transmittals** lists
transmittals across projects. Set a tender to Won or Lost on **Tenders and bids** when you hear the result. **Remove from
list** leaves the project file as it is.