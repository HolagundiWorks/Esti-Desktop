# CPWD-oriented estimating and billing specification

**Status** The WinUI preview supports project and party setup, estimate reporting, quarterly RateCard versions, frozen contractor agreements, and running account bills with work-done measurements and Excel/PDF exports. A standalone measurement book, material reconciliation, deductions, and payment tracking remain planned. Confirm the governing documents for each project before issuing authority-specific forms. [Using ESTI](user/manual.md)

## Source basis

| Source | Use in this design |
| --- | --- |
| [Department of Expenditure Manual for Procurement of Works, 2025](https://doe.gov.in/files/manuals_documents/Works_Manual_SE_2025.pdf#page=131) | Measurement, interim certification, deductions, final bills and official publication references |
| [CPWD Works Manual 2024](https://cpwd.gov.in/Publication/CPWD_Works_Manual_2024.pdf) and [SOP 2024](https://cpwd.gov.in/Publication/SOP_2024.pdf) | Governing baseline to check before reproducing CPWD forms and role rules. These editions are listed in [Annexure 12 of the 2025 procurement manual](https://doe.gov.in/files/manuals_documents/Works_Manual_SE_2025.pdf#page=262). |
| [CPWD 2022 SOP, detailed estimate](https://www.cpwd.gov.in/Publication/SOP_for_CPWD_Works_Manual_2022_13122022.pdf#page=25) and [measurement book procedure](https://www.cpwd.gov.in/Publication/SOP_for_CPWD_Works_Manual_2022_13122022.pdf#page=73) | Historical evidence for report structure and the physical MB workflow. Confirm edition-specific fields against the applicable current SOP. |
| [CPWD 2022 Works Manual, measurement of work](https://cpwd.gov.in/Publication/CPWD_Works_Manual_2022_13122022.pdf#page=64) | Historical distinction between MB records and official CPWD e-MB/PFMS entry |
| [CPWD Delhi Analysis of Rates, civil 2023](https://cpwd.gov.in/Publication/CPWD_DAR_Vol_I_14092023-Civil.pdf#page=7), [E&M DSR 2025 general notes](https://cpwd.gov.in/Publication/DSR_EM_2025.pdf#page=14) and [GCC clause 7 amendment](https://cpwd.gov.in/WriteReadData/con_cir/63733.pdf#page=1) | Examples of rate components, discipline-specific inclusions and contract amendments. Each project pins the actual applicable edition and amendments. |

ESTI should support an offline CPWD-style workflow and generate traceable working outputs. A local ESTI approval records an ESTI action. Official sanctions, e-MB approval, payment credentials, statutory calculations and PFMS submission depend on the competent authority, signed contract and validated integration.

The 2025 procurement manual was accessible for review. The CPWD host did not serve the full 2024 Manual, 2024 SOP or 2023 Construction GCC in this review. The 2022 details therefore serve as historical workflow references pending verification of current form fields and contract clauses. Use the source edition and corrections that apply to the specific work.

## Project setup and responsible parties

| Form section | Planned fields |
| --- | --- |
| Work identity | Project/work number and title, site and full address, district/state, work category, scope and exclusions, estimate purpose, date and revision |
| Administration | Client requisition and date, department, zone/circle/division/subdivision where applicable, funding or budget head, sanction and technical sanction references, dates and amounts |
| Client or owner | Individual or legal organisation name, department and office, postal address, authorised representative, designation and optional contact details |
| Preparing office | Firm or department legal and display names, office address, branch, optional phone/email/logo, and optional identifiers required by the selected report |
| Prepared by | Engineer or estimator name, designation, discipline, organisation, credentials or registration where applicable, role date, and signature placeholder or separately validated signing reference |
| Review and approval | Separate checked-by, reviewed-by, approving/sanctioning and contract Engineer-in-Charge roles. Each has authority or designation, timestamp and reference. Record contractor acknowledgement separately. |
| Contract and pricing setup | Agreement/LOA and tender references, contractor, start and stipulated/actual completion dates, discipline, currency, measurement policy, applicable GCC/SCC and Schedule F, SOR/DAR/specification editions and corrections, geography/cost-index date and authority |
| Evidence register | Drawing/specification IDs, revision, hash, source and acceptance status, and references to surveys and approved changes |

At draft creation require only enough information to save the project. At issue validate metadata required by the chosen report. Use structured party and role records with stable IDs and an address/contact snapshot for every issued revision. Existing workbooks retain the original number, name, location and client text. Prefill the new fields where the correspondence is clear and let users complete the remaining details. Keep optional personal identifiers out of reports unless the selected template requires them.

## Workflow and records

1. **Preliminary estimate.** Capture the requisition, scope, assumptions, preliminary drawings, basis such as plinth area or analogous work, provisions and exclusions. Track administrative approval and expenditure sanction references where applicable.
2. **Detailed estimate.** Freeze the drawing/specification set. Record proposed quantities by work item, building, level or chainage, with numbers, dimensions, addition/deduction, result, unit and source. Allow direct quantities with an explicit basis, BBS and supplementary calculation sheets. Keep source descriptions and specification references attached to each item. Produce the technical report, measurement detail and cost abstract. Record technical sanction independently of any internal ESTI approval. The historical CPWD format references Forms 1–3 and uses Form 4 in a specific excess-reporting context. [Historical CPWD detailed estimate SOP](https://www.cpwd.gov.in/Publication/SOP_for_CPWD_Works_Manual_2022_13122022.pdf#page=25)
3. **Tender and agreement.** Derive a BOQ from an approved estimate snapshot. Record the accepted tender and agreement schedule as independent immutable baselines. Keep estimated rates and accepted contract rates separate. Quote extra, substituted and deviated work against an explicit instruction, linked original item where applicable, validated rate and approval.
4. **Execution and MB.** Create work-done entries under the agreement, with a stable book/page or electronic entry reference, item and location, measurement and work dates, first/previous set references, recorder and checker, source evidence, quantity and deduction details. Track site/hidden work evidence, contractor acknowledgement or dispute, and applicable test checks. Stage recording, checking and certification separately. Corrections use linked versions or reversals with reason and author. The original certified record remains traceable. Offline MB print/export has an optional cross-reference to the official e-MB identifier. [Historical MB procedure](https://www.cpwd.gov.in/Publication/SOP_for_CPWD_Works_Manual_2022_13122022.pdf#page=73)
5. **Quantity reconciliation.** Group by agreement item, work location and cut-off. Show sanctioned estimate, agreement, approved variation, cumulative measured, verified, certified and previously billed quantities. Report overmeasurements, unapproved changes, duplicate source rows, disputes, and withheld quantities with resolution and authorisation. Keep rejected and pending quantities visible outside the payable quantity.
6. **Running account bill and final bill.** Build the bill from verified eligible MB entries with a cut-off and stable links to the previous certified bill. Show previous, this period and cumulative quantity and value per agreement item or approved variation. Maintain separate entries for approved adjustments, advances and their recoveries, retention/withheld amounts and releases, material recoveries and applicable statutory deductions with explicit bases and source references. Track gross, net certified, and actual payment references separately. Reverse or supersede issued records by explicit action. Final bill adds completion evidence, final checks, outstanding recovery/withholding and closing statement. [Procurement manual, interim and final bills](https://doe.gov.in/files/manuals_documents/Works_Manual_SE_2025.pdf#page=131)

### ESTI navigation and data integrity

Use one Carbon-styled window with a single project context. Organize it as **Project → Estimates → Agreement → Measurement book → Reconciliation → Bills & reports**. The item code and stable ID follow through every view. Retain a selected record when opening its evidence, calculation, or rate breakdown. Keep an Estimate Measurements sheet and an MB work-done ledger as separate data models. A projected quantity can seed planning only. A bill line references verified work-done measurement and the agreement rate or a separately authorised variation rate.

Persist a project profile, parties/roles, authority context, estimate issues, tender/contract schedules, MB entries and checks, variation approvals, material transactions, reconciliation exceptions, bills/recoveries/payments, and an audit trail. Give all records stable project and version references. Freeze the report template, calculation policy and source records with each issue. Enforce matching agreement and item IDs and unit compatibility. Prevent concurrent bills from claiming the same certified measurement share. Keep published totals, prior claims and recoveries reproducible after restart, backup and restore.

## Schedule of rates and analysis

- Pin the SOR item code, full nomenclature, specification, rate, billing denominator, discipline, region, edition, base date, adjustment reference, inclusions and source page. Preserve regional/market rate packs such as ESTI's user-supplied **00-Default** with their own labels. Treat published DSR rates, approved analyzed rates and accepted contract rates as distinct fields.
- For a non-schedule item, state the output quantity, unit and specification. Build the analysis from material, labour and plant/hire inputs, and carriage or other allowed costs as applicable. Capture component quantities, unit conversions, effective dates, source and inclusions. Labour can include basic pay and allowance from the pinned source. Apply permitted adjustments with a defined base and order. Record approval before using an analysis as a bill rate.
- Keep adjustment levels explicit. A component, finished rate, abstract provision and bill recovery each have their own purpose. Detect duplicate application of overhead, tax or index adjustments already included in the selected basis. The E&M 2025 general notes illustrate why inclusions must be checked by edition. [CPWD DAR civil 2023](https://cpwd.gov.in/Publication/CPWD_DAR_Vol_I_14092023-Civil.pdf#page=7) · [CPWD E&M DSR 2025 general notes](https://cpwd.gov.in/Publication/DSR_EM_2025.pdf#page=14)

### Material reconciliation

Track opening stock, receipts, transfers in/out, returns, closing stock and documented adjustments by material, unit, source and custodian. Derive accounted consumption from those movements. Compute theoretical consumption from accepted work quantities and approved coefficients, with permitted allowances recorded separately. Show variance, evidence, explanation and approval. Any recovery needs a contract term, rate and approval. Keep stock variance separate from a difference in certified work quantity.

## Report sets

| Output | Required sections |
| --- | --- |
| Estimate cover and technical report | Work identity, client, preparer/organisation, review roles, stage/date/revision, scope, site/design assumptions, specification and drawing register, rate basis, exclusions, and approval references |
| Estimate measurement sheet | Package/subhead, work code and full or referenced specification, location and drawing revision, original dimensions, deduction, calculated quantity, unit and note |
| Detailed estimate and abstract | Item code and description, physical quantity, billing quantity and unit, rate source, unit rate, line amount, subhead totals, provisions, grand total, and sanctioned/revised comparison when applicable |
| BOQ and rate-analysis appendix | Priced/unpriced issue with stable line IDs, specifications and measurement basis. Analysis shows output basis, inputs, conversions, cost columns, adjustments, unit rate, source references and approval. |
| Executed-work MB and MB abstract | Agreement and work metadata, book/page or entry range, periodic/first/final labels, cross-references, original and certified quantities, date, recorder, checker and acknowledgement/evidence |
| Reconciliation and variation statements | Estimate, agreement, changes, executed/verified/certified/prior billed quantities, material balances and authorised resolution. Show adjustments by explicit source and approval. |
| RA/final bill and payment memorandum | Cut-off, bill number/type, agreement, MB range, previous/current/cumulative work, separate deductions/recoveries and releases, net certified, prior paid and payment references, attachments, certification and completion references as applicable |

Use A4 or A3 as appropriate, repeat table headings, number pages, and preserve full nomenclature in issue output or a stable cross-reference. Include document ID, revision, stage, currency, preparer and authority records. Maintain distinct labels for draft, checked, certified and issued. Support PDF print and XLSX detail from the same immutable dataset, with exact decimal values and totals. Before claiming a named government form, verify its edition, applicability and field layout and compare against an authorised sample.

## Worked acceptance fixture

The quantities and agreement rates below are synthetic. The estimate rate is borrowed from the supplied **00-Default Works1 item 1.1**.

| Step | Expected result |
| --- | --- |
| Detailed estimate | 12 × 3 − 2 × 1 = 34 m². At INR 70/m² the estimate is INR 2,380.00. |
| Agreement | Accepted synthetic rate INR 65/m². Agreement value for 34 m² is INR 2,210.00. |
| RA 1 | First verified MB set certifies 20 m². Gross and net with no deductions are INR 1,300.00. |
| RA 2 | Next verified set certifies 12 m². Current gross INR 780.00, cumulative gross INR 2,080.00. Synthetic retention INR 80.00 and advance recovery INR 25.00 give net INR 675.00. |
| Final | Final verified 2 m² → current gross INR 130.00 and cumulative gross INR 2,210.00. Synthetic authorised retention release INR 80.00 gives net INR 210.00. Sum of the three net certifications is INR 2,185.00, which reconciles to gross less INR 25.00 advance recovery. |
| Material reconciliation | Separate synthetic material ledger shows 90 units accounted consumption against 85 theoretical, a variance of +5. This produces a review exception with no automatic recovery. |

## Implementation order and acceptance

1. **Project profile and estimate reporting.** Migrate metadata, snapshot preparer and client roles, add report cover/measurement/abstract, and reproduce the estimated INR 2,380.00 after reopening an upgraded workbook.
2. **Schedule, analysis and agreement.** Verify actual governing editions and correction slips, reproduce specified rate analyses, generate BOQ, and freeze the INR 65.00 agreement rate independently of the estimate.
3. **MB, checks and reconciliation.** Verify previous-set links, approved corrections, variation controls, missing evidence and material balances. Reject duplicate claims and preserve prior certified records.
4. **RA and final bills.** Reconcile the three fixtures, test earlier adjustments, reversals, held/released sums, backup/restore and PDF/XLSX parity. Verify the signed contract, applicable authorities and exact form mapping with an authorised CPWD estimator or accounts reviewer before labelling outputs as official.

Confirm before implementation whether the first target is CPWD civil item-rate contracts, which documents and corrections govern it, which paper/e-MB references the user needs, whether State PWD/private workflows need a separate profile, and which anonymised example documents may be used for validation.
