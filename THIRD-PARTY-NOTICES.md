# Third-party notices

The Noto Sans font files in `src/Esti.UI.Carbon/Fonts` are cut by `scripts/Build-NotoFonts.py` from the variable font of [Noto Sans](https://github.com/notofonts/latin-greek-cyrillic) 2.015. Copyright 2022 The Noto Project Authors. The SIL Open Font License 1.1 is included in [OFL.txt](src/Esti.UI.Carbon/Fonts/OFL.txt).

The WinUI icons and pictograms are IBM Carbon Design System artwork from the npm packages `@carbon/icons` 11.94.0 and `@carbon/pictograms` 12.90.0, licensed under Apache-2.0. `scripts/Import-CarbonIcons.ps1` converts the ones ARTO uses into native WinUI path data. Copyright IBM Corp. The [Carbon licence](docs/release/licenses/Carbon-icons-Apache-2.0.txt) is included with ARTO.

Direct NuGet dependencies are declared in `Directory.Packages.props`. Resolved direct and transitive dependencies are recorded in each project's `packages.lock.json`.

| Direct dependencies | Declared licence |
| --- | --- |
| CommunityToolkit.Mvvm, Microsoft.Data.Sqlite, Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.Logging.Debug | MIT |
| Dapper | Apache-2.0 |
| ClosedXML, PDFtoImage, SkiaSharp | MIT |
| LiveChartsCore.SkiaSharpView, SkiaSharp.HarfBuzz | MIT. See the [LiveCharts2 licence](docs/release/licenses/LiveCharts2-MIT.txt). The installer collects native dependency notices from the resolved packages. |
| PdfPig | Apache-2.0 |
| Microsoft.WindowsAppSDK | Microsoft Windows App SDK license terms, included in the NuGet package |
| Microsoft.NET.Test.Sdk | MIT |
| xunit, xunit.runner.visualstudio | Apache-2.0 |

Resolved transitive and native components, with the licence each NuGet package declares (checked 2026-12-20 against the locked graph):

| Component | Declared licence |
| --- | --- |
| SQLitePCLRaw (bundle, core, provider, native e_sqlite3 library) | Apache-2.0. The SQLite engine it wraps is public domain. |
| PDFium native libraries from `bblanchon.PDFium.*` (used by PDFtoImage) | Apache-2.0 package licence. The bundled upstream PDFium licence files ship with the package. |
| HarfBuzzSharp and HarfBuzzSharp.NativeAssets.Win32 | MIT |
| SixLabors.Fonts 1.0.0 (used by ClosedXML) | Apache-2.0 |
| Microsoft Windows App SDK component packages, Microsoft.Web.WebView2, Microsoft.Windows.AI.MachineLearning, Windows SDK build tools | Microsoft licence terms bundled in each package. The installer copies each package licence file into `licenses/`. |
| All other resolved packages (Microsoft.Extensions.*, System.*, ClosedXML helpers) | MIT |

The installer build generates an SBOM from the locked dependency graph. Complete transitive and native redistribution review remains a public release gate.
