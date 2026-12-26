# Component catalogue

ESTI-authored components are governed by the root [Apache 2.0 licence](../../LICENSE). Source locations below are relative to the repository. External packages keep their original names and terms. See the [technology stack](technology-stack.md) and [third-party notices](../../THIRD-PARTY-NOTICES.md).

| Component and owner | Interface and integration | Dependencies and verification |
| --- | --- | --- |
| Measurements · `src/Esti.Domain` | `MeasurementCalculator` serves estimate rows and formula entry. | .NET and domain models. Measurement template and draft regression tests. |
| Pricing, issues and bills · `src/Esti.Domain` | `EstimatePricing`, `IssueComparison`, agreement and RA-bill types govern calculations used by workbook workflows and reports. | .NET and domain records. Agreement, pricing, release milestone and RA bill tests. |
| Drawing and assembly engines · `src/Esti.Domain` | `DrawingTakeoff` and `AssemblyGraph` evaluate source-linked geometry and dependency graphs. | .NET and domain records. Issue and takeoff tests cover geometry, links and graph validation. |
| Application contracts and SOR parser · `src/Esti.Application` | `IProjectWorkbook`, `IProjectHistory`, `IResourceLibrary` and `SorCsv` connect desktop workflows to storage and imports. | Domain and .NET. Workbook and SOR import tests cover the contracts through real implementations. |
| Storage and recovery · `src/Esti.Infrastructure` | `SqliteProjectWorkbook`, `SqliteProjectHistory`, `SqliteResourceLibrary` and `ProjectRecovery` implement app composition, migrations, resource pinning and snapshots. | Application, Domain, Microsoft.Data.Sqlite and Dapper. Workbook integration, compatibility and recovery tests. |
| Catalogue and office records · `src/Esti.Infrastructure` | `RateCard`, `OfficeDirectory`, `DefaultResources`, `DefinitionExchange` and `ContractorQuoteCsv` feed estimate, profile and agreement screens. | Domain, Application and local files. SOR, agreement, office and exchange scenarios. |
| Reports, packages and DXF adapter · `src/Esti.Infrastructure` | `EstimateExport`, `ProjectReports`, `PortableProject` and `DxfTakeoff` transform committed evidence for document, package and drawing workflows. | Domain, Application, ClosedXML and SkiaSharp as applicable. Export, geometry and package integration tests. |
| Company, sign-in and backup · `src/Esti.Infrastructure` | `CompanyWorkspace`, `CompanyDatabase`, `CompanyAccounts` and `CompanyBackup` hold the company folder, its users and its zip backup. | Microsoft.Data.Sqlite and Dapper. Company, account and backup tests. |
| Office network · `src/Esti.Infrastructure` | `OfficeServer`, `OfficeClient` and `OfficeCertificate` share the projects of one PC with ARTO and COBIT on others. | .NET TCP and TLS. `OfficeNetworkTests` run a server and clients on one PC. |
| Diagnostics · `src/Esti.Infrastructure` | `DiagnosticLog` provides bounded local logs used by the WinUI host. | .NET local file I/O. Diagnostic retention tests. |
| Desktop presentation · `src/Esti.Desktop`, `src/Esti.WinUI`, `src/Esti.UI.Carbon` | WPF and WinUI composition roots consume app contracts. Carbon XAML resources and Noto Sans support the existing design. | Windows, corresponding UI framework and project references. Installer and UI Automation smoke checks. |
| ARTO CAD Kit · `cad-kit/` | Ships as an optional host-specific ZIP. Draft quantities are exchanged as CSV. | Vendor CAD API and companion licence. Follow the [CAD plan](../cad-kit-takeoff-plan.md) for host verification. |
