# Resources and schedules of rates

The WinUI workflow for project-selected specifications, contractor quotes and manually entered branded materials is defined in [ADR 0011](decisions/0011-project-specifications-and-branded-materials.md).

The current application supports custom work definitions, publication history and project pins. See [Using the current app](user/manual.md) and [ADR 0004](decisions/0004-resource-library.md). The [custom SOR CSV workflow](#custom-sor-csv-import) stages, validates and imports priced items.

## BIM element discovery

The v2 **Elements and specifications** catalogue groups work by building element. The SOR remains the source for work codes, units, rates, editions and source pages. Initial explicit links use the original source document and work code for 27 individual rows in the bundled Works CSVs. Some rows in `Works2.csv` identify `WORKS3.pdf` as their original document. ESTI displays that attribution as recorded.

Explicitly linked items appear first in the family picker. Text and unit matches remain suggestions, and **Include other compatible work** exposes additional rows for review. A catalogue link does not generate a charge. Review flags distinguish alternative excavation methods, the original area unit on 6.4, RCC bands included in 6.31, and reinforcement versus formwork.

## Definition and snapshot contract

### Bundled source catalogue

The WPF **Work definition library** loads the five bundled CSVs from `Esti_SOR_CSV` on first use and exposes them as edition `00-Default`. Select **Materials**, **Works**, **Labour**, or **Machinery** and choose **Search**. RateCard uses the same source tables as version `2026-Q1`. A writable workbook can keep pinned records with their edition and provenance.

| Catalogue | Source | Records and pricing basis |
| --- | --- | --- |
| Materials | Materials.csv | 106 records with market rates, source units, category, HSN and GST references |
| Works | Works1.csv and Works2.csv | 1,635 work rows, including specifications, headings and notes |
| Labour | Wages.csv | 270 zone records from 90 wage rows, preserving basic pay, DA and the supplied zone total |
| Machinery | Machinery.csv | 138 operating and hire cost records with source units |

The local `2026-Q1` RateCard import keeps the original PDF filename and physical page number. The rows from WORKS3 are stored in the existing `Works2.csv` slot. Source prices deferred to a reference and missing prices remain unpriced.

Rates are in INR. Source notes and blank rates stay unpriced. Labour billing units are unspecified in the CSV. Duplicate source codes retain both rows, with a filename and line suffix on the later code. The app keeps source filenames and available page references. Material tax metadata is reference information.

Phase 1 supplies the versioned library and workbook pins. P2.1 uses pinned works and their specifications in the estimate register. P3.1 consumes pinned rates subject to unit and pricing policy. P3.2 uses materials, labour and machinery as rate-analysis components with explicit quantities and units. The supplied CSVs contain component rates. Component recipes and conversions require separate inputs.

A reusable definition has a stable ID, immutable version, category, display name, source, rights and creation timestamp, with explicit lineage when superseded. Categories include work definitions, SOR catalogues, specifications, materials, labour, equipment, units, formulas, measurement templates and rules, rate analyses, assemblies, relationship templates and report/project templates. Each project pins the versions used by its estimates. Editing a library creates a new version. An update workflow previews affected draft items and cost differences, applies selected updates in one transaction, and preserves approved snapshots.

An SOR catalogue records authority, department, region, edition, effective date, amendments, currency, inclusions, rights and source references. Each item retains original code, chapter, verbatim description, specification, original and normalized unit, rate, template mapping and page/file provenance. Detect duplicates within catalogue version and code, allowing an explicit variant when required. Rates supplied by a user retain their stated source. Custom work items can be entered without an SOR.

## Import and lookup

1. Stage source files. Record identity, rights, source and supported file type. Begin with CSV and a synthetic catalogue. Add XLSX column mapping after package and fixture review. Stage PDF extractions for explicit review.
2. Map source columns, decimal culture, currency and unit aliases in a preview. Preserve raw source values alongside parsed fields. Surface invalid rates, missing columns, unsupported units and collisions with row references before commit.
3. Commit validated data atomically. Cancellation or validation failure leaves the active catalogue version intact. Retain the import summary for review.
4. Search by code, description, chapter, category and edition. Index common keys and page results. Add a selected definition and rate to the active draft by pinning its source version.
5. Compare resource versions before refreshing draft quantities or prices. Preserve the original source after update.

Material purchase and consumption units require explicit conversions, such as a configured mass per bag. Labour and equipment time units require an agreed working-day conversion for rates entered per day. Packages require a versioned manifest, source/rights metadata, dependencies and hashes with path, size and archive validation. The storage boundary, exchange extensions and lawful datasets are tracked in the [decision register](decisions/README.md).

## Custom SOR CSV import

The custom SOR import workflow uses the WPF resource library. The WinUI preview can pin eligible work from RateCard and create quarterly rate revisions from the RateCard CSV template. See [Using ESTI](user/manual.md) for the two workflows.

In **Resources → Work definition library**, choose **Import SOR CSV…**. Try the [synthetic catalogue](../samples/synthetic-sor.csv) for a two-item walkthrough.

1. Select a comma-delimited UTF-8 CSV with a unique header for each column. Quote fields containing commas, newlines or double quotes. Use doubled quotes inside quoted fields.
2. Enter catalogue name, edition, source and rights. Verify the currency (initially INR) and select the decimal separator used by the source. For comma decimals, quote the numeric field. Omit grouping separators.
3. Map four distinct columns to **Code**, **Description**, **Unit** and **Rate**. Matching English headers are preselected. Other source headers can be selected manually.
4. Choose **Preview**. Inspect row numbers, original and normalized units, raw and parsed rates, and diagnostics. Editing catalogue settings or mapping requires a fresh preview. Correct invalid source rows and reopen the file. A valid preview contains at least one item and zero row errors.
5. Choose **Import catalogue** to commit all rows in one transaction. Codes must be unique within a catalogue and edition, including previously imported items. Conflicts and cancellation before commit roll back the entire batch. Publish changed SOR rates under a new edition.
6. Enter a code prefix in the library and choose **Search**. Select the matching item and **Pin selected version** in a writable project. The workbook retains the description, code, rate, currency, unit, raw rate/unit, source, rights and edition. Check the project **Resources** tab after reopening or restoring a backup.

| Supported input | Stored unit |
| --- | --- |
| m, metre, meter | m |
| m², m2, sqm | m² |
| m³, m3, cum | m³ |
| kg | kg |
| t, tonne | t |
| no, nos, each, ea | each |
| LS | LS |
| h, hour | h |

Unit matching ignores case and surrounding spaces. Rates must be exact nonnegative .NET decimal values. Currency is supplied by the importer as a three-letter uppercase code. This workflow limits input files to 32 MiB and treats spreadsheet-looking descriptions as text.

## Storage and format scope

Library schema 2 adds indexed code lookup, a catalogue/edition/code uniqueness constraint, and rate/source fields. Opening a schema 1 library creates a sibling SQLite backup before the transactional upgrade. Workbook schema 4 adds the same fields to pinned snapshots. Custom definitions from earlier schemas retain their metadata.

Phase 1 uses the CSV reader provided by the .NET runtime. XLSX ingestion is a separate adapter decision under D-09. Its evaluation requires workbook-specific fixtures for sheet selection, formula caches, cell formatting and package licensing. CSV is the Phase 1 exchange format verified by the acceptance gate.
