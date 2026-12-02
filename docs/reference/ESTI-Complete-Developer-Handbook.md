# ESTI — Complete Developer Handbook

Version 2.0 · Greenfield implementation specification · 1 December 2026

Status: proposed consolidated implementation baseline. MUST denotes a release requirement; SHOULD denotes a recommended implementation. This document is a specification, not evidence of an implemented or tested application. Where this handbook adds decisions beyond the prior baseline, record them in ADRs before implementation.

## 1. Product charter and boundaries

ESTI is an offline Windows desktop construction estimation and quantity takeoff application for architects, civil engineers, quantity surveyors and contractors. It replaces disconnected Excel measurement workbooks, rate books and drawing measurements with a structured, auditable calculation model. Preserve Excel muscle memory; do not require BIM or node programming. A user must be able to complete a traditional estimate without importing drawings. Advanced users may derive quantities from DXF/PDF geometry and reusable parametric assemblies. ESTI is not CAD authoring, structural design, ERP, accounting, scheduling or a site management platform. AORMS interoperability is optional and must not introduce a runtime dependency. No login, activation, subscription or cloud is required. Apache-2.0 applies to ESTI-owned code, not imported content.

## 2. Product vocabulary and ownership

| Object | Meaning | Owner |
|---|---|---|
| Project | Construction undertaking, parties, locations, drawings and estimates | Project file |
| Resource | Reusable material, labour, equipment, work definition, specification or template | Global library or project snapshot |
| SOR | Versioned departmental schedule of rates | Resource library |
| Estimate | Named costing scope or alternative | Project |
| Revision | Editable draft or frozen approved version of an estimate | Estimate |
| Work item | Definition of a measurable construction activity | Resource library |
| Estimate item | Instance of a work item with quantity and applied rate | Revision |
| Measurement | One quantity contribution with source, dimensions and sign | Estimate item |
| Construction element | Logical geometry and parameters generating several work quantities | Revision |
| Abstract | Derived priced summary | Revision |
| BOQ | Derived schedule for issue or tender | Revision |

Projects own construction information; resources define reusable knowledge; engines calculate; views display. Never maintain independently editable copies of the same total.

## 3. Application shell and screen contract

Use native WPF with Carbon semantic tokens and IBM Plex Sans/Mono. Shell: title bar, menu, primary navigation, document tabs, contextual toolbar, optional left tree/right properties, central workspace, status bar. Use 4 DIP grid, compact 28–32 DIP rows as initial defaults, square corners, accessible focus, light/dark/system themes, DPI-aware layouts. No HTML renderer, Electron, React or WebView. Use keyboard-accessible controls and UI Automation peers. Screen states: loading, empty, ready, validation error, read-only and recoverable failure. Never block UI during imports or recalculation. Preserve tabs and layouts locally; prompt on closing unsaved work.

| Screen | Primary actions | Output / navigation |
|---|---|---|
| Home / Projects | New, open, search recent, duplicate, archive, locate missing | Open project workspace |
| Project overview | View current selected estimate, warnings and cost breakdown | Navigate to relevant record |
| Project information | Edit identity, client, consultant, address, logo | Saved project metadata |
| Locations | Add/reorder buildings, floors, rooms, zones | Optional grouping hierarchy |
| Drawings | Import, calibrate, revise, inspect, takeoff | Drawing register and linked measurements |
| Project resources | Import snapshots, compare and update | Versioned project resource catalogue |
| Estimates | Create, duplicate, select revision, compare | Estimate item register |
| Measurement sheet | Add rows, paste, edit, deduct, link geometry | Net quantity and provenance |
| Relationships | Apply template, edit graph or properties | Generated measurement rows |
| Rate analysis | Select resource rates and coefficients | Applied unit rate |
| Abstract | Group, inspect totals, configure adjustments | Derived cost summary |
| BOQ | Select priced/unpriced, group, preview | Derived issue schedule |
| Reports | Choose template, preview, export | PDF/XLSX/CSV/JSON |
| Revisions | Validate, approve, branch, compare | Immutable history |
| Resources | Browse SOR, materials, labour, equipment, work items, specs, templates | Reusable versioned definitions |
| Settings | Organisation, units, currency, rounding, backup, theme | Defaults for new projects |

Keyboard: Ctrl+N/O/S/Shift+S, Ctrl+Z/Y, Ctrl+C/V/D/F, F2 edit, Enter commit, Tab next, Esc cancel, Ctrl+P preview. Scope shortcuts to active document; do not intercept text editing unexpectedly. Grid supports selection ranges, frozen headers, column resize, row grouping, TSV clipboard, formula bar and error indicators. Read-only cells must explain why they cannot be edited.

## 4. Project lifecycle and navigation

New project wizard: name and save location required; project code, description, address, client, architect/preparer, registration, organisation, currency, unit system, rounding, SOR edition and locations optional. Default INR and metric are proposed defaults for Indian users, not hardcoded constraints. Create database atomically, register recent path only after success. Open validates format and schema, obtains exclusive writer lock or offers read-only mode, checks migrations, opens last selected estimate. Save As creates independent project identity and copies dependencies; archive hides recent entry, never deletes files. Delete requires explicit confirmation. Missing external file references retain cached values with warnings.

Hierarchy: Project → optional Location tree (building/floor/zone/room); Project → Estimate → Revision → WorkPackage/Chapter → EstimateItem → MeasurementGroup → MeasurementRow. Locations are orthogonal tags, not duplicate measurement trees. Multiple estimates may be alternatives or additive scopes; project overview MUST require an explicit rollup selection and must not sum alternatives or all revisions. Support preliminary area-based estimates, detailed civil/services/interior, tender, supplementary and comparative estimates using the same core model. Default chapters: preliminary, earthwork, foundation, PCC, RCC, steel, formwork, masonry, waterproofing, plastering, flooring, doors/windows, painting, plumbing, electrical, external works, miscellaneous. User may reorder and customise.

## 5. Resource system

Global library is a separate local SQLite database. Categories: SOR catalogues, work items, materials, labour, equipment, specifications, units, measurement templates, formulas, measurement rules, rate analyses, assemblies, relationship templates, project/estimate/report templates. Each definition has stable ID, immutable version, name, category, source, rights, created date and optional supersedes ID. Editing creates a new version. Projects copy selected versions into local snapshots; global changes never silently alter project costs. Update wizard compares old/new definitions, shows affected items and cost deltas, allows selection, applies only to draft in one transaction. Approved revisions retain original definitions.

SOR catalogue metadata: authority, department, region, edition, effective date, amendment, source URL/file/page, currency, tax inclusions, rights. Item: original code, chapter, verbatim description, specification reference, unit, rate, measurement template mapping, provenance. Unique key includes catalogue version and source code (plus variant if needed). Support PWD/CPWD and user catalogues without assuming rates are official. Import CSV/XLSX through column mapping, locale/decimal parsing, unit normalisation, preview, duplicate report and commit. PDF extraction is staged, reviewed and never automatically published. Preserve source text; reject ambiguous units and invalid rates. No bundled copyrighted datasets without permission. Export resource packages with manifest, schema version, hashes, dependencies and rights; validate all before import. Proposed extensions .estir and .estit are not final standards.

Resource search: indexed code/name/chapter/category/edition; paging and cancellation; add selected work item to active draft with pinned definition and rate. User can create custom items without SOR. Materials have purchase unit and consumption unit conversion (e.g. bag mass explicitly configured); labour and equipment use time or agreed unit; no assumed conversion between day and hour without a configured working day.

## 6. Measurement workspace and input contract

Estimate register columns: code, description, chapter, unit, net quantity, rate source, rate, amount, status. Double-click opens item sheet. Sheet rows: stable ID, location, description, sign, count, template-specific dimensions, calculated quantity, source, remarks. UOM plus measurement type determines input columns; m² alone cannot distinguish floor and wall. Templates specify field key, label, dimension, allowed units, required/default, validation and formula. Template edits create versions; migration maps fields and previews differences.

| Template | Fields (in addition to count N) | Formula |
|---|---|---|
| Count | none | N |
| Running length | L | N*L |
| Floor/ceiling | L,W | N*L*W |
| Wall area | L,H | N*L*H |
| Excavation/footing | L,B,D | N*L*B*D |
| Column | L,B,H | N*L*B*H |
| Beam | L,W,D | N*L*W*D |
| Slab | L,W,T | N*L*W*T |
| Masonry volume | L,T,H | N*L*T*H |
| Reinforcement | diameter, bar length, unit mass | N*L*unitMass |
| Structural steel | section, length, unit mass | N*L*unitMass |
| Weight | mass | N*mass |
| Direct area/volume | measured quantity | N*quantity |
| Lump sum | agreed price | quantity 1 LS times price |

Count defaults to one only on new rows; required blank is incomplete, never zero. Sign is separate addition/deduction; dimensions nonnegative and counts positive unless template explicitly allows zero. Use explicit deductions with parent reference and rule. Negative net totals block approval unless an authorised domain-specific adjustment rule permits them. Source types Manual, Formula, DXF, PDF, Relationship. Computed cells are read-only. Manual override is a separate record with reason, original result and effective value; never erase provenance. Paste validates entire range and previews invalid cells; commit as one undoable operation or cancel. Fill-down copies relative references intentionally; internal references resolve to stable IDs, not mutable row positions. Sorting does not change formulas. Deleting a referenced row requires dependency review. Display subtotals and totals from engine, not grid arithmetic.

## 7. Units, formulas and deterministic calculations

Canonical SI length m, area m², volume m³, mass kg, time s; count dimensionless but semantically distinct; currency ISO code. Preserve original input and unit. Exact conversions: 1 ft=0.3048 m, 1 in=0.0254 m, 1 tonne=1000 kg. Parse feet/inches explicitly; reject ambiguous input. Use decimal for money and manual quantities, double for geometry with documented tolerance and finite/range checks at conversion. SQLite monetary values use canonical decimal text or checked scaled integers, never REAL. Store rounding policy with revision: quantity precision, rate precision, amount precision, midpoint rule and stage. Default proposal: compute full precision, round item amounts to currency minor units, sum rounded amounts; displayed quantity may be rounded without changing calculation; exports must disclose policy. No mixing currencies without explicit exchange-rate record.

Restricted expression grammar: literals, named references, parentheses, unary +/- and binary +,-,*,/; whitelist MIN, MAX, ABS, ROUND with typed signatures. No arbitrary C#, reflection, filesystem, network, macros or external workbook execution. AST resolves stable references and dimension vectors. Addition/subtraction requires compatible dimensions; multiplication/division combines dimensions; division by zero and overflow are errors. Limit expression length/depth and graph size. Store expression source, parser version and resolved references. Project variables have scope project/building/floor/estimate/element; explicit reference IDs prevent accidental shadowing. Changes show impacted records. Missing references propagate invalid status; never substitute zero.

Calculation pipeline: validate inputs → convert units → evaluate dependency graph → apply measurement rules → sum signed contributions → convert to pricing unit → resolve pinned rate → calculate item amount → group abstract → apply ordered financial adjustments → publish consistent result. Use one transaction for input and dependent results or mark revision dirty and prevent export until recomputation succeeds. Engine outputs include value, unit, status, diagnostics and provenance. Rule sets are versioned; actual IS 1200/PWD/CPWD deduction rules require expert validation. Do not assume identical deductions for masonry, plastering and painting.

## 8. Parametric relationship engine

A construction element stores typed parameters and geometry references. Examples: wall → masonry/plaster/paint; room → floor/skirting/ceiling; footing → excavation/PCC/RCC; beam/column/slab → concrete/formwork and explicitly defined reinforcement inputs. Never infer structural reinforcement design from geometry alone. Nodes: constant, variable, measurement, geometry, arithmetic, condition, opening, element, work output. Ports carry dimension, cardinality and unit; edge insertion validates type and checks cycles. Use topological ordering and dirty descendant propagation. Graph edit is atomic; invalid graph cannot publish results. Each generated row uses unique (revision, graph instance, output port, target item, occurrence) key; recomputation upserts rather than appends. Duplicate source geometry in same scope triggers warning, not automatic deletion; legitimate separate trades are allowed. Removing output previews affected rows and requires confirmation. Template instances pin version; update explicitly. Visual editor: pan/zoom, node palette, typed sockets, connections, property panel, error highlighting, undo; equivalent form workflow mandatory.

Example: wall length 20 m, floor height 3.2 m, beam depth .45 m, thickness .23 m, openings .9×2.1 and 1.5×1.2. Assuming full deductions and two finished faces, clear height 2.75, gross area 55, openings 3.69, net area 51.31 m², masonry 11.8013 m³, plaster and paint 102.62 m² each. At illustrative rates 6500, 280, 180, respective amounts 76708.45, 28733.60, 18471.60; total 123913.65 INR. Changing length to 22 updates the same output rows, not duplicates. These are test fixtures, not official measurement rules.

## 9. Drawing register and takeoff

Register document ID, number, title, discipline, revision, date, SHA-256, storage reference, units/calibration, status. Preserve immutable source revisions. Embedded files or relative external paths; package authorised attachments for portability. Viewer read-only; overlays stored separately. DXF import through adapter, support model space, layers, line/arc/polyline, bulges, closed polygon, block instances, nested transforms, unit confirmation. Distinguish paper/model space. Unsupported geometry flagged. Pan/zoom, fit, layer filter, endpoint/midpoint/intersection snaps where implemented, hit test, multi-select, length, area, perimeter and count. Spatial index and viewport culling; no UI object per CAD entity. Closed areas must validate topology; handle holes explicitly; nonuniform block scale affects geometry. Do not sum duplicate edges blindly.

PDF: PDFium renderer, PdfPig vector extraction candidate; raster/manual tracing fallback. Page/region calibration using known real dimension and two selected points; factor = real length / page distance, area uses factor squared. Record coordinate transform, page rotation/crop and calibration version. Verify against second reference where possible; warn distortion, mixed scales and raster uncertainty. Block acceptance until calibrated. Do not treat printed scale as verified. Measurement workflow: select tool → geometry/trace → preview quantity and unit → choose target item/location → confirm → create linked measurement → highlight source. Store source hash, page/entity handle, selected geometry, method, scale, raw value, converted quantity, timestamp. Revised drawings create new source version; compare candidate matches and classify unchanged/changed/missing/ambiguous; user approves remapping in draft. Old revisions remain reproducible. Missing sources preserve last result with stale status; approval requires resolution or explicit documented exception policy. Limit parser resources, validate file signatures and isolate native parser failures where practical.

## 10. Rate analysis and pricing

Rate source types: SOR, market, supplier quotation, contract, analysed, custom. Pin source version, currency, unit, date, inclusions and justification. Analysis defines output basis (e.g. 1 m³), resource consumption coefficients, units, rates, wastage and ordered adjustments. Direct cost = sum(converted consumption × pinned resource rate); divide by output basis to derive unit rate. Support nested analyses with cycle detection. Distinguish material/labour/equipment, transport and fixed costs. Each markup has basis (direct cost, selected components, prior subtotal), percentage/fixed amount and inclusion flags. Prevent duplicate tax/overhead/profit at item and abstract levels. Resource statement = estimate quantity × per-unit consumption; distinguish theoretical requirement from procurement allowance/packaging. Missing rate is unpriced, not zero; zero rate requires explicit reason. All examples use synthetic rates, not current market data.

## 11. Abstract, BOQ, tender and reports

Abstract groups by work package, chapter, location or item without duplicating records. Amount = quantity in rate unit × rate. Adjustment list ordered with explicit bases: contingencies, cess, taxes, profit, overhead, escalation, discounts, fixed additions. Reject invalid or cyclic bases; do not hardcode legal rates. Show basic total, adjustments and grand total. Cost per area uses explicit denominator and scope. BOQ consolidates only compatible item definition, spec, UOM, rate/commercial conditions and rules; unpriced export hides rates/amounts and private analysis. Tender comparison extension: freeze issued BOQ ID/version; import contractor rates against stable item IDs, flag missing/extra/changed quantities and calculate comparable totals without changing original estimate. Reports: cover, detailed measurement, abstract, priced/unpriced BOQ, analysis, material/labour/equipment, drawing evidence, specs, location breakdown, revision and tender comparison. A4/A3, portrait/landscape, repeated headers, page numbers, branding, signature placeholders. PDF preview and XLSX/CSV/JSON export from same snapshot. XLSX formulas where faithfully supported; otherwise clearly labelled snapshot values. Escape formula injection in imported/exported text. Unpriced export must not leak rates in hidden sheets or metadata. Export atomically; errors preserve previous file. Reconcile every output to authoritative totals.

## 12. Revision lifecycle and validation

Draft editable → UnderReview (optional local lock) → Approved immutable snapshot → new Draft revision cloned from approved. Superseded is metadata on earlier approval, not deletion. Archive retains history. Approval runs full validation, stores resource/template/rule versions, geometry evidence, inputs, results, report configuration, engine version, timestamp and local approver label. Local approval is not a secure digital signature or verified identity. Never edit approved rows, even through import or resource update. Compare by stable lineage IDs: quantity, rate, scope/spec changes, additions/removals; reconcile cost deltas. Audit events record actor label, time UTC, action, entity, before/after references and reason. Local audit is not tamper-proof. Critical blockers: invalid/missing dimensions, unresolved formula/cycle, unit mismatch, missing required rate, unconfirmed scale, unresolved stale source, failed calculation. Warnings: potential duplicate, old resource, unusual rate, optional metadata missing. Draft export may carry explicit watermark and warnings. Approval and report generation must use consistent transaction snapshot.

## 13. Persistence and schema contract

Three stores: application settings/recent projects; global resources SQLite; independent .esti SQLite project. Use schema version, foreign_keys=ON on every connection, parameterised SQL, transactions, indexed foreign keys and explicit migrations. One writer per project, background read connections. Use SQLite backup API for live backups; do not copy only main file while WAL active. Checkpoint/close before portable copy. Backup before migration; refuse newer unsupported schema; recovery UI never overwrites sole original. Autosave committed commands, configurable backup retention, atomic export. Attachments can be BLOBs or managed sidecar with manifest; proposed MVP uses embedded BLOBs for portability, external refs optional. Validate size, paths and checksums. Never extract archive traversal paths. Settings outside project, project overrides pinned.

Logical schema (PK UUID unless noted; FK required unless optional; revision-scoped records cannot reference another revision except explicit lineage):

| Table | Essential fields / constraints |
|---|---|
| Project | id, name, code, address, currency, unitPolicy, schemaVersion |
| Party | id, projectId, role, name, contact, registration |
| Location | id, projectId, parentId nullable, kind, name, sortOrder; no cycles |
| Estimate | id, projectId, name, purpose, scopeKind |
| Revision | id, estimateId, parentRevisionId, number, state, policyJson, engineVersion, approvedAt; unique estimate+number |
| WorkPackage | id, revisionId, parentId, name, order |
| ResourceSnapshot | id, originId, version, kind, payload, hash; unique origin+version |
| SorCatalogue/SorItem | catalogue metadata; item code, description, unit, rate, source, version |
| EstimateItem | id, revisionId, lineageId, packageId, resourceSnapshotId, templateId, rateId, order |
| MeasurementGroup | id, itemId, locationId, label, order |
| MeasurementRow | id, itemId, groupId, lineageId, sign, sourceKind, sourceId, order, overrideId |
| MeasurementInput | rowId, fieldKey, originalText, unitId, canonicalDecimal, expressionId; unique row+field |
| Template/RuleSnapshot | id, version, schemaJson, expression, provenance |
| Variable | id, revisionId, scopeId, key, unit, value/expression |
| Expression | id, revisionId, source, parserVersion, resolvedRefs |
| RateSnapshot | id, revisionId, sourceKind, sourceRef, unit, currency, decimalRate, inclusions |
| RateAnalysis/Line | basis, outputUnit, resourceSnapshotId, coefficient, unit, pinnedRate |
| DrawingDocument | id, projectId, number, discipline, title |
| DrawingRevision | id, documentId, revisionLabel, hash, attachmentId, units |
| Calibration | id, drawingRevisionId, page, region, transform, factor, reference |
| Takeoff | id, revisionId, drawingRevisionId, calibrationId, geometryJson, rawValue, unit, method, status |
| Element | id, revisionId, locationId, type, parameterJson, geometryRef |
| Graph/Node/Edge | graph instance, templateVersion, typed node payload, source/target ports |
| GeneratedOutput | revisionId, graphId, portId, itemId, occurrence, rowId; unique composite key |
| CalculationResult | revisionId, targetId, value, unit, status, inputHash, engineVersion |
| Adjustment | revisionId, order, basis, kind, value, inclusionFlags |
| Attachment | id, hash, mime, size, blob or external reference |
| AuditEvent | id, revisionId, timestampUtc, action, target, reason, payload |

Enforce cross-revision ownership and approved immutability in application services plus database constraints/triggers where practical. JSON payloads must be versioned and validated; do not hide searchable relationships in opaque blobs. Use explicit decimal serialisation with invariant culture. Migrations and seed fixtures tested from every supported schema.

## 14. Engineering architecture and interfaces

C#/.NET 10 LTS, WPF/XAML, MVVM CommunityToolkit.Mvvm, Microsoft.Extensions DI/logging, SQLite/Dapper, SkiaSharp, ACadSharp candidate (netDxf fallback), PDFium/PdfPig, NetTopologySuite, restricted formula parser (NCalc candidate only after sandbox review), ClosedXML, SkiaSharp PDF, xUnit, BenchmarkDotNet, Windows UI Automation, NSIS. Python optional developer automation only. Exact versions and native/transitive licences must be reviewed before locking. Use modular monolith, no microservices. Desktop → Application → Domain/contracts; engines implement pure contracts; infrastructure implements repositories and adapters; composition root wires services. Domain never references WPF/SQLite. UI commands invoke application use cases, not SQL. Use cancellation, structured diagnostics, no sensitive data in logs by default.

Suggested solution projects: Esti.Desktop, Esti.UI.Carbon, Esti.UI.Spreadsheet, Esti.Domain, Esti.Application, Esti.Engine.Units, Esti.Engine.Formulas, Esti.Engine.Estimation, Esti.Engine.Relations, Esti.Engine.Geometry, Esti.Engine.Takeoff, Esti.Engine.RateAnalysis, Esti.Infrastructure, Esti.Interop.Dxf, Esti.Interop.Pdf, Esti.Reporting; tests, benchmarks, samples, assets, installer, docs. Keep contracts small; avoid needless service abstraction for trivial pure functions.

```csharp
// Illustrative contracts; refine in ADRs, not a complete compilable API.
public record Quantity(decimal Value, string UnitId);
public record Diagnostic(string Code, string Severity, string Message, Guid? TargetId);
public record Calculation<T>(T? Value, IReadOnlyList<Diagnostic> Diagnostics);
public interface IUnitEngine {
    Calculation<Quantity> Convert(Quantity input, string targetUnit);
}
public interface IFormulaEngine {
    Calculation<Quantity> Evaluate(string expression, IReadOnlyDictionary<string, Quantity> inputs);
}
public interface IEstimateService {
    Task ApplyAsync(EstimateCommand command, CancellationToken ct);
    Task<EstimateSnapshot> ReadSnapshotAsync(Guid revisionId, CancellationToken ct);
    Task ApproveAsync(Guid revisionId, CancellationToken ct);
}
```

Application commands: CreateProject, OpenProject, AddEstimate, AddItemFromResource, EditMeasurement, PasteMeasurements, ImportSor, ApplyResourceUpdate, ImportDrawing, CommitTakeoff, ApplyGraphTemplate, EditGraph, SetRate, Recalculate, ApproveRevision, CreateRevision, ExportReport. Each validates ownership/state, executes transaction, recalculates affected outputs, returns diagnostics and change set. Undo/redo command journal for draft edits; bulk paste/import one logical action; approval cannot be undone as an ordinary edit. Use optimistic revision generation token to reject stale background results. No partial UI totals during recalculation.

## 15. Security, reliability and accessibility

Offline by default; no telemetry or network access without explicit opt-in. Treat imported DXF/PDF/XLSX/CSV/resource archives as untrusted; limit size, decompression, entity count and formula complexity; never execute macros. Parameterised SQL, safe paths, native parser isolation where feasible. Logs rotate and exclude drawings/client details by default. Local files are not encrypted by default; disclose and rely on OS access controls unless encryption explicitly implemented. Crash recovery, disk-full handling, locked-file handling, cancellation and corrupted database diagnostics must be tested. Keyboard-only workflows, high contrast, screen reader names, focus restoration, scalable text, status not conveyed by colour alone.

## 16. Development and acceptance gates

| Phase | Deliverable | Gate |
|---|---|---|
| 0 | Repository, CI, ADRs, dependency review, design tokens | Clean Windows build and tests |
| 1 | Shell, project CRUD, SQLite, resources/SOR import | Create/open/backup project offline |
| 2 | Units, formula engine, spreadsheet, item register | Dynamic columns, deductions, paste/undo, verified totals |
| 3 | Rate analysis, abstract, BOQ, exports, basic approval | Complete traditional estimate and immutable revision |
| 4 | DXF/PDF viewers, calibration, takeoff | Known geometry fixtures and source provenance |
| 5 | Relationship engine, templates, node editor | Incremental recalculation, no duplicate outputs, cycle rejection |
| 6 | Advanced revisions, tender comparison, reporting | Reconciled comparisons and portable projects |
| 7 | Accessibility, performance, installer, compliance | Release checklist signed off |

Do not postpone validation, transactional persistence or backup until late phases. Each phase must be independently usable. CI on Windows: restore locked packages, build Release, unit/integration tests, dependency vulnerability/licence inventory, installer smoke test. Initial commands after solution exists: `dotnet restore --locked-mode`, `dotnet build -c Release --no-restore`, `dotnet test -c Release --no-build`. Pin SDK in global.json, central package versions and lockfiles. No claim of successful build until actual logs exist.

## 17. Test matrix and reference fixtures

| Test | Expected result |
|---|---|
| 10 ft conversion | 3.048 m exactly |
| Wall 12×3×.23 | 8.28 m³ |
| Two 0.9×2.1×.23 deductions | 0.8694 m³ deduction |
| Wall net after deductions | 7.4106 m³ |
| Area assigned to volume | rejected |
| Blank required dimension | incomplete, not zero |
| Formula cycle A→B→A | rejected |
| PDF known 5 m / 100 units, measured 240 | 12 m |
| PDF square 100×100 units with same scale | 25 m² |
| Rate update 500→550 | existing approved estimate unchanged |
| Relationship re-evaluation | same output IDs, no duplicate rows |
| Wall example section 8 | total 123913.65 INR |
| Import invalid unit | staged error, no silent commit |
| Paste then undo | exact original values and totals |
| Approved edit | rejected at service and persistence boundaries |
| Alternative estimates | not summed by default |
| Unpriced BOQ | no rate leakage |
| Missing drawing | stale flag, retained last quantity |
| Backup/restore | all records and attachments match |
| Migration failure | original recoverable |
| Export | totals equal snapshot |

Additional tests: geometry arcs/bulges/holes/transforms, PDF rotation and mixed scales, duplicate SOR codes, locale decimals, rounding midpoint, negative net, cancellation, disk full, concurrent open, malformed archives, graph removal, resource package rights, accessibility and keyboard workflows. Use synthetic fixtures and independently checked golden outputs. Proposed benchmarks: 10k then 100k measurement rows, 100k SOR items, 100k then 250k DXF entities, 1k graph nodes. Measure startup, memory, paste, recalculation, frame time on documented reference hardware. Target simple edit under 100ms and smooth viewport where practical; not verified performance guarantees.

## 18. Release, documentation and governance

Apache-2.0 LICENSE, NOTICE, third-party notices, SBOM, version-specific licence inventory including native binaries, fonts and icons. No proprietary dependency without approval. SOR/specification data and drawings retain separate rights. NSIS installer with upgrades, clean uninstall preserving user projects, optional code signing. Document supported Windows versions after testing. Maintain docs for product, functional workflows, schema, engines, UI tokens, ADRs, component catalogue, dependency inventory, import formats, user manual, test fixtures, release notes and migration guide. Developer agents must read this handbook, inspect current repo before edits, implement one phase at a time, run tests, report actual results and blockers, update docs and never remove functionality without approval.

## 19. Open decisions and limitations

Proposed choices requiring confirmation: separate global resource database, multiple estimates and explicit rollups, embedded attachments default, optional UnderReview state, resource package extensions, tender comparison extension, exact rounding policy, benchmark thresholds and supported Windows versions. Official SOR datasets and measurement rule packs require domain review and redistribution permission. Exact dependency versions, licences, native PDF/DXF support and performance have not been audited. This handbook does not implement the application or certify engineering calculations. The prior master specification is incorporated and expanded; phase ordering is refined to deliver rate analysis and basic approval before drawing takeoff. All illustrative rates are synthetic.

## 20. Definition of done

A user can install ESTI offline, create a project, import lawful resources, create an estimate, enter UOM-specific measurements, link calibrated drawings, derive dependent work quantities, analyse rates, validate, approve and export reconciled reports, then revise without changing the approved history. Projects remain portable and recoverable. No silent errors, mandatory cloud or duplicate authoritative totals. All acceptance tests, licence checks and release builds must actually pass before production release.
