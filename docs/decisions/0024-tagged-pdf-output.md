# ADR 0024 Tagged PDF output

Accepted (2026-12-20): option A. Keep the current SkiaSharp PDF writers and add no dependency. PDF reports carry a title, subject and creator but no structure tree, and the Excel and CSV exports are the accessible formats.

## Context

ESTI writes PDF reports and estimate exports with SkiaSharp (`ReportWriter`, `EstimateExport`). The files have selectable text and now embed a title, subject and creator. They carry no structure tree, no document language and no reading order, so screen readers get no headings or table semantics. The [accessibility audit](../accessibility-audit.md) and the [release sign-off checklist](../testing/RELEASE_SIGNOFF_CHECKLIST.md) keep this open. SkiaSharp 4.150.1 exposes no tag tree or language setting (checked by compiling against `SKDocumentPdfMetadata`).

This is a candidate dependency under D-09. ESTI must stay offline-first, redistributable inside the installer, and free of accounts or cloud calls.

## Options

Licence and capability notes come from vendor pages and search results gathered on 2026-12-20. Confirm exact terms and versions against the package and licence text before adoption.

| Option | Tagging | Licence | Cost to ESTI |
| --- | --- | --- | --- |
| A. Keep SkiaSharp and publish Excel and CSV as the accessible route | None | Already in use | No code. The PDF stays untagged and the accessibility gate stays open for PDF. |
| B. [PDFsharp](https://docs.pdfsharp.net/PDFsharp/Topics/PDF-Features/Accessibility.html), pinned to 6.2.x | `UAManager` and `StructureBuilder` write a structure tree, document language, headings and tables (see Spike result) | MIT in 6.2.0 and 6.2.4 (read from their NuGet metadata). **6.5.0 and later are AGPL-3.0-only or commercial and add an `empira.License` dependency**, so the MIT statement on the project licence page and repository does not hold for current releases. | Rewrite both PDF writers: layout, fonts, tables, pagination. Pure managed code. Pinning to 6.2.x forgoes later fixes. |
| C. [QuestPDF](https://questpdf.com/concepts/accessibility.html) | PDF/UA-1 tagging in the library | Free below a revenue threshold, otherwise paid ([NuGet listing](https://www.nuget.org/packages/questpdf)). Not an open-source licence. | Rewrite both writers in its layout model. A licence condition would travel with every ESTI release. |
| D. [iText Core](https://itextpdf.com/solutions/universal-accessibility-pdfua) | Tagged PDF and PDF/UA | AGPLv3 or a privately priced commercial licence | Rewrite both writers. AGPL obligations or a purchase. |

## Spike result (2026-12-20)

A scratch console project outside the repository (PDFsharp 6.2.4, IBM Plex Sans from `Esti.UI.Carbon/Fonts`) wrote a one-page landscape report with a heading and a table:

- The file contains `/StructTreeRoot`, `/MarkInfo` with `/Marked true`, `/Lang`, `/Title`, and structure elements `Document`, `H1`, `Table`, three `TR`, two `TH` and four `TD`.
- The page rendered with IBM Plex Sans and the rupee symbol (₹) in the heading cells and the data cells. The file was 18 KB.
- Second spike (500 rows, 7 columns, IBM Plex Sans): 9 portrait pages, 216 ms to build and 137 ms to save, 473 KB. Every page repeats the header row inside its own `Table`, `THead` and `TBody` (9 tables, 63 `TH`, 3,500 `TD`, 509 `TR`), and the document keeps `/Lang` and `/Marked true`. Page 2 rendered with the repeated header and the rupee symbol. Text in the spike overlapped because I used fixed column positions, not because of the library, so the port must measure and clip text as the current writers do.
- Overriding `System.Security.Cryptography.Pkcs` to the latest release made `dotnet list package --vulnerable --include-transitive` report no vulnerable packages, so acceptance check 6 passes.
- Not yet checked: a PDF/UA validator (veraPDF needs Java, which is not installed here), a screen-reader read-through, and the bold weight (the spike mapped bold to IBM Plex Sans SemiBold). Each page is a separate table, so a screen reader announces nine tables, not one; the structure API has no way to continue a table across pages.
- PDFsharp 6.2.4 pulls `System.Security.Cryptography.Pkcs` 8.0.1, which NuGet flags with a moderate and a high advisory (NU1902, NU1903). Adoption must override it to a patched version, or the dependency scan gate fails.
- Text layout, wrapping and pagination are manual in PDFsharp, as they are today with SkiaSharp, so the rewrite is a port of the existing layout code, not a new layout engine.

## Decision

The owner chose option A. The spike below stays as evidence if the choice is revisited.

## Conditions for revisiting option B

Finish the spike on option B (6.2.x only) before deciding. Adopt it only if all of these hold:

1. A synthetic report PDF passes a PDF/UA checker (for example veraPDF or the PDF Accessibility Checker) with no failures for headings, tables, language, title and reading order.
2. Narrator or another screen reader reads the title, headings, the cover details, and each table with header cells and row order.
3. The embedded font subset keeps IBM Plex Sans and the rupee symbol (₹) rendering correctly.
4. Output size and export time for the 500-row benchmark estimate stay within the existing quality-release limits.
5. The package, its transitive packages and any native files have licences that allow redistribution in the installer, and the SBOM and notices list them.
6. The vulnerable `System.Security.Cryptography.Pkcs` transitive reference is overridden and `dotnet list package --vulnerable` is clean.

Reject C and D unless the owner accepts their licence terms. Do not move PDFsharp to 6.5 or later without accepting its AGPL or commercial terms.

## Consequences of option A

- PDF reports are not tagged, so they do not meet PDF/UA. Say so in the manual and the sign-off checklist, and point users to the Excel and CSV exports.
- No change to the writers, the dependency audit or the notices file.

## Consequences if B were adopted later

- Both writers move to one shared tagged writer so reports and estimate exports stay consistent.
- Existing PDF layout tests change from "starts with %PDF" to structure assertions.
- The sign-off checklist item for tagged PDFs can close once the checks above pass on the published installer.
- Add the dependency to `Directory.Packages.props`, the dependency audit and the notices file in the same change.
