# ADR 0024 Tagged PDF output

Proposed. Not adopted. No dependency has been added.

## Context

ESTI writes PDF reports and estimate exports with SkiaSharp (`ReportWriter`, `EstimateExport`). The files have selectable text and now embed a title, subject and creator. They carry no structure tree, no document language and no reading order, so screen readers get no headings or table semantics. The [accessibility audit](../accessibility-audit.md) and the [release sign-off checklist](../testing/RELEASE_SIGNOFF_CHECKLIST.md) keep this open. SkiaSharp 4.150.1 exposes no tag tree or language setting (checked by compiling against `SKDocumentPdfMetadata`).

This is a candidate dependency under D-09. ESTI must stay offline-first, redistributable inside the installer, and free of accounts or cloud calls.

## Options

Licence and capability notes come from vendor pages and search results gathered on 2026-12-20. Confirm exact terms and versions against the package and licence text before adoption.

| Option | Tagging | Licence | Cost to ESTI |
| --- | --- | --- | --- |
| A. Keep SkiaSharp and publish Excel and CSV as the accessible route | None | Already in use | No code. The PDF stays untagged and the accessibility gate stays open for PDF. |
| B. [PDFsharp](https://docs.pdfsharp.net/PDFsharp/Topics/PDF-Features/Accessibility.html) 6.x | PDF/UA support documented; third-party reviews say it matured in the 6.2 line | MIT per the [project licence page](https://pdfsharp.net/Licensing.ashx) | Rewrite both PDF writers: layout, fonts (IBM Plex embedding), tables, pagination. Pure managed code. |
| C. [QuestPDF](https://questpdf.com/concepts/accessibility.html) | PDF/UA-1 tagging in the library | Free below a revenue threshold, otherwise paid ([NuGet listing](https://www.nuget.org/packages/questpdf)). Not an open-source licence. | Rewrite both writers in its layout model. A licence condition would travel with every ESTI release. |
| D. [iText Core](https://itextpdf.com/solutions/universal-accessibility-pdfua) | Tagged PDF and PDF/UA | AGPLv3 or a privately priced commercial licence | Rewrite both writers. AGPL obligations or a purchase. |

## Proposed decision

Spike option B first. Decide to adopt it only if all of these hold:

1. A synthetic report PDF passes a PDF/UA checker (for example veraPDF or the PDF Accessibility Checker) with no failures for headings, tables, language, title and reading order.
2. Narrator or another screen reader reads the title, headings, the cover details, and each table with header cells and row order.
3. The embedded font subset keeps IBM Plex Sans and the rupee symbol (₹) rendering correctly.
4. Output size and export time for the 500-row benchmark estimate stay within the existing quality-release limits.
5. The package, its transitive packages and any native files have licences that allow redistribution in the installer, and the SBOM and notices list them.

If the spike fails, record that and choose option A, documenting that PDF reports are not tagged and pointing users to the Excel and CSV exports. Reject C and D unless the owner accepts their licence terms.

## Consequences if B is adopted

- Both writers move to one shared tagged writer so reports and estimate exports stay consistent.
- Existing PDF layout tests change from "starts with %PDF" to structure assertions.
- The sign-off checklist item for tagged PDFs can close once the checks above pass on the published installer.
- Add the dependency to `Directory.Packages.props`, the dependency audit and the notices file in the same change.
