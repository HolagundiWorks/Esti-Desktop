# ESTI — Developer Architecture and Implementation Specification

**Status:** Proposed implementation baseline<br>
**Version:** 1.0<br>
**Audience:** Developers, AI coding agents, architects and quantity surveyors<br>
**Licence target:** Apache-2.0<br>
**Product:** Offline-first native desktop parametric construction estimation

## 1. Mission and scope

Replace the item-first workflow with an element-first workflow. Users configure a building, enable applicable element families, select specifications, enter physical measurements and generate traceable quantities and estimates. Retain manual BOQ entry as a first-class alternative. ESTI is not a structural design or certification application.

Normative terms MUST, SHOULD and MAY indicate mandatory, recommended and optional requirements. This document defines a target architecture, not an assertion about the current repository. The agent MUST inspect the repository before implementation and reconcile existing conventions with this specification.

### 1.1 Non-negotiable constraints

- Preserve existing working features, data, project formats, branding and native desktop UI. No React, Electron or browser-based application shell.
- Retain the existing C# desktop stack where viable; Python is optional for isolated import/analysis tasks, not a mandatory second runtime for routine calculations. Verify actual frameworks and licences before selecting dependencies.
- Keep all essential functions offline; no activation, account, cloud or telemetry requirement.
- Maintain Carbon tokens, compact spreadsheet interactions, keyboard accessibility and high-DPI support.
- Use a modular monolith; logical engines need not become separate assemblies.
- Do not infer safe foundation depth from SBC or invent structural reinforcement. Approved design inputs are authoritative.
- Do not silently change formulas, rates, deductions or existing estimates.

## 2. Agent execution protocol

1. Inspect Git status, source tree, build files, database, current measurement model, existing graph implementation, rate import, UI, tests and agent instructions. Preserve unrelated changes.
2. Create a dedicated branch; record baseline build/test results and representative performance measurements. Do not commit secrets or private project data.
3. Produce an inventory mapping existing modules to target responsibilities, migration plan, ADRs and prioritised backlog. Reuse working implementations.
4. Implement vertical slices in the sequence in section 19. Separate file moves from behavioural changes. Commit logical changes and test each slice.
5. Escalate destructive migrations, breaking changes, licence changes and unverified engineering rules. Continue safe work without waiting for cosmetic decisions.
6. Report exact commands, results, changed files, unresolved risks and checks not executed. Never claim compliance or passing tests without evidence.

## 3. Logical architecture

```mermaid
flowchart TD
 UI[Native desktop UI] --> APP[Application use cases]
 APP --> P[Project and levels]
 APP --> C[Catalogue and specifications]
 APP --> M[Measurements and schedules]
 P --> G[Dependency graph]
 C --> A[Assembly expansion]
 M --> G
 A --> G
 G --> Q[Geometry and quantity engine]
 G --> B[Rebar and BBS engine]
 Q --> R[Measurement rule engine]
 B --> R
 R --> S[Rate mapping and costing]
 S --> E[Estimate revisions and reports]
 APP --> I[Persistence and import adapters]
```

Domain code MUST NOT depend on UI, database, Python processes or network APIs. Application services orchestrate domain operations and transactions. Infrastructure implements persistence, import/export and platform interfaces. UI binds view models to application commands. Engines communicate through typed contracts rather than shared mutable global state.

| Logical module | Responsibility | Key output |
|---|---|---|
| Project | Building hierarchy, datum, levels | Resolved level values |
| Elements | Definitions and project instances | Typed element inputs |
| Spec | Versioned specifications and inheritance | Effective specification |
| Assembly | Conditional activity expansion | Work item candidates |
| Measure | Manual, schedule and drawing inputs | Normalised measurements |
| Graph | Dependencies, invalidation, cycle detection | Evaluation plan |
| Quant | Geometry, intersections and deductions | Geometric quantities |
| Rebar | Approved reinforcement take-off | Bar marks and weights |
| Rules | Contract measurement policy | Billable quantities |
| Rate | SOR and custom rate mapping | Resolved rates |
| Cost | Aggregation, monetary arithmetic | Estimate lines |
| Validate | Completeness and consistency | Diagnostics |
| Revision | Draft and immutable approvals | Snapshots |
| Report | Measurement sheets, BOQ, BBS | Exports |

## 4. Project workflow and state

Create project → define site and datum → define buildings and floors → enable element families → select project specifications → create type schedules → enter element instances → assign openings and finishes → validate → calculate → map rates → review → approve → export.

The configuration checklist enables families; it MUST NOT create fictitious quantities. An enabled family with no measurements is incomplete, not zero. Disabling a family with existing instances requires confirmation and reversible exclusion, not deletion. Show status: Not applicable, Not started, Incomplete, Ready, Warning, Error. Support multiple types within each family and bulk creation of identical instances.

Draft edits trigger incremental recalculation. Approval freezes input, rules, catalogue versions, rates and outputs. A revision clones the approved snapshot into a new editable draft. Old estimates remain reproducible. Approval is an estimation workflow action, not engineering certification.

## 5. Project information model

### 5.1 Hierarchy and parameters

Project → Building → Level → Space/Zone → ElementInstance. Elements spanning levels reference start and end levels. Site-level elements may belong directly to a building or project. All entities have stable IDs independent of display names.

| Field | Type / unit | Behaviour |
|---|---|---|
| Project name, code, client, consultant, location | Text | Report metadata |
| Measurement display system | Enum | Metric or imperial; no change to stored physical quantity |
| Datum | Length | Common vertical reference |
| NGL | Elevation / surveyed surface | Existing ground, optionally varying spatially |
| PGL | Elevation / proposed surface | Finished external ground |
| FFL | Elevation per level | Finished floor level |
| SSL | Elevation per level | Structural slab level; explicit or derived from approved finish build-up |
| Founding level | Elevation | Approved bearing level, explicit definition of reference surface |
| Excavation bottom | Elevation | Derived from approved assembly or explicitly entered |
| SBC | Pressure, kPa | Geotechnical metadata; not a depth calculator |
| Soil, groundwater | Classification/elevation | Earthwork specification selection |
| Lintel bottom, sill height | Length above FFL | Defaults with overrides |
| Floor-to-floor | Length | Difference between adjacent FFLs |
| Beam depth, slab thickness | Length | Actual structural inputs |
| Working space, slopes | Length/ratio | Approved excavation geometry |

Use one authoritative value for each level: absolute elevation or relative offset, never two independently editable values. Resolve level references with cycle detection. Floor heights must be positive for ordered floors. Basement elevations may be negative. Distinguish top of footing, bottom of footing, PCC bottom and excavation bottom.

### 5.2 Earthwork level logic

For a flat vertical-sided excavation, depth = excavation start elevation − excavation bottom elevation; volume = excavation plan area × depth. Negative depth is invalid. Use actual starting ground at time of excavation, not automatically PGL. For sloping sides use verified prismoidal geometry; irregular sites require surveyed sections or explicit volume. Separate cut, fill, compacted fill and loose disposal volumes; conversion factors are explicit and sourced. Shared trenches and overlapping pits must not be counted twice.

## 6. Master catalogue design

Catalogue packs are versioned, local, data-driven and validated at import. Stable definition IDs must survive display-name changes. Each pack records author, version, jurisdiction, source, effective date and licence. User custom packs must not overwrite shipped definitions. Projects pin versions; updates require explicit migration.

### 6.1 Starter element families

| Family | Required definitions |
|---|---|
| Earthworks | Clearance, topsoil, excavation pits/trenches/basements, filling, backfill, disposal, dewatering, anti-termite treatment |
| Foundations | Isolated, stepped, sloped, combined, strap, strip, raft, pile, pile cap, PCC bed |
| Vertical RCC | Pedestal, column, retaining wall, shear wall, basement wall |
| Horizontal RCC | Plinth/grade/tie beam, floor/roof beam, lintel, band, coping |
| Slabs | Ground slab, one-way, two-way, flat, sunken, roof, cantilever, chajja, loft |
| Stairs | RCC waist slab, landing, folded plate, precast, fabricated steel, spiral, ramp |
| Masonry | Brick, SSM (size stone masonry), rubble, AAC, solid/hollow concrete block, fly ash brick, partitions |
| Finishes | Internal/external/ceiling plaster, putty, primer, paint, flooring, dado, skirting, stone, cladding, false ceiling |
| Openings | Timber, flush, WPC/FRP, uPVC, aluminium/system aluminium, steel, glass, fire-rated doors/windows, ventilators, shutters |
| Fabrication | Grills, gates, MS/SS railings, structural steel, canopies, louvres |
| Commercial | Structural glazing, curtain wall, toughened/laminated/insulated glass, ACP, commercial partitions, skylights |
| Other optional | Waterproofing, roofing, plumbing, electrical, HVAC, fire protection, lifts, external works, landscaping, demolition, preliminaries |

Starter masonry thicknesses (mm): brick 115/230/345; AAC 75/100/125/150/200/225/230; concrete block 100/150/200; SSM 230/300/380/450/600. These are configurable illustrative options, not mandatory IS dimensions. Store actual unit dimensions, nominal thickness, mortar joint and manufacturer separately.

Starter tile sizes (mm): 200×300, 300×300, 300×450, 300×600, 400×400, 600×600, 800×800, 600×1200, 800×1600, 1200×1200, 1200×2400, 1600×3200, 150×900, 200×1200. Support custom sizes, actual dimensions, thickness, carton quantity, installation method, joint width, pattern and waste. Granite and marble support slab dimensions, thickness and cutting allowance. Market availability must be verified locally.

### 6.2 Definition contract (illustrative JSON)

```json
{
  "id": "struct.footing.isolated",
  "version": 1,
  "category": "structure.foundation",
  "name": "Isolated RCC footing",
  "parameters": [
    {"key":"length","type":"length","required":true,"minExclusive":0},
    {"key":"width","type":"length","required":true,"minExclusive":0},
    {"key":"thickness","type":"length","required":true,"minExclusive":0},
    {"key":"count","type":"integer","required":true,"min":1},
    {"key":"foundingLevel","type":"levelReference","required":true}
  ],
  "assemblyId":"assembly.footing.isolated",
  "supportedRebarModes":["allowance","parametric","approvedBbs"]
}
```

The final schema MUST define types, units, cardinality, allowed values, required conditions, validation, UI labels, defaults, references and schema version. Reject unknown executable fields. Parameter defaults are not substitutes for required engineering inputs.

## 7. Specification engine

Resolve values in order: catalogue defaults → project → building → floor/zone → element type → instance. Explicit unset differs from inherit. Show source of each effective value and allow reset to inherited value. Freeze resolved values on approval.

Specifications include material, grade, thickness, finish, construction method, mortar/adhesive, reinforcement grade, cover, measurement policy, procurement allowance, rate mapping constraints and source. Structural grades and cover require approved values; no universal defaults. Finish specifications may differ on each face. Composite specifications contain layers and optional activities.

## 8. Assembly engine

An assembly is a versioned template that expands one element into conditional work activities. It does not contain prices. Every generated activity has a stable key (element ID + assembly component ID + occurrence), unit dimension, formula reference, measurement rule, specification and ownership policy. Recalculation replaces the same derived activity instead of appending duplicates.

| Assembly | Typical generated activities (conditional) |
|---|---|
| Isolated footing | Excavation, PCC, RCC, steel, formwork, backfill, disposal |
| Column/pedestal | RCC, main steel, ties, formwork, surface finish if exposed |
| Beam/lintel | RCC, steel, formwork, finish if exposed |
| Slab/chajja | RCC, steel, soffit/edge formwork, waterproofing, finishes |
| Retaining wall | Stem/base RCC, steel, formwork, drainage, waterproofing, backfill |
| Masonry wall | Masonry, mortar/adhesive, optional bands, face-specific plaster/paint |
| Flooring | Installed area, screed/adhesive, grout, tiles/stone, skirting |
| Opening | Frame, shutter, glazing, hardware, grill, sill; references to host deductions |
| Stair | RCC or fabricated structure, BBS, formwork, tread/riser finish, landing, railing |
| ACP/glazing | Panel/glass area, subframe, fittings, sealants if separately measured |

An activity may be owned by a separate shared element (e.g. common lintel or excavation). Use references rather than creating a second physical element. Composite rates affect billing, not physical quantity generation.

## 9. Measurement schemas and geometry

All measurement records carry ID, element ID, source type, dimensions, unit, count, source reference, timestamp and override provenance. Canonical storage uses SI dimensions with explicit conversions; use decimal or suitable fixed precision for quantities and money, and controlled tolerances for geometric algorithms. Never round intermediate results for display convenience.

| Element | Required measurement inputs | Geometry basis |
|---|---|---|
| Rectangular footing | L, B, T, count, levels | L×B×T×count |
| Stepped footing | Non-overlapping tier dimensions | Sum tier volumes |
| Sloped footing | Top/bottom profiles, height | Verified prismoid/frustum formula for applicable shape |
| Pedestal/column | Section, start/end, count | Section area × effective height |
| Beam/lintel | Span convention, section, depth, count | Net owned volume |
| Slab/chajja | Polygon or L/B, thickness, voids | Net plan area × thickness for constant thickness |
| Retaining wall | Stem/base profiles, lengths, levels | Non-overlapping component volumes |
| Masonry | Path/length, thickness, bottom/top, host openings | Net owned volume |
| Plaster/paint | Surface IDs, face, finish spec | Face-specific billable area |
| Flooring | Room polygon or measured area | Net surface area |
| Railing | Path length, slope, exclusions | Actual specified running length |
| Fabrication | Profile, length, count, unit mass | Sum length × unit mass × count |
| Glazing/ACP | Panel schedule, dimensions, openings | Net installed area or contractual basis |
| Stair | Flight geometry, tread/riser, waist, landings | Verified component geometry |

### 9.1 Intersection ownership

Define an explicit project measurement policy for beam/slab, beam/column, column/wall, wall/wall and footing/pedestal intersections. Use actual geometry where available or declared clear-span conventions. Never deduct the same overlap twice. If manual aggregate dimensions do not resolve intersections, require user confirmation or a measured adjustment. Store gross, deductions and net separately. Invalid negative net quantities are errors, not silently clamped to zero.

### 9.2 Three quantity classes

- Geometric: physical volume, area, length or count.
- Billable: contractual measurement under the pinned rule pack and SOR.
- Procurement: material consumption including explicit waste, stock and packaging.

For a 5 m × 3 m wall, 230 mm thick, with a 0.9 m × 2.1 m opening and no other overlaps: gross area 15 m²; opening 1.89 m²; net geometric area 13.11 m²; net geometric masonry 3.0153 m³. Two-face geometric area is 26.22 m² before reveals and other adjustments. Billable values may differ by rule. This is a golden test fixture, not a universal deduction policy.

## 10. Openings and surface schedules

OpeningType stores nominal opening size, frame/shutter system, glazing, hardware, finish, sill/lintel specification and optional accessories. OpeningInstance references type, host wall, level, position or grouped count, actual size override and orientation. Distinguish rough opening from frame and clear opening dimensions. Validate fit, overlap and counts. Unallocated schedule counts are flagged and cannot silently deduct from walls.

A host opening generates geometric voids; each measurement rule independently determines masonry, plaster and paint deductions and reveal additions. Lintels/chajjas/sills can be linked or generated as owned elements with stable IDs. Do not duplicate an existing manually measured lintel. Support shared lintels and nonstandard openings.

Space/Surface entities hold floor, ceiling and wall-face IDs. Assign finish assemblies per face or room; prevent two mutually exclusive finishes on the same surface unless explicitly layered. Tile procurement = ceiling(net area × (1 + allowance) / actual tile area), then carton rounding if applicable. This is area-based estimation, not a cutting-layout optimiser.

## 11. Reinforcement and BBS engine

Modes: preliminary allowance (kg/m³, explicitly approximate), detailed parametric take-off from approved detailing, and approved BBS import. Never mix modes for the same reinforcement set without explicit reconciliation.

| Element | Reinforcement input groups |
|---|---|
| Footing/raft | Top/bottom X/Y bars, spacing/count, cover, hooks, dowels |
| Column/pedestal | Longitudinal bars, ties, confinement zones, laps/couplers |
| Beam/lintel | Top/bottom/extra/side bars, stirrup zones, anchorage |
| Slab/chajja | Main/distribution/support bars, top/bottom layers, edge bars |
| Retaining wall | Vertical/horizontal bars per face, stem/base, starter bars |
| Stair | Inclined main bars, distribution, landing and anchorage |

BarMark fields: stable mark, element, grade, diameter, shape reference, segment dimensions, bend radius, hook details, cutting length, count, unit mass, total mass, source drawing/BBS revision and validation status. Store centreline cutting length conventions and verified bend allowances. For spacing-based layouts define first/last bar positions and rounding policy; avoid simplistic universal floor/ceiling formulas. Zone boundaries must not double-count stirrups. Lap and development length require approved inputs or verified applicable rules; never assume a universal multiple of diameter.

Mass = count × cutting length (m) × unit mass (kg/m). Unit mass from verified product/standard table or explicitly identified theoretical density calculation. Keep installed steel, lap steel and procurement waste distinct. Example test: 10 bars × 2 m × 0.888 kg/m = 17.76 kg. This tests arithmetic only.

### 11.1 Standards governance

Candidate references: IS 456, IS 1786, IS 2502, SP 34, IS 13920 (where applicable), IS 1200 series, IS 1904, IS 6403, IS 383, IS 10262, IS 1077, IS 2185 series and IS 2250. Verify current editions, amendments, status and applicability using authorised sources. Do not redistribute copyrighted standards text without permission. Rule packs store reference, edition, clause, interpretation, author/reviewer, test fixtures and verification status. Unverified rules must remain draft and cannot be represented as code-compliant. A qualified engineer/quantity surveyor must review production rules. ESTI does not certify structural adequacy.

## 12. Dependency graph and formula runtime

Use a directed acyclic evaluation graph of typed parameter, geometry, activity, rule and cost nodes. Domain relationships may be bidirectional for navigation, but evaluation edges must be acyclic. Build reverse adjacency for invalidation. On edit, validate inputs, mark downstream nodes dirty, evaluate in topological order and atomically publish results for the current input revision. Discard stale background results. Cache by input hash, formula/rule version and dependencies. Missing inputs propagate an explicit incomplete state, not zero.

Formula DSL supports numeric literals, typed references, arithmetic, comparisons, conditional expressions, bounded aggregation and allowlisted functions. Validate dimensional consistency (length × length = area). Reject arbitrary scripts, file/network access, recursion and unbounded expressions. Limit graph size and evaluation cost. Report cycle path and affected nodes. Graph editor is optional; predefined assemblies work without manual graph authoring.

## 13. Rate schedules and cost engine

RateSchedule identifies department, region, edition, effective date, currency, source and import hash. RateItem stores original code, description, UOM, rate, inclusion/exclusion metadata and source row. Support PWD/CPWD/custom schedules, material/labour/machinery resources and custom analysis. Preserve original imported records and version edits.

Mapping uses activity type, specification, UOM, region and edition. Exact approved mappings take priority; ambiguous candidates require review. Never silently map unrelated descriptions or incompatible units. Composite rates explicitly identify covered activities; suppress separate billing only when coverage is confirmed, while retaining physical quantities. Missing rates remain unresolved, not zero. Rate analysis supports resource coefficients, labour, equipment, overheads and applicable tax policy without double-counting.

Amount = billable quantity × resolved unit rate, with explicit contractual rounding policy. Aggregate by work item, trade, floor, building and project. Separate taxes, contingencies and overheads; document whether rates include them. Manual lines and overrides retain reason, original value, author and timestamp.

## 14. Persistence and data contracts

Reuse existing database technology if suitable; embedded relational storage is a reasonable offline option, not a mandate to replace existing persistence. Enforce foreign keys, transactional writes, migration versioning and appropriate indexes. Store typed common fields relationally; validated extensible parameter payloads may use JSON where supported. Avoid uncontrolled EAV designs.

| Entity | Key relationships / fields |
|---|---|
| Project, Building, Level, Space | Parent IDs, datum and metadata |
| CataloguePack, ElementDefinition | Version, schema, source |
| Specification, SpecificationAssignment | Version, scope, effective values |
| AssemblyDefinition, AssemblyComponent | Version, formula, condition, ownership |
| ElementType, ElementInstance | Definition version, building/level, parameters, enabled state |
| Measurement, Surface | Element, source, geometry, units |
| OpeningType, OpeningInstance | Type, host wall, placement |
| ReinforcementSet, BarMark | Element, mode, approved source |
| RulePack, MeasurementRule | Version, reference, verification |
| DependencyEdge | Source, target, edge type |
| QuantityResult | Stable activity key, gross/net, class, provenance, input revision |
| RateSchedule, RateItem, RateMapping | Versioned source and mapping |
| EstimateRevision, EstimateItem | State, frozen inputs and outputs |
| AuditRecord | Actor, timestamp, action, before/after references |

Use unique constraints on stable generated activity keys per revision, indexes on project/level/element references, host openings and rate codes. Use decimal serialization without locale-dependent parsing. Persist source data as authoritative; derived caches may be rebuilt. Approved snapshots are immutable and retain sufficient rule/formula data to reproduce or explain results even after catalogue updates.

### 14.1 Application interfaces (conceptual C#)

```csharp
public interface IAssemblyExpander {
    IReadOnlyList<ActivityDefinition> Expand(ElementSnapshot element, EffectiveSpec spec);
}
public interface IQuantityEvaluator {
    QuantityEvaluation Evaluate(ActivityDefinition activity, EvaluationContext context);
}
public interface IRateResolver {
    RateResolution Resolve(ActivityDefinition activity, QuantityEvaluation quantity, RateContext context);
}
public interface IEstimateGenerator {
    Task<EstimateResult> GenerateAsync(ProjectSnapshot project, CancellationToken cancellationToken);
}
```

Types are illustrative contracts to adapt to existing code. Results include diagnostics and provenance; no engine may silently return zero on error. Use immutable snapshots for background work. Application commands include CreateProject, SetLevel, EnableFamily, CreateElement, AssignSpecification, UpdateMeasurement, AssignOpening, UpdateRebar, MapRate, GenerateEstimate, ApproveRevision and CreateRevision. Commands validate and transact; queries are read-only. Support undo/redo for draft changes.

## 15. Native desktop UI and UX

Navigation: Project (details, levels, specifications, openings, spaces); Elements (earthworks, RCC, masonry, finishes, openings, fabrication, commercial, optional trades); Estimate (measurements, BBS, rates, BOQ, abstract, reports, revisions). Use existing Carbon shell and tokens; no unrelated rebranding.

Project setup is a resumable wizard, not a mandatory long form. Element selection is a grouped checklist with applicability and completion status. Selecting a family opens a type/instance table. Dynamic columns are generated from parameter schemas, with units in headers, inherited values indicated, required fields and inline validation. Provide compact row density, keyboard navigation, multi-cell paste, fill-down, sorting/filtering, undo, virtualised rows and accessible focus. Paste validates in a transaction and previews errors. Avoid modal dialogs for routine editing.

Dedicated editors: floor schedule; specification inspector; opening schedule with host assignment; reinforcement/BBS grid with schematic preview; room finish schedule; rate mapping review; optional graph editor. Generated BOQ is read-only by default; explicit override command records provenance. Clicking a quantity opens its source measurements, formula, deductions and rule reference. Show unresolved counts and calculation state. Never show stale totals as current. Long operations are cancellable with progress and no artificial splash delay.

## 16. Drawing take-off and imports

Common measurement adapter accepts manual, spreadsheet, DXF and PDF inputs. Preserve source file hash, page/entity reference, layer, scale, units, transform and user confirmation. DXF supports selected lines/polylines and closed area geometry; validate units and closure. PDF requires calibrated scale per relevant viewport/page; scanned drawings need manual verification. No automatic structural interpretation without user confirmation. Changed source files flag linked measurements for review. Re-import updates stable links rather than duplicating elements.

Treat imported files as untrusted: size limits, parser isolation where practical, no macro execution, path traversal protection, bounded decompression and safe temporary files. Spreadsheet exports must mitigate formula injection in untrusted text fields. Preserve original source values and report rejected rows.

## 17. Reports and lifecycle

Generate detailed measurement sheets (gross/deductions/net), BOQ, abstract, floor/trade/element summaries, BBS, material/procurement schedules, openings, finishes, rate analysis, revision comparison and calculation audit. Export existing supported formats; add PDF/CSV/XLSX only with suitable verified dependencies. Include project metadata, units, rate edition, rule version, revision, date and draft/approved status. Draft reports clearly mark incomplete items. Approval requires all mandatory quantities and rates resolved, no blocking diagnostics and explicit review of permitted warnings.

## 18. Reliability, security and performance

Atomic saves, transactional migrations, backup before migration, crash recovery and explicit restore. Preserve old project formats through tested migration or legacy mode; never overwrite original files during conversion. Prevent conflicting writes with appropriate file/database locking. Keep logs local, bounded and redacted. No credentials in source. Scan dependencies and licences, produce SBOM, retain Apache notices. No arbitrary formula execution.

Benchmark on documented reference hardware and datasets (e.g. 100, 1,000 and 10,000 elements; representative opening and BBS counts). Measure startup, edit-to-result latency, full generation, memory and UI responsiveness. Proposed targets: routine UI response under 100 ms, no UI-thread heavy calculations, incremental edits under 250 ms for typical projects where feasible. Treat these as provisional until baseline profiling. Use cancellation, bounded concurrency, virtualisation, indexed queries and incremental evaluation. Verify prolonged editing does not leak memory. Accuracy takes precedence over speed.

## 19. Implementation phases and exit gates

| Phase | Deliverable | Exit gate |
|---|---|---|
| 0 | Repository audit, baseline, ADRs, migration plan | Existing build/test state recorded |
| 1 | Project/level model and persistence | Level changes propagate; legacy data preserved |
| 2 | Catalogue/specification schemas and checklist | Versioned packs load; inheritance tested |
| 3 | Assembly/graph/quantity vertical slice | Footing and wall generate traceable activities |
| 4 | Structural catalogue and BBS | Approved input modes, geometry and steel tests |
| 5 | Openings, surfaces, masonry and finishes | Host deductions and face finishes correct |
| 6 | Fabrication, stairs, glazing, ACP | Typed measurement and assembly tests |
| 7 | Rate mapping, cost, revisions, reports | Composite rates and snapshots verified |
| 8 | Drawing/import adapters | Scale, provenance and duplicate prevention tested |
| 9 | Migration, UI polish, hardening and packaging | Clean build, regression, recovery and release checks |

Each phase must include tests, documentation, migration impact and measured results. Do not implement all catalogues before proving the footing/wall vertical slice. Optional MEP and external works may follow the core release; do not advertise incomplete modules.

## 20. Verification matrix

| Test | Expected result |
|---|---|
| Change upper FFL | Only dependent heights/quantities update |
| Add/remove opening | Host geometric deductions update; each billing rule independent |
| Recalculate twice | Same stable activity keys, no duplicates |
| Disable/re-enable family | Reversible exclusion, source data preserved |
| Missing required dimension | Incomplete diagnostic, no fabricated zero |
| Opening larger than wall | Blocking geometry error |
| Overlapping footing pits | Union/ownership or explicit adjustment; no duplicate excavation |
| Beam/slab intersection | Consistent ownership, no double deduction |
| Rebar zone boundary | No duplicate stirrups |
| BBS arithmetic fixture | 17.76 kg for supplied example |
| Wall fixture | 3.0153 m³ geometric masonry |
| Tile fixture | 24 m², 600×600 mm, 5% allowance → 70 tiles before carton rounding |
| Circular formula | Reject with dependency path |
| Invalid dimensional formula | Reject incompatible units |
| Composite rate | Covered activity not billed twice |
| Missing/ambiguous rate | Explicit unresolved state |
| Approve and change catalogue | Approved snapshot unchanged |
| Concurrent edit during calculation | Stale result discarded |
| Interrupted save/migration | Original recoverable |
| Legacy project import | Totals preserved or differences explicitly reported |
| Malformed import | Safe rejection without data loss |
| Large grid and repeated edits | Responsive UI and bounded memory |

Add unit, property-based where useful, integration, UI, migration, security and performance tests. Independently prepared reference estimates must be reviewed by a domain professional. Verify actual IS/SOR rule fixtures before claiming compliance.

## 21. Repository and documentation

Adapt to actual framework conventions. Suggested logical layout:

```text
src/
  Esti.Desktop/
  Esti.Application/
  Esti.Domain/
    Project/ Elements/ Specifications/ Assemblies/
    Measurements/ Graph/ Quantities/ Reinforcement/ Rates/ Estimates/
  Esti.Infrastructure/
  Esti.UI/
catalogues/
  elements/ assemblies/ specifications/ materials/ openings/ rules/
tests/
  unit/ integration/ regression/ performance/ fixtures/
docs/
  architecture/ decisions/ developer/ user/ release/
packaging/
scripts/
samples/
.github/
```

Keep generated artifacts out of Git. Avoid empty projects and redundant documentation. Maintain README, LICENSE, applicable NOTICE and third-party notices, SECURITY, CONTRIBUTING, changelog, user manual, offline help, wiki and catalogue authoring guide. Update AGENTS.md/CLAUDE.md to reference this architecture and actual build/test commands. Preserve native installer/uninstaller, publisher branding and licence information viewer; no activation system.

## 22. Definition of done

A user can configure a building, select applicable families, choose specifications, enter measurements and approved reinforcement, link openings and finishes, generate quantities, resolve rates, review and approve a reproducible estimate. Source edits propagate without duplicate quantities. Every generated line is traceable. Manual estimating remains available. Existing projects remain accessible. Builds, tests, migration, recovery and packaging are verified. Unverified standards, unavailable signing credentials, unsupported environments and deferred modules are explicitly disclosed.

## 23. Final agent directive

Begin with repository discovery and architecture reconciliation. Implement the smallest complete vertical slice, validate it against independent fixtures, then extend the catalogue. Do not substitute a UI mock-up or an audit report for working code. Do not invent engineering defaults, SOR codes, standards clauses or test results. Deliver implementation, evidence and updated documentation in reviewable increments.
