# Third-party notices

The IBM Plex Sans and IBM Plex Mono font files in `src/Esti.UI.Carbon/Fonts` are from [IBM Plex](https://github.com/IBM/plex/tree/ba3013d72a8419a22c758cc51c44e04ac7ea565b). Copyright © 2017 IBM Corp. with Reserved Font Name “Plex”. The SIL Open Font License 1.1 is included in [OFL.txt](src/Esti.UI.Carbon/Fonts/OFL.txt).

The WinUI action icons are adapted from the IBM [Carbon Design System icon source](https://github.com/carbon-design-system/carbon/tree/f95011da047c37d2a2ca8ab31bda62ab58c78e7b/packages/icons/src/svg), licensed under Apache-2.0. Their SVG paths and shapes were transcribed into native WinUI geometries. The [Apache licence](LICENSE) is included with ESTI.

The WinUI estimate editor includes a snapshot of [AORMS-UI design resources and grid metrics](https://github.com/HolagundiWorks/AORMS-UI/tree/50070d4a636dd791f100b48cc32a44ddb02972bc) under the [MIT licence](src/Esti.WinUI/Design/Aorms/LICENSE).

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
