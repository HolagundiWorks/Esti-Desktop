# **ESTI — Complete Functional Specification**

**Construction Estimation, Quantity Takeoff and Parametric Cost Management**

This specification defines what ESTI is, how the application works, how information is organised, how users interact with it, and how construction quantities and costs are calculated.

Unlike the previous technical developer guidelines, this document focuses on the **functional architecture, application behaviour, data organisation, user workflows and business logic**. It should serve as the product specification before development begins.

# **1. What is ESTI?**

ESTI is an independent, open-source, native desktop application for construction estimation, quantity surveying, rate analysis and preparation of Bills of Quantities.

It is intended to replace the fragmented workflow in which architects and engineers use Excel for estimation, AutoCAD for measurements, PDF documents for specifications and separate reference books for construction rates.

ESTI brings these activities into a single structured environment.

**Excel**

Measurements and formulas

**CAD drawings**

Geometry and quantities

**SOR publications**

Rates and specifications

**Parametric modelling**

Relationships and dependencies

# **ESTI**

Integrated construction estimation workspace

Detailed estimates

Bills of quantities

Rate analysis

Cost abstracts

Material requirements

Revised estimates

ESTI is not a full CAD application, ERP system, accounting application or BIM authoring platform. Its primary responsibility is to understand, calculate, organise and document construction quantities and costs.

## **1.1 Intended users**

| User                | Primary use                                     |
| ------------------- | ----------------------------------------------- |
| Architect           | Preliminary and detailed construction estimates |
| Civil engineer      | Engineering measurements and quantities         |
| Quantity surveyor   | Detailed takeoff, BOQ and rate analysis         |
| Contractor          | Tender pricing and construction costing         |
| Interior designer   | Finishing and interior work estimates           |
| Government engineer | SOR-based departmental estimates                |
| Project consultant  | Cost planning and estimate comparison           |
| Student             | Learning construction estimation                |

## **1.2 Fundamental principles**

- Excel-like working experience without Excel's unstructured data problems.
- Native desktop performance without web-based interfaces.
- Drawing-linked measurements without requiring full BIM adoption.
- Reusable construction resources and specifications.
- Transparent, traceable and verifiable calculations.
- Offline operation with complete user ownership of data.
- Open-source distribution under Apache License 2.0.

# **2. Application information architecture**

ESTI shall organise its entire functionality around three primary environments:

**Projects, Resources and Settings.**

# **ESTI**

**Projects**

Project details

Drawings

Estimates

Measurements

Relationships

Rate analysis

BOQ & abstracts

Reports

Revisions

**Resources**

SOR libraries

Work items

Materials

Labour

Equipment

Specifications

Formulas

Templates

Measurement rules

**Settings**

Organisation

User preferences

Units

Currency

Calculation rules

Appearance

Storage

Backup

Import & export

The most important distinction is that **Projects contain project-specific information, whereas Resources contain reusable construction knowledge.**

For example, the rate and specification of M25 concrete belong to Resources. The quantity of M25 concrete required for a particular residential building belongs to a Project.

# **3. Application home screen**

When ESTI is launched, the user shall enter a project management workspace rather than an empty spreadsheet.

Proposed Carbon-style home screen with illustrative project data.

| Home screen action | Behaviour                                   |
| ------------------ | ------------------------------------------- |
| New project        | Launch project creation wizard              |
| Open project       | Open an existing `.esti` file               |
| Recent projects    | Display recently accessed projects          |
| Duplicate project  | Create an independent project copy          |
| Archive project    | Remove project from active workspace        |
| Import project     | Import supported estimation data            |
| Resources          | Open global construction resource libraries |
| Settings           | Configure application and organisation      |

ESTI shall allow users to work with multiple independent project files. Projects must not be locked into a central application database that prevents easy sharing or backup.

# **4. Project management**

A project represents an actual construction development, renovation, infrastructure work or other undertaking.

A single project may contain multiple buildings, multiple estimates, drawings and revisions.

## **4.1 Project hierarchy**

&#x20;**Residential Development — P001**

&#x20;Project information

&#x20;Client and consultants

&#x20;Drawings and documents

&#x20;Project resources

&#x20;Buildings and locations

&#x20;Block A

├── Foundation

├── Ground floor

├── First floor

└── Terrace

&#x20;Block B

&#x20;External development

&#x20;Estimates

├── Preliminary estimate

├── Detailed civil estimate

├── Electrical estimate

├── Plumbing estimate

└── Interior estimate

&#x20;Revisions

&#x20;Reports

Buildings, floors and zones are optional organisational structures. A small renovation project must not require the user to create an elaborate building hierarchy before entering measurements.

## **4.2 New project creation**

| Step                     | Information                                     |
| ------------------------ | ----------------------------------------------- |
| 1. Project identity      | Project name, project code, description         |
| 2. Project location      | Address, city, district, state                  |
| 3. Client                | Name, organisation, address, contact            |
| 4. Prepared by           | Architect, engineer, quantity surveyor          |
| 5. Project configuration | Currency, measurement units, rounding           |
| 6. Resources             | SOR library, specifications, resource catalogue |
| 7. Organisation          | Buildings, floors, zones, work packages         |
| 8. Storage               | Project filename and save location              |

Only essential information should be mandatory during creation. The user must be able to fill in the remaining details later.

## **4.3 Project workspace**

Project overview concept. The cost distribution represents example work packages.

The overview shall summarise the project, while the actual working interfaces remain spreadsheet-oriented.

# **5. Resource management**

Resources are the reusable foundation of ESTI. They are independent of individual projects and can be used across multiple estimates.

Over time, an architect or quantity surveyor should be able to build a complete personal or company-owned construction knowledge library.

## **5.1 Resource categories**

| Resource               | Purpose                                  |
| ---------------------- | ---------------------------------------- |
| Schedule of Rates      | Official departmental construction rates |
| Work items             | Measurable construction activities       |
| Materials              | Cement, sand, steel, bricks, tiles, etc. |
| Labour                 | Mason, carpenter, plumber, helper, etc.  |
| Equipment              | Excavators, mixers, cranes, vibrators    |
| Specifications         | Technical execution requirements         |
| Measurement rules      | Quantity calculation and deduction rules |
| Formulas               | Reusable calculation expressions         |
| Assemblies             | Composite construction systems           |
| Relationship templates | Linked construction quantities           |
| Unit catalogue         | Standard and custom measurement units    |
| Project templates      | Reusable project structures              |
| Estimate templates     | Standard estimation formats              |
| Report templates       | Print and export layouts                 |

## **5.2 Resource library structure**

&#x20;**Global resource library**

**Official resources**

Karnataka PWD · CPWD · Other departments

**Organisation resources**

Company specifications · Standard rates · Templates

**Personal resources**

Custom items · Formulas · Assemblies

**Imported resources**

Excel catalogues · External resource packages

## **5.3 Schedule of Rates**

The SOR manager shall support multiple departments, publication years, regions and amendments.

Each SOR library shall contain its own metadata, chapters and item catalogue.

| Field            | Example                            |
| ---------------- | ---------------------------------- |
| Department       | Karnataka PWD                      |
| Publication year | Selected SOR edition               |
| Chapter          | Masonry works                      |
| Item code        | Official source item code          |
| Description      | Brick masonry in cement mortar     |
| Specification    | Referenced technical specification |
| Unit             | m³                                 |
| Basic rate       | Rate from selected edition         |
| Region           | Applicable geographical region     |
| Amendment        | Applicable revision reference      |
| Source           | Publication and page reference     |

The application must not invent official rates or automatically assume that a published rate is applicable to every region or project.

SOR importing should support Excel, CSV and structured resource packages. PDF import should include a review and validation stage before imported data becomes usable.

## **5.4 Work items**

A work item represents an activity that can be measured, priced and included in an estimate.

Examples include earthwork excavation, PCC, RCC, brick masonry, plastering, painting, flooring, waterproofing and plumbing installation.

Each work item contains:

| Property             | Purpose                           |
| -------------------- | --------------------------------- |
| Unique ID            | Permanent internal identifier     |
| Item code            | Human-readable reference          |
| Name                 | Short item description            |
| Detailed description | Complete scope of work            |
| Category             | Civil, electrical, plumbing, etc. |
| UOM                  | Unit of measurement               |
| Measurement template | Required input dimensions         |
| Formula              | Quantity calculation              |
| Specification        | Technical requirements            |
| Rate                 | Fixed, SOR-derived or calculated  |
| Measurement rules    | Deductions and adjustments        |
| Resource composition | Materials, labour and equipment   |

A work item is not itself a project quantity. It defines what is being measured and how it should be measured.

## **5.5 Material, labour and equipment resources**

| Resource type | Example             | Rate unit  |
| ------------- | ------------------- | ---------- |
| Material      | Cement              | Bag / kg   |
| Material      | Reinforcement steel | kg / tonne |
| Material      | Sand                | m³         |
| Material      | Bricks              | Nos.       |
| Labour        | Mason               | Day / hour |
| Labour        | Helper              | Day / hour |
| Equipment     | Concrete mixer      | Hour       |
| Equipment     | Excavator           | Hour       |

These resources are primarily used for rate analysis, procurement estimates and resource requirement reports.

## **5.6 Global versus project resources**

When a resource is added to a project, ESTI must preserve its version and source information.

If a global rate changes from ₹500 to ₹550, existing project estimates must not change automatically. The user shall be offered an explicit update operation with a comparison of the resulting cost differences.

Approved estimates shall always preserve the original rates and quantities.

# **6. Estimate management**

An estimate is a structured calculation of the anticipated cost of construction work.

A project can contain multiple independent estimates, each with its own purpose, resources, measurements, pricing and approval status.

## **6.1 Estimate types**

| Estimate type          | Working method                            |
| ---------------------- | ----------------------------------------- |
| Preliminary estimate   | Plinth area or approximate unit cost      |
| Detailed estimate      | Item-wise measurements and rates          |
| Civil estimate         | Structural and architectural works        |
| Services estimate      | Electrical, plumbing and mechanical works |
| Interior estimate      | Interior construction and finishes        |
| Tender estimate        | Detailed BOQ with tender pricing          |
| Revised estimate       | Updated quantities, rates or scope        |
| Supplementary estimate | Additional construction works             |
| Comparative estimate   | Comparison of construction alternatives   |

## **6.2 Estimate hierarchy**

```
Project
└── Estimate
    ├── Work package
    │   ├── Chapter
    │   │   ├── Work item
    │   │   │   ├── Measurement group
    │   │   │   │   ├── Measurement row
    │   │   │   │   ├── Measurement row
    │   │   │   │   └── Deduction row
    │   │   │   ├── Net quantity
    │   │   │   ├── Applied rate
    │   │   │   └── Amount
    │   │   └── Work item
    │   └── Chapter
    ├── Abstract
    ├── BOQ
    └── Reports
```

This hierarchy should remain flexible. The user can organise an estimate by construction trade, building, floor, work package or departmental SOR chapter.

## **6.3 Standard construction chapters**

| Code | Chapter                      |
| ---- | ---------------------------- |
| 01   | Preliminary works            |
| 02   | Site clearance and earthwork |
| 03   | Foundation works             |
| 04   | Plain cement concrete        |
| 05   | Reinforced cement concrete   |
| 06   | Reinforcement steel          |
| 07   | Formwork                     |
| 08   | Masonry                      |
| 09   | Waterproofing                |
| 10   | Plastering                   |
| 11   | Flooring and cladding        |
| 12   | Doors and windows            |
| 13   | Painting and finishing       |
| 14   | Plumbing and sanitary        |
| 15   | Electrical works             |
| 16   | External development         |
| 17   | Miscellaneous works          |

These are proposed default chapters, not mandatory classifications. Users must be able to add, rename, reorder and remove chapters.

# **7. Measurement workspace**

The measurement workspace is the heart of ESTI. It should feel familiar to an experienced Excel user while understanding construction-specific data.

The application shall have two distinct spreadsheet levels.

### **Level 1 — Estimate item register**

This is the master list of all work items in an estimate.

| Code | Description          | Unit | Quantity | Rate   | Amount        |
| ---- | -------------------- | ---- | -------- | ------ | ------------- |
| 01   | Earthwork excavation | m³   | 45.00    | ₹350   | ₹15,750       |
| 02   | PCC                  | m³   | 12.50    | ₹5,500 | ₹68,750       |
| 03   | RCC                  | m³   | 32.00    | ₹8,500 | ₹2,72,000     |
| 04   | Reinforcement        | kg   | 3,200    | ₹75    | ₹2,40,000     |
| 05   | Brick masonry        | m³   | 28.00    | ₹6,500 | ₹1,82,000     |
|      | **Total**            |      |          |        | **₹7,78,500** |

Illustrative rates and quantities, not official SOR values.

Double-clicking an item opens its detailed measurement sheet.

### **Level 2 — Detailed measurement sheet**

Every work item has its own measurement table, generated according to its measurement requirements.

Illustrative measurement sheet. Actual columns change according to the selected measurement template.

## **7.1 Dynamic measurement templates**

A measurement template defines the input fields, units and calculation formula for a particular type of work.

| Work item            | UOM  | Required dimensional inputs  |
| -------------------- | ---- | ---------------------------- |
| Earthwork excavation | m³   | Length, breadth, depth       |
| RCC footing          | m³   | Length, breadth, depth       |
| RCC column           | m³   | Length, breadth, height      |
| RCC beam             | m³   | Length, width, depth         |
| RCC slab             | m³   | Length, breadth, thickness   |
| Brick masonry        | m³   | Length, thickness, height    |
| Partition masonry    | m²   | Length, height               |
| Wall plastering      | m²   | Length, height               |
| Ceiling plastering   | m²   | Length, breadth              |
| Flooring             | m²   | Length, breadth              |
| Skirting             | m    | Length                       |
| Wall cladding        | m²   | Length, height               |
| Waterproofing        | m²   | Length, breadth              |
| Plumbing pipe        | m    | Length                       |
| Sanitary fixtures    | Nos. | Count                        |
| Reinforcement steel  | kg   | Diameter, bar length, count  |
| Structural steel     | kg   | Section, length, unit weight |
| Painting             | m²   | Surface dimensions           |
| Lump-sum work        | LS   | Quantity and agreed rate     |

Each template may additionally contain count, location, description, deduction, multiplier and remarks fields.

The application shall support custom templates for irregular or specialised construction activities.

## **7.2 Measurement sources**

A quantity can originate from five different sources.

**Manual input**

Dimensions entered directly by the user.

**Formula**

Quantity calculated from a mathematical expression.

**DXF drawing**

Length, area or count extracted from CAD geometry.

**PDF drawing**

Measurements taken from a calibrated drawing.

**Relationship**

Quantity derived from another measurement or construction element.

A single work item can contain measurement rows from multiple sources. Each row must identify its source and retain its calculation history.

## **7.3 Spreadsheet behaviour**

The spreadsheet must support familiar desktop productivity features, including keyboard navigation, cell editing, multi-cell selection, copy and paste, fill-down, undo and redo, row insertion, row duplication, sorting, filtering, grouping, subtotals and a formula bar.

Unlike an unrestricted spreadsheet, ESTI must distinguish editable input cells from calculated output cells.

| Cell type                 | Behaviour                          |
| ------------------------- | ---------------------------------- |
| Manual input              | Directly editable                  |
| Formula input             | Editable expression                |
| Calculated quantity       | Read-only result                   |
| Drawing-linked input      | Updated through source measurement |
| Relationship-linked input | Updated through dependency engine  |
| Approved value            | Locked                             |
| Invalid input             | Error indicator and explanation    |

# **8. Measurement groups and locations**

Construction quantities should be organised without duplicating work items unnecessarily.

For example, brick masonry can be measured separately for every floor but consolidated into a single BOQ item.

**Brick masonry — 230 mm**

Ground floor

18.50 m³

First floor

16.20 m³

Second floor

14.80 m³

Terrace

4.50 m³

**Consolidated quantity**

## **54.00 m³**

The same data must be available in several views: by floor, by work item, by building, by work package or by SOR chapter.

These views shall be generated from the same underlying records, rather than maintaining duplicate quantities in separate tables.

# **9. Formula and calculation engine**

The formula engine shall understand both arithmetic and physical measurement dimensions.

Supported expressions should include arithmetic operations, parentheses, named variables, cell references, measurement references, constants, unit conversions and approved mathematical functions.

Examples:

```
= Length * Breadth * Depth

= GrossArea - OpeningArea

= WallLength * (FloorHeight - BeamDepth)

= BarCount * BarLength * UnitWeight

= Quantity * AppliedRate
```

## **9.1 Project variables**

The user shall be able to define common parameters once and reuse them throughout an estimate.

**Interactive project variable example**

Floor-to-floor height

**3.20 m**

Beam depth

**0.45 m**

Wall length

**12.00 m**

Wall thickness

110 mm230 mm

Clear wall height

# **2.75 m**

Masonry volume

# **7.590 m³**

Plastering — two faces

# **66.00 m²**

Painting — two faces

# **66.00 m²**

Simplified example assuming both faces are plastered and painted, with no openings or additional deductions.

Changing a project variable must update all measurements that explicitly reference that variable.

Variables should support different scopes: project-wide, building-specific, floor-specific, estimate-specific and individual measurement-specific.

## **9.2 Calculation rules**

ESTI must validate dimensional compatibility. For example, multiplying length by length produces area, whereas multiplying area by length produces volume.

It must not allow an area value to be assigned directly to a volume-based work item without an appropriate conversion formula.

The engine shall preserve full calculation precision internally and apply configurable rounding only at the designated calculation or reporting stage.

## **9.3 Measurement rules**

Construction measurement is more than multiplication.

Different specifications and measurement standards may prescribe different rules for openings, deductions, overlapping quantities, minimum measurable dimensions and additional surfaces.

ESTI should support versioned measurement rule sets based on applicable standards, such as the relevant parts of IS 1200 and departmental specifications.

These rules must be configurable, traceable and reviewed before being published as official standard templates.

# **10. Parametric relationship system**

This is one of the major differentiating features of ESTI.

Instead of repeatedly entering dimensions for masonry, plastering, painting, formwork and other related activities, the user can create a construction element and derive multiple work quantities from it.

The concept is similar to Grasshopper, but specifically designed for construction estimation.

## **10.1 Construction elements**

A construction element is a reusable geometric or logical object from which multiple quantities can be calculated.

| Element   | Derived work items                                  |
| --------- | --------------------------------------------------- |
| Wall      | Masonry, plastering, painting, skirting             |
| Column    | Concrete, reinforcement, formwork                   |
| Beam      | Concrete, reinforcement, formwork                   |
| Slab      | Concrete, reinforcement, formwork, ceiling finishes |
| Footing   | Excavation, PCC, RCC, reinforcement                 |
| Room      | Flooring, skirting, wall finishes, ceiling finishes |
| Door      | Opening deduction, frame, shutter, hardware         |
| Window    | Opening deduction, frame, glazing                   |
| Staircase | Concrete, reinforcement, formwork, finishes         |

## **10.2 Relationship editor**

Conceptual node editor illustrating the relationship between wall dimensions and construction work quantities.

The user shall be able to connect inputs, calculation nodes and work item outputs visually.

The same relationship must also be editable through a conventional properties panel, without requiring the user to understand node-based programming.

## **10.3 Node categories**

| Node                   | Function                              |
| ---------------------- | ------------------------------------- |
| Number                 | Fixed numerical value                 |
| Variable               | Reference to a project parameter      |
| Measurement            | Reference to a measurement row        |
| Geometry               | Reference to DXF or PDF geometry      |
| Formula                | Mathematical expression               |
| Addition / subtraction | Combine or deduct quantities          |
| Multiplier             | Repetition, faces or coefficients     |
| Condition              | Apply a rule based on a condition     |
| Opening                | Deduct or adjust opening quantities   |
| Element                | Wall, beam, column, slab, room        |
| Work item output       | Transfer quantity to an estimate item |

The relationship engine shall use a directed dependency graph. Circular dependencies must be detected and prevented.

## **10.4 Reusable relationship templates**

Once a wall relationship has been configured, the user can save it as a reusable resource.

For example, a template named `230 mm Brick Wall — Standard Finish` could contain masonry, internal plastering, external plastering, primer and painting outputs.

When applied to another project, the template retains its calculation logic but accepts the new project's dimensions, specifications and rates.

## **10.5 Preventing double counting**

Every generated measurement must have a unique source identifier.

If a wall already generates its masonry quantity through a relationship, ESTI must warn the user before the same geometry is added manually to the same work item.

Changing a source should update its existing derived measurement rather than creating another measurement row.

This is essential for maintaining trustworthy quantities.

# **11. Drawing and document management**

ESTI shall have an integrated drawing register.

Drawings are project resources from which measurements can be extracted. They are not simply attachments.

## **11.1 Drawing register**

| Drawing no. | Description       | Format | Revision | Status     |
| ----------- | ----------------- | ------ | -------- | ---------- |
| A-101       | Ground floor plan | DXF    | R02      | Current    |
| A-102       | First floor plan  | DXF    | R01      | Current    |
| S-101       | Foundation layout | PDF    | R03      | Current    |
| S-102       | Beam layout       | PDF    | R01      | Superseded |

Each drawing shall retain its filename, document identifier, drawing number, discipline, revision, issue date, source path, file checksum, scale and measurement references.

Supported documents in the initial scope should include DXF, PDF and common image formats for reference.

Native DWG editing is outside the initial scope.

## **11.2 DXF quantity takeoff**

Proposed integrated drawing takeoff workspace.

The user opens a drawing, selects the measurement tool, selects the relevant geometry and assigns the result to a work item.

Supported takeoff operations should include line length, cumulative length, polyline length, closed polygon area, manually traced area, perimeter, block count, entity count and multiple selections.

Drawing units must be confirmed before quantities are accepted.

## **11.3 PDF quantity takeoff**

PDF drawings require a separate calibration workflow because PDF page coordinates do not inherently represent real-world construction dimensions.

**PDF calibration example**

Known real-world length (m)

Reference length in PDF coordinate units

Measured length in PDF coordinate units

Calculated real-world length

# **12.000 m**

Calibration must be stored per page or per drawing region where different scales exist.

Scanned drawings may contain distortion, so ESTI should warn users when calibration is inconsistent across reference dimensions.

## **11.4 Drawing revisions**

When a revised drawing is imported, ESTI shall preserve the earlier version and identify measurements linked to the superseded drawing.

Measurements should be classified as unchanged, changed, missing, newly detected or requiring manual review.

The user must explicitly approve the migration of quantities to the revised drawing.

Automatic matching of entities across revisions is not always reliable; ambiguous matches must never silently replace existing measurements.

# **12. Rate analysis**

Rate analysis calculates the cost of executing one unit of a construction work item.

For example, the rate of one cubic metre of concrete can be built from material quantities, labour, equipment and other applicable charges.

## **12.1 Rate analysis workspace**

**Illustrative rate analysis — concrete, per m³**

| Resource  | Consumption | Rate (₹) | Amount |
| --------- | ----------- | -------- | ------ |
| Cement    | 6.5 bags    |          | ₹2,730 |
| Sand      | 0.45 m³     |          | ₹720   |
| Aggregate | 0.9 m³      |          | ₹1,260 |
| Labour    | 1 LS        |          | ₹1,200 |
| Equipment | 1 LS        | 350      | ₹350   |

Direct cost

**₹6,260**

Overheads and profit — illustrative combined markup

**10%**

Analysed unit rate

# **₹6,886.00 / m³**

Demonstration values only. Material coefficients are not a verified concrete mix design or official rate analysis.

## **12.2 Rate sources**

Each estimate item may use one of several rate sources.

| Rate source    | Description                                  |
| -------------- | -------------------------------------------- |
| SOR rate       | Rate from an official catalogue              |
| Market rate    | User-entered current market rate             |
| Analysed rate  | Calculated from constituent resources        |
| Quotation rate | Rate from a supplier or contractor quotation |
| Contract rate  | Agreed contractual rate                      |
| Custom rate    | Manually entered rate with justification     |

The source and date of the applied rate must be visible and auditable.

## **12.3 Resource requirements**

Once rate analysis is linked to measured quantities, ESTI can calculate the total resource requirements for an estimate.

For instance, if a rate analysis specifies 6.5 cement bags per cubic metre and the estimated concrete quantity is 32 m³, the theoretical cement requirement is 208 bags.

The same principle applies to labour hours, equipment hours and material quantities.

Resource requirements must be distinguished from actual procurement quantities, which may include packaging, stock availability and separately configured allowances.

# **13. Abstract of estimate**

The abstract consolidates the detailed measurements and applied rates into a financial summary.

The user must not have to enter quantities again in the abstract. All values shall originate from the measurement and rate engines.

## **13.1 Chapter-wise abstract**

Total estimated construction cost

# **₹85,40,000**

Civil works

₹52,00,000

60.9%

Electrical works

₹8,40,000

9.8%

Plumbing works

₹7,00,000

8.2%

Finishing works

₹14,00,000

16.4%

External development

₹4,00,000

4.7%

Illustrative project cost distribution.

## **13.2 Additional financial components**

The abstract shall support configurable additions and deductions.

| Component               | Calculation method                        |
| ----------------------- | ----------------------------------------- |
| Basic construction cost | Sum of item amounts                       |
| Contingencies           | Percentage or fixed amount                |
| Labour cess             | Applicable configured basis               |
| Contractor overheads    | Percentage or fixed amount                |
| Contractor profit       | Percentage or fixed amount                |
| Taxes                   | Applicable configured tax basis           |
| Transportation          | Percentage, fixed amount or analysed rate |
| Escalation              | Configured adjustment                     |
| Discounts               | Percentage or fixed amount                |
| Grand total             | Final calculated amount                   |

The user must define the calculation order and applicable base for each adjustment. ESTI must prevent overheads, taxes or contractor profit from being unintentionally applied twice.

## **13.3 Cost indicators**

The project overview may display cost per square foot, cost per square metre, cost per building, cost per floor, material cost, labour cost, equipment cost and construction trade distribution.

These indicators are derived analytics, not independently editable estimate values.

# **14. Bill of Quantities**

The BOQ is the formal schedule of measurable construction works issued for pricing, tendering or contractual purposes.

Unlike the detailed measurement sheet, the BOQ does not necessarily expose every dimensional calculation.

## **14.1 BOQ structure**

| Sl. No. | Item description           | Unit | Quantity | Rate | Amount |
| ------- | -------------------------- | ---- | -------- | ---- | ------ |
| 1       | Earthwork excavation       | m³   | 45.00    | —    | —      |
| 2       | Plain cement concrete      | m³   | 12.50    | —    | —      |
| 3       | Reinforced cement concrete | m³   | 32.00    | —    | —      |
| 4       | Reinforcement steel        | kg   | 3,200.00 | —    | —      |
| 5       | Brick masonry              | m³   | 28.00    | —    | —      |

## **14.2 BOQ formats**

| Format          | Contents                                       |
| --------------- | ---------------------------------------------- |
| Unpriced BOQ    | Description, unit and quantity                 |
| Priced BOQ      | Description, quantity, rate and amount         |
| Tender BOQ      | Contractor-editable pricing fields             |
| SOR BOQ         | Official item codes and specifications         |
| Detailed BOQ    | Additional location and measurement references |
| Comparative BOQ | Multiple contractor quotations                 |

The BOQ shall support consolidation of identical work items where their units, specifications, measurement rules and commercial conditions are compatible.

Different specifications must not be combined merely because their item names are similar.

# **15. Contractor quotation comparison**

This can be implemented as an extension to the BOQ module.

The architect prepares a common BOQ and exports an unpriced copy to multiple contractors. Their quotations are then imported or entered into ESTI for comparison.

| Work item     | Quantity | Contractor A  | Contractor B  | Contractor C  |
| ------------- | -------- | ------------- | ------------- | ------------- |
| Excavation    | 45 m³    | ₹350          | ₹380          | ₹340          |
| PCC           | 12.5 m³  | ₹5,500        | ₹5,800        | ₹5,600        |
| RCC           | 32 m³    | ₹8,500        | ₹8,200        | ₹8,800        |
| Reinforcement | 3,200 kg | ₹75           | ₹77           | ₹74           |
| **Total**     |          | **₹5,96,500** | **₹5,98,400** | **₹6,03,700** |

Illustrative contractor unit rates and calculated totals.

The comparison engine shall identify missing rates, unusually high or low prices, arithmetic discrepancies, excluded items and differences from the architect's estimated cost.

The original estimate must remain unchanged when contractor quotations are imported.

# **16. Reports and documentation**

ESTI shall provide a structured report-generation system suitable for professional architectural and engineering submissions.

| Report                 | Contents                                    |
| ---------------------- | ------------------------------------------- |
| Cover page             | Project, client and consultant details      |
| Detailed estimate      | All item-wise measurements and calculations |
| Abstract estimate      | Consolidated quantities and costs           |
| Bill of quantities     | Priced or unpriced work schedule            |
| Rate analysis          | Detailed resource composition               |
| Material statement     | Consolidated material requirements          |
| Labour statement       | Estimated labour requirements               |
| Equipment statement    | Equipment usage requirements                |
| Drawing takeoff report | Drawing references and measurement evidence |
| Specification report   | Technical specifications                    |
| Floor-wise estimate    | Quantities and costs grouped by floor       |
| Revision comparison    | Differences between estimate versions       |
| Tender comparison      | Comparison of contractor quotations         |

## **16.1 Report layout**

Proposed professional estimate report layout.

Reports must support organisation branding, company logos, letterheads, signature fields, page numbering, headers, footers, A4 and A3 paper sizes, portrait and landscape orientations.

The application shall support PDF, Excel and CSV exports. Structured JSON export should also be available for future interoperability.

Exporting a report shall not change the underlying estimate.

# **17. Estimate approval and revision management**

Every estimate must have a defined lifecycle.

## **17.1 Estimate states**

| State        | Behaviour                                        |
| ------------ | ------------------------------------------------ |
| Draft        | All permitted inputs editable                    |
| Under review | Editing restricted according to review workflow  |
| Approved     | Quantities, rates and calculation results frozen |
| Superseded   | Earlier approved version retained                |
| Archived     | Preserved for reference                          |

For a standalone offline application, approval is a local workflow state and audit record. It must not be represented as a secure digital signature or verified multi-user authorisation unless those capabilities are separately implemented.

## **17.2 Revision comparison**

| Item          | Revision 00 | Revision 01 | Difference |
| ------------- | ----------- | ----------- | ---------- |
| Excavation    | 45 m³       | 48 m³       | +3 m³      |
| Concrete      | 32 m³       | 35 m³       | +3 m³      |
| Reinforcement | 3,200 kg    | 3,500 kg    | +300 kg    |
| Masonry       | 28 m³       | 26 m³       | −2 m³      |

The comparison report shall distinguish quantity changes, rate changes, newly added items, removed items and specification changes.

It must be possible to determine why the estimated cost increased or decreased between two revisions.

# **18. Complete end-to-end working example**

Consider an architect preparing a detailed estimate for a residential building.

## **Step 1 — Create the project**

The architect creates a project named `Residential Villa`, enters client and consultant information, selects metric measurement units and chooses the applicable SOR library.

## **Step 2 — Organise the building**

The project is divided into foundation, ground floor, first floor, terrace and external development.

## **Step 3 — Import drawings**

Architectural plans are imported as DXF files. Structural details are imported as PDF files.

The architect verifies drawing units and calibrates the PDF drawings.

## **Step 4 — Create the estimate**

A detailed civil estimate is created. The architect selects the required construction chapters and adds work items from the SOR catalogue.

## **Step 5 — Measure construction elements**

The architect selects wall centre lines from the DXF drawing and assigns the appropriate wall thickness and clear height.

For this example:

| Parameter             | Value         |
| --------------------- | ------------- |
| Wall length           | 20.00 m       |
| Floor-to-floor height | 3.20 m        |
| Beam depth            | 0.45 m        |
| Clear wall height     | 2.75 m        |
| Wall thickness        | 0.23 m        |
| Door opening          | 0.90 × 2.10 m |
| Window opening        | 1.50 × 1.20 m |

## **Step 6 — Generate dependent quantities**

ESTI calculates the masonry, plastering and painting quantities using the selected relationship template.

For illustration, assume both openings are fully deducted, both wall faces are finished and opening reveals are excluded.

Gross wall area — one face

# **55.00 m²**

20 × 2.75

Opening deductions

**3.69 m²**

Net wall area — one face

**51.31 m²**

Net masonry

# **11.801 m³**

51.31 × 0.23

Plastering

# **102.62 m²**

51.31 × 2 faces

Painting

# **102.62 m²**

Actual deduction rules must follow the selected measurement standard and specification rather than this simplified example.

## **Step 7 — Apply construction rates**

**Automatically generated estimate**

| Item       | Quantity   | Rate (₹) | Amount     |
| ---------- | ---------- | -------- | ---------- |
| Masonry    | 11.801 m³  |          | ₹76,708.45 |
| Plastering | 102.620 m² |          | ₹28,733.6  |
| Painting   | 102.620 m² |          | ₹18,471.6  |

Total estimated cost

# **₹1,23,913.65**

Editable demonstration rates, not official SOR rates.

## **Step 8 — Complete the remaining measurements**

The architect measures foundations, slabs, columns, beams, flooring, doors, windows and other construction elements using the same workflow.

The abstract and BOQ are continuously updated as measurements are entered.

## **Step 9 — Review and approve**

ESTI checks for incomplete measurements, missing rates, incompatible units, duplicate quantities, outdated drawings and unresolved relationships.

Once the architect completes the review, the estimate is approved and frozen.

## **Step 10 — Handle design changes**

Suppose the wall length changes from 20 metres to 22 metres.

The user updates the source geometry or measurement in a new draft revision. ESTI recalculates the masonry, plastering, painting, resource requirements and associated costs.

The original approved estimate remains available for comparison.

**One dimensional change propagates through the entire connected estimate without repeated manual entry.**

# **19. Data architecture and ownership**

ESTI should maintain three separate categories of persistent data.

**Application database**

Preferences, recent projects, organisation profiles and application configuration.

**Global resource database**

SOR catalogues, materials, specifications, formulas and reusable templates.

**Independent project files**

Project details, estimates, measurements, drawings, project resources and revisions.

## **19.1 Proposed file formats**

| Extension  | Purpose                       |
| ---------- | ----------------------------- |
| `.esti`    | Independent project file      |
| `.estir`   | Shareable resource package    |
| `.estit`   | Project or estimate template  |
| `.estibak` | Project backup                |
| `.xlsx`    | Spreadsheet import and export |
| `.pdf`     | Reports and drawing documents |
| `.dxf`     | CAD drawing input             |
| `.json`    | Structured interoperability   |

The additional ESTI-specific extensions are proposed conventions and can be finalised during implementation.

## **19.2 Core data entities**

| Entity              | Responsibility                        |
| ------------------- | ------------------------------------- |
| Project             | Root project information              |
| Organisation        | Company or consultant profile         |
| Contact             | Client and consultant details         |
| Location            | Building, floor, zone or room         |
| Estimate            | Independent estimation scope          |
| EstimateRevision    | Historical estimate snapshot          |
| WorkPackage         | Organisational grouping               |
| EstimateItem        | Measured and priced construction work |
| MeasurementGroup    | Group of measurement records          |
| MeasurementRow      | Individual dimensional calculation    |
| MeasurementTemplate | Input schema and formula              |
| Resource            | Material, labour or equipment         |
| ResourceVersion     | Historical resource definition        |
| SORLibrary          | Departmental rate catalogue           |
| SORItem             | Published construction work item      |
| Specification       | Technical requirements                |
| RateAnalysis        | Unit cost composition                 |
| RateAnalysisLine    | Individual resource contribution      |
| DrawingDocument     | Drawing identity                      |
| DrawingRevision     | Individual drawing version            |
| TakeoffGeometry     | Measured drawing geometry             |
| ConstructionElement | Logical construction object           |
| RelationshipNode    | Dependency calculation node           |
| RelationshipEdge    | Connection between nodes              |
| ProjectVariable     | Reusable calculation parameter        |
| CalculationRule     | Measurement or financial rule         |
| ReportTemplate      | Document layout                       |
| AuditRecord         | History of significant changes        |

## **19.3 Project portability**

A project should be portable between computers without requiring the original user's global resource database.

This means the project must retain the resource versions, formulas, measurement templates and specifications used by its estimates.

For drawings, ESTI should support both embedded copies and external file references. External references must be identified as missing when unavailable, and a project packaging operation should allow all required drawings to be included for transfer.

# **20. Application settings**

| Settings category | Configuration                                      |
| ----------------- | -------------------------------------------------- |
| General           | Language, startup behaviour, recent projects       |
| Appearance        | Light, dark, system theme and interface density    |
| Organisation      | Logo, company details, consultant information      |
| Units             | Metric, imperial and custom units                  |
| Currency          | INR and other currencies                           |
| Precision         | Length, area, volume, weight and monetary rounding |
| Measurement       | Default templates and rule sets                    |
| Estimation        | Default financial adjustments                      |
| Drawing viewer    | Snap, colours, line weights and selection          |
| Spreadsheet       | Row height, keyboard behaviour and formatting      |
| Storage           | Default project and resource locations             |
| Backup            | Autosave interval and backup retention             |
| Reports           | Paper sizes, fonts and default report templates    |
| Accessibility     | Text scaling, contrast and keyboard navigation     |
| Updates           | Application and resource update preferences        |

Application defaults shall apply to newly created projects. Existing projects must retain their own configuration unless explicitly updated.

# **21. Validation and error management**

ESTI must actively identify errors instead of allowing incorrect quantities to silently enter the final estimate.

| Validation             | Application response                             |
| ---------------------- | ------------------------------------------------ |
| Missing rate           | Mark item as unpriced                            |
| Missing dimension      | Mark measurement incomplete                      |
| Incompatible unit      | Prevent invalid calculation                      |
| Circular relationship  | Reject connection                                |
| Uncalibrated PDF       | Prevent acceptance of drawing measurement        |
| Unknown DXF units      | Request unit confirmation                        |
| Missing drawing        | Preserve quantity but flag source unavailable    |
| Superseded drawing     | Mark linked measurements for review              |
| Duplicate measurement  | Warn about potential double counting             |
| Invalid formula        | Display error without silently substituting zero |
| Negative net quantity  | Require correction or justified override         |
| Outdated resource      | Offer explicit resource update                   |
| Approved estimate edit | Require creation of a new revision               |

An estimate with unresolved critical errors must not be approved.

Draft exports may be allowed with clearly identified warnings.

# **22. User experience and navigation**

ESTI shall use the Carbon design system implemented natively in WPF, retaining IBM Plex typography and compact desktop components.

The interface should prioritise information density and professional productivity rather than decorative dashboards.

## **22.1 Main navigation structure**

&#x20;**Application home**

&#x20;**Projects**

Overview

Project details

Locations

Drawings

Project resources

Estimates

Measurements

Relationships

Rate analysis

Abstract

BOQ

Reports

Revisions

&#x20;**Resources**

Schedule of Rates

Work items

Materials

Labour

Equipment

Specifications

Measurement templates

Formulas

Relationship templates

Report templates

&#x20;**Settings**

## **22.2 Workspace behaviour**

ESTI should support document tabs for open estimates, measurement sheets, drawings, rate analyses and relationship graphs.

A user should be able to open a drawing alongside a measurement sheet, select geometry, assign a quantity and continue entering measurements without repeatedly switching between separate windows.

The left panel provides navigation, the central workspace provides the primary working interface, and the optional right panel displays properties and contextual information.

## **22.3 Keyboard shortcuts**

| Shortcut         | Action                   |
| ---------------- | ------------------------ |
| Ctrl + N         | New project              |
| Ctrl + O         | Open project             |
| Ctrl + S         | Save                     |
| Ctrl + Shift + S | Save as                  |
| Ctrl + Z         | Undo                     |
| Ctrl + Y         | Redo                     |
| Ctrl + C         | Copy                     |
| Ctrl + V         | Paste                    |
| Ctrl + D         | Fill down                |
| Ctrl + F         | Find                     |
| F2               | Edit selected cell       |
| Enter            | Confirm cell input       |
| Tab              | Move to next cell        |
| Esc              | Cancel current operation |
| Ctrl + P         | Print or report preview  |

These shortcuts should follow established desktop conventions wherever possible.

# **23. Performance and reliability**

The application should be designed to handle large professional construction estimates without requiring high-end hardware.

The following are proposed engineering acceptance targets, to be benchmarked on a defined reference computer.

| Capability                | Initial target                             |
| ------------------------- | ------------------------------------------ |
| Measurement records       | 100,000 per project                        |
| SOR catalogue             | 100,000 items                              |
| Spreadsheet rendering     | Virtualized rows and columns               |
| Simple cell recalculation | Under 100 ms                               |
| Drawing geometry          | Test with 250,000 entities                 |
| Drawing navigation        | Target 60 FPS where practical              |
| Saving                    | Transactional, non-blocking where possible |
| Crash recovery            | Recover last successfully committed data   |
| Recalculation             | Update affected dependencies only          |
| Undo and redo             | Transaction-based history                  |

These are design targets, not measured application performance.

The architecture must avoid loading entire resource catalogues or large drawing collections into memory unnecessarily.

# **24. Development scope and implementation order**

The complete ESTI vision is substantial. Implementing every module simultaneously would increase complexity and make the core application difficult to validate.

Phase 01

**Traditional estimation**

Projects, resources, SOR, measurement sheets, formulas, abstract, BOQ and exports.

Deliverable: Standalone usable estimator

Phase 02

**Professional resource system**

Rate analysis, specifications, materials, labour, equipment and resource statements.

Deliverable: Complete cost estimation

Phase 03

**Drawing intelligence**

DXF viewer, PDF viewer, calibration, geometry selection and linked takeoff.

Deliverable: Drawing-based estimation

Phase 04

**Parametric estimation**

Construction elements, relationships, reusable assemblies and node editor.

Deliverable: Intelligent quantity generation

Phase 05

**Professional workflows**

Approval, revisions, tender comparison, reporting and advanced validation.

Deliverable: Production-ready ESTI

Phase 06

**Future extensions**

Optional AI assistance, external integrations and interoperability with other applications.

Deliverable: Extended ecosystem

Basic persistence, validation, undo/redo, backup and calculation traceability must be introduced from Phase 01, rather than postponed until the final release.

# **25. What ESTI should not become**

Maintaining a clearly defined product boundary is important, particularly with the wider AORMS ecosystem under development.

| Function                      | ESTI responsibility |
| ----------------------------- | ------------------- |
| Construction estimation       | Core                |
| Quantity surveying            | Core                |
| Rate analysis                 | Core                |
| SOR management                | Core                |
| BOQ preparation               | Core                |
| Drawing takeoff               | Core                |
| Parametric quantities         | Core                |
| Tender comparison             | Extension           |
| Full CAD drafting             | Outside scope       |
| BIM authoring                 | Outside scope       |
| Construction scheduling       | Outside scope       |
| Site attendance               | Outside scope       |
| Accounting and invoicing      | Outside scope       |
| Office ERP                    | Outside scope       |
| Client and contractor portals | Outside scope       |

ESTI should remain independently useful. Future integration with AORMS can occur through documented file formats and interfaces without making ESTI dependent on the larger suite.

# **26. Final product architecture**

## **27. The defining philosophy of ESTI**

The conventional estimation process revolves around individual spreadsheets. ESTI should instead revolve around **structured construction information**.

A wall is not merely a row containing length, breadth and height. It is a construction element that can generate multiple measurable activities.

A rate is not merely a number. It has a source, specification, date and resource composition.

A drawing is not merely an attachment. It is a potential source of measurable geometry.

An estimate is not merely a report. It is a connected, verifiable calculation model of the proposed construction.

That is the distinction between a conventional estimation calculator and what ESTI should eventually become.

## **28. Developer documentation structure**

I recommend maintaining this functional specification separately from the technical implementation guidelines.

```
docs/
├── 00-PRODUCT-VISION.md
├── 01-FUNCTIONAL-SPECIFICATION.md
├── 02-APPLICATION-STRUCTURE.md
├── 03-PROJECT-MANAGEMENT.md
├── 04-RESOURCE-MANAGEMENT.md
├── 05-SCHEDULE-OF-RATES.md
├── 06-MEASUREMENT-WORKFLOW.md
├── 07-SPREADSHEET-ENGINE.md
├── 08-UNITS-AND-FORMULAS.md
├── 09-CONSTRUCTION-ELEMENTS.md
├── 10-RELATIONSHIP-ENGINE.md
├── 11-DXF-TAKEOFF.md
├── 12-PDF-TAKEOFF.md
├── 13-RATE-ANALYSIS.md
├── 14-ABSTRACT-AND-BOQ.md
├── 15-REPORTING.md
├── 16-REVISIONS-AND-APPROVAL.md
├── 17-DATA-ARCHITECTURE.md
├── 18-BRANDING-AND-DESIGN.md
├── 19-UI-UX-GUIDELINES.md
├── 20-TECHNOLOGY-STACK.md
├── 21-TESTING-AND-VALIDATION.md
├── 22-LICENSING.md
├── 23-DEVELOPMENT-ROADMAP.md
└── 24-ACCEPTANCE-CRITERIA.md
```

### **Decisions requiring confirmation**

I have expanded the original ESTI concept with several proposed product decisions: the separation of global and project resources, multiple estimates within a project, construction element objects, contractor quotation comparison, portable resource packages and versioned measurement rules.

These are recommendations rather than previously approved requirements. The official SOR datasets, measurement standards, dependency licences and performance targets still require verification before implementation.

My recommendation is to establish **Projects, Resources, Estimates and Measurements** as the four fundamental data structures first. Everything else—including drawing takeoff, parametric relationships, rate analysis and reporting—should build upon those foundations rather than operate as disconnected features.