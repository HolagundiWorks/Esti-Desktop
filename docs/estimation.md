# Estimation and reporting

The estimation rules are shared by both desktop hosts. The WPF baseline provides the spreadsheet-style measurement grid, drawing takeoff, and tender comparison. The WinUI preview provides measurement-row forms, pricing, approvals, and report export. See the [user guide](user/manual.md) for each host's workflow.

## Register and measurement sheet

An estimate contains revisions. A draft revision owns its items, measurement groups, rates, policies and results. A package or chapter provides grouping and order. Locations label contributions without creating parallel rows. The register shows item code, description, chapter, quantity unit, net quantity, rate source, rate, amount and status. Opening an item shows rows with stable ID, location, description, sign, count, template inputs, calculated quantity, source and remarks.

The measurement type and unit together select the input schema. Template versions define field keys, labels, required/default rules, dimensions, allowed units, validation and formula. Converting to a different template previews mappings and changed results.

| Measurement type | Inputs beyond count N | Quantity |
| --- | --- | --- |
| Count | None | N |
| Running length | Length L | N × L |
| Floor or ceiling | Length L, width W | N × L × W |
| Wall area | Length L, height H | N × L × H |
| Excavation or footing | Length L, breadth B, depth D | N × L × B × D |
| Column | Length L, breadth B, height H | N × L × B × H |
| Beam | Length L, width W, depth D | N × L × W × D |
| Slab | Length L, width W, thickness T | N × L × W × T |
| Masonry volume | Length L, thickness T, height H | N × L × T × H |
| Reinforcement or structural steel | Size or section, length and mass per unit length | N × L × unit mass |
| Weight | Mass | N × mass |
| Direct area or volume | Typed measured quantity | N × quantity |
| Lump sum | Agreed price | 1 LS priced separately |

Count may default to one on new rows. Required blanks remain incomplete. Dimensions are nonnegative and counts positive unless a reviewed template provides another rule. Store additions and deductions with explicit sign, rule and parent where applicable. Legitimate negative adjustments require an explicit policy. Preserve manual, formula, DXF, PDF and relationship provenance. An authorized override records original result, effective value and reason. Paste previews invalid cells and applies a whole range as one undoable command. Internal references use stable identifiers, including after sorting and fill-down. Preview references before row deletion. The grid displays engine outputs.

## Quantity and formula pipeline

1. Parse user inputs and retain original text and unit. Convert manual quantities with decimal arithmetic to canonical m, m², m³, kg or s. Count is semantically distinct. Currency carries an ISO code. Use exact factors such as 1 ft = 0.3048 m, 1 in = 0.0254 m and 1 t = 1000 kg. Reject ambiguous input.
2. Resolve references by stable ID and evaluate a bounded expression tree. The planned grammar allows literals, named references, parentheses, unary signs, arithmetic and reviewed signatures for MIN, MAX, ABS and ROUND. Enforce compatible dimensions on addition and subtraction. Combine dimensions for products and quotients. Report missing references, division by zero, overflow and cycles. Store source, parser version and resolved references.
3. Apply pinned measurement rule versions and combine signed contributions. Keep physical accuracy until the configured rounding stage. Convert quantities to a compatible pricing unit. Geometry can use double internally with explicit finite-value, tolerance and conversion checks.
4. Resolve pinned source rates and apply versioned currency and rounding policies. Treat missing rates as unpriced. An intentional zero rate needs a reason. Require explicit exchange information for cross-currency work. Store currency values as canonical decimal text or checked scaled integers.
5. Publish coherent results with value, unit, status, diagnostics and provenance. If recomputation fails or is pending, block issuance until the inputs and results agree. Engine version, inputs, policies and output values support traceability.

## Pricing, issue and approval

### Worked example from 00-Default

| Source item | Measurement input | Billing calculation | Amount |
| --- | --- | --- | --- |
| Works1 item 1.1 | A 12 m × 3 m surface less a 2 m × 1 m opening gives 34 m². The catalogue prices this row by area. | 34 m² × INR 70/m² | INR 2,380.00 |
| Works2 item 19.20 | An eligible steel work quantity of 0.25 t gives 250 kg. | 250 kg ÷ 100 kg = 2.5 billing units at INR 45 per unit | INR 112.50 |
| Total | | | INR 2,492.50 |

The dimensions and quantities are illustrative. The rates and billing units come from the supplied catalogue rows. Selecting a pinned work filters the input templates by compatible unit. Pricing and priced exports show both the measured quantity and the converted billing quantity. A source rate with a blank unit needs a verified billing basis before use. A manual rate can specify a compatible billing unit and requires a reason.

The current pricing and issue screen supports pinned work rates, manual rates with reasons, component and nested analyses, ordered markups, abstracts, priced and unpriced BOQ exports, and immutable local approvals. See the [user guide](user/manual.md) and [pricing and drawing decisions](decisions/0006-pricing-issues-and-drawings.md).

Rate sources include SOR, market, supplier, contract, analyzed and custom. Pin version, unit, currency, date, inclusions and justification. Rate analysis divides converted resource consumption costs by an explicit output basis. Model transport, fixed costs, wastage and ordered markups with explicit bases. Detect nested cycles and duplicate tax or overhead across rate and abstract. Resource statements distinguish theoretical consumption from procurement allowances.

The abstract groups one authoritative result set by package, chapter, location or item. Calculate quantity in rate unit × rate. Apply ordered financial adjustments with reviewed bases and explicit inclusion flags. Show base total, adjustments and grand total. Cost per area requires an explicit denominator. Consolidate BOQ rows only when definitions, specifications, units, rate/commercial conditions and rules agree. Unpriced output must exclude commercial values throughout the file, including metadata and hidden worksheets.

Approve a draft only after resolving critical validation errors. Block for missing required dimensions or rates, incompatible units, formula errors or cycles, calculation failure, unconfirmed scale and unresolved stale sources. Flag potential duplicates, outdated resources, unusual rates and optional metadata gaps for review. Pin resource, template, rule, evidence, calculation and report versions together with input and result snapshot, local approver label and timestamp. Approval is a local workflow record. Block mutations to approved data in services and persistence. Create a new draft with lineage for later edits. Compare quantities, rates, specifications, scope and values by lineage. Record important changes with UTC time, local actor, target, action and reason. A tender comparison references a frozen issue and flags unmatched or changed items without changing the issue.

Generate abstract, measurement, BOQ, resource, drawing-evidence and revision reports from the same consistent snapshot. Support preview, branded A4/A3 layouts and repeated headers as the report surface matures. Draft outputs carry visible status and warnings. Preserve XLSX formulas only where they faithfully reproduce the calculation. Label exported snapshot values, sanitize spreadsheet-triggering text and write destination files atomically. Reconcile PDF, XLSX, CSV and JSON totals to the snapshot. Exact rounding and departmental rule packs require the decisions in [the register](decisions/README.md).
