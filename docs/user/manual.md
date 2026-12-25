# Using ARTO

The [WinUI 3 preview](#winui-3-preview) and [WPF release baseline](#wpf-release-baseline) use the same workbook format. The [migration roadmap](../roadmap.md#winui-3-migration) tracks features still being ported.

## Administration

The **Administration** tab manages the company you have open. COBIT has the same tab for the contractor's company. Once sign-in is on, only an administrator sees it.

- **Database** shows where the company and its projects are kept. **Back up company…** writes one zip with the records and projects; choose a folder on another drive. **Daily backup** makes one each day while ARTO is open, and **Restore company…** opens a backup as a company in an empty folder. See [Backup and recovery](backup-and-recovery.md).
- **Users and sign-in** adds users and sets their roles.
- **Network sharing** serves the company's projects to other PCs and phones.
- **New company…** makes a company in another folder and opens it. The company name at the bottom of the side panel changes between them.

The **Company profile**, **Clients** and **Contractors** are under **Company**. A manager or administrator can change them.

### Sharing projects on the office network

1. On the main PC, turn sign-in on, then open **Administration, Network sharing** and choose **Start sharing**. It shows the address, port and fingerprint. If Windows Firewall asks, allow ARTO on private networks. Sharing works while ARTO is open with this company; it asks before you close it or open another company. It continues while ARTO is locked, and starts again when ARTO opens the company.
2. On another PC, open ARTO or COBIT, choose **File, Office server**, enter the address, port and your user, and **Connect**. The first time, check that the fingerprint matches the one on the main PC.
3. **Take out and open** copies a project to this PC and reserves it for you. **Read only** opens a copy without reserving it.
4. **Send back** returns your work. The server keeps the earlier copy in `server-backups`. **Release** gives up the reservation without sending; an administrator can release anyone's.

**Project access**, on the same page, sets who sees each project from other PCs. Every project is open to everyone who signs in until you choose **Change access…** and tick the users. Administrators always see all of them. If someone you leave out has the project out, ask them to send it back first. Removing a user also removes their access, so set it again if you add them back. It does not protect the files on the main PC.

**Activity** lists who signed in, took out, read, sent back, released or added a project, and from which PC. It is kept in the company folder and its backup.

The address, port and user are remembered; the password is not.

**Company records** can come from the server too. On the **Office server** page of the other PC, choose **Use the server's records**. The company profile, clients, contractors, contractor rate lists, PWD rate versions, mapped items, saved mapper groups and saved chains are then taken from the main PC, and changes arrive within about two minutes while you are connected. What that PC had before is copied to `records-before-server` in its company folder.

- Change these records on the main PC. The other PC shows them but does not change them.
- Contractor rate lists can still be published from the other PC while it is connected. They are saved on the server.
- A PWD rate version already on the PC is kept, and ARTO says so if it differs from the server's. A PWD rate version you create on the other PC stays there.
- **Keep own records** stops the updates. The records received stay and can be changed on that PC again.

### Site records and bills from ARTO on the phone

ARTO also has a phone app for site work. It signs in to the same office server.

1. Start sharing on the main PC. The phone's user needs the Estimator role or higher.
2. On the phone, open **Settings, Esti at the office**, enter the address, port and user, and compare the fingerprint. Choose the projects to join.
3. While the phone is on Wi-Fi and the app is open, it syncs every minute. Away from the office, records wait on the phone.
4. On the desktop, open **Execution, From site**. Choose a record to read it, set its status and write **Reply to site**. The phone shows both after its next sync.
5. For a running bill, choose **Take into RA bills**. It becomes a draft RA bill at the frozen agreement; check and finalise it as usual. **Return to site** sends it back with your note, so that it can be corrected and sent again.

The amount on site is a guide: the phone rounds quantities to two decimals, so the desktop's amount can differ by a few paise. A bill already taken cannot be changed from the phone. Photos and fees are not sent.

## WinUI 3 preview

ARTO and COBIT are the same application in two editions. Company setup is under [Administration](#administration); sign-in and roles are under [Sign-in](#sign-in).

- The **Dashboard** opens with a **Project workflow** checklist: project details, planning and zoning, building and levels, scope of work, specifications, measurements, estimate, agreement schedule and RA bills. Each stage shows Done, Next or To do from the saved project data, and its Open or Review button goes to the page that completes it. The first incomplete stage is Next.

- With a project open, use **Dashboard** for saved building-element and measurement counts, the number of estimates, contractor schedules with a frozen version, and draft and final RA bill status. The certified work amount sums the amounts from final bills. Open the relevant workspace or register from each section.

- ARTO opens a **company**: its profile, clients, contractors, rate lists and projects. **Company → Dashboard** shows work in hand, what to follow up and each project's progress; **Projects**, **Tenders** and **Transmittals** list them across the company. Open a project, then use the **Project** tab and its side panel to move between its pages. Within **Project details**, use **Overview** for project identity and description, **Property and survey** for the site address, identifiers and dimensions, **Client and contractor** for the parties, **Office and engineers** for preparation and review, and **Files and backups** for workbook operations. Cards sit side by side in a wide window and stack in a narrow window.
- Under **Project**, the side panel lists building and levels, scope of work, level specifications, measured elements and room finishes. Choose **Project datum** or a building tab to view or edit its parameters. **Estimates** opens the register. An open estimate has tabs for measurements and pricing. **Agreement schedule** and **RA bills** cover contracts and billing. An open bill groups its details, measurements and abstract. Use breadcrumbs to return to a parent page and **F6** to enter the workspace by keyboard.
- Register clients and contractors under **Company**. In **New project**, select both parties from their dropdowns to fill the saved contact details. The workbook retains a copy. Enter the project-specific client requisition reference separately. **Company profile** maintains company details and the engineer profiles.
- Open **Reference → PWD rates** to browse the bundled `2026-Q1` catalogue, pin eligible work items, or export and create a quarterly version. In the table, select a heading to sort and select it again to reverse the order. Numeric rates sort by value and unpriced entries follow priced entries. Column headings stay visible during vertical scrolling. Scroll sideways to see additional columns.
- Open **Contracts and billing → Agreement schedule**, select the contractor and base quarter, add work and enter any rate overrides. Freeze to publish an ID such as `2026-Q1-C01-A`. **Start contractor rate revision** opens an editable copy. The next freeze yields `2026-Q1-C01-B` and both versions remain available in RateCard.
- In the Agreement schedule, choose an approved estimate to add its SOR works and to see **Compare with the approved estimate**. It applies the agreed rates (override, or the SOR rate) to the estimate's approved quantities and shows both totals, the saving or excess, and any estimate work missing from the agreement, agreement work missing from the estimate, work without a rate, and custom estimate items that cannot be agreed.
- Open **Estimates → New estimate** after saving the building scope. Use **New manual estimate** for direct work-item and measurement entry. Open **Pricing and issue** for rate analysis, approval, revisions, and priced or unpriced reports.
- In an editable measurement grid, **Tab** follows the native field order. **Enter** in a text or number cell moves to the same column in the next editable row. At the end of a populated item, Enter opens a blank row for continued entry. **Save measurements** stays visible at the bottom right while you scroll. Use **F6** to focus the command or **Ctrl+S** to save from the grid.


### ARTO CAD Kit takeoff

**Link the push file.** In CAD, run **Push to ARTO** (`ESTIPUSH`). In ARTO, on **Estimates**, under **CAD Kit takeoff**, choose **Link push file…** and pick the `.esti-push.csv` file written beside the drawing. ARTO does not open the drawing. After each push, choose **Review pushed changes**, check the added, changed and removed marks and choose **Apply changes**. ARTO keeps one estimate for the drawing: your work items, rates and typed rows stay, and quantities follow the drawing. An approved estimate is not changed; a new one is created.

DWG drawings are measured with the ARTO CAD Kit, the AutoCAD, BricsCAD and ZWCAD plug-in in the CAD-KIT folder of the install. In the drawing, set the units, define floors in MSCHED and run **ESTITAKEOFF** to mark walls, beams, columns, slabs, openings, rooms, floor outlines and steel, then export the unpriced draft BOQ as a CSV. The **Floor** option takes a slab outline and its cut-outs and gives slab concrete, soffit formwork, edge formwork and any floor or ceiling finish you name, from that one outline. Leave a finish code blank when rooms already carry it, so it is not counted twice. In ARTO choose **Estimates → Import ARTO CAD Kit takeoff…**. The review lists every row with its mark, floor, unit, quantity and basis, and tells you if a floor matches no project level, if the file was already imported, or if the drawing changed since an earlier import. **Create CAD takeoff draft** makes an unpriced estimate; open it in the measurement book to map each item to a pinned SOR work before pricing. To take an element's length or count from the drawing, select it in **Measured elements**, choose **Drawing links**, then **Choose CAD takeoff CSV…** and pick the row for the element. **Link CAD length to element** sets the length in metres; **Link CAD count to element** sets the count. The quantity must stay equal to the CAD row, a row can feed only one element, and a row whose geometry changed since linking is flagged when you pick a later CSV. The estimate draft records the mark, drawing and geometry hash in its row notes. **Clear CAD length link** and **Clear CAD count link** keep the saved value. The same page clears links saved by an earlier version of ARTO from a PDF or DXF.

### Quantity mapper

The mapper works out item quantities on a canvas of wired nodes. It follows the specifications: freeze them and create the estimate from them; ARTO then opens its [mapped items](#mapped-items). The canvas itself is under **Estimating**, **Quantity mapper**, with one **Item quantity** node for each item.

Use **Add node** for a **Number** (with its unit), a **Measured item**, **Add**, **Subtract**, **Multiply**, **Divide** or **Waste %**. Drag from a node's right-hand dot to another's left-hand dot, or select one and then the other. Select a connected left-hand dot to remove its wires. Drag a node by its title, move it with the arrow keys, or select it, choose **Move node** and click the new place; **Delete** removes it. Each node shows its value as you work.

For building work, **Wall** takes length, height and thickness and gives the face area and the volume; **Slab** and **Column** give their areas and volumes. Wire **Opening** nodes (width, height and number) into a wall to take them out of its volume in full, and into **Deduct openings** to take them off a plaster area by the IS 1200 (Part 12) choices described under Linked quantities.

**Groups** saves the selected node and everything wired to it under a name, for any estimate of the company. An added group picks items with the same descriptions; check them. Rename or delete a saved group from the same menu. **Open assembly** copies an item's assembly onto the canvas as named nodes. The copy fills no item, because the assembly still does; to fill the same item from the mapper, remove its assembly first. **Show links** adds your linked items as boxes, which you can wire onward.

Units travel with the values: metres × metres gives m², and an item refuses a quantity in the wrong unit. **Save mapper** writes one **Quantity mapper** row into each wired item. That row cannot be retyped; change the mapper instead. Rows you add by hand stay. Linked plaster and paint can follow a mapped area, but not a mapped volume.

### Mapped items

A mapped item is several related items that share their dimensions, such as a wall with its plaster and paint.

1. Open **Reference → Mapped items** and choose **New mapped item**. Name it.
2. Add a **Dimension input** for each size the estimator will type (size, plain number or openings), then the building
   or maths nodes, then one **Item quantity** node for each related item, and connect them. Choose each item from the
   PWD schedule, the market rates (only items priced at the chosen rate type are listed) or describe your own.
   No sizes are entered here.
3. In an estimate's **Measurements** page choose **Mapped items**, pick it and choose **Add to estimate**.
4. Type one row for each place: location, number and the sizes. Openings are typed as width x height x number,
   separated by semicolons. **Save dimensions** fills every related item. Its rows are read-only on the measurement
   sheet; change them through **Dimension tables**.

The estimate keeps its own copy, so a later change to the library item leaves it alone. **Duplicate** on the Mapped items page starts a similar one, and Enter in the last box of a dimension row goes to the next row. Rows copied from a spreadsheet, with the columns in the table's order, can be pasted into the table.

**In a running bill:** open the draft bill's **Mapped items** tab, pick the mapped item, choose **Add to bill**, type the
work executed since the previous bill and **Save bill**. Each related item that is in the agreement takes its quantity at
the agreed rate. The next bill starts with the same mapped items, ready for new dimensions. Items not in the agreement are marked and not billed; raise them under **Additional work**.

### Linked quantities

Measure a wall once and let its finishes follow it. On an estimate's **Measurements** page choose **Linked quantities**. Pick the wall in **Start from**, select its box, choose an item in m² or **New item…**, and **Add link**. Select a plaster box to link its paint in the same way. The map shows each item with its quantity, and the linked rows are recalculated on every save. They cannot be retyped; rows you add by hand to a linked item are kept.

A link from a wall takes length × height of every wall row, including drawing takeoff rows. Choose **One face** or **Both faces, same finish**, and how openings are deducted. The IS 1200 (Part 12) 1976 choices follow clause 3.8: openings up to 0.5 m² are not deducted, openings from 0.5 to 3 m² are deducted on one face only, and larger ones on each face. Measure jambs, soffits and sills of openings above 3 m² as typed rows. ARTO does not compare reveal widths: pick this face, the other face, half, or full deduction yourself. Paint takes the same area as its plaster.

**Floors and ceilings:** start from a slab or floor item to link its flooring or ceiling finish. The link takes length × width, for one surface or for two with the same finish. Cut-outs are deducted in full, which is a proposed rule to check against your method of measurement.

**Saved chains:** when an item has its links, name them under **Saved chains** and choose **Save chain**. Select another wall, floor or slab and choose **Add chain** to give it the same linked items. They are new items, so choose their rates.

**Remove link** removes the linked rows. If the source item itself is deleted, the linked rows stay as ordinary rows. A wall row entered with a formula or as an assembly cannot supply a link. Give a new item its rate under **Pricing and issue**.

### Drawing takeoff (DXF)

DXF drawings are measured in their own window, straight into the open project. Create the estimate and its items first.

1. Choose **Project, Quantities, Drawing takeoff**, or **Drawing takeoff** on an estimate's **Measurements** page. Save or cancel other changes first. Then choose the estimate, the level and the item. Levels come from **Building and levels**.
2. **Reference drawing** (Ctrl+R) shows a DXF saved as text underneath. It is not copied into the project. Points are read in the project's **Drawing units** (Project details), metres unless changed there.
3. The pick bar follows the item: walls and running lengths in metres or square metres give a **Line**; floors and everything in cubic metres an **Area**; numbered items **Count** points. Switch with the other buttons on the bar.
4. Type a description, click the points and press Enter. The row is saved to the item at once, with the level in front of its description.
5. For an area in cubic metres the height, depth or thickness comes next: draw a line for it (two points), or type it and press Enter. With **Default heights** ticked, a height is the level's floor-to-floor height (the lintel height for a deduction), and the row is saved at once. A slab's thickness and a footing's depth start from the sizes set in **Building and levels → Project datum**; type over them where they differ.
6. To place the same shape again, press Esc, click it and choose **Copy to another place** (`CO`). Each click adds one to Nos.
7. To change or delete a measurement, press Esc and click its shape or its row. Tick **Deduction** before drawing an opening or cut-out.

Each item is drawn on its own layer under **Takeoff layers**, with a colour from the CAD colour index and a lineweight and linetype by the kind of work. A length with a typed thickness is shown that wide, and deductions are dashed. Only the chosen level's shapes are shown.

The measurement sheet shows these rows when you return to the main window, and so do printed measurements, with their sizes and quantities; an outline shows its area under the first dimension. Change them in the takeoff window. It closes when you close or change the project, or lock ARTO. If the drawing file has changed since a row was measured, the row is marked **drawing changed**. Lump-sum, weight, steel and assembly items are not offered. PDF drawings are not supported.

### WinUI menus, files and support

The main menus are the tabs along the top. The side panel lists the items of the selected tab.

- The top menus are the same in every app. **File** holds what opens, saves and closes: New project (Ctrl+N), Add existing project… (Ctrl+O), Save (Ctrl+S), Duplicate project… (Ctrl+Shift+S), Close project (Ctrl+W), Office server, Settings (Ctrl+,) and Exit. The bar at the bottom of the side panel shows the company (select it to open another), who is signed in with **Lock**, and the latest message. **Company** holds Dashboard, Projects, Tenders, Transmittals, Company profile, Clients and Contractors. **Project** holds the dashboard and four groups: **Setup**, **Quantities**, **Estimating** and **Execution**. **Reference** (in COBIT, **Rates**) holds the rate lists and resources, then catalogues and regulations. **Help** opens the offline topics. **Administration** holds the database, users, network sharing, and new, back up and restore company.
- Project files are under **Project details → Files and backups**: **Create backup…**, **Save project as…** and **Close project**, plus **Export project package…**, **Export pinned resources…** and **Import pinned resources…** under Import and export. **Restore backup…** and **Restore project package…** are on **Company → Projects**. Restoring always writes a new workbook.
- **Help → Quick start** (F1) opens the quick start; **User manual**, **Keyboard shortcuts** and **More help topics** open the other bundled pages. **Help → Support and about** shows the version and Windows details and lists every offline topic. **Export diagnostics…** saves a ZIP with the version, Windows, architecture and runtime details only; it contains no project data. Review it before sharing. **Verify update checksum…** compares a downloaded installer or ZIP with its `.sha256` file and reports a match or mismatch; it does not check the publisher signature. **Open release page** and **Report a bug or request a feature** open the project's GitHub pages in your browser.
- **Settings → Appearance** sets the command density. **Settings → Component gallery** shows the native controls for checking focus and disabled states.
- To publish a new rate version, open **Reference → PWD rates**, select the base version and choose **Rate creator wizard**. Enter the new version name such as `2026-Q2`, choose **Export base CSV…**, edit only the rate columns in a spreadsheet, then choose **Choose edited CSV…** and **Review changes**. The review reports how many records changed. **Create version** is enabled only after a review of the current name and file, and changing either clears it.
- In **Agreement schedule**, **Quote request…** saves the agreement's works as a CSV with blank rate cells. **Import quote…** reads the returned CSV and applies each quoted rate as a rate override on the draft. Review the draft and choose **Save draft**, then **Freeze agreement** to publish the version.
- For a concrete measured element without a reinforcement schedule, **Preliminary steel allowance** records a documented kg/m³ allowance and its source for early planning. The review shows the resulting kilograms, and **Clear preliminary allowance** removes it. A reinforcement schedule replaces the allowance once it is entered.
- In an estimate's **Pricing and issue** page, choose a work item and **Edit rate analysis** to change its rate build-up before approval.
- In the assembly editor, **Remove assembly** states the measured quantity before and after removal, and how many manual rows remain, before it asks for confirmation. Measured elements can link a saved drawing length or count with **Link length to element** or **Link count to element**, and **Clear link and keep length** or **Clear count link and keep count** releases the link while keeping the value.

WinUI assigns new master records a number on save. Projects use `PRJ-YYYY-NNNN` (for example, `PRJ-2026-0001`), clients use `CLT-NNNNN`, and contractors use `CTR-NNNNN`. Project sequences restart each calendar year. Client and contractor sequences continue across years. Existing references remain as recorded.

## WPF release baseline

ARTO opens editors and workspaces inside its main window. Choose **Back** or press Alt+Left to return to the previous workspace. Windows still provides file pickers and confirmation prompts.

## Create and open a project

1. Select **New project** or press Ctrl+N. Enter a name and any optional project code, location and client.
2. Select **Save project** or press Ctrl+S. Choose a new `.esti` file. ARTO refuses to replace an existing file when creating a project.
3. Use **Open project** or Ctrl+O to reopen a workbook. An older schema 1 workbook is backed up in the same folder before conversion. Keep the resulting `.estibak` file if you need the earlier version.
4. Open **Project details** in the project workspace and choose **Edit project details**. Save or cancel to return to the read-only view. If another copy was saved first, reopen the workbook before applying your changes again.
5. Choose **File → Close project** or press Ctrl+W. If project details have unsaved changes, choose **No** to keep editing or **Yes** to discard them.

## Inspect a workbook read-only

Choose **Company → Projects → Open as read-only** to inspect project details and estimates or make a backup. Windows files marked read-only open in this mode automatically. The sidebar displays **Read-only**. You can inspect older schema 1 projects this way before upgrading them. To edit a restored copy, open the writable copy normally.

If another save holds the workbook lock, retry when it finishes. If ARTO reports that a record changed, reopen the workbook and review the current values before reapplying your changes.

## Where to start and what comes next

A project opens on its **Project dashboard**, which lists the steps and marks the next one. On **Company → Dashboard**, select a project and choose **Continue** to go straight to that step. After bids are in, choose the **Winning bidder** under **Tenders and bids** and **Set up agreement**: the bid rates become a draft agreement schedule to check and freeze.

## Running bills

An agreement schedule carries an **Agreed quantity** for each item. It is filled from an approved estimate or a winning bid, and can be typed. A bill's **Abstract** shows the quantity measured beyond it as **Additional**.

Work outside the agreement is billed only once approved; see [Additional work](#additional-work). Approved items appear with the items to measure in the bill.

The exported bill is a running bill for work done, with the measurement record, for the contractor to attach to their own bill. It has no taxes, deductions or payment tracking; those belong to the accounts department.

**Needs attention** on the company and project dashboards lists bids due, late tasks, items near or beyond the agreed quantity, additional items without a reference and draft bills.

## Additional work

**Project → Additional work** records work added to, or omitted from, a contractor's frozen agreement.

1. In COBIT, choose **New request**, add each item (pick an agreement item for more or less of it, or enter a new one; a negative quantity omits work), **Submit**, then **Export request** and send the `.estiwork` file.
2. In ARTO, **Import request**. Select each item to change the accepted quantity or a new item's rate, add a remark or refuse it, then enter **Checked by** and **Complete check**.
3. Record who at the client decided, the date and the letter, then **Client approved** or **Client rejected**.
4. **Export decision** and send it back. In COBIT, **Import decision**.

Only approved work reaches a running bill. It adds to the agreed quantity, or appears as an additional item with its approval reference. Both offices need the same project code.

## Signed files between companies

Tender, bid, additional work and running bill files (`.estitender`, `.estibid`, `.estiwork`, `.estibill`) are signed with your company's own key. The key is made the first time it is needed and kept in the company folder, protected for your Windows user. **File > Settings** shows its fingerprint.

When you open a file:

- **First file from a sender.** ARTO shows their fingerprint. Ask them by phone to read it from their Settings page, and choose **Trust and open** only if it is the same. You are asked once.
- **A known name with a different key.** ARTO says so. This happens after a change of PC or Windows user, and also when someone else uses the name, so confirm it again.
- **Changed after signing.** The file is not opened. Ask the sender for it again.
- **Not signed** (made by an earlier version). ARTO asks before opening it, and the tender, bid or request stays marked **Unsigned file**.

The company backup leaves the key out. On a new PC or Windows user, delete `signing-key.dat` from the company folder; a new key is made and your receivers are asked to trust it. Each PC with its own company folder signs with its own key. A signature is not a digital signature under the IT Act.

**Encrypted bids.** A signed tender carries a key for bids, so a bid on it can be read only by the office that exported that tender. Not even the bidder can open the `.estibid` file again; their rates stay in their project. ARTO shows who the bid is encrypted for before it is submitted.

- **Import bids on the PC and Windows user that exported the tender.** The key is `bid-key.dat` in the company folder, and the backup leaves it out.
- **"Encrypted for another key".** The tender was exported elsewhere, or the key was lost or replaced. There is no way to recover that file: export the tender again and ask the bidder to open it and submit again. If `bid-key.dat` belongs to another Windows user, delete it first.
- **A later copy of the tender with a different key.** Opening it changes who the bid is encrypted for. If someone else signed it, ARTO asks first; change only if the issuer told you.
- **Not encrypted.** A bid made by an earlier version, or on an unsigned or earlier tender, is still imported and is marked as readable by anyone who had the file. Export the tender again for later bids. Earlier versions of ARTO cannot open an encrypted bid.

**Running bill files.** Open a bill and choose **Export bill file…** under Reports. The receiver chooses **Open bill file…** on the RA bills page of the project with the same code and sees the abstract and measurements as you priced them. The received bill is not stored in their project.

## Rate types

Every work item is priced as one of three:

- **Complete**: materials, labour, transport, lifting, scaffolding, curing, tools, wastage and cleaning, where applicable. PWD SOR items are complete items.
- **With material**: supply of materials and labour, without those incidentals.
- **Labour only**: labour and tools; materials are supplied separately.

Choose the **Rate type** when adding sub items or a market item, or change it under **Pricing and issue → Edit rate analysis**. The item description states what the rate includes. An SOR item changed to with material or labour only stays unpriced until you enter that rate or analyse it.

## Estimates by trade

Under **Project → Estimates**, open **Estimates by trade**, tick what the project needs and **Create estimates**. Each has its own measurements, total and tender. In a draft, open **Add main and sub items**, choose the trade and tick sub items under their main items. Sub items that have a market rate are priced; price the others under **Pricing and issue**.

To divide an estimate you already have, select it and choose **Split by trade**, check the trade suggested for each item and **Create separate estimates**. The original is kept unchanged.

## Market rates

**PWD rates** holds the schedule of rates. **Market rates**, under **Reference** (**Rates** in COBIT), holds interior finishing items priced from the market: carpentry, painting, polishing and stone or tile laying as labour only, and false ceiling with material. Electrical and plumbing labour is priced per **point** (one wired or plumbed outlet) or per item fixed, with material priced apart. Select an item to read its specification, scope and exclusions, and to save your own rate. Items shown as **Quote** need a rate before they can be used.

In a draft estimate or agreement, open **Add from market rates**. Rates quoted per sq ft or running ft are converted to m² and m; points are counted. The starting figures are indicative web guides, not a published schedule.

## Sign-in

A company opens without a password until you turn sign-in on under **Administration, Users and sign-in** by creating an administrator. Administrators add users, change roles and remove users; **Lock** closes the company until someone signs in again. A signed-in company also locks itself after 15 minutes without keyboard or mouse use. The page is kept as you left it; if it has unsaved changes, only the same user can unlock. On the office server, five wrong sign-ins from one PC or for one name stop further tries for a minute.

| Role | Can |
| --- | --- |
| Viewer | Open projects read-only. |
| Estimator | Also create and edit projects, and record stock. |
| Manager | Also approve estimates, freeze agreements, finalise bills, award tenders, record client decisions, place purchase orders and change the company profile, clients and contractors. |
| Administrator | Also manage users. |

Roles guard ARTO's commands, not the files.

Sign-in does not encrypt the files: anyone who can read the company folder can still read them, so also protect the Windows account and disk. If every password is lost, someone with access to the folder can delete `company.db`. That turns sign-in off; projects are not affected.

## Companies and projects

A company is a folder. ARTO starts with the one it has always used and reopens the company you used last. **New company…** under **Administration** sets one up in a folder you choose; the company name at the bottom of the side panel switches to another. New projects are saved in the company's projects folder (`Documents\ESTI Projects` for the first company). **Add existing project…** brings in a `.esti` file from anywhere else. **Remove from company** takes a project off the list and leaves its file.

Choose **File → Duplicate project…** or press **Ctrl+Shift+S** to create and open an independent copy, which joins the company. A company folder is for one PC at a time; do not open it from two computers together. To work from several PCs, [share its projects](#sharing-projects-on-the-office-network).

## Work with estimates

**Company profile**, **Clients** and **Contractors** are under **Company**; a manager or administrator edits them. Each contractor has a **Rate list** on the **Contractors** page. Use **Import rates CSV…** (columns Code, Description, Unit, RateINR, ItemId; **Export blank SOR template…** prepares one) or **Edit rates**, then publish. Every publish adds a version and earlier versions are kept. In **Agreement schedule**, choose the contractor's rate list version and **Apply contractor rates**: it sets the agreed rate on works that match by SOR item, or by code and unit; review and save. Rate lists are stored with the company on this computer, not inside project files. **Company profile** opens read-only; choose **Edit company settings** to change the details. Under **Engineers**, choose **New engineer**, **Edit engineer** or **Remove engineer** to keep each engineer's name, designation, discipline, registration number and credentials.

The company profile records the display and legal names, branch, contact person and designation, email, phone, address, website, GSTIN, PAN, registration number and a logo. Contractors record the name, contact person and designation, email, phone, address, GSTIN, PAN, reference, registration number, class, registering authority, validity date and a logo. ARTO checks the GSTIN and PAN format and that the PAN matches the GSTIN. Logos must be PNG or JPEG files of up to 2 MB. ARTO copies them into the `logos` folder beside `office.json`. The WPF release does not show these fields, but keeps them when you edit a record there.

When you choose a contractor and save a project, ARTO copies that contractor's directory details, including the logo, into the project. Each save also copies the current company profile. **Project details** shows these copies under **Contractor** and **Preparing office**, so a project keeps them after it moves to another computer. Later changes in the office directory reach a project only when you select the contractor again and save. Estimate reports do not yet print GSTIN, PAN or logos.

Under **Project details**, choose **Edit project details** to enter the work scope and parties. Choose **Prepared by** and **Checked by** from the engineers in the company profile. ARTO copies their designation, discipline, registration and credentials into the project. Projects no longer record a sanction reference or an SOR edition. Estimate reports state the SOR catalogues and editions of the rates each estimate uses. Contractor billing uses the edition or version in the contractor's agreement. Older projects keep any sanction reference or rate basis already saved, and their reports fall back to that rate basis when an estimate has no pinned edition. Save the project before opening pricing. Estimate exports include the saved profile and measurement detail. Approved reports use the profile recorded when the revision was approved. Client contact details stay in the project profile.

Save the project first. In **Estimates**, choose **New estimate** and enter the name, type and optional purpose. Select the estimate and choose **Open estimate** to work in its item register. **Edit estimate** changes the estimate details. Estimate records save directly to the workbook.

### Measure a work item

1. Expand **Add work item**. Enter package and chapter labels, then choose a custom description, an existing project pin, or **Choose from SOR**. In the SOR picker, search by item code and choose **Use selected work**. ARTO saves that catalogue version as a project pin and returns to the item form. Confirm the compatible quantity template and choose **Add item**.
2. Choose **Add row**. Enter count, dimensions and notes. The column heading shows the default unit. To enter another compatible unit, include a suffix such as `230 mm` or `10 ft`. Select **Deduct** for openings and other deductions.
3. Choose **Save rows**. Review the signed row quantities, diagnostics and net quantity. An incomplete or invalid row suppresses the total. A negative net is flagged for review.
4. Enter an optional formula using `N`, `A`, `B` and `C` for count and the visible input columns in their original template order. Copy a row's **Reference** value to refer to its signed quantity. For example, `ROUND(A*B*C*N, 4)` calculates a masonry volume. Sorting only changes the grid order.
5. Select a starting cell and use **Preview paste** or Ctrl+V for tab-separated data. Apply the preview to save the range as one action. For **Fill down** or Ctrl+D, select at least two cells in one editable column. Use Ctrl+Z or Ctrl+Y on the grid to undo or redo saved changes during the session.

In the WinUI measurement book, copy rows from a spreadsheet and choose **Paste rows** under an item. Columns are Item, Deduct (Yes or No), Nos, Length, Breadth and Height; a blank Nos means 1, and a dimension the item does not use is rejected. Pasted rows appear with their quantities for review and are saved with **Save estimate**. Press Ctrl+D in a cell to copy the cell above it.

**Undo** and **Redo** in the measurement book's bottom bar step back and forward through saved changes. Each one saves the earlier or later measurements as a new draft version, so approved revisions are never rewritten. History is kept per estimate while ARTO is open. It is cleared if the draft was changed elsewhere, and it stops at an approved revision. When the table has unsaved edits, **Undo** discards them all at once and **Redo** brings them back until you save. Saves made from the row editor, the assembly editor and the rate analysis page are also in the history, so Undo steps back through them too. Changing the SOR rate version is not part of the history.

**Import worksheet…** on Measured elements adds many elements at once from a spreadsheet saved as CSV. **Blank worksheet…** writes a file with the columns ARTO reads: Name, Kind, Building, Level, Top level, Length, Breadth, Thickness, Count, Opening area, Source and Specification. Name, Kind, Level, Length and Breadth are required. Kind is a measured-element kind such as Masonry wall or Rectangular slab. Building may be blank when the project has one. Numbers use a point as the decimal separator. ARTO checks every row with the same calculation as the element editor and lists each problem with its line. Nothing is added unless every row passes, and a row that repeats an existing element name, kind and level is rejected.

### SOR reference

Use **SOR reference** in the bottom bar to show or hide the read-only guide. Select a rate version, browse by chapter, or search by code or text. Select a work item to see its specification, unit, rate and source. Hiding the guide preserves the version, search and selection. To add work to a project, use the catalogue picker under **Design and specifications**.

### Resource library

Choose **Resource library** under Resources to search definitions by code prefix and catalogue. Select a definition you created and choose **Publish** to create its next version, or enter a new name, unit, catalogue, edition, source and licence. Imported schedule items are read-only. **Pin to project** adds the selected version to the open project. To import a schedule of rates, choose **Choose SOR CSV…**, map the Code, Description, Unit and Rate columns, enter the catalogue details and decimal format (rates are always in Indian rupees, ₹), then **Preview import**. Rows with errors are listed, and **Import** is enabled only when none remain.

### Archi Calc

The architect calculator is no longer part of ARTO. It is a separate app with its own repository and installer: [Archi Calc](https://github.com/HolagundiWorks/Archi-Calc).

### Project property and zoning

Open **Project details → Property and survey** to view the saved property title, client name as per Aadhaar, address, plot and assessment numbers, locality, survey number, PID, ward, Khata, surveyed dimensions, and Check Bandi boundaries. Use **Edit project details** to change them. Enter a surveyed site area in square metres and the dimensions in metres. Set **Survey depth axis** to the direction measured as depth on the survey. Enter average depth or width where applicable. The zoning calculation uses the surveyed site area when available and uses the average dimensions for the axes where entered.

Select **Hospet**, **Hampi**, **BBMP**, **Belagavi**, or **Hubballi–Dharwad** under **Planning authority** in **Project details → Overview** before saving a new project. The saved authority is read-only in the overview and in **Project zoning**. To change it, use **Edit project details** and save again. **Project zoning** opens the saved authority’s form. **Save project zoning** saves the inputs for that authority. If you later return to a previous authority, its saved inputs are available again. In Hospet, select a building type and record height, parking inputs, road widths, names, classifications and surveyed offsets. The widest road is the main road. Select the main road when the widest roads tie. The other roads are shown in width order. Frontage and depth follow the chosen road and the fixed survey axes. Use **Calculate all** to view the regulation results and **Export PDF** to save the report.

### Hospet Zoning Calculator

After selecting **Calculate all**, choose **Export PDF** to save the site inputs, calculation results, source notes and the **Documents required** checklist. Changing an input clears the results until you calculate again.

The **Deviation comparison** card shows the applicable Table 3 values beside a requested planning scenario with a 5% relative increase in FAR and a 20% relative increase in ground coverage. For example, 60% coverage becomes 72%. Confirm whether any deviation is permissible for the project with HUDA.

For a miscellaneous site, choose **Reference → Zoning** and select **Hospet** under **Planning authority**. These inputs stay separate from saved projects. To use the same calculator independently, open **BYLO Calc** from the Windows Start menu and select **Hospet**. Enter the project use, **North–south (m)** and **East–west (m)** dimensions, and building height in **Site inputs**. Select each boundary's road width or **No road**. The widest road becomes **Front** and the next widest becomes **Front 2**. For tied widest roads, select the primary front. Plot area is north–south × east–west for a rectangular site. A north or south front uses the east–west dimension as frontage and the north–south dimension as depth. An east or west front reverses those roles. **Controlling setbacks** shows the derived primary frontage and depth. Front 2 uses the depth perpendicular to its own road. Choose a specific **Building use** in **Site inputs**. It supplies the FAR and setback group, parking occupancy and corridor category. Enter any required parking area, bed count, room count or dwelling counts in **Parking inputs** within the site panel. Select **Calculate all** to see FAR, setbacks, building lines, parking and corridor width on the same page.

Setbacks use the depth inward from each road-facing boundary. Each road direction has a row with its width and classification. For Table 18, the four listed road widths match exactly. Select the authority-confirmed Table 18 row for a national highway, state highway or major district road. The controlling setback is the larger of the exterior setback and the centreline requirement measured back from the plot boundary. Open **Surveyed centreline distances** to enter measured offsets. When an offset is blank, the calculator marks the result as estimated using half the road width.

The ruleset uses [Hospet Local Planning Area Master Plan (Revision 1), Annexure II](https://indiapropertyregister.com/files/plans/7f073dc0cbcb0fbee5777ddde005fff396c049231e7f3f84dbf21791b5345d58.pdf#page=26), printed pages 102–104 and 109–110. Table 1 values are read in metres, following its column headings and notes. Table 2 uses 4.5 m on all sides above 15 m through 18 m, and 5 m above 18 m through 21 m. Table 3 uses the plot-area band for coverage and reduces FAR to the road-width band when the road is narrower than required. The footprint shown is based on coverage alone. Table 11 rounds partial car spaces up, applies the shop exception and hospital or nursing-home area minimum, and estimates the scooter and cycle allocation as 25% of car parking area.

These calculations cover the cited tables for preliminary design. Confirm the permitted use, height restrictions, setbacks, parking layout and other site-specific rules with HUDA before filing. Check applicable updates, including the [May 2026 Karnataka zoning notification](https://egazette.servantsofknowledge.in/details/in.gazette.karnataka_eo.2026-05-22.10356/), against the plot and proposal.

### Hampi Zoning Calculator

Open **Hampi zoning** in ARTO or select **Hampi** in **BYLO Calc**. Choose a village, then confirm the parcel’s planning area, mapped land use and special controls against the authority’s survey maps. Enter the net site area. For an ordinary buffer or peripheral settlement, enter the distance from the existing built-up envelope. For a monument-regulated parcel, enter the monument height and confirm the required clearance before screening building types. [Official survey maps](https://hwhama.tpa.gov.in/en/LPAM)

Select a building type from the screened list. Enter the north–south and east–west dimensions, front boundary, existing road width and road classification. A listed road class requires the surveyed centreline offset. Enter the proposed height, storeys and applicable parking quantities to check the proposal. **Calculate** shows FAR, coverage, setbacks, building line, corridor and parking where available. **Export PDF** saves the inputs and results.

The calculation uses the Hampi master plan’s village and land-use provisions and its own Tables 4, 5, 7, 14 and 15. The village list follows Part A, Table 1. The calculator covers standard single-frontage building proposals in the represented uses. Refer corner sites, private access, road widening, special layouts, agriculture and tourism proposals, and uses requiring special permission to HWHAMA. Where Table 5 does not identify a unique road-width fallback, the result calls for authority review. The PDF is a preliminary screening record. [Master plan and village list](https://hwhama.tpa.gov.in/en/master-plan) · [HWHAMA zonal regulations](https://hwhama.tpa.gov.in/en/node/118)

### BBMP Zoning Calculator

Open **BBMP zoning** in ARTO or select **BBMP (Bengaluru)** in **BYLO Calc**. Enter the city corporation, mapped RMP land use and planning ring, plot area, existing public-road width, site dimensions and front boundary. Choose a screened building type. Enter the proposed height above any parking-only stilt and record the stilt height separately. For a small plot with a one-side setback, select which side will carry it. Enter the confirmed building line measured inward from the plot boundary if one applies.

Select **Calculate** to review base FAR, the setback envelope, development checks and applicable parking. Select **Export PDF** to save the inputs and results. **Include 2003 Table 4 setback comparison** shows the older byelaw values for buildings up to 9.5 m as a reference.

This calculator covers standard rectangular, single-frontage plots up to 4,000 m² in four mapped residential and commercial zones. It covers Table 8 and the applicable Table 9 height bands on eligible plots. Table 9 uses total height for buildings over 15 m, including a parking stilt where present. It uses the lower of the two Table 10 bands when the site area and road width give different bands. The footprint is bounded by the entered plot area and the setback envelope. Obtain a separate review for corner sites, irregular plots, road widening, private access, special overlays, and uses outside the screened list. Higher bands screen setbacks only and require separate height eligibility, access and fire review. Confirm parking bay dimensions and any exemption or additional parking with the city corporation.

The calculation references the [RMP 2015 zoning regulations](https://site.bbmp.gov.in/documents/Zoning_Regulations_RMP2015f.pdf), the [January 2026 Gazette](https://egazette.servantsofknowledge.in/details/in.gazette.karnataka_eo.2026-01-05.9676/), the [October 2026 Gazette](https://egazette.servantsofknowledge.in/details/in.gazette.karnataka_eo.2026-10-17.12631/) and the [2003 building byelaws](https://site.bbmp.gov.in/documents/BBMP%20Building%20Bye-Laws%202003.pdf).

### Belagavi and Hubballi–Dharwad Zoning Calculators

For a miscellaneous site, select **Belagavi** or **Hubballi–Dharwad** in **BYLO Calc**. For workbook-backed inputs, select the authority in **Project details** and open **Project zoning**. Enter the mapped density or FAR area, the land-use zone, net plot area, road width, site dimensions and front boundary. Select a building type and enter the proposed height. If a building line applies, enter the distance confirmed from the plot boundary. Commercial proposals also require the assessed parking floor area. **Calculate** shows base FAR, coverage, footprint, setbacks and applicable parking. **Export PDF** saves the preliminary calculation.

Belagavi uses the Belgaum Master Plan 2021 Revision II, Tables 2–4 and 11. Where adjoining road-width labels overlap, this calculator uses the lower band at the shared boundary. Hubballi–Dharwad uses the Hubballi–Dharwad Master Plan 2031 Revision II and its amendment to Tables 10-1 and 10-3 for setbacks, with Tables 11-1, 11-3 and 11-10 for the other limits. These profiles cover ordinary rectangular, single-frontage houses and selected commercial buildings. Confirm current amendments and refer corner plots, road widening, special overlays and group housing to the relevant authority. Higher bands screen setbacks and require separate checks for access, use and fire requirements. [Belagavi zoning regulations](https://belagavi.uda.gov.in/en/zonal-regulation) · [Hubballi–Dharwad planning documents](https://hubballi-dharwad.uda.gov.in/en/planning) · [State zoning amendments](https://egazette.servantsofknowledge.in/details/in.gazette.karnataka_eo.2026-05-22.10356/)

### Karnataka General Zoning

Select **Karnataka General · Outside Local Planning Areas** in **BYLO Calc**. Use it for preliminary screening of standard rectangular sites in urban or rural local-body jurisdictions outside declared Local Planning Areas. Confirm the site's jurisdiction, choose a building use, and enter the north–south and east–west dimensions, proposed height and road widths. Enter any prescribed building line as a distance from the relevant plot boundary. When the widest roads tie, select the primary front. Select **Calculate**, review the results and any site findings, then choose **Export PDF**.

The calculator uses Regulations 16–17 and Tables 4, 4A, 5 and 6 for setbacks, with applicable occupancy checks from Table 9 and parking from Table 8. Below 15 m the setback calculation uses the ordinary tables, subject to the plot and road height limits. At 15 m and above it switches to Table 5 and compares Table 6 where industrial. Each controlling frontage uses its own road-width band for the front setback and any confirmed line. For residential sites up to 150 m², select the side swap only if seeking approval under Table 4 note (i). Table 6 supplies low-rise industrial FAR and coverage. For other cases, enter the limits and source in **Authority-confirmed FAR and coverage** if supplied by the relevant authority. The app reports the setback envelope as a percentage of the plot and labels it separately from the permitted ground coverage. Confirm applicable corridor width with the authority. The parking estimate rounds upward to whole bays and displays bay area without circulation. Above 55 m the Table 5 allowance is applied conservatively in started 5 m increments. Confirm the applicable road width above that height and any unlisted or ambiguous road or dwelling-size band with the authority.

The app screens standard new buildings. Gramatana and existing-building exceptions, special-control overlays, courtyards, mixed use, filling stations, and authority-specific relaxations require separate review. [Karnataka Government notifications, UDD 16 TTP 2023 (E), published 19 May 2025](https://mangaluru.adtcp.gov.in/en/government-notifications).

### BYLO Calc for miscellaneous sites

Open **BYLO Calc** (Building Bye-Laws Calculator) from the Windows Start menu. The splash artwork appears on the launch screen until you select a **Planning authority**. The combined app includes Hospet, Hampi, BBMP (Bengaluru), Belagavi, Hubballi–Dharwad, Kalaburagi Draft 2041, and Karnataka General for sites outside declared Local Planning Areas. Each authority opens its own form and PDF export in the same window. Switch with the selector at any time. Each form retains its inputs and results until you close the window.

Enter parcel, road, building and parking inputs on the left. New site forms start at 10 m, with 8 m for Hampi. Change the height and recalculate to use the applicable local band. Hampi reports proposals above the mapped height cap for review. Saved heights take precedence over defaults. The results and PDF group FAR and coverage, setbacks and building lines, parking, corridor width, and site or proposal checks. The layout stacks at narrower widths.

Use **Project → Project details** to enter the project name, client name, PID, ward, area or locality, city and village. These fields appear on each authority's PDF cover. Enter the measured site area or dimensions separately in the authority form.

Use **File → Save project** or **Save project as** to write a local `.bylo` file. **File → Open project** restores project details, the selected authority, and the inputs for each authority edited in the file. Select **Calculate** again after reopening to generate results and a PDF. A BYLO project contains site and client information, so share the file only with its intended recipients.

Open **Reference → Definitions** to search the 73 definitions in Section 2 of the supplied Kalaburagi Draft 2041 regulations. The guide names its source. Consult the selected authority's rules when definitions differ between jurisdictions.

Hospet and Hampi report the smaller of the setback envelope and the coverage- or use-limited footprint. Their solar section uses the selected solar occupancy and its own floor area, rooms, beds, workers or dwelling count. Hampi also screens the proposed covered area against the 300 m² Schedule II accessibility threshold for public uses.

BBMP uses the Table 9 stilt minima above 12 m through 15 m total height on plots above 250 m², taking the greater of each Table 8 setback and the applicable stilt minimum. Belagavi and Hubballi–Dharwad support apartment parking by dwelling band. For boundary or larger-unit cases identified on the forms, confirm the applicable parking basis with the authority. Hubballi–Dharwad shows the combined car and scooter bay area and reports applicable premium FAR separately from base FAR.

In Karnataka General, enter a courtyard's dimensions and tallest adjoining wall to screen Table 7. The report excludes its open area from the footprint and applies Table 5 height setbacks where required. **Solar and EV charging** screens the Annexure II hot-water trigger and calculates charging spaces from the authority-confirmed parking share and notification reference.

| Authority | Roads and building lines | FAR, coverage, parking and corridor |
| --- | --- | --- |
| Hospet | Compass frontages, width-based and classified lines, and surveyed centreline offsets | Tables 3, 11 and 12, with the separately labelled deviation comparison and HUDA document checklist |
| Hampi | Single public frontage, Table 15 classification and surveyed offset | Mapped use screening, development limits, occupancy parking where listed and corridor width |
| BBMP | Single public frontage and confirmed building line | Base FAR, setback-limited footprint, supported parking cases and RMP Table 24 exit corridor width. Confirm coverage and additional egress requirements for the proposal. |
| Belagavi | Single public frontage and confirmed building line | Base FAR, coverage, supported parking and Table 13 corridor widths for houses, retail and offices |
| Hubballi–Dharwad | Single public frontage and confirmed building line | Base FAR, coverage and supported parking. Table 10-6 supplies retail and office corridor widths and distinguishes internal dwelling stairs from common stairs. |
| Kalaburagi Draft 2041 | Compass frontages, widest-road selection, corner setbacks and confirmed Table 17 lines entered from the plot boundary | Draft Tables 2–4 and 6 supply the implemented setback and FAR bands, with Table 8 parking and draft corridor widths. Confirm numeric coverage with KUDA. |
| Karnataka General | Compass frontages and confirmed building lines on each road | Table 8 parking and low-rise industrial FAR and coverage. Confirm other FAR, coverage and corridor requirements under applicable bye-laws. |

Hampi, BBMP, Belagavi and Hubballi–Dharwad refer corner and special-control sites for separate review. Verify restaurant corridor classification where the regional tables do not identify a specific restaurant row. The Hospet deviation scenario and document list are specific to that profile.

#### Kalaburagi Draft 2041

Select **Kalaburagi · Draft 2041** to screen a standard rectangular plot. Enter the existing road widths, including main and service roads where the draft aggregates them for FAR. If more than one road has the widest width, select the primary front. For a listed road, choose a stretch under **Draft Table 17 building lines** and enter the surveyed centreline-to-boundary offset. The calculator converts the published line to a boundary distance and applies the greater of the setback and the applicable line. A manually confirmed boundary line can also be entered. Record the mapped use and approval reference in the form for the PDF. KUDA's publication identifies 2041 as provisionally approved and submitted for final approval. Confirm the governing approved rules before using the figures for an application. [KUDA notice](https://kalaburagi.uda.gov.in/sites/kalaburagi.uda.gov.in/files/gazate.pdf)

The report identifies the draft basis and separates the geometric setback envelope from the coverage allowance. It uses the lower applicable road-width FAR band, rounds parking capacity upward to whole bays, and identifies ambiguous draft boundaries for review. For example, Tables 2 and 3 exclude a building height of exactly 15.00 m, and Table 8 leaves dwellings of exactly 75 m² unclassified. Confirm the approved plan and amendments, coverage, mapped use and special controls with KUDA. Large development plans, plot widening, overlays and special schemes require separate assessment. [Kalaburagi Draft Master Plan Revision III–2041](https://kalaburagi.uda.gov.in/sites/kalaburagi.uda.gov.in/files/DRAFT%20ZR%20BOOK%20%28revision-3%202041%29.pdf).

### Building and levels

Open **Building and levels → Project datum**. Each building shows a read-only section with horizontal lines and signed offsets, ordered from highest to lowest. The diagram is not to scale. Choose **Edit project datum** or **Edit building levels** and confirm the warning before making changes. Changing saved levels can affect quantities and totals when an estimate is recalculated or rebuilt. Choose **Natural Ground Level**, **Road Level** or **Plinth Level** as the datum. ARTO fixes the selected field at **0.00 m**. Enter the other two heights as signed offsets from it.

In **Floor setup**, enter the number of floors above and below plinth. If the heights are uniform, enter one finished-floor-to-finished-floor height and one lintel height. For different heights, clear **All floors have the same heights** and choose **Set individual floor heights** to enter each interval and lintel. Choose **Generate levels** to populate the elevations. Numbering follows elevation relative to the datum, and a separate LVL 0 is included when no floor coincides with it. Generation opens **Level details**, where you can adjust individual level or lintel values before saving. Regenerate after changing plinth or the datum if the floor stack should follow the new reference. Existing numeric datum projects retain their manual setup.

For a blank BOQ, choose **Estimates → New manual estimate** and add your own work descriptions and measurement templates.

1. In **Design and specifications → Scope of work**, tick the items to include and choose **Save and select specifications**. Use **Add custom BIM item** for a missing item. Custom items support rectangular area or volume and are saved in the project.
2. Expand an item to show related work from the bundled SOR. Ctrl+click to select individual entries or Shift+click to select a range. The collapsed header shows the selected count. For Earthworks, you can select both **1.4.1** for depth up to 1.5 m and **1.4.2** for depth over 1.5 m through 3 m. Set an optional default, or use **Level specifications** for location-specific mappings. Use **Browse specifications** for other compatible work or to publish custom work, then choose **Save and enter measurements**.
3. Choose the building and enter each row's description, level, dimensions, count and source. Use **Add measurement row** for additional occurrences or a different measurement type. For Earthworks excavation, explicitly choose the applicable depth band on each row. Tab moves between cells and Enter moves down to the next editable cell in that column. Blank rows are skipped. Resolve any missing prerequisites shown above the table, then choose **Save measurement rows**. Use **Review saved measurements** for quantity traces and detailed editors.

Rectangular volume work uses length × breadth × height or depth. For rectangular area work, choose **Length × breadth**, **Length × height** or **Breadth × height**. The table enables the two dimensions used by that orientation. Enter dimensions in metres. ARTO converts the resulting square metres to square feet when the selected specification bills in `sqft` or `ft²`. Wall volumes can derive height from the saved base and top levels.

To check the conversion, map a `cum` specification to a volume activity such as excavation and a `sqft` specification to a rectangular area activity such as a screen. In **Enter measurements**, choose the specification for each row. Save the rows, create a building-item estimate, and open **Pricing and issue**. The pricing table shows the work code, description, **Measured quantity**, **Billing quantity**, rate, amount and status, with the total below.

In a new building-item draft, open **Estimates → Measurements** and expand a work item. Edit **Nos** and the dimensions enabled for that item. Volume rows use three dimensions, and area rows retain their selected orientation. Positioned wall openings appear as separate deduction rows. Activities with only a documented net quantity and approved contract quantity overrides use a direct quantity field. Existing estimate revisions retain their saved rows.

When the units differ, a priced Excel or PDF estimate includes both measurement and billing quantities. Pricing and issue and the formatted reports display quantities to two decimal places. Amounts use the full converted quantity before rounding. After export, the status bar shows the file location and offers **Open export**.

| Activity | Dimensions in metres | Measured quantity | Billing quantity |
| --- | --- | ---: | ---: |
| Length × breadth | 3 × 2 | 6.00 m² | 64.58 sqft |
| Length × height | 4 × 2.5 | 10.00 m² | 107.64 sqft |
| Breadth × height | 2 × 1.5 | 3.00 m² | 32.29 sqft |
| Length × breadth × depth | 2 × 1.5 × 0.8 | 2.40 m³ | 2.40 cum |

In **Measured elements**, select a family to see its measurements and add actions. Each measurement editor offers only dimension types for that element kind. For rectangular RCC slabs, enter the clear plan length, breadth, thickness and count. For a rectangular footing, enter the approved or measured length, breadth, thickness and count of identical footings. For a wall, select its base and top levels, then enter length, thickness and the verified total opening area. Enter zero opening area for a solid wall. Select a saved element to review its gross volume, deductions, net geometric volume, source and formula.

Select a masonry wall and open **Wall opening schedule** to record a positioned opening. Enter its mark, offset from the chosen wall start, sill above the wall base, rough width, rough height and source. Openings may touch edges and must fit without overlapping. Confirm before replacing a previously saved aggregate opening area. Remove or edit a scheduled opening to recalculate the same wall activity.

For wall work billed in square metres, use **Add area-based wall** and choose an area specification. Record measured rectangular portions and use the count for identical portions. Account for openings and shared portions in the entered dimensions. Use separate rows for irregular shapes or differing clear dimensions.

Choose **Wall finish surfaces** to assign plaster, paint or cladding separately on faces A and B. Select a saved area-based specification and choose whether to measure the whole face or deduct all measured openings. The result shows gross, deductions and net area.

Enable **Stairs and ramps**, **Fabrication**, or **Glazing and cladding** to add a stair waist, fabricated member or rectangular panel. Enter the measured inclined length for a stair waist or the approved unit mass for a fabricated member. Glazing and ACP quantities use rectangular panel dimensions.

For foundations, **Add foundation excavation** and **Add foundation blinding** record independent rectangular volumes. Enter the measured length, breadth and depth, the number of identical occurrences and the source reference. Measure overlapping pits as non-overlapping portions. Select the appropriate mapped volume specification when entering each activity. Excavation and blinding do not inherit the RCC footing specification.

Use **Add foundation formwork** to record the measured contact area of rectangular faces. Enter dissimilar faces separately and use the count for identical faces. Use **Add foundation backfill** and **Add foundation disposal** to record separately measured quantities in cubic metres. Select the work specification for each activity. ARTO uses the dimensions and source entered for each row, so the estimator must review overlap, reuse, and any work already covered by another rate.

Choose **New estimate** from **Estimates** or **Measured elements**. Review quantities by building and level, the effective specification and rate for each activity, and any contract quantity or composite coverage before creating the draft. The estimate snapshots the saved scope. Unmapped rates remain available for pricing review before issue. For CAD quantities, choose **Import CAD takeoff CSV**, review the rows and create an unpriced draft. A revised export creates a separate draft for comparison.

During **Review measured scope**, apply a documented quantity override or choose the covering activity for work included in a composite rate. Covered work keeps its measurement and contributes zero separately billed amount once the covering line is priced. The contract reference is retained with the generated item.

In the review, pick a work item, enter the contract quantity, covering activity or activity specification, and give the contract reference (required whenever any of the three is set). Choose **Apply decision** to record it. The applied decisions are listed below the form, and clearing all three fields removes the decision. Apply or reset the current fields before choosing another item or **Create reviewed estimate**; the page will not create the estimate while a decision is unapplied. **Reset decision fields** restores the saved values for the selected item.

Use **Element specification** on a measured item to set a type or instance override. Use **Link saved drawing length or count** to reuse a calibrated length or a calibrated count (a Count takeoff in each) already recorded in a workbook takeoff row. A linked count sets how many identical members the element covers and is locked to the drawing until you clear the link. A masonry wall has no count. Panel and area elements (glazing, ACP, stair treads and risers, foundation formwork, area wall) can also take the area of one member from an m² row of an ARTO CAD Kit CSV with **Link CAD area to element**. The quantity is then the CAD area × Nos, length and breadth are not used, and the area link cannot be combined with a length link. If a newer drawing revision is imported, review and relink before creating a new draft or approving the linked work.

In **Design and specifications → Room finishes**, record measured floor and ceiling areas and explicit exclusions. Under **Further layers over the same area**, name a layer such as screed or waterproofing, choose its specification and select **Add layer** (up to 10 per room surface). Each layer becomes its own estimate line with the same net area. On a masonry wall with positioned openings, **Wall finish surfaces** also takes a **Reveal depth** (no more than the wall thickness). The reveal area is the depth times the two jambs and head of each opening, plus the sill when **Include the sill in reveals** is ticked, and becomes a separate estimate line with the finish specification. This reveal rule is a proposal (decision D-14); it applies no contractual deduction or addition rule. In the wall opening editor, save rough dimensions as a named type to reuse them on other openings. Enable **Stairs and ramps** to measure landings, groups of identical treads, and groups of identical risers in addition to the waist slab.

For stirrups and distribution bars, **Approved spacing zones** takes zones as `length@spacing` in metres, for example `1.2@0.1; 1.6@0.15; 1.2@0.1`. Leave **Bars per member** empty to derive it, or enter it and ARTO checks that it matches. Each zone counts its length divided by its spacing, rounded up, and one closing bar is added for the member. This counting rule is a proposal (decision D-12), so check the count against your approved bar schedule.

**IS detailing rules** on the reinforcement schedule shows, for a chosen bar diameter, steel grade (Fe 250 to Fe 550D) and concrete grade (M20 to M60): the unit mass (d² ÷ 162), the development length (0.87 fy φ ÷ 4 τbd, with the 60 % bond increase for deformed bars and 25 % for compression), lap lengths for flexural tension, direct tension and compression, the 45°, 90°, 135° and 180° bend deductions, the standard 180° hook and the stirrup hook extension. It also gives the cutting length of a closed rectangular stirrup from the member width, depth and clear cover (2(a + b) plus two hook extensions, less three 90° and two 135° bend deductions). **Use as stirrup bar mark** opens the bar editor filled with that stirrup. These rules are proposals until decision D-13 is resolved, so check them against your approved detailing, which always takes precedence. **Reference → IS standards** lists the BIS standards that material specifications cite (cement, aggregates, concrete, reinforcement, structural steel, masonry, finishes and glass) with their grades and classes. It is a reference list of numbers and titles, not the standards themselves. With a project open, select a standard and choose **Adopt for this project** (or **Remove from this project**). Adopted standards are saved with the project and appear as "Standards adopted" on the cover of PDF, Excel, CSV and JSON estimate reports. In the bar editor, **Fill unit mass from IS 1786** sets the unit mass from the diameter, and **Add IS lap allowance to cutting length** adds the chosen number of laps, at the lap length for the chosen concrete grade and lap condition, to the cutting length. Both only fill the fields when you click, and need a diameter and a steel grade such as Fe 500. Enter a straight bar length to get the cutting length with a 180° hook at both ends, and a crank height and number of cranks for a bar cranked at 45°; **Use as hooked bar mark** and **Use as cranked bar mark** start a bar mark from them.

In a reinforcement schedule, enter approved segment lengths and a signed adjustment only when the approved detail supplies both. For early planning, a sourced preliminary allowance can be recorded separately and must be cleared before adding an approved schedule.

To reuse standard dimensions, enter an optional type name before saving a manual measurement. Choose that type when adding another element of the same kind. Enable **Vertical RCC** for rectangular columns or **Horizontal RCC** for rectangular beams. Use the approved clear length, section and count from the detail and record its reference.

Select a footing, beam or column in **Measured elements**, then open **Reinforcement schedule → Add bar mark**. Enter the approved drawing or BBS revision, mark, grade, diameter, shape reference, cutting length, bars per member and approved unit mass. The schedule multiplies bars per member by the saved count of identical members. Select a mark to inspect its total cutting length, mass and calculation. Each schedule uses a single approved source revision.

Use **Import BBS…** to preview a replacement schedule. Supply the approved revision and a CSV with the columns `mark,grade,diameter_mm,shape,cutting_length_m,bars_per_member,unit_mass_kg_m`. Use decimal points and counts per member. Confirm replacement after reviewing the marks and total mass.
In the WinUI preview, **Measurements** is laid out like a measurement book. A shared header labels the work item, billing UOM, rate, measured quantity and amount. Use **Find work item** to filter by code or description. Expand a work item to enter measurements or open its **Work specification**. Below it is a table with columns Sl, Item, Deduct, Nos, Length, Breadth, Height and Quantity. The work's unit sets which dimension columns can be filled:

- **Volume (m³):** length × breadth × height. Excavation uses depth, a slab or levelling course uses thickness, and masonry uses thickness as its breadth.
- **Floors and flooring (m²):** length × breadth.
- **Plaster, paint and other wall finishes (m²):** length × height.
- **Running work (m):** length only.
- **Count items:** Nos only.

When you pin an SOR work, ARTO suggests the matching template from its unit and wording. You can choose a different compatible template before adding the item. Type in the table directly. Quantities, the total and the amount update as you type, and rows that need attention show **Check**. Choose **Add row** for more rows and the bin icon to remove one. The pencil icon saves the table and opens the row's formula and notes. Choose **Save measurements**, or press Ctrl+S, to save.

## Back up and restore

1. Save pending project details.
2. Choose **Projects → Create backup** and select a new `.estibak` destination.
3. To recover a snapshot, choose **Projects → Restore backup** and name a new `.esti` file.
4. Open the restored file from the Projects menu. Compare it with your original before deciding which copy to use.

Backups contain committed data. Restoring creates a separate workbook and preserves the original backup. See [workbook compatibility](../workbook-format.md) for schema details.

## Save project specifications and assign them to building items

Existing projects can choose **Upgrade to BIM element catalogue** to adopt the 11-group hierarchy while keeping assignments and measurements. During estimate review, **Activity specification** assigns compatible saved work to an individual measured activity. Enter a contract reference for the override.

1. Save **Building and levels**, then choose the applicable BIM items under **Scope of work**.
2. Choose a saved specification or add one using **Browse specifications** for the selected item. Saving the scope keeps the definition in the project specification library.
3. Assign the saved specifications to families. Set a default where appropriate and override it under **Level specifications** when a building or level uses different work. Save the measurements.
4. Start a **New estimate** and review the generated quantities. The building-item route accepts saved project specifications before freezing. **New estimate** remains available under **Other estimate routes** for traditional work schedules.

To request contractor rates, open **Agreement** and choose a contractor. New schedules use the saved project specifications. Use **Add missing specifications** to bring additions into an existing draft. Export a blank quote request, ask the contractor to fill **RateINR** while retaining the headers and identifiers, then import and review the rates before freezing the agreement.

Under **Resources → Branded materials** or **Branded works**, expand the add-rate form. Search the existing list and choose an item from the dropdown to copy its description and billing unit. For works, searches such as `uPVC window`, `fire door`, or `fabrication` can help locate an item. Choose **Manual entry** for an item outside the catalogue. Enter the brand, INR rate, and supplier reference before publishing. Pin a branded material for rate analysis or a branded work for estimate pricing. Branded works are also available in the project specification picker.

## Publish and pin work definitions

Open **PWD rates** for the bundled `2026-Q1` catalogue. **Works** expands to **Work items**, **Notes**, and a work category selector. Sub-items show the parent specification and a bold sub-item line. You can pin a work item from a main rate version to a writable project for use in estimates.

Choose **Export rates to CSV** from a main version. Edit the rate columns, preserve the headers and all rows, and save as UTF-8 CSV. In **Rate creator wizard**, enter a new year and quarter such as `2026-Q2` and review the changes before creating it. The format accepts Q1 through Q4.

From a saved project, choose **Project → Agreement schedule**. Select a contractor and a quarterly base version, add works, and enter rate overrides. Freezing publishes a version such as `2026-Q1-C01-A`, where `C01` is the contractor's code within the project. Carry the custom base RateCard in the app data directory for the full derived catalogue and CSV export.

The agreement sets both the specifications and the rates the contractor is paid at. In the WinUI preview it is a table of Sl, Code, Specification, Unit, SOR rate and Agreed rate. Leave an agreed rate blank to pay the SOR rate. Under **Add from an approved estimate**, choose an approved estimate and **Add its SOR works** to bring in every SOR work it prices at the agreement's base version. Custom estimate items and works missing from that version are reported and skipped. **Find SOR work** adds individual works.

### Estimate rate version

The WinUI **Measurements** page shows the estimate's **SOR rate version** and the editions of the work already pinned. SOR choices enter through project specifications. Changing the estimate's version leaves saved pins on their selected editions. Contractor billing follows the agreement version.

### Running account bills

Choose **Project → RA bills** after freezing a contractor's agreement. Choose the contractor, set the bill date and choose **New RA bill**. The bill records the agreement version frozen at that time, such as `2026-Q1-C01-A`, and is priced at its agreed rates.

1. Each agreement item appears as a measurement-book table with dimensions set by its unit. Measure only the work done since the previous bill. Unmeasured items count as zero.
2. The **Abstract** lists each item's previous, this-bill and up-to-date quantities and amounts. Previous figures come from earlier final bills. It updates as you type.
3. Choose **Save bill** to keep a draft, or **Discard draft** to delete it.
4. In **Bill details**, check **Certified by**. Choose **Finalise bill**, then **Confirm finalisation** on the page. A final bill is locked. Each bill keeps the agreement version it was created with. New bills use the latest frozen revision.

Only one draft bill per contractor is allowed. Bills are stored in the project file, schema 9. ARTO backs up older projects before upgrading them. Bills export to Excel and PDF. ARTO does not record taxes, deductions or payments.

Open **RateCard → Work definition library…**. Choose **New definition**, enter the name, unit, catalogue, source and rights, and optionally an edition. Choose **Publish version**. To revise a definition, select its latest published version, edit the fields and publish again.

With a writable project open, select the published version you want and choose **Pin selected version**. The project's **Resources** tab lists its saved snapshots, including their source and rights. Pinning a later version keeps both versions available. A read-only project displays its existing pins.

## Import priced SOR items

Choose **Import SOR CSV…** in the resource library, map the columns, review the preview and import. Search by code prefix and pin an item to the active project. See [CSV format and walkthrough](../resources-sor.md#custom-sor-csv-import).

## Price and issue an estimate

1. From the estimate register, select an item and choose **Review pricing and issue**. ARTO saves pending measurement cells and opens pricing at that item. **Back** returns to the same work item. You can also open **Pricing and issue** directly from the Estimates list. Review amounts or diagnostics for pinned work rates.
2. Select a line to enter a manual rate and reason, or add pinned material, labour and machinery consumption. Enter the unit for a rate with an unspecified billing basis. Set the analysis output basis and add nested rates and markups in order. Choose **Save pricing**.
3. Review the **Abstract** and **Resource statement**. Enter the local approver's name and choose **Approve**. Use **Start next revision** to continue editing. Select an earlier approved revision to see or export its frozen totals.
4. Under **Export estimate**, choose **Excel…**, **PDF…**, **CSV…** or **JSON…**. Clear **Include rates and amounts** for an unpriced copy. Draft and approved outputs carry their revision status.

### Reports in Excel and PDF

Estimates, RA bills and agreement schedules export to Excel (.xlsx) and PDF. Each report opens with a cover showing the project, parties and engineers, plus the company logo when one is set, and then its tables:

- **Estimate:** bill of quantities grouped by package and chapter, with rate, amount and total when priced. Then the abstract and the measurement book, with Nos, length, breadth, height or depth, and quantity, deductions shown as Less, and a net per item.
- **RA bill:** from the bill page, **Excel…** or **PDF…**. The abstract shows previous, this-bill and up-to-date quantities and amounts with totals, followed by the bill's measurements. A draft exports what is on screen and is marked DRAFT.

**Accessibility of exports:** PDF reports are not tagged for screen readers. For an accessible copy, use the Excel or CSV export of the same estimate or bill.
- **Agreement schedule:** from the Agreement page. It lists each work's code, full specification, unit, SOR rate and agreed rate. A draft is marked DRAFT.

Excel reports use one sheet per table, with number formats, a frozen header and landscape fit-to-width printing. Text such as `=1+2` stays text and never becomes a formula. PDFs are A4 landscape, with the table header repeated on each page and page numbers. After saving, ARTO offers to open the file.


## Invite and compare bids

1. **Approve** the estimate in Pricing and issue, then open **Project, Tenders and bids**, choose the approved revision and **Call for tender…**.
2. Save the tender package and send the `.estitender` file to each contractor. It holds the client, site, scope, due date, instructions, items and measurement sheets, and no rates. **Export tender package…** writes it again.
3. The contractor opens it in COBIT, which makes it a project, prices it there and sends back the bid file.
4. Back in **Tenders and bids**, **Import bid…** for each file. Importing a bidder again replaces their bid.
5. Under **Scoring**, set the price weight and criteria (weights total 100), give each bidder a mark out of 100 and **Save scoring**.
6. Read the ranking and each bidder's remarks, then **Excel…** or **PDF…** for the comparison report.

Ranking uses the tender quantities. A bid with an unpriced item is not ranked, and the "as proposed" amount (the bidder's quantities, omissions and added items) is shown but not scored. Bid files are [signed](#signed-files-between-companies) but not sealed: anyone who holds one can read its rates.

## Record transmittals

**Project > Transmittals** records documents you send or receive: date, party, method, purpose, subject, the documents with their
revisions and copies, and who acknowledged them. Numbers (TR-0001) are assigned in order and are kept in the project file.
Select a transmittal to export its covering note as PDF or Excel.

## Link measurements from drawings

This section describes the legacy WPF host. To measure a DXF now, use [Drawing takeoff](#drawing-takeoff-dxf) or the [ARTO CAD Kit](#arto-cad-kit-takeoff).

1. Open **Measurements**, select an item and choose **Drawings and takeoff**. Enter a drawing number and title and import an ASCII DXF. Importing the same number creates a new embedded version.
2. For DXF, confirm the unit and select a layer or vector entity. For PDF, select a page, enter a known distance in metres, choose **Calibrate 2 points** and click both ends of that distance. Select an extracted vector path or trace along the page image.
3. Choose **Length**, **Area** or **Count**, then **Preview** and **Link to item**. Use a matching measurement template. Select a linked row and reopen the drawing window to review its stored evidence. To update a superseded link, measure the new version and confirm replacement.

## Work with assemblies

In **Measurements**, under an area or volume item choose **Add assembly** or **Edit assembly**. The wall template provides a starting graph. Edit the input values and dependencies, select an output node and preview the result. Name each node's inputs by node ID; **Preview** lists every calculated value. **Apply assembly** produces one measurement row and keeps its ID when the graph changes. Use **Export template** and **Import template** to share a versioned assembly.

**Drawings and takeoff (WPF only).** On **Measurements** choose **Drawings and takeoff**. Open **Import a drawing**, enter a number and title, and import a DXF; importing an existing number creates its next revision. New PDF drawings cannot be added; those already in a project still open. For a PDF page, enter a known length in metres, choose **Calibrate page** and click its two ends. For a DXF, confirm the drawing units. Choose Length, Area or Count, then click points or select a vector path, use **Preview quantity**, pick a work item measured in the same unit, and choose **Link to work item** to add a measurement row that keeps the drawing evidence.

## Review issues and exchange projects

Open an approved revision in **Pricing and issue** and use **Review approved revision** to view approval history, compare two frozen issues or import tender rates. Tender CSV starts with `ItemId,Rate`. Copy item IDs from the approved BOQ, use the issue currency and pricing unit, and enter plain decimal rates. The review flags missing and unmatched entries. Choose a baseline in **Compare with** and select **Compare revisions** to list each work item as Added, Removed, Scope changed, Quantity or pricing changed or Unchanged, with quantities before and after and the amount change in ₹. The net change appears under the table. **Export review** saves the result as JSON.

Use **Projects → Export project package** to share a saved workbook with embedded drawings, pins and approvals in a single `.estipkg` file. Choose **Restore project package** to validate it and save a new `.esti` file. Use **Export pinned resources** and **Import pinned resources** to exchange only resource definitions and their provenance.
