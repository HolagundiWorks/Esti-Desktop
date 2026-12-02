# Third-party notices

The IBM Plex Sans and IBM Plex Mono font files in `src/Esti.UI.Carbon/Fonts` are from [IBM Plex](https://github.com/IBM/plex/tree/ba3013d72a8419a22c758cc51c44e04ac7ea565b). Copyright © 2017 IBM Corp. with Reserved Font Name “Plex”. The SIL Open Font License 1.1 is included in [OFL.txt](src/Esti.UI.Carbon/Fonts/OFL.txt).

Direct NuGet dependencies are declared in `Directory.Packages.props`. Resolved direct and transitive dependencies are recorded in each project's `packages.lock.json`.

| Direct dependencies | Declared licence |
| --- | --- |
| CommunityToolkit.Mvvm, Microsoft.Data.Sqlite, Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.Logging.Debug | MIT |
| Dapper | Apache-2.0 |
| ClosedXML, PDFtoImage, SkiaSharp | MIT |
| PdfPig | Apache-2.0 |
| Microsoft.WindowsAppSDK | Microsoft Windows App SDK license terms, included in the NuGet package |
| Microsoft.NET.Test.Sdk | MIT |
| xunit, xunit.runner.visualstudio | Apache-2.0 |

The installer build generates an SBOM from the locked dependency graph. Complete transitive and native redistribution review remains a public release gate.
