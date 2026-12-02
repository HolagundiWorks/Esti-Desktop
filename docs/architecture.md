# Engineering architecture

ESTI uses a modular monolith on C#/.NET 10 and native WPF/XAML. Dependency injection and logging are configured at the desktop entry point. CommunityToolkit.Mvvm supplies observable properties and commands. SQLite and Dapper implement workbook access. Domain models and engines remain independent of platform presentation and SQL.

| Module | Present responsibility |
| --- | --- |
| [Esti.Domain](../src/Esti.Domain) | Project and estimate records and validation |
| [Esti.Application](../src/Esti.Application) | Project workbook port |
| [Esti.Infrastructure](../src/Esti.Infrastructure) | SQLite persistence, compatibility checks, migration and snapshots |
| [Esti.UI.Carbon](../src/Esti.UI.Carbon) | WPF resources, style primitives and licensed fonts |
| [Esti.Desktop](../src/Esti.Desktop) | Composition root, windows, dialogs and commands |
| [Esti.Infrastructure.Tests](../tests/Esti.Infrastructure.Tests) | Workbook integration tests |

Desktop invokes application contracts. Infrastructure implements those contracts and is wired by the composition root. Platform-independent engines handle units, expressions, estimation, rates, geometry and relations as those slices arrive. Native import/viewer adapters keep parser-specific representations out of stored domain data. Reporting formats consume a common immutable export snapshot. Add projects as real implementation boundaries emerge.

## Commands and state

Application use cases own validation of identifiers, revision state and ownership. A successful mutating command commits together with the affected persisted results or marks them dirty and blocks final issue until recalculated. Return diagnostics and a change set. Undo and redo operate on logical commands for draft changes. A bulk paste or import is a single operation. Approved snapshots remain immutable. Use generation tokens to detect a stale background result. Do long imports and calculations off the dispatcher with cancellation and marshal UI updates back to it.

Suggested commands follow workflow terminology, including CreateProject, OpenProject, AddEstimate, AddItemFromResource, PasteMeasurements, ImportSor, ApplyResourceUpdate, CommitTakeoff, EditGraph, SetRate, Recalculate, ApproveRevision and ExportReport. Keep interfaces small and expose units, status, provenance and structured diagnostics where callers need them.

## Storage, faults and privacy

The project is an independent SQLite workbook. Local preferences and recent projects use a separate per-user SQLite database as described in [ADR 0002](decisions/0002-local-project-history.md). Workbook access follows [ADR 0003](decisions/0003-workbook-access.md). Reusable work definitions follow [ADR 0004](decisions/0004-resource-library.md). For attachment defaults, see [the decision register](decisions/README.md). The current [workbook format](workbook-format.md) describes the schema and migration behavior implemented today.

Handle database lock, disk-full, corruption, invalid file, interrupted import and cancellation cases with actionable outcomes. Use parameterized SQL, indexed foreign keys, storage limits and explicit ownership checks. Treat documents and packages as untrusted inputs. Bound parsing, reject unsafe archive paths and avoid executing macros and imported expressions in unrestricted runtimes. Advertise the actual data protection behavior. Keep default logs free of client, drawing and estimate data. Optional external services or telemetry require explicit consent.

## Dependency lifecycle

The combined Phase 3–4 milestone uses ClosedXML for Excel, SkiaSharp for the DXF viewport and PDF issues, PDFtoImage with PDFium for rendering, and PdfPig for supported PDF vector paths. The DXF adapter is a bounded in-repository ASCII parser. The selected versions and release review status are recorded in the [dependency notices](../THIRD-PARTY-NOTICES.md) and [ADR 0006](decisions/0006-pricing-issues-and-drawings.md).

[Central versions](../Directory.Packages.props) and project lockfiles govern existing NuGet packages. A broader DXF adapter, NetTopologySuite, BenchmarkDotNet and NSIS remain roadmap candidates or targets. Confirm version, maintenance, transitive/native redistribution, architecture and performance for the relevant slice. Verify the candidate with synthetic fixtures before adoption and document the result. Python can support optional development automation outside the application runtime.
