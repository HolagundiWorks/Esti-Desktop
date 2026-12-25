# ARTO

The repository includes the five `2026-Q1` RateCard CSVs in `Esti_SOR_CSV` for local catalogue tests. Release review artifacts omit those files while redistribution is reviewed. Run `./prototype/Build-RateCard.ps1` to prepare the browser mockup from the local sources. A checkout without the catalogue can use `dotnet test -c Release --filter "Data!=LocalCatalogue"`.

ARTO is a Windows-native, offline-first application for construction estimation and quantity takeoff. The WPF release baseline supports workbook management, resource libraries, measurements, pricing, approved estimates, drawing takeoff, assemblies and tender review. The WinUI 3 preview provides the new desktop shell and the workflows listed in the [migration roadmap](docs/roadmap.md#winui-3-migration).

The WinUI application ships in two editions: **ARTO** for the engineer's office and **COBIT** for the contractor. Both manage their company and can share its projects on the office network. ARTO also measures DXF drawings. No online account or cloud service is involved.

## Documentation

ARTO was called ESTI, and COBIT was called ESTI-Builder, until December 2026. Project names, file types and data folders keep the earlier names; see the [rebrand handover](docs/rebrand-arto-cobit.md).

The WPF header, WinUI sidebar, and executable icons use the ARTO and COBIT marks in the [brand kit](assets/brand/README.md). The [desktop UX guide](docs/desktop-ux.md) identifies the assets used on each surface.

- [Documentation index](docs/README.md) for product behavior and technical references.
- [Development roadmap](docs/roadmap.md) for the next milestone and acceptance criteria.
- [Agent rules](AGENTS.md) and [development practices](docs/development-practices.md) for contributors.
- [User guide](docs/user/manual.md) for the current app and [COBIT guide](docs/user/builder.md).
- [Quick start](docs/user/quick-start.md), [installation](docs/user/installation.md), and [support](SUPPORT.md).
- [Product readiness checklist](docs/release/product-readiness-checklist.md), [licence and compliance](docs/LICENSING_ARCHITECTURE.md), and [release engineering](docs/release/build-and-release.md).

## Build and run

Use Windows and the .NET 10 SDK version in `global.json`. The initial package restore requires NuGet access.

```powershell
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
```

Run the WinUI preview with `dotnet run --project src/Esti.WinUI -c Release --no-build`. Run the WPF baseline with `dotnet run --project src/Esti.Desktop -c Release --no-build`. See [Verification and release](docs/quality-release.md) for installers, portable builds and smoke checks.

## Code layout

- `Esti.Desktop` is the WPF shell and dependency injection composition root.
- `Esti.WinUI` is the native WinUI 3 preview shell and its composition root, built as ARTO or COBIT.
- `Esti.UI.Carbon` provides shared WPF colors, spacing conventions and typography.
- `Esti.Application` defines the workbook persistence contract.
- `Esti.Domain` defines project data and validation.
- `Esti.Infrastructure` implements the workbook contract with SQLite and Dapper, and holds company data, backup and the office network.

See [Architecture](docs/architecture.md) for component boundaries and [Workbook format](docs/workbook-format.md) for schema and recovery details.

ARTO source is Apache-2.0. See [third-party notices](THIRD-PARTY-NOTICES.md) for separately licensed dependencies and assets.
