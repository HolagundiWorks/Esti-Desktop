# ESTI — Master Developer Guidelines

Reconstructed baseline from the 1 December 2026 v1.2 native-stack, branding and spreadsheet decisions. This is a consolidated greenfield specification, not a verbatim copy of the original files. Proposed implementation details and acceptance targets require validation.

## 1. Product charter
ESTI is a standalone Windows-native, offline-first construction estimation and quantity takeoff application for architects, engineers, quantity surveyors and contractors. Preserve Excel muscle memory, Indian SOR workflows and traceable drawing-linked quantities. No mandatory account, cloud, subscription, React, WebView or Python runtime. ESTI-owned code is Apache-2.0; commercial use is allowed. AORMS integration is optional through documented interfaces.

## 2. Approved stack
| Concern | Baseline |
|---|---|
| Runtime | C# / .NET 10 LTS |
| Desktop | WPF/XAML, MVVM, CommunityToolkit.Mvvm |
| Services | Microsoft.Extensions DI and logging |
| UI | Esti.UI.Carbon, IBM Plex, custom virtualized WPF grid |
| Rendering | SkiaSharp |
| DXF | ACadSharp candidate; netDxf fallback |
| PDF | PDFium rendering, PdfPig extraction |
| Geometry | NetTopologySuite |
| Formula | Restricted parser; NCalc candidate |
| Relations | Native node canvas and dependency engine |
| Persistence | SQLite, Dapper |
| Export | ClosedXML, SkiaSharp PDF |
| Verification | xUnit, BenchmarkDotNet, Windows UI Automation |
| Installer | NSIS |
| Optional | Python automation outside authoritative runtime |

Verify exact dependency versions, transitive/native licences, maintenance and performance before locking packages. Exclude PDFsharp/MigraDoc and Inno Setup per previous baseline. Do not treat imported SOR or drawings as Apache-licensed content.

## 3. Repository and architecture
Use a modular monolith with one-way dependencies: Desktop -> Application -> Domain/engine contracts; Infrastructure implements ports. Domain and calculation engines never reference WPF or SQLite. Composition root wires services. Keep UI state separate from persistent data. Use cancellation and background processing for imports and large recalculations; marshal UI changes to dispatcher.

```text
src/
  Esti.Desktop/
  Esti.UI.Carbon/
  Esti.UI.Spreadsheet/
  Esti.Application/
  Esti.Domain/
  Esti.Engine.Units/
  Esti.Engine.Formulas/
  Esti.Engine.Estimation/
  Esti.Engine.Relations/
  Esti.Engine.Geometry/
  Esti.Engine.Takeoff/
  Esti.Engine.RateAnalysis/
  Esti.Infrastructure/
  Esti.Interop.Dxf/
  Esti.Interop.Pdf/
  Esti.Reporting/
tests/ benchmarks/ assets/ samples/ installer/ docs/
LICENSE NOTICE THIRD-PARTY-NOTICES.md README.md
```

## 4. Branding and UX
Uppercase ESTI, independent striped wordmark; no IBM affiliation. Carbon-inspired native implementation, IBM Plex Sans and Mono, blue #0F62FE, black #161616, canvas #F4F4F4, white #FFFFFF. Use semantic theme tokens, 4-unit spacing grid in WPF device-independent units, square corners, compact density, Carbon icons, light/dark/system themes, accessible focus and contrast. Provide menu, project tree, document tabs, formula bar, spreadsheet, optional properties panel, status bar. Avoid web-style cards and excessive motion. Support DPI scaling, keyboard navigation, screen reader labels and high contrast. Preserve user layouts locally.

## 5. Project data and storage
Use versioned SQLite-backed .esti workbook initially. Store project number/name/location, client, architect/preparer and registration details, estimate purpose/date, currency, units, rounding, SOR source and revision. Core entities: Project, Party, Estimate, Revision, SorCatalog, SorItem, RateSnapshot, MeasurementSheet, MeasurementRow, MeasurementTemplate, DrawingSource, TakeoffRecord, RelationNode, RelationEdge, RateAnalysis, RateComponent, AuditEvent. Stable IDs and foreign keys; transactional writes, migrations, backup before upgrade, recovery and integrity checks. Store drawing references and hashes; provide explicit portable project export including authorized source files. Do not assume absolute paths remain valid. Approved revisions snapshot inputs, rates, formulas and outputs. Draft revisions editable; approval creates immutable snapshot; changes create a new draft. No destructive migration without recovery.

## 6. Measurement workflow
Create project -> import/select SOR -> add item -> choose measurement template -> enter/extract measurements -> review deductions -> calculate -> rate analysis -> abstract -> BOQ -> approve -> export.

| Template | Inputs | Quantity |
|---|---|---|
| Count | N | N |
| Running length | N,L | N*L |
| Floor/ceiling | N,L,W | N*L*W |
| Wall area | N,L,H | N*L*H |
| Volume | N,L,B,D | N*L*B*D |
| Reinforcement | N, diameter, length | N*L*unit mass |
| Weight | N, weight | N*weight |
| Lump sum | amount | direct amount (separate pricing semantics) |

UOM plus measurement type selects columns, not UOM alone. Allow user-defined templates with typed dimensions. Use explicit addition/deduction rows and net totals. Support manual override with reason and provenance. Spreadsheet: cell navigation, range selection, Excel TSV paste, fill down, formula bar, row insertion/deletion, undo/redo, validation, subtotal, frozen headers, keyboard shortcuts, virtualization. No silent conversion of blank to zero. Errors visibly block approval. Use decimal for monetary values; geometry may use double with explicit tolerances and conversion boundaries. Keep unrounded calculation values and apply documented rounding at specified stages. Support metric and imperial input; store canonical units and retain original input units. Rate unit must match quantity unit or use validated conversion.

## 7. Calculation and relationships
C# is authoritative. Restricted expression grammar, typed quantities, deterministic evaluation, no arbitrary code execution or external network/file access. Validate units and detect divide-by-zero, missing references and cycles. Dependency DAG with incremental recomputation, stable IDs, versioned formulas and reusable templates. Visual node canvas optional; conventional spreadsheet works independently. Example wall L=10m H=3m T=.23m -> masonry 6.9m3; two-face plaster 60m2 -> paint 60m2 before deductions. Openings and face-specific rules must be explicit; do not assume identical deductions for every trade. Store links to source rows and expose formula explanations. Support transaction-level undo and prevent partially updated totals.

## 8. Drawing takeoff
Native SkiaSharp viewport. DXF: layers, pan/zoom, entity selection, snapping, line/polyline lengths, closed areas, block counting, units, transforms and nested blocks. Handle unsupported entities explicitly. PDF: page navigation, vector extraction where possible, raster/manual measurement, per-page calibration, scale verification, length/area/count overlays. Never infer scale silently. Original files read-only. Store source ID/hash, entity handle or page, geometry, units, scale, method, measured quantity and estimate row ID. Source changes mark records stale; require review/remapping, not silent replacement. Keep geometry overlays separately. Sandbox or isolate risky native parsing where feasible; validate size and malformed inputs. Test known geometry and calibrated PDFs.

## 9. SOR and rate analysis
Support PWD, CPWD and other departmental catalogues via import adapters. Record item code, full description/specification, UOM, rate, department, region, year, amendments, source and data rights. Import preview, mapping, validation and duplicate detection. Preserve original source text. Rate snapshots protect historical estimates. Custom rate analysis supports material, labour, machinery, transportation, wastage, overhead, profit and tax with configurable bases and order. No universal hardcoded tax or deduction percentages. Follow project-specific measurement rules and relevant specification editions.

## 10. Reporting
Live abstract and BOQ aggregate by item, section and rate snapshot. Amount = net quantity * applicable unit rate, with explicit rounding rules. Export Excel, PDF and structured JSON/CSV. Include project, client, preparer, revision, SOR source, quantities, units, rates, amounts, notes and totals. Excel export should preserve usable formulas where supported and identify snapshot values otherwise. PDF pagination, repeated headers and print preview. Export must reconcile to authoritative totals. Approved reports remain reproducible.

## 11. Performance and quality gates
Proposed benchmark workloads: 10,000 measurement rows, 100,000 DXF entities, 1,000 relation nodes; measure cold start, memory, viewport frame time, paste and incremental recalculation on documented reference hardware before setting release thresholds. Use virtualization, batched transactions, spatial indexes, caching and cancellation. Avoid full workbook recalculation for isolated edits. Unit tests for conversions, dimensional formulas, deductions, rounding, DAG cycles, rate snapshots; integration tests for migrations, recovery, import/export and revision immutability; UI automation for keyboard workflows and accessibility. Golden fixtures with independently checked quantities. CI builds, tests, dependency scan and reproducible packaging. Never claim benchmarks passed without running them.

## 12. Licensing and distribution
Apache License 2.0 for ESTI-owned source. Maintain LICENSE, NOTICE, third-party notices, dependency inventory and SBOM; preserve upstream notices and satisfy native binary redistribution terms. Verify exact versions before shipping. IBM Plex and icons retain their upstream licences. SOR, specifications, user drawings, imported content and brand assets have separate rights; do not relicense third-party data. NSIS installer with clean uninstall, user data preservation, versioned upgrades and optional code signing. No mandatory telemetry or activation; explicit consent for any optional data collection or AI training. Keep core complete and free for commercial use.

## 13. Implementation phases
1. Foundation: solution, contracts, CI, design tokens, shell, SQLite migrations and project CRUD.
2. Estimation MVP: SOR import, measurement templates, virtualized grid, formula/unit engines, deductions, rate snapshots, abstract and Excel/PDF export.
3. Drawing takeoff: DXF and PDF viewers, calibration, geometry tools, provenance and stale-source detection.
4. Relationships: DAG, typed ports, templates, native editor and incremental recalculation.
5. Professional release: rate analysis, approved revisions, recovery, accessibility, benchmark tuning, installer and compliance review.

Each phase requires working build, tests, documentation and acceptance review before proceeding. Maintain architecture decisions, schema documentation, component catalogue, licence inventory and developer onboarding. Do not introduce new frameworks without an architecture decision record.

## 14. Definition of done
A user can create an offline project, import a lawful SOR, measure items with correct dynamic columns, calculate and audit quantities, link drawing takeoffs and dependent items, review rates, approve a revision and export matching reports. No silent errors, mandatory cloud or data loss. All release dependencies reviewed and tests executed. This document is a reconstructed specification; no repository inspection, implementation, licence audit or performance testing was performed in preparing it.
