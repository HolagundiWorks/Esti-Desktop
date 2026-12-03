# Technology stack

| Layer | Authoritative configuration |
| --- | --- |
| C# and .NET SDK | [global.json](../../global.json), [shared build properties](../../Directory.Build.props) and per-project target frameworks |
| WPF production and WinUI 3 migration | [ADR 0009](../decisions/0009-winui-desktop.md) and the two desktop projects |
| SQLite, Dapper, reporting and document dependencies | [Central package versions](../../Directory.Packages.props), per-project restore locks, and [third-party notices](../../THIRD-PARTY-NOTICES.md) |
| Testing and benchmarks | xUnit in [tests](../../tests), benchmark console in [tools](../../tools) and the [verification matrix](../quality-release.md) |
| Packaging | PowerShell 7.2+, NSIS, Windows x64 self-contained publish and CycloneDX output. See [build and release](../release/build-and-release.md). |
| Workflow mockup | Static HTML, CSS and JavaScript in [prototype](../../prototype). RateCard demo data can be regenerated with PowerShell. |

Normal builds require Windows and access to restored NuGet packages. The packaged application works offline. CAD vendor tooling is required only for rebuilding the optional companion.
