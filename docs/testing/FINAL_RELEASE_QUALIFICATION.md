# ARTO system qualification

2026-12-11 · Windows x64 · local cutover review

**Disposition:** 1.0.2-beta.5 qualifies for local acceptance. WPF remains the production host because the WinUI candidate has open workflow, accessibility, signing and distribution gates. [Release gates](../quality-release.md)

## 1.0.2-beta.5 WinUI cutover qualification

The local Windows x64 candidate passed checksum, silent install and startup, repair, uninstall, upgrade from beta.4, and rollback to beta.4. The synthetic approved workbook retained its SHA-256. The candidate bundled the locally rebuilt AutoCAD Kit at CAD source commit e86ba72. Its installed ZIP matched the input hash and the SBOM entry. The installed payload included all five catalogue CSVs and a 39-component SBOM.

Installed and relocated portable WinUI smoke checks passed startup, help, Office, RateCard, five appearance choices and three command densities. WPF and WinUI each opened the same synthetic approved workbook read-only. The workbook hash stayed the same, and WinUI displayed the approved INR 301.53. All 178 ARTO automated tests passed.

The WinUI candidate accepts a workbook path at launch and the installer declares an independent Open with registration. Direct launch opened a read-only workbook with spaces in its path and preserved its SHA-256. The isolated installer lifecycle avoids modifying the user's live file association.

### Workflow parity

| Workflow | Result |
| --- | --- |
| Workbook access and recovery | Both hosts opened the same protected approval without changing its SHA-256. Installed WinUI also passed upgrade, rollback and data preservation. |
| Projects, Office and rate catalogue | Packaged WinUI smoke exercised navigation, offline help, directories, RateCard and appearance. This verifies the tested entry points. Directory editing and catalogue exchange have separate historical acceptance evidence. |
| Building-item estimate through billing | On a disposable Maple Court copy, the relocated package saved levels and an SOR shortlist, added a mapped excavation, approved its estimate, froze a contractor revision, finalised RA 2 and created RA 3. JSON, Excel and PDF exports from a separate approved quantity fixture all completed. Extracted PDF text included the sqft billing quantities and the approved INR 6,94,287.37 total. |
| Drawing register and takeoff | Closed in WinUI: **Drawings and takeoff** on the measurement book imports PDF and DXF revisions, calibrates PDF pages, confirms DXF units, traces or selects vector paths for length, area and count, and links the quantity to a matching work item with its drawing evidence. Verified in the running app with a synthetic DXF: a 10 m × 5 m closed polyline previewed 50 m² and linked to an m² work item, adding a measurement row (item quantity 53.38 m², amount 3,736.25 at 70.00) and the link to an m³ item was rejected. A synthetic one-page PDF was also imported, calibrated by two mouse clicks on a 5 m edge, traced by three clicks (6.27 m for a true 6.25 m, within click precision) and its vector paths read 9.96, 4.98 and 1.24 m against true 10, 5 and 1.25 m. Multi-page navigation and a scanned (raster-only) PDF are not yet checked. |
| Assembly editing | WPF exposes the assembly editor and applies its output to a measurement row. WinUI now has **Add assembly** and **Edit assembly** on each area or volume item in the measurement book: a node table (ID, name, operation, unit, value, left and right inputs), output node, preview of calculated values, apply, remove, and `.estiasm` template import and export. In a debug build with a synthetic project, the default masonry assembly previewed 36 m², 8.28 m³ and an output of 7.4106 m³, and applying it added the generated Assembly output row showing 7.41. The WPF dependency canvas is replaced by the calculated-values list. |
| Bulk measurement editing | WPF exposes preview paste, fill down and transactional undo and redo. WinUI now has **Paste rows** in each measurement-book item (tab-separated Item, Deduct, Nos, Length, Breadth, Height from a spreadsheet, validated by `MeasurementPaste`) and Ctrl+D to copy the cell above. Pasted rows show their quantities before **Save estimate**. In a running debug build with a synthetic project, a two-row paste filled the rows and added a blank row. WinUI has no saved-change undo stack; unsaved edits are cancelled with **Cancel**. |
| Custom resource publishing | WPF exposes new definitions, version publishing and SOR import in its work-definition library. WinUI now has **Resource library** in the Resources navigation: search by code prefix and catalogue, publish a definition or its next version, pin to the open project, and import a rate schedule CSV with column mapping, decimal format, preview and error list. In a debug build with synthetic data, a published definition and its version 2 appeared in the list, and a two-row CSV imported with 0 errors and listed both items with their rates and unit conversions. |
| Tender comparison | WPF exposes tender CSV import and comparison from issue review. WinUI now has **Review approved revision** on an approved revision in Pricing and issue: approval history, revision comparison, tender CSV import (`TenderCsv`, 4 MiB limit) and JSON export. In a debug build with a synthetic project, two approvals produced the comparison (INR 0.00 net change, all items Unchanged) and the two-row approval history. The tender file picker step was not exercised in the running app; the CSV parser and matching are covered by automated tests. |

Locked solution restore and all 178 tests passed. The local WinUI NuGet audit found no vulnerable packages from the configured source.

### Accessibility, signing and distribution

Open items are tracked in the [release sign-off checklist](RELEASE_SIGNOFF_CHECKLIST.md).

- Packaged UI Automation verified responsive layout, named inputs, focus, inline validation and disabled states. The live High Contrast check passed these controls and exposed the chart alternative at 168 DPI (175%). Full keyboard-only and Narrator walkthroughs, independent 200% coverage, and accessible exported reports remain open. The exported PDF had selectable content but lacked structural tagging. [Accessibility evidence](../accessibility-audit.md)
- SHA-256 matched for the installer and portable archive. Authenticode returned `NotSigned` for the installer, app and uninstaller. The current-user and local-machine stores exposed no unexpired code-signing certificate with a private key. [Microsoft SignTool](https://learn.microsoft.com/windows/win32/seccrypto/signtool)
- Both dependency inventories carried licence declarations. The complete package contained 39 components. A catalogue- and CAD-free package contained 38 and passed checksum, install, startup, repair and uninstall, and reproduced the saved INR 301.53 approval. The Windows App SDK 2.7.0 package licence describes redistribution of files placed in the self-contained payload and imposes distribution conditions. Approval of publisher terms and native notices, and rights for the optional source catalogue and CAD assets, remain separate release decisions. [Microsoft deployment guidance](https://learn.microsoft.com/windows/apps/package-and-deploy/self-contained-deploy/deploy-self-contained-apps)

## 1.0.2-beta.3 export and display package

Built from `8b56991` with the hcwCAD-KIT AutoCAD 1.0.0 bundle. Installer checksum, silent installation, startup, repair, uninstall, upgrade from beta.2 and rollback passed. The installed CAD ZIP matched the source and the SBOM hash. The installed app opened the Maple Court UOM draft and displayed 64.58, 107.64 and 32.29 sqft and 2.40 cum, with the total preserved at INR 21,051.43. All 178 tests passed. The installer remains unsigned.

## 1.0.2-beta.2 measurement and certification package

Built from `4151e9e` with the hcwCAD-KIT AutoCAD 1.0.0 bundle and five catalogue CSVs. The installer checksum, silent installation, startup, repair, uninstall, upgrade from beta.1 and rollback passed. The Maple Court demo workbook was preserved by hash. Installed CAD payload checks matched the input ZIP and the 34-component SBOM. Installed WinUI smoke checks passed, and all 177 automated tests passed.

The Maple Court UOM draft priced three area orientations in `sqft` and one excavation in `cum` for INR 21,051.43. The separate live workflow test approved an estimate, certified RA 2 and opened RA 3 at a newer agreement revision. The installer is unsigned. NSIS emitted a missing copyright metadata warning.

## 1.0.2-beta.1 adaptive WinUI package

Built from `52c7a86` with the hcwCAD-KIT AutoCAD 1.0.0 bundle. The checksum passed. Silent install, startup, repair, uninstall, upgrade from 1.0.1 and rollback passed with the synthetic workbook preserved. Installed payload checks verified five catalogue CSVs and the AutoCAD archive against its source and SBOM hash. The SBOM contains 34 components. The installed WinUI smoke passed offline help, Office, RateCard, five appearance choices and three command densities. All 174 automated tests passed.

Authenticode reported `NotSigned`. NSIS reported the existing missing `LegalCopyright` version-resource key.

## 1.0.1 building-item acceptance scenario

Open a workbook with lower-level M20 and upper-level M30 slab specifications saved in the project library. Start a building-item estimate, review both activities and confirm that each uses the matching level and pinned rate. Create the draft without freezing the project specification list. The automated workbook fixture verifies that two 6 m³ lines at INR 100/m³ and INR 150/m³ price to INR 1,500. Manual and frozen-specification routes remain available under **Other estimate routes**. See the [quick start](../user/quick-start.md) for setup.

On Windows 11 x64, UI Automation verified both specification traces and created the draft in the published 1.0.1 application. All 160 regression tests passed. The 1.0.1 installer passed checksum, install, startup, repair, uninstall, upgrade from 1.0.0 and rollback. The synthetic approved workbook retained its SHA-256. Installed resources included five rate catalogue CSVs, the AutoCAD companion archive, offline help and a 34-component SBOM. The WinUI smoke checked help, Office, RateCard, five appearance choices and three command densities. Authenticode signing remains outstanding.

The refreshed 1.0.1 build includes the combined **Elements and specifications** tab and the assignment-only **Office and engineers** view. All 161 regression tests passed. The installer lifecycle and WinUI smoke passed again, and the installed AutoCAD Kit ZIP matched both the source archive and its SBOM hash.

## 1.0.0 package verification

The Windows x64 WinUI installer checksum matched. Silent install, startup, repair, uninstall, upgrade from beta.9 and rollback all passed using the synthetic approved workbook. Its SHA-256 was preserved. The installer contained five catalogue CSVs, the AutoCAD companion and a 34-component SBOM. The installed WinUI smoke passed Quick start, Company settings, branded catalogue pickers, RateCard, Notes and all three appearance options. The ARTO suite passed 159 tests. This local installer is unsigned and retains the existing WinUI install identity to support upgrade.

## Environment and baseline

Windows 11 Home x64 build 26300, AMD Ryzen 7 7435HS (8 cores, 16 logical), 15.8 GiB reported RAM, NVIDIA GeForce RTX 4060 Laptop GPU, 1920×1080. AutoCAD 2022 Core Console R24.1.51.0.0. Display scaling, other Windows versions, and other GPU configurations were outside this run.

Baseline `9dce621`: locked restore and Release build succeeded with zero errors and warnings. ARTO passed 157 tests before changes and 159 after. The CAD Kit host source at `e1cc7e0` built against the installed AutoCAD 2022 assemblies. Its suite passed 674 managed tests using .NET runtime roll-forward and 14 Core Console host smoke cases. These covered host loading, walls, openings, columns, unit cases and bridge operations. The graphical ribbon and dialogs were outside the host smoke.

## Independent CAD references and integration

The [generator](../../tools/AutoCADReferenceGenerator/New-ReferenceDrawings.ps1) creates synthetic DWG files in AutoCAD and exports ASCII DXF. It captures native point distances, AutoCAD object areas and analytical curve lengths from native entity parameters. [Machine-readable results](cad-reference-results.json) record each drawing, handle, metric, expected and measured values, absolute and relative errors, and pass tolerance. Unitless fixtures use an explicit calibration. Straight quantities use absolute tolerance 0.000001 m or m². Curve quantities use the greater of that tolerance and 0.01% of the reference value.

| Requested group | Observed coverage |
| --- | --- |
| CAD-01 basic and CAD-02 complex | Lines, rectangles, concave paths, circles, arc and bulged semicircle checked. Unsupported ellipse skipped. Spline and hatch reference comparisons outstanding. |
| CAD-03 architectural, CAD-04 structural, CAD-05 commercial | Measured room, footing, partition, glazing and plate outlines. Full buildings, schedules and independently checked structural drawings outstanding. |
| CAD-06 layers, CAD-07 units and coordinates | Metres, millimetres, centimetres, inches, feet, explicit unitless calibration, rotated and negative coordinates and large offsets. Layer/render presentation and comprehensive block and coordinate-system compatibility outstanding. |
| CAD-08 stress | 1,000 and 10,000 entities parsed. 50,000, 100,000, 500,000 and 1,000,000 rejected at parser bounds as expected. The largest two also exceed the 32 MiB application import limit. |
| CAD-09 formats, CAD-10 invalid | Native AutoCAD DWG generation and ASCII DXF ingestion verified. Parser suite covers malformed DXF and unsupported geometry. ARTO does not offer general DWG ingestion. Historical AutoCAD versions, broad malformed-file corpus, and cross-host CAD Kit compatibility outstanding. |

40 reference checks and 14 drawing parses completed with zero unexpected outcomes. Measured parser timings include file read and managed allocation. 1,000 entities took 7.26 ms and allocated 5.46 MB. 10,000 entities took 102.21 ms and allocated 39.49 MB. Oversized fixtures reached a parser bound in 118–171 ms in this raw-parser harness. The application applies its separate file-size guard before loading drawings. These measurements do not cover GPU rendering, process peak memory or UI input latency.

An AutoCAD-generated rectangular slab was imported into a real SQLite workbook through the same storage and pricing contracts used by ARTO. Independent calculation was 4 m × 3 m = 12 m² and 12 m² × INR 100/m² = INR 1,200. Approval and reopen reproduced the total and original drawing hash. Excel, PDF and CSV exports were produced. The interactive CAD Kit `HCWESTI` selection/export and GUI import journey were not completed. The Core Console trial timed out during its interactive commands, which does not establish a product defect.

## Defects and regression

| Priority | Finding | Resolution and evidence |
| --- | --- | --- |
| P1 | ARTO exposed a sloped line as 5 m. AutoCAD measured 13 m in 3D. The value could be used in takeoff. | Sloped lines are skipped. A horizontal line at common nonzero elevation remains measurable. Verified with the original native drawing and regression test. |
| P2 | DXF decoding allocated a complete decoded copy before group checks. | The reader decodes by line. Added BOM and slope regressions and enforces the vertex budget before adding an expanded instance. |

## Coverage and remaining acceptance checks

The 1,000-item benchmark used eight rows per item and 25 final bills. Draft save took 80.5 ms, median draft read 59.6 ms, pricing 40.3 ms, Excel export 954.5 ms, and PDF export 482.7 ms across five repeat samples where applicable. Retained managed heap after the run was 21.0 MiB.

The local Windows installer passed silent install, installed startup, beta.8 to beta.9 upgrade, repair, silent uninstall and rollback to beta.8. The synthetic workbook hash was preserved. Installed payload verification covered five catalogue CSVs, the bundled AutoCAD ZIP and a 34-component SBOM. An installed WinUI session opened all 13 offline help topics and UI Automation matched them to the packaged files. Authenticode reported `NotSigned`. NSIS emitted a version-resource warning for the missing `LegalCopyright` field.

The installed WinUI smoke also passed Company settings, both branded-catalogue pickers, RateCard and Notes, and System, Dark and Light appearance. A separate UI Automation trial opened a synthetic approved workbook read-only, reached its pricing and issue workspace, and confirmed that the file's SHA-256 stayed the same. Repeat the installed smoke with `packaging/Test-WinUIPreview.ps1 -Setup $setup`.

| Areas | Evidence and limitations |
| --- | --- |
| Project model, RCC, BBS, masonry and openings | Repository regression suite covers project metadata, measured geometry, opening deductions and approved reinforcement lengths and provenance. Independent full-building quantity reconciliation is pending. |
| Assemblies, costing, SOR, exports and reports | Repository regression suite covers rate mapping, assemblies, agreement and billing checks, and report exports. The synthetic CAD slab verifies one complete costing path. Full commercial tender, schedule reconciliation and visual report review are pending. |
| Reference projects A–F | No complete single-storey residential, multi-storey residential, commercial, basement/retaining, renovation or large-scale project was independently validated. The synthetic outlines and benchmark are component evidence. |
| UI, accessibility and reliability | Interactive render, navigation, selection, snapping, editing and keyboard/accessibility matrices remain open. Long-duration operation, resource monitoring, crash-injection matrix and external clean-machine GUI checks remain open. |
| Recovery and integrity | Repository tests exercise workbook recovery, stale writes, immutable approval and compatibility. Extended interruption, network/removable storage and endurance scenarios remain open. |
| Security | NuGet reported no vulnerable direct or transitive packages across seven solution projects from the configured source. Repository credential scan found no configured patterns in tracked files or available history. The managed source scan did not start because its required Python runtime was unavailable. The source scan and independent security sign-off remain open. |
| Documentation and distribution rights | Installed payload and licence declarations are checked by the installer harness. Final distribution rights for catalogues, signed release, clean no-AutoCAD machine validation and independent quantity rules approval remain open. |

## Reproduction

Use a headless-capable AutoCAD installation and a clean template from that release. Supply new output paths. The stress generator creates large files, so reserve disk space and keep outputs outside Git.

```powershell
./tools/AutoCADReferenceGenerator/New-ReferenceDrawings.ps1 -Output $references -CoreConsole $coreConsole -Template $template -StressCounts @(1000,10000,50000,100000,500000,1000000)
dotnet run --project tools/Esti.Benchmarks -c Release -- --cad-qualification $references $comparisonJson
dotnet run --project tools/Esti.Benchmarks -c Release -- --cad-estimate-fixture (Join-Path $references 'geometry-mm/reference.dxf') $estimateOutput
dotnet test Esti.slnx -c Release
```
