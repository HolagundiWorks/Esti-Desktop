# COBIT guide

COBIT is the contractor's edition of ARTO. It prices tenders that an engineer's office issues from ARTO, and keeps
your company details, rate lists and bids on your own computer. It works offline; sign-in is optional.

Company details and clients are under **Company**. Users, backup and network sharing are under **Administration**, which only an administrator sees once sign-in is on. They work as in [ARTO](manual.md#administration).

Its data is kept apart from ARTO's, in `%LOCALAPPDATA%\ESTI-Builder`.

## Set up

1. **Company > Company profile** — enter your firm's name, address, GSTIN, PAN, registration class and validity, logo and engineers.
2. **Company > Clients** — add the engineers' offices and clients you bid to.
3. **Rates > My rate lists** — import a CSV or enter your rates, then publish version 1. **Blank template…** writes a CSV of the
   schedule of rates for you to fill in. Publishing again adds a version; earlier versions are kept.

## Price a tender

1. **File > Open tender…** and choose the `.estitender` file you received. It becomes a project in your company. A tender with the
   same project code as a project you already have, such as a later revision, goes into that project.
2. **Project > Tenders and bids** shows the due date and instructions. Choose **Price bid**.
3. Enter your bidder name. Choose **Apply my rates** to fill empty rates from a rate list version. Rates match on work code and
   unit; items without a match stay empty for you to price.
4. For any item, open **Remarks and measurement sheet** to write remarks, propose a specification change or an omission, and
   change or add measurement rows. **Add an item** covers work the tender missed.
5. **Save draft** keeps the bid in the project. **Submit bid…** writes the `.estibid` file to send to the issuer. Files are [signed](manual.md#signed-files-between-companies) with your company's key, and the bid is encrypted so that only the issuing office can open it. Your bid stays in the project; the file cannot be opened again by you.
A project made from a tender has its own steps: price, submit, record the result, agreement, schedule and RA bills. When you set a tender to **Won**, **Set up agreement** turns your bid rates into a draft agreement schedule.

Running bills list additional quantities and additional items separately, for you to attach to your own bill. See [Running bills](manual.md#running-bills).

## Additional work

Raise work outside your agreement under **Project → Additional work** and send it to the engineer's office. See [Additional work](manual.md#additional-work).

## Sharing projects on the office network

**File → Office server** connects to COBIT on your main PC, so that several PCs can work on the same projects one at a time. See [Sharing projects on the office network](manual.md#sharing-projects-on-the-office-network). On the main PC, start sharing under **Administration, Network sharing**. If ARTO shares its own company on the same PC, give COBIT another port.

## Bills from the phone

A phone app made from COBIT that has **COBIT on the PC** under **More** can send its bills to this PC. COBIT 2.5.1 for the phone does not have it yet.

1. Freeze your rates under **Agreement schedule** and start sharing under **Administration, Network sharing**. The phone's user needs the Estimator role or higher.
2. On the phone, enter the address, port and user, and compare the fingerprint. Add the agreement; its rates come from this PC.
3. Measure a bill for it on the phone and choose **Send to office**. The bill goes without rates, while the app is open and on Wi-Fi.
4. In the project, open **Execution, From site** and choose **Take into RA bills**, or **Return to site** with a note. Once taken, the bill cannot be changed on the phone.

The phone rounds each row to two decimals, so its amount can differ slightly. The amount on the desktop stands.

## Codes and versions

The **project code** is the one ARTO gave the project, so you and the issuer mean the same job. **Our code** is yours: set it on a project (**Project details**) and the tender and project lists sort by it. File names and printed documents carry the project code and a version: tender revision (R1), bid version (V1, V2 …), bill number and transmittal number.

## Company and projects

COBIT opens your company: its profile, clients, rate lists and projects. New projects are saved in
`Documents\ESTI-Builder Projects`; **Add existing project…** brings in one from elsewhere.
The company name at the bottom of the side panel opens another company, made with **Administration > New company…**. A new project has your company as its contractor. Each project has details,
levels, scope, measured elements, room finishes, estimates, **Agreement schedule** (your agreed rates, which you can fill
from your rate list and freeze), **RA bills** priced at that contract, and **Transmittals**.
## Schedule

In a project, **Project → Schedule** holds the tasks. **New task** takes a name, who is responsible, a duration in working days (0 for a milestone), an optional **Not before** date, progress and the tasks it follows. ARTO works out start and finish dates from the project start date, the float of each task and the critical path, and draws a timeline, with filled bars for critical tasks and outlined bars for tasks that have float. The first task sets the start date to that day; **Set start date** changes it.

**Work calendar** on the same page sets the days you work and the holidays. Clear the weekly day off, add each holiday with its first day, an optional last day and a name, then choose **Save**. Tasks then skip those days, and duration and float count working days. Until you set a calendar, every day is a working day.

**Baseline** keeps the programme as it stands, for example when it is agreed. Name it and save it, then choose it to compare: each task shows its **Baseline finish** and **Slip** in days. A baseline does not change when the tasks do. Deleting one asks first.

**Company → Schedule** lists unfinished tasks across all projects, with those that are late.

## Purchase orders, warehouses and stock

The **Stores** tab holds the company's materials, shared by its projects.

1. **Items and warehouses** — add each stock item with its code, unit and reorder level, and each warehouse.
2. **Purchase orders** — **New order** takes the supplier (choose one or type a new name), an optional project code and the items with quantities and rates. **Save draft**, then **Place order**. Open a placed order to **Receive** all or part of it into a warehouse. An order can be cancelled until something is received. Export an opened order to Excel or PDF to send it to the supplier.
3. **Stock** — shows what each warehouse holds and every movement. **Issue…** sends material to work, **Transfer…** moves it between warehouses and **Adjust…** records a counted quantity with its reason. Items at or below their reorder level are marked **Reorder**. Each item shows its average rate and value.
4. **Suppliers** — keeps each supplier's address, GSTIN and contact, which print on their orders.

The average rate comes from the rates of what you received, and from an adjustment when you give it a rate. It helps planning and is not an account.

**Materials needed**, in a project, lists the materials of a priced estimate from the rate analysis of its items. Link each material to a stock item, or add it as one, once; the link is kept for the company. The page then shows what was issued, is on order, is in stock and is still to order, and **New order for these** starts an order. Items without a rate analysis are named and not counted. Stock is shared by all projects, so check it when two projects need the same material.

Movements are never edited or deleted; correct a mistake with an adjustment. Stores are kept in `stores.sqlite` in the company folder; include that folder in your backups. The first opening after this update keeps a copy of the earlier file beside it, ending in `.bak`. An earlier COBIT cannot open the updated file.
## Dashboard

**Company > Dashboard** shows tenders to price, bids awaiting a result, value won, bills and transmittals to follow up, and
each project's progress. **Company > Tenders** lists every tender with its due date, status and amount; **Transmittals** lists
transmittals across projects. Set a tender to Won or Lost on **Tenders and bids** when you hear the result. **Remove from
list** leaves the project file as it is.
