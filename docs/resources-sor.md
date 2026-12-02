# Resources and schedules of rates

The current application supports custom work definitions, publication history and project pins. See [Using the current app](user-guide.md) and [ADR 0004](decisions/0004-resource-library.md). The [SOR CSV workflow](sor-csv.md) stages, validates, imports and searches priced items.

## Definition and snapshot contract

### 00-Default source catalogue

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
