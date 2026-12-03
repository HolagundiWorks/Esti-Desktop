# ESTI

The repository includes the five `2026-Q1` RateCard CSVs in `Esti_SOR_CSV` for local catalogue tests. Release review artifacts omit those files while redistribution is reviewed. Run `./prototype/Build-RateCard.ps1` to prepare the browser mockup from the local sources. A checkout without the catalogue can use `dotnet test -c Release --filter "Data!=LocalCatalogue"`.

ESTI is a Windows-native, offline-first application for construction estimation and quantity takeoff. The WPF release baseline supports workbook management, resource libraries, measurements, pricing, approved estimates, drawing takeoff, assemblies and tender review. The WinUI 3 preview provides the new desktop shell and the workflows listed in the [migration roadmap](docs/roadmap.md#winui-3-migration).

## Documentation

The WPF header, WinUI sidebar, and executable icons use the supplied [ESTi brand kit](ESTi-brand-kit/README.md). The [desktop UX guide](docs/desktop-ux.md) identifies the assets used on each surface.

- [Documentation index](docs/README.md) for product behavior and technical references.
- [Development roadmap](docs/roadmap.md) for the next milestone and acceptance criteria.
- [Agent rules](AGENTS.md) and [development practices](docs/development-practices.md) for contributors.
- [User guide](docs/user-guide.md) for the current app.
- [Quick start](docs/QUICK_START_GUIDE.md), [installation](docs/INSTALLATION_AND_DISTRIBUTION.md), and [support](docs/SUPPORT_POLICY.md).
- [Product readiness audit](docs/PRODUCT_READINESS_AUDIT.md), [licence and compliance](docs/LICENSING_ARCHITECTURE.md), and [release engineering](docs/RELEASE_ENGINEERING.md).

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
- `Esti.WinUI` is the native WinUI 3 preview shell and its composition root.
- `Esti.UI.Carbon` provides shared WPF colors, spacing conventions and typography.
- `Esti.Application` defines the workbook persistence contract.
- `Esti.Domain` defines project data and validation.
- `Esti.Infrastructure` implements the workbook contract with SQLite and Dapper.

See [Architecture](docs/architecture.md) for component boundaries and [Workbook format](docs/workbook-format.md) for schema and recovery details.

ESTI source is Apache-2.0. See [third-party notices](THIRD-PARTY-NOTICES.md) for separately licensed dependencies and assets.
