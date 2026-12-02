# ESTI

The supplied catalogue files stay local. For full catalogue tests and Windows packaging, place `Machinery.csv`, `Materials.csv`, `Wages.csv`, `Works1.csv`, and `Works2.csv` in `Esti_SOR_CSV`. Run `./prototype/Build-RateCard.ps1` to prepare the browser mockup from those files. A checkout without the catalogue can use `dotnet test -c Release --filter "Data!=LocalCatalogue"`.

ESTI is a Windows-native, offline-first application for construction estimation and quantity takeoff. Phase 1 provides offline project and estimate management, backup and restore, and a versioned resource library with SOR CSV import and portable priced snapshots. See the [SOR walkthrough](docs/sor-csv.md).

## Documentation

The desktop header, executable icon and window icons use the supplied [ESTi brand kit](ESTi-brand-kit/README.md). The [desktop UX guide](docs/desktop-ux.md) identifies the assets used on each surface.

- [Documentation index](docs/README.md) for product behavior and technical references.
- [Development roadmap](docs/roadmap.md) for the next milestone and acceptance criteria.
- [Agent rules](AGENTS.md) and [development practices](docs/development-practices.md) for contributors.
- [User guide](docs/user-guide.md) for the current app.

Estimates also support decimal pricing, rate analysis, approved revisions, priced and unpriced exports, and embedded DXF/PDF takeoff. See the [user guide](docs/user-guide.md).

## Build and run

The combined Phase 5–7 milestone adds assemblies, revision and tender review, verified exchange packages and a self-contained Windows x64 installer. See the [release evidence](docs/quality-release.md) and [installer scripts](installer).

Use Windows and the .NET 10 SDK version in `global.json`. The initial package restore requires NuGet access.

```powershell
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
dotnet run --project src/Esti.Desktop -c Release --no-build
```

Choose **New project**, enter a name and any optional details, and save to a new `.esti` file. Choose **Open project** to reopen the workbook. Ctrl+N, Ctrl+O and Ctrl+S map to those actions.

After saving a project, use the **Estimates** tab to create and edit its estimates. Under **File**, **Create backup** saves a snapshot of the data already committed to disk. **Restore backup** creates a separate `.esti` file that you can open from the same menu.

## Code layout

- `Esti.Desktop` is the WPF shell and dependency injection composition root.
- `Esti.UI.Carbon` provides shared WPF colors, spacing conventions and typography.
- `Esti.Application` defines the workbook persistence contract.
- `Esti.Domain` defines project data and validation.
- `Esti.Infrastructure` implements the workbook contract with SQLite and Dapper.

See [Architecture](docs/architecture.md) for component boundaries and [Workbook format](docs/workbook-format.md) for schema and recovery details.

ESTI source is Apache-2.0. See [third-party notices](THIRD-PARTY-NOTICES.md) for separately licensed dependencies and assets.
