# Engineering architecture

ARTO uses a modular monolith on C#/.NET 10. The WPF release baseline and the native WinUI 3 preview have separate desktop entry points and share application, domain, and infrastructure projects. The WPF host configures dependency injection and logging and uses CommunityToolkit.Mvvm. SQLite and Dapper implement workbook access. Domain models and engines remain independent of UI frameworks and SQL.

| Module | Present responsibility |
| --- | --- |
| [Esti.Domain](../src/Esti.Domain) | Project and estimate records, validation and calculation engines |
| [Esti.Application](../src/Esti.Application) | Workbook, project history and resource-library contracts |
| [Esti.Infrastructure](../src/Esti.Infrastructure) | SQLite persistence, compatibility checks, migration and snapshots |
| [Esti.UI.Carbon](../src/Esti.UI.Carbon) | WPF resources, style primitives and licensed fonts |
| [Esti.Desktop](../src/Esti.Desktop) | WPF release shell and composition root |
| [Esti.WinUI](../src/Esti.WinUI) | Preview shell, native controls and WinUI composition root |
| [Esti.Infrastructure.Tests](../tests/Esti.Infrastructure.Tests) | Workbook integration tests |

Desktop invokes application contracts. Infrastructure implements those contracts and is wired by the composition root. Platform-independent engines handle units, expressions, estimation, rates, geometry and relations as those slices arrive. Native import/viewer adapters keep parser-specific representations out of stored domain data. Reporting formats consume a common immutable export snapshot. Add projects as real implementation boundaries emerge.

## Editions and the office network

One WinUI executable runs as ARTO or COBIT, chosen by a mode file beside it or a command-line switch. Both work on company folders and hold the administration pages and the drawing takeoff window ([ADR 0048](decisions/0048-one-arto-app.md)). Either can serve its company over TLS while it is open ([ADR 0040](decisions/0040-connector-app-and-storage-modes.md)): `OfficeServer` and `OfficeClient` in Infrastructure exchange whole project files, so a client edits a local copy with the same workbook code and no screen talks to the network directly. No third-party server or HTTP framework is used. The ARTO phone app uses the same server for site records ([ADR 0045](decisions/0045-site-records-from-arto.md)): `SiteRecords` keeps them in `site.sqlite` in the company folder, apart from the project files.

## Commands and state

Application use cases own validation of identifiers, revision state and ownership. A successful mutating command commits together with the affected persisted results or marks them dirty and blocks final issue until recalculated. Return diagnostics and a change set. Undo and redo operate on logical commands for draft changes. A bulk paste or import is a single operation. Approved snapshots remain immutable. Use generation tokens to detect a stale background result. Do long imports and calculations off the dispatcher with cancellation and marshal UI updates back to it.

Suggested commands follow workflow terminology, including CreateProject, OpenProject, AddEstimate, AddItemFromResource, PasteMeasurements, ImportSor, ApplyResourceUpdate, CommitTakeoff, EditGraph, SetRate, Recalculate, ApproveRevision and ExportReport. Keep interfaces small and expose units, status, provenance and structured diagnostics where callers need them.

## Storage, faults and privacy

The project is an independent SQLite workbook. Local preferences and recent projects use a separate per-user SQLite database as described in [ADR 0002](decisions/0002-local-project-history.md). Workbook access follows [ADR 0003](decisions/0003-workbook-access.md). Reusable work definitions follow [ADR 0004](decisions/0004-resource-library.md). For attachment defaults, see [the decision register](decisions/README.md). The current [workbook format](workbook-format.md) describes the schema and migration behavior implemented today.

Handle database lock, disk-full, corruption, invalid file, interrupted import and cancellation cases with actionable outcomes. Use parameterized SQL, indexed foreign keys, storage limits and explicit ownership checks. Treat documents and packages as untrusted inputs. Bound parsing, reject unsafe archive paths and avoid executing macros and imported expressions in unrestricted runtimes. Advertise the actual data protection behavior. Keep default logs free of client, drawing and estimate data. Optional external services or telemetry require explicit consent.

## Dependency lifecycle

The combined Phase 3–4 milestone uses ClosedXML for Excel, SkiaSharp for the DXF viewport and PDF issues, PDFtoImage with PDFium for rendering, and PdfPig for supported PDF vector paths. The DXF adapter is a bounded in-repository ASCII parser. The selected versions and release review status are recorded in the [dependency notices](../THIRD-PARTY-NOTICES.md) and [ADR 0006](decisions/0006-pricing-issues-and-drawings.md).

[Central versions](../Directory.Packages.props) and project lockfiles govern NuGet packages. The [Windows installer](../packaging/Build-Installer.ps1) uses NSIS. Confirm maintenance, platform support, redistribution terms, and performance before adopting dependencies. Verify candidates with synthetic fixtures and record the decision.
