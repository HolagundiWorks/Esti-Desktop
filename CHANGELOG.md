# ARTO changelog

## Unreleased

- **One ARTO app**: ARTO Admin and ARTO Takeoff are now part of ARTO. The **Administration** tab holds the database, backups, users and network sharing; managers and administrators edit the company profile, clients and contractors under **Company**; **Drawing takeoff** opens from **Project, Quantities** or an estimate. COBIT has the Administration tab too. Installing ARTO removes the two separate apps and keeps all data.
- **Bills from the contractor's phone**: a phone app made from COBIT can sign in to COBIT on the desktop, get agreements with their rates and send measured bills to **From site**.
- **Drawing takeoff**: the toolbar icons stay in view in a narrow window, long layer names wrap, and an approved estimate is view only.
- **Work calendar** in COBIT: set a project's working days and holidays, and the schedule skips days off.
- **Schedule baselines** in COBIT: keep the agreed programme and see how far each task has slipped.
- **Suppliers and stock value** in COBIT: supplier details print on orders, and stock shows its average rate and value. The stores file is upgraded once, with a copy kept.
- **Materials needed** in COBIT: what an estimate needs, what is issued, ordered and in stock, and an order for the rest.
- **Linked quantities** follow slabs and floors for flooring and ceilings, and a set of links can be saved and added to another item.
- **Drawing takeoff** starts slabs and footings from the project's usual thickness and depth.
- **Quantity mapper**: open an item's assembly as nodes.
- **Network sharing**: connected PCs also take mapped items, saved mapper groups and chains from the main PC.
- Table rows line up with their headings, and icon buttons keep one size beside text buttons.
- **Additional work**: the item form is empty again after each new item is added.
- The WPF app adds DXF drawings only. PDF drawings already in a project still open.
- **New names**: ESTI is now **ARTO**, ESTI-Builder is **COBIT**, Esti Admin and Esti Takeoff are parts of ARTO and the Esti CAD Kit is the **ARTO CAD Kit**, with new logos and icons. Files, data folders and office sharing work as before, and an update installs over the earlier version. Entries below use the names of their time.
- **Network sharing**: connected PCs can take the company profile, clients, contractors and rate lists from the main PC.
- **Network sharing**: limit a project to chosen users, and see who took out, read or sent back each project.
- **ARTO on the phone**: it connects to ARTO's office server on the office Wi-Fi. Its snags, queries, daily logs, other site records and running bills appear under **Execution, From site**. A running bill from site becomes a draft RA bill at the agreed rates; replies, statuses and bill states go back to the phone. A reply or status saved while the phone is syncing is kept.
- **One light design**: all apps are light, also when Windows is in dark mode, and the theme setting is gone. Text is Noto Sans in the apps and PDFs, and buttons, fields and rows are smaller. Windows contrast themes and Command density still work. The Windows accent colour no longer shows in buttons, fields or selections.
- **Carbon controls**: field outlines, selected rows and table headers use the shared Carbon colours, the shell and row commands use Carbon icons, and ARTO shows its name alone in the title bar. The main button in ARTO CAD Kit dialogs is Carbon Blue.
- The New and Edit estimate forms put the name and type side by side when the window is wide enough.
- **Administration**: a daily backup while it is open, and **Restore company…** into an empty folder.
- COBIT: purchase orders export to Excel and PDF.
- Rows drawn in drawing takeoff show their sizes on the measurement sheet and in printed measurements. The agreement report shows agreed quantities.
- Cutting lengths for hooked and cranked bars; renaming and deleting saved mapper groups; a setting for recent projects; more Hospet road widths.
- Drawing takeoff lists deductions as negative.
- Command buttons in ARTO, COBIT and the tool bar of drawing takeoff show icons, with the command name as tooltip.
- **Drawing takeoff** measures DXF drawings in its own window. It opens an ARTO project, shows the drawing as a reference and saves each line, area or count drawn over it as a measurement row of the chosen estimate item; the pick tool follows the item's unit. Items get their own CAD-style layers, volumes are picked as area then height (or the level's default), and a measured shape can be copied to count more of it. Drawings are read in the new **Drawing units** project setting (metres by default). ARTO no longer opens drawings.
- Accessibility: schedule bars keep their contrast, the quantity mapper has a Move node command that needs no dragging, repeated fields and ports have distinct names, images are named and the sidebar no longer cuts off labels.
- **Encrypted bids**: a bid on a signed tender can be opened only by the office that exported it. Unencrypted bids still import and are marked. Earlier versions cannot open an encrypted bid.
- A new estimate from frozen specifications opens its Mapped items page instead of the Quantity mapper.
- Mapped items open from the top of the Measurements page, and dimension rows can be pasted from a spreadsheet.
- **Security**: a signed-in company locks after 15 idle minutes; the office server limits sign-in guesses and connections from one PC and drops a silent one after 20 seconds.
- Mapped items: the next running bill keeps them, Enter moves to the next dimension row, and Duplicate copies a definition.
- **Mapped items in running bills**: type the executed dimensions once to fill every related agreement item.
- **Mapped items**: connect related items once under Reference, then type only dimensions in an estimate to fill all of them.
- Quantity mapper: wall, slab, column, opening and deduction nodes, DXF layer totals, saved groups and links shown as boxes.
- Quantity mapper: wire numbers, measured items and maths into item quantities on a canvas, after the specifications. Projects upgrade to schema 11.
- Linked quantities: a map on the Measurements page makes plaster and paint follow a measured wall.
- DXF takeoff has a menu bar with the ARTO CAD Kit tools: wall, beam, column, footing, slab, floor outline, opening, room and reinforcement bar.
- **Network sharing**: Administration serves projects to other PCs over an encrypted connection; ARTO and COBIT take a project out, then send it back.
- **Side panel bar**: the company, the signed-in user with Lock, and messages sit at the bottom of the side panel.
- **Menus**: every app has the same File, Company and Help menus; project pages are grouped into Setup, Quantities, Estimating and Execution.
- **Administration**: the company profile, users, clients, contractors and company backup in one place.
- **DXF takeoff**: load a DXF on an estimate and add lengths, areas and counts to its measurements. The CAD Kit link now points at the pushed file, and ARTO no longer opens DWG drawings.
- Optional **sign-in** for a company, with viewer, estimator, manager and administrator roles, and **Lock**. It controls access in ARTO and does not encrypt the files.
- **Additional work** approval: the contractor raises and submits a request, the office checks it and records the client's decision, and only approved work can be billed. A `.estiwork` file carries it between ESTI-Builder and ESTI.
- Work items have a rate type: **Complete** (as a PWD SOR item, with transport, scaffolding, curing and other incidentals), **With material** or **Labour only**. Market items hold a rate for each.
- Electrical and plumbing labour is billed per point or per item fixed, as labour-only market rates.
- Estimates can be made for nine trades (civil; flooring and cladding; painting and polishing; carpentry and woodwork; false ceiling; aluminium, uPVC, glass and ACP; electrical; plumbing and sanitary; furniture and furnishings) from main items and sub items, and an existing estimate can be split into them.
- Rates are split into **PWD rates** and **Market rates**. Market rates hold interior finishing items with specification, scope of work and rate type, and can be added to estimates and agreements.
- RA bills show additional quantities beyond the agreed quantity, and can bill additional items outside the agreement with their own rate and reference.
- The company and project dashboards list what needs attention: bids due, late tasks, quantities at or beyond the agreement and draft bills.
- Projects open on their workflow, with steps suited to ARTO, to a COBIT project and to a received tender. **Continue** on the company dashboard goes to the next step.
- A winning bid can be turned into a draft agreement schedule.
- The company dashboard asks for the company profile until it has a name.
- COBIT: project schedules with tasks, dependencies, critical path and timeline, and a company-wide list of unfinished work.
- COBIT: stock items, warehouses, purchase orders with part receipts, issues, transfers, adjustments and reorder flags.
- ARTO and COBIT open a company, with a dashboard, progress, and project, tender and document lists across it. Your existing data is the first company.
- Both apps start on a dashboard. Call for tender writes the tender package; COBIT turns it into a project and keeps the tender and bid inside it. ARTO no longer prices tenders.
- A half paisa now rounds up in estimates and agreements too, as it already did in RA bills and bids.
- Fixed popup messages cut off, an empty party when editing a transmittal, COBIT not starting with a damaged bid register, and help text showing Markdown symbols.
- Fixed a crash when a popup closed, including the progress popup of a slow export.
- Fixed cut-off large amounts, a crushed bidder column and a hidden side-panel item.
- ARTO and COBIT share the project code; COBIT adds your own code. Tenders, bids, bills, agreements, estimates and transmittals carry the code and a version.
- COBIT, a contractor's edition: company profile, bid register, own versioned rate lists with **Apply my rates** on a tender, and projects with estimates, contract and agreed rates, and RA bills.
- Transmittal register in both editions, kept in the project, with a PDF or Excel covering note.
- Amounts in the tender ranking, estimate and revision review use Indian digit grouping.
- Measured elements can link their length or count to a row of an Esti CAD Kit CSV (**Drawing links**). The row's mark, drawing and geometry hash travel into the estimate draft notes.`n- Drawing input: ESTI no longer imports PDF or DXF drawings. The Esti CAD Kit (forked from TOQ-CAD-KIT into `cad-kit/`, command `ESTITAKEOFF`) is the only drawing input. The CAD import review compares floors with project levels, refuses an already imported file and flags a changed drawing as a revision.
- Panel and area elements can take the area of one member from an ARTO CAD Kit m² row (**Link CAD area to element**); the quantity is the CAD area times Nos. an assembly now shows how the item's measured quantity changes before it is confirmed.
- Measured elements: link a calibrated drawing count to an element, checked against its evidence and carried to the estimate draft.
- Measured elements: import many elements from a worksheet CSV with row-by-row checks, all-or-nothing, and a blank worksheet to start from.
- Measurement book: Undo and Redo of saved changes (Ctrl+Z and Ctrl+Y outside text boxes), saved as new draft versions.
- Reinforcement: a bar mark can take approved spacing zones (length@spacing) and derive or check its bars per member. The counting rule is proposed as decision D-12.
- Reinforcement: **IS detailing rules** (bar mass, development and lap lengths, bends, hooks and closed stirrup cutting length) with **Use as stirrup bar mark**, and **Reference → IS standards**, a list of BIS standards for material specifications. Both are proposals pending decision D-13.
- Projects can adopt standards from **Reference → IS standards**; they print on estimate report covers. The bar editor can fill the unit mass from IS 1786 and add an IS lap allowance on request.
- Long tables page at 25 rows, more lists are tables, slow exports and imports show progress, and some explanations moved into popovers.
- Icons and pictograms come from IBM Carbon: side panel icons, more icon buttons and empty-screen pictograms.
- Records show as Carbon tables, key details as structured lists, on the 2x grid; button labels are shorter and Back, Edit and Remove are icon buttons.
- Pages use a top action bar, content cards and a bottom form bar, so buttons have three predictable places.
- Buttons follow Carbon: clear kinds, one primary per view, 32 px controls, equal-width groups and consistent placement.
- Tendering: make a tender from an approved estimate, price it in ARTO from a file with no rates (with remarks, specification proposals and editable measurement sheets), import the bids, score them on price and criteria and export the comparison. Projects upgrade to schema 10.
- Contractors have versioned rate lists that can be applied to a project's agreement schedule.
- Navigation: the main menus are now tabs along the top and their items are listed in the side panel.
- A project can link its CAD drawing and open it. **Push to ARTO** in the CAD kit sends the takeoff, and ARTO applies the reviewed changes to one estimate for that drawing.
- Esti CAD Kit **Floor** can draw its outline and cut-outs, and keeps them on the `ESTI-FLOOR` and `ESTI-CUTOUT` layers.
- ARTO CAD Kit takeoff: **Floor** measures slab concrete, soffit and edge formwork and optional finishes from a floor outline and its cut-outs (proposed rule D-15).
- Room finishes can carry further layers over the same area, and wall finishes can measure opening reveals (proposed rule D-14).
- Measurement book: Undo discards unsaved table edits and Redo brings them back; saves from the row editor, assembly editor and rate analysis join the undo history.
- Agreement schedule: add the SOR works of an approved estimate also when the project uses selected specifications, and compare the approved estimate with the agreed rates, with unmatched and unpriced items listed before billing.

- The Dashboard shows the project workflow as an ordered checklist with the next action, derived from saved project data and linked to each page.

- Standard input widths in the shared grid, so numbers and dates no longer stretch across a wide window. Project zoning and Scope of work open read-only with an Edit command and a Cancel and Save bar while editing.

- Inputs, dropdowns, list rows and buttons are more compact. Fixed light-theme defects: selected radio buttons, checked boxes, toggles and sliders now use Carbon blue instead of the system accent colour, and button icons no longer disappear on light backgrounds. Fixed road-frontage side labels wrapping in the zoning pages and gave the element family picker a minimum width.

- Tighter, more compact interface: Compact density is now the default, spacing steps and the type scale are smaller (body 13, title 18, section 15), and tabs, breadcrumbs and bands use less height. Density remains selectable in Settings.

- Office and Reference pages now show their sub-items as tabs (Company settings, Clients, Contractors; Zoning, Branded materials, Branded works, Resource library, RateCard with its category tabs). The menu entries still open the same pages.

- Removed the side panel. Navigation is through the menu bar and project tabs; Ctrl+, opens Settings.

- Zoning reference now includes Kalaburagi and Karnataka General. Added the coverlet coverage collector (ADR 0025).

- Refreshed the win-x64 package lock files so locked-mode restore passes with PDFtoImage and PdfPig; added the installer LegalCopyright key and a resolved-component licence table to the notices.

- Decided to keep untagged PDF reports (ADR 0024). The manual now points to the Excel and CSV exports as the accessible formats.

- Added a menu bar (File, Project, Office, Reference, Help). Office and Resources moved out of the sidebar into their menus; the Help menu opens the offline how-to topics.

- PDF reports and estimate exports now embed the document title, subject and creator. Structural tagging needs a PDF library with a tag tree; SkiaSharp does not expose one.

- Updates the Karnataka zoning rules to the latest BYLO set: mixed development (commercial with dwellings) in every authority, road-width and road-line checks for Hospet, Belagavi and Hubballi–Dharwad road bands that are half-open, surveyed net plot area for Kalaburagi and Karnataka General, eight city dwelling profiles, road widening and side naming. The WinUI zoning forms offer mixed development and road-cut inputs (proposed road width or surveyed cut), and BYLO Calc lists the eight city dwelling authorities.

- Adds **Drawings and takeoff** to the WinUI measurement book: register, PDF calibration, DXF units, length, area and count takeoff linked to work items.
- Adds assembly editing to the WinUI measurement book.
- Prices are in Indian rupees only and show the rupee symbol (₹); the currency field is gone from the pricing editor and the SOR import. See ADR 0023.
- Adds a **Resource library** page to the WinUI Resources navigation for publishing definitions and versions and importing SOR CSV schedules.
- Adds revision comparison, tender CSV import and review export to the WinUI Pricing and issue page.
- Adds **Paste rows** and Ctrl+D fill-down to the WinUI measurement book.

- Moves Archi Calc, the architect calculator, to its own repository (https://github.com/HolagundiWorks/Archi-Calc). ARTO no longer builds or ships it, and the `ArchiCalc` installer product, `--calculator` flag and `archi-calc.mode` marker are removed.

## 1.0.2-beta.8

- Launches **ESTI Calculator** as a standalone Windows Start menu app and leaves the read-only SOR reference in ESTI's bottom bar.
- Stacks Metric and Imperial results, uses standard area and volume symbols, and displays diagonal inch fractions rounded to the nearest 1/16 inch.
- Adds the floating-window toggle and a fixed-width bottom pane for the last 50 calculations and editable saved numbers. Double-click a result to save it.
- Uses shared IBM Plex Sans typography across the WinUI workspace and the calculator. The local WinUI installer bundles AutoCAD Kit 1.0.0 and the SOR catalogue.

## 1.0.2-beta.3

- Keeps WinUI open after report export and offers **Open export** in the status bar.
- Shows billing units and converted quantities alongside measured quantities in priced Excel and PDF estimates. Pricing and formatted reports display quantities to two decimal places.

## 1.0.2-beta.2

- Supports `cum` and `sqft` billing units and three rectangular area orientations in WinUI measurement entry.
- Shows saved building levels as a section with labelled elevation lines and signed offsets.
- Removes the spurious unsaved-changes prompt when going from newly generated measurements to pricing.
- Moves RA bill certification and confirmation into Bill details, resolving the reproduced dialog crash.

## 1.0.2-beta.1

- Adopts Material 3 Expressive in WinUI with an adaptive 4/8/12-column grid, shared spacing and grouped forms for project, office, estimating and billing workflows.
- Simplifies datum and floor setup, including generation from plinth, editable individual heights and read-only review of saved levels.
- Shows related SOR work automatically and supports several specifications per item. Excavation rows can use different depth bands.
- Adds measured foundation formwork, backfill, disposal and area-based wall work.

## 1.0.1

- Adds the 11-group BIM catalogue, project-local custom items, and an explicit upgrade for projects using the original catalogue.
- Guides building-item estimates through scope checkboxes, per-item specification dropdowns, and spreadsheet-style measurement entry.
- Starts new estimates from saved building items and reviews quantities, effective specifications and rates by building and level.
- Keeps manual, CAD CSV and frozen-specification estimate routes available.
- Adds compact Carbon themes, nested project tabs, labelled action icons and fixed save commands for measurements and RA bills.

## 1.0.0

- Prepared the first production-version Windows x64 WinUI package for local acceptance with offline help, the rate catalogue and the AutoCAD companion.
- See the [release qualification record](docs/testing/FINAL_RELEASE_QUALIFICATION.md) for public distribution and desktop cutover gates.

## 0.1.0-beta.9

- Rejects sloped DXF lines that cannot be represented faithfully in the planar takeoff viewer.
- Streams DXF text decoding and accepts UTF-8 input with a byte-order mark.

## 0.1.0-beta.8

- Added contract quantity and composite coverage review, element type and instance specification overrides, and saved calibrated drawing length links.
- Added room surface measurements, reusable opening types, and measured stair landings, treads and risers.
- Added separate preliminary reinforcement allowances and approved segment-based cutting lengths.

## 0.1.0-beta.7

- Added wall-face finishes, stair waist volumes, fabricated member mass and rectangular glazing and ACP takeoff.
- Added measured-element draft generation with compatible rate pins, and reviewed CAD takeoff CSV import.
- Added preview and replacement of approved bar schedules from CSV.

## 0.1.0-beta.6

- Added positioned wall openings with host containment and overlap validation, measurement provenance, and recalculated geometric masonry deductions.

## 0.1.0-beta.5

- Added approved-input reinforcement schedules for measured footings, beams and columns. Each bar mark retains its approved source, cutting length, count and unit mass.

## 0.1.0-beta.4

- Added the element family catalogue, building and level specification inheritance, and measured footing and wall quantities.
- Added reusable dimension types and rectangular beam and column measurements from approved clear dimensions.

## 0.1.0-beta.3

- Added optional project datum, building and relative level setup in WinUI.
- Routed SOR reference selections through project specifications and added a manual estimate entry point.
- Added developer attribution and bundled the AutoCAD companion with the local Windows x64 installer.

## 0.1.0-beta.1

- Added product help, licence information, diagnostics and release metadata for the WinUI preview.
- Added project specification lists, scoped contractor rate requests and branded material and work catalogues.
- Added versioned Windows packaging, checksums, explicit app file registration, and local recovery checkpoints.
- Added CAD Kit companion packaging and updated the WinUI calculator and SOR reference tools.

Earlier milestone evidence is recorded in the [roadmap](docs/roadmap.md).
