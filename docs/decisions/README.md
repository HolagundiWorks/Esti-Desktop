# Decision register

A decision record should name the owner, date, status, problem, options, decision, consequences, verification and any superseded record. Use a numbered file for a resolved material change. A proposal stays open until its criteria are met and the product or technical decision is recorded. The roadmap can sequence independent work while these choices remain open.

## Baseline in use

- [ADR 0046 ARTO and COBIT](0046-arto-and-cobit.md) renames ESTI and ESTI-Builder and lists what keeps its earlier name. Earlier records use the earlier names.
- [ADR 0022 BYLO project files](0022-bylo-project-files.md) records the standalone project format and export lifecycle.
- [ADR 0023 Rupee-only pricing](0023-rupee-only-pricing.md) fixes the currency at INR and shows the rupee symbol.
- [ADR 0027 linked CAD drawing and push](0027-linked-cad-drawing-push.md) links a drawing to a project and applies pushed takeoff after review.
- [ADR 0047 One light Carbon design](0047-one-light-carbon-design.md) sets one light theme, Noto Sans, ultra compact sizes and shared tokens for all apps.
- [ADR 0049 Work calendar](0049-work-calendar.md) counts schedule durations in working days.
- [ADR 0053 Live drawing database](0053-project-exchange-file.md) keeps ARTO and ARTO CAD in step through one database beside the drawings.
- [ADR 0054 Drawing tree and transmittals](0054-drawing-tree-and-transmittals.md) lets ARTO send the drawings ARTO Sheets issues, with a logged transmittal.
- [ADR 0052 Component codes across the apps](0052-component-codes.md) names doors and windows `D1` by type and `GF-D03` by item in every app.
- [ADR 0051 Bills from the contractor's phone](0051-contractor-phone-bills.md) connects a phone app made from COBIT to COBIT on the desktop.
- [ADR 0050 Baselines, suppliers, stock value and material requirements](0050-site-planning.md) adds site planning to COBIT and stores schema 2.
- [ADR 0048 One ARTO app](0048-one-arto-app.md) brings administration and drawing takeoff into ARTO.
- [ADR 0043 Takeoff measures into the project](0043-takeoff-measures-into-the-project.md) over a referenced drawing.
- [ADR 0042 Esti Takeoff](0042-esti-takeoff-app.md) moved DXF viewing and measuring into a separate app. Replaced by ADR 0048.
- [ADR 0041 DXF takeoff](0041-dxf-takeoff.md) loads DXF drawings in the app and leaves DWG to the CAD Kit.
- [ADR 0028 Offline tendering](0028-offline-tendering.md) records tender and bid files, their storage and scoring.
- [ADR 0029 Carbon artwork](0029-carbon-artwork.md) records the source, licence and import of the icons and pictograms.
- [ADR 0030 ESTI-Builder and transmittals](0030-esti-builder-and-transmittals.md) records the contractor edition and where transmittals are kept.
- [ADR 0031 Company workspace](0031-company-workspace.md) records the company folder that holds projects, tenders and documents.
- [ADR 0032 Schedule and stores](0032-schedule-and-stores.md) records project tasks, purchase orders and stock.
- [ADR 0034 Additional work approval](0034-additional-work-approval.md) records how extra items and quantities are requested, checked and approved.
- [ADR 0035 Company sign-in](0035-company-sign-in.md) records the optional users and passwords of a company, managed under Administration.
- [ADR 0039 Connector](0039-connector.md) is withdrawn; its Supabase connection was removed. It had superseded ADR 0036, 0037 and 0038.
- [ADR 0045 Site records from ARTO](0045-site-records-from-arto.md) connects the ARTO phone app to the office server and brings back a site app, which ADR 0040 had dropped.
- [ADR 0040 Esti Admin](0040-connector-app-and-storage-modes.md) is accepted and partly built: administration (now inside ARTO, ADR 0048), office network sharing, daily backup, restore and signed files are in place; the Windows service is not.
- [ADR 0026 Esti CAD Kit drawing input](0026-esti-cad-kit-drawing-input.md) makes the Esti CAD Kit the only drawing input and removes PDF and DXF import from WinUI.
- [ADR 0024 Tagged PDF output](0024-tagged-pdf-output.md) records the choice to keep untagged PDF reports and use Excel and CSV as the accessible exports.
- [ADR 0025 Test coverage tool](0025-test-coverage-tool.md) adopts the coverlet collector for local and CI coverage figures, with no percentage gate yet.

- [Hospet zoning calculation rules](../user/manual.md#hospet-zoning-calculator) records the companion's source tables, FAR road-width adjustment and parking rounding policy.

- [Karnataka General Zoning calculation rules](../user/manual.md#karnataka-general-zoning) records jurisdiction, source tables and preliminary rounding policy.

- [ADR 0021 WinUI chart library](0021-winui-charts.md) records library selection, offline use and licence handling.

- [ADR 0020 Local entity numbering](0020-local-entity-numbering.md) records formats, allocation and offline limits.

- [ADR 0043 Quantity mapper](0043-quantity-mapper.md) wires numbers and maths into item quantities and adds schema 11.
- [ADR 0044 Mapped items](0044-mapped-items.md) makes related items one library item that asks an estimate only for dimensions.
- [ADR 0042 Linked quantities](0042-linked-quantities.md) makes plaster and paint follow the measured wall.
- [ADR 0041 CAD Kit tools in the DXF takeoff](0041-cad-kit-tools-in-dxf-takeoff.md) puts the kit's take-off tools on the drawing screen.
- [ADR 0001 Native offline baseline and standalone workbooks](0001-native-offline-and-workbooks.md)
- [ADR 0002 Local preferences and project history](0002-local-project-history.md)
- [ADR 0003 Workbook access and recovery](0003-workbook-access.md) resolves D-02.

- [ADR 0004 Resource library and pinned work definitions](0004-resource-library.md) completes D-01.
- [ADR 0005 Draft measurements and units](0005-draft-measurements.md) records the Phase 2 portion of D-03.
- [ADR 0006 Pricing, issue and drawing evidence](0006-pricing-issues-and-drawings.md) records pricing, approval, attachment and dependency choices for the combined milestone.
- [ADR 0007 Assemblies, interchange and local release](0007-assemblies-exchange-release.md) records local tender, packaging and benchmark scope.
- [ADR 0008 Quarterly RateCard and contractor agreements](0008-quarterly-rates-and-agreements.md) records catalogue versioning and workbook agreement storage.
- [ADR 0009 WinUI 3 desktop migration](0009-winui-desktop.md) records the native desktop target and release gates.
- [ADR 0010 Running account bills and estimate rate versions](0010-running-account-bills.md) records schema 9 bill storage and how agreements and estimates state their pricing version.
- [ADR 0011 Project specifications and branded materials](0011-project-specifications-and-branded-materials.md) records project scope, contractor quotes and local catalogue extensions.
- [ADR 0012 CAD takeoff companion](0012-cad-kit-companion.md) records the data boundary and draft quantity basis.
- [ADR 0013 Building and level setup](0013-building-level-profile.md) records the compatible first element-first persistence change.
- [ADR 0014 Versioned element family selection](0014-element-family-catalogue.md) records the starter pack and project defaults.
- [ADR 0015 Geometric quantities for measured footings and walls](0015-measured-footing-wall-quantities.md) records formula, activity identity and persistence.
- [ADR 0016 Approved-input reinforcement schedule](0016-approved-reinforcement-schedule.md) records steel measurement and provenance.
- [ADR 0017 Host-linked wall openings](0017-host-linked-wall-openings.md) records positioned geometry and the deduction basis.
- [ADR 0018 Element quantities and CAD takeoff drafts](0018-element-draft-and-cad-import.md) records finish rules, rate pinning and interchange provenance.
- [ADR 0019 Reviewed quantities, coverage and drawing evidence](0019-reviewed-quantities-and-drawing-links.md) records explicit contract decisions, scoped selections and calibrated length links.

## Open decisions

| ID | Decision | Needed by | Criteria |
| --- | --- | --- | --- |
| D-04 | Project cost rollups across estimates | Before project overview totals | Preserve scope semantics, require explicit selection and review additive scopes versus alternatives. |
| D-05 | Lawful SOR catalogues and departmental or IS measurement rule packs | Before claiming authority-specific conformance or approving public redistribution | Verify source edition, expert interpretation, data rights and independent acceptance fixtures. The repository's PWD catalogue retains PDF provenance. |
| D-12 | Bar spacing count rule | Before treating spacing-derived bar counts as authoritative | A zone gives its length divided by its spacing, rounded up, and one closing bar is added per member. This is a proposal. Confirm it against the detailing practice and IS 2502 and SP 34 conventions with an independent bar schedule before it is relied on. Counts always reconcile to an approved bars-per-member value. |
| D-13 | IS reinforcement detailing rules and the BIS standards list | Before they are described as conforming to the IS codes | Independent engineer review of the bond stress table, development and lap length rules (IS 456 cl 26.2), the bend deduction, hook and stirrup allowances (SP 34 and IS 2502), bar mass (IS 1786), and each listed standard number, title and edition against the current BIS publications. Rules are implemented as proposals with golden fixtures; approved detailing always overrides them. |
| D-14 | Opening reveal measurement rule | Before reveal quantities are used under a contract | Reveal area is depth × (2 × rough height + rough width), plus one width when the sill is included, on rough opening sizes. Confirm the basis (rough or finished size) and any small-opening deduction and reveal-addition rules against the governing method of measurement (for example IS 1200) with independent fixtures. Implemented as a proposal. |
| D-15 | Floor outline measurement rule | Before floor outline quantities are used under a contract | Concrete is net outline area × thickness, soffit formwork is net area and edge formwork is outline plus cut-out edges × thickness. No beam, column or wall deduction and no small-opening rule is applied. Confirm against the governing method of measurement. Implemented as a proposal. |
| D-16 | Tender evaluation rule | Before a ranking is used to award work | Price scored on tender quantities, lowest complete bid gets the full price weight and others pro rata; unpriced bids unranked; criteria marked out of 100. Confirm against the procurement rules that apply. Implemented as a proposal ([ADR 0028](0028-offline-tendering.md)). |
| D-17 | Opening deduction for linked plaster and paint | Before linked quantities are used under a contract | Choices follow IS 1200 (Part 12) 1976 clause 3.8; confirm the edition in force and the rule for painting (Part 13). |
| D-18 | Cut-outs in linked floors and ceilings | Before linked floor and ceiling quantities are used under a contract | Plan area is length × width of the slab and every cut-out is deducted in full, with no small-opening rule and no addition or deduction at walls and beams. Confirm against the governing method of measurement. Implemented as a proposal. |
| D-07 | Extended UnderReview state, override authority and audit requirements | P6.1 | Confirm role semantics, transition behavior and audit content. Local approval is covered in ADR 0006. |
| D-09 | Candidate dependencies and versions | Before each adoption | Test interoperable output, build reproducibility, maintenance, platform support and transitive/native redistribution. |
| D-11 | Public support matrix and performance thresholds | Public release | Repeat local checks on the supported Windows configurations and validate workload and accessibility limits. |

The handbook provides suggestions for these choices. Existing use of multiple estimate scopes and the current workbook and backup extensions are documented in ADR 0001.
