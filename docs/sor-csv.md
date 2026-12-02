# SOR CSV import

The custom SOR import workflow uses the WPF resource library. The WinUI preview can pin eligible work from RateCard and create quarterly rate revisions from the RateCard CSV template. See [Using ESTI](user-guide.md) for the two workflows.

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
