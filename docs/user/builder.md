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

1. **Bids > Open tender or bid…** and choose the `.estitender` file you received.
2. Enter your bidder name. Choose **Apply my rates** to fill empty rates from a rate list version. Rates match on work code and
   unit; items without a match stay empty for you to price.
3. For any item, open **Remarks and measurement sheet** to write remarks, propose a specification change or an omission, and
   change or add measurement rows. **Add an item** covers work the tender missed.
4. **Save draft** writes an `.estibid` file. **Submit bid…** marks it submitted. Send that file to the issuer.

## Codes and versions

The **project code** is the one ESTI gave the project, so you and the issuer mean the same job. **Our code** is yours: set it on a project (**Project details**) or on a tender (**Bid register**), and both lists sort by it. File names and printed documents carry the project code and a version: tender revision (R1), bid version (V1, V2 …), bill number and transmittal number.

## Projects

**Projects > Projects list** creates and opens .esti projects. A new project has your company as its contractor. Each project
has details, levels, scope, measured elements, room finishes, estimates, **Contract and rates** (your agreed rates, which you
can fill from your rate list and freeze), **RA bills** priced at that contract, and **Transmittals**.

## Bid register

**Bids > Bid register** lists every tender you have opened, with its due date, status and amount on the tender quantities.
Set a tender to Won or Lost when you hear the result. Removing an entry leaves its files where they are.
