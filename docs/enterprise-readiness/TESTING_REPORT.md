# Testing report

The baseline, performance and manual UI results come from the 2026-12-02 audit. The automated suite was rerun on 2026-12-03 with the pinned .NET 10.0.404 SDK and locked restore.

## Automated tests

`dotnet test -c Release -p:RestoreLockedMode=true` passed **119 of 119** (0 failed, 0 skipped, 5 s reported test duration). The run included three `LocalCatalogue` tests, which CI excludes.

| Test class | Tests | Covers |
| --- | --- | --- |
| ProjectWorkbookTests | 27 | Create, open and save; stale-write rejection; schema upgrades 1→9 with backups; profile snapshots; damaged payloads (new) |
| ArithmeticTests | 17 | Decimal expression engine; malformed input; overflow; division by zero |
| OfficeDirectoryTests | 12 | Office records; GSTIN and PAN validation; logos; engineers; rate basis |
| ArchitectCalculatorTests | 12 | ARCHICAL length, area and volume; feet and inches; exact results |
| SorImportTests | 11 | CSV preview, limits and validation |
| MeasurementTemplateTests | 11 | Unit-to-dimension template choice |
| DraftMeasurementTests | 10 | Measurement rows, units, formulas, stale drafts |
| IssueAndTakeoffTests | 6 | Approval, drawings, report reconciliation, formula-injection safety |
| RaBillTests | 5 | Bill flow; agreement revisions; immutability; reports; schema 8 upgrade |
| DiagnosticLogTests | 3 | Masking, size cap, rotation, unwritable folder (new) |
| ReleaseMilestoneTests | 3 | Release fixtures |
| RateAgreementTests | 2 | Quarterly rates and frozen agreements, including one test using the local catalogue |

## Regression tests added for issues found

| Issue | Test |
| --- | --- |
| ER-08 damaged payloads | `ProjectWorkbookTests.DamagedStoredPayloadsAreReportedAsDamagedProjects` (2 cases), `DamagedDraftPayloadIsReportedAsDamaged` |
| ER-02 diagnostics | `DiagnosticLogTests` (3) |
| ER-06 and ER-07 report layout | `IssueAndTakeoffTests.ExportsReconcile…` updated for the new layout; `RaBillTests.BillAndAgreementReportsExportToExcelAndPdf` |

## Performance and stress

| Check | Result |
| --- | --- |
| Engine benchmark (`tools/Esti.Benchmarks`), 500 × 6 rows and 20 bills | See [benchmarks](PERFORMANCE_BENCHMARKS.md) |
| UI stress: 500 × 6 estimate opened in the WinUI app | Before: crash. After: 1.66 s, 361 MiB, no error logged. |
| Start-up and idle | 4 launches: 0.63–1.03 s, idle CPU ≈ 0 |

## Manual UI checks (screenshots)

| Screen | What was checked |
| --- | --- |
| Projects | Layout |
| Project details | Parties, engineers, logos |
| Measurements | Measurement book, live recalculation, check flags |
| Pricing | Approved revision totals |
| Agreement | Agreement table |
| RA bills | List, final bill, draft carrying previous figures |
| RateCard | Category navigation |
| Company settings, contractors | Records and engineers |
| SOR reference | Hierarchy, search and detail |
| Calculator | Area and volume cases |
| Reports | Estimate, bill and agreement PDFs inspected page by page |

## Phase 7 packaging

| Check | Result on 2026-12-03 |
| --- | --- |
| Windows Release solution and benchmark builds | Both passed with zero warnings and errors. |
| WPF NSIS installer | Built and passed install, launch, same-build reinstall and uninstall. The synthetic project marker survived reinstall and uninstall. SBOM lists 31 packages. |
| Portable WinUI ZIP | Built and passed startup, portable preferences, Company settings, RateCard, Notes and all three Appearance choices. Updated stale menu selectors to follow the current sidebar. SBOM lists 33 packages. |

## Not executed

| Check | Reason |
| --- | --- |
| Cross-version installer upgrade | Same-build reinstall tested. |
| Relocating the Phase 7 WinUI package | Fresh extraction and launch tested. |
| End-to-end UI Automation suite in CI | None exists beyond the release smoke script |
| Long-session memory soak, leak detection | Not scripted yet |
| Fuzzing of importers | Not set up |
| xunit.v3 migration | Deferred (ER-11) |
