# Verification and release

## Checks in use

The Windows CI workflow runs locked restore, a Release build and the catalogue-independent tests. Run `dotnet test -c Release --no-build` after building a full checkout to include the bundled-catalogue tests. Local integration tests cover workbook compatibility, calculation and pricing, resource exchange and contractor revision history. See [the test project](../tests/Esti.Infrastructure.Tests) and the [CI definition](../.github/workflows/ci.yml). The roadmap records local verification separately from hosted CI.

## Acceptance matrix for upcoming work

| Area | Representative fixture or fault | Expected |
| --- | --- | --- |
| Migration and recovery | Fail an upgrade and attempt restore into an existing path | Prior workbook and valid backup remain recoverable. Restoration creates a new file. |
| Projects | Create alternate estimate scopes | Totals require an explicit rollup scope when implemented. |
| SOR | Ambiguous unit, conflicting code, locale decimal, invalid rate or cancelled preview | Actionable row errors and no partial import. |
| Units | 10 ft converted to m; assign area to a volume field | 3.048 m exactly. Incompatible dimensions rejected. |
| Measurements | Wall 12 × 3 × 0.23 m with two openings of 0.9 × 2.1 m through full thickness | 8.28 m³ gross, 0.8694 m³ deductions, 7.4106 m³ net. |
| Grid and formulas | Blank required input, divide by zero, A → B → A, range paste then undo | Incomplete/invalid states, cycle rejected, original values and totals restored after undo. |
| Rates and approval | Update library rate from 500 to 550 after approval, then attempt to edit approved row | Approved rate and result preserved. Mutations rejected. |
| Export | Produce priced and unpriced BOQ from the same issued snapshot | Priced totals reconcile. Unpriced output contains no rates or amounts, including hidden data. |
| DXF | Arc, bulge, closed area with hole and a nested transformed block | Known quantities match reference tolerance. Unsupported or duplicate geometry is flagged. |
| PDF | Known 5 m over 100 page units, length 240 page units, square 100 × 100 page units | 12 m and 25 m² respectively. Verify crop, rotation and mixed scale checks. |
| Provenance | Remove or revise a linked drawing | Last quantity retained with explicit stale status. Draft remapping requires review. |
| Relationships | Recalculate the handbook wall example and change length | Synthetic total 123,913.65 INR at the stated rates. Re-evaluation updates the same row IDs. |
| Audit and tender | Compare frozen issue with a revised scope or tender return | Stable lineage, unmatched rows flagged and deltas reconcile to displayed totals. |
| Accessibility and faults | Keyboard-only workflow, high contrast, DPI/text scaling, cancellation, locked database and disk full | Predictable navigation, recoverable failure and clear feedback. |

Use independent expected values, synthetic inputs and authorised fixtures. Include malformed input rejection, archive limits, lossless compatibility and cancellation wherever affected. Keep workbook or report samples free of client data.

## Benchmarks and release gate

The local release candidate was measured on Windows 11 x64 build 26300 with an eight-core AMD Ryzen 7 7435HS and 15.8 GiB RAM. A Release-mode synthetic run calculated 10,000 measurement rows in 60.5 ms and 100,000 in 570.4 ms. It ran 1,000 edits to a seven-node assembly in 6.8 ms. Staging 100,000 SOR items took 517.2 ms, inserting the batch 2.72 s and looking up a code prefix 21.1 ms. Decoding 25,000 ASCII DXF lines took 147.2 ms. The larger console workload peaked at 142.0 MiB. These are local observations of computation and storage, with UI frame timing and larger DXF workloads still open.

Local WPF checks verified keyboard command binding, the recent-project list's UI Automation name, the shell's system-color resource bindings and keyboard-focusable assembly nodes. Full screen reader, DPI and additional Windows version coverage remains open.

The self-contained Windows x64 installer is built with [Build-Installer.ps1](../installer/Build-Installer.ps1). [Test-Installer.ps1](../installer/Test-Installer.ps1) runs an isolated local install, startup, reinstall and uninstall. The installer follows the [NSIS command-line interface](https://nsis.sourceforge.io/Docs/Chapter3.html). The release builder accepts optional host-specific CAD kit ZIPs for both package forms. See the [CAD takeoff plan](cad-kit-takeoff-plan.md#package).

For portable testing, run `./installer/Build-Installer.ps1 -Portable -Output ./artifacts/ESTI-Portable.zip` in PowerShell 7 (`pwsh`). The release scripts declare `#Requires -Version 7.2` and do not run in Windows PowerShell 5.1. The build uses the five RateCard CSVs included in the repository. Extract the ZIP into a writable folder and run `Esti.Desktop.exe`. Move the entire folder to carry the app and its `Data` directory, which holds the portable resource library, preferences, office directory, and custom RateCard versions. Keep any projects you want to carry in a subfolder and reopen them from the new location after moving, since recent project entries store absolute paths.

To update, close ESTI, extract the new ZIP into a fresh folder, and copy the previous `Data` directory and any project subfolder into it. The archive contains application files and bundled rates. Each build includes the runtime, licenses and SBOM.

For the native WinUI migration candidate, run `./installer/Build-Installer.ps1 -Portable -WinUIPreview -Output ./artifacts/ESTI-WinUI-Preview.zip` and start `Esti.WinUI.exe` after extracting it. This archive uses app-local WinUI and .NET runtimes. [The preview smoke script](../installer/Test-WinUIPreview.ps1) checks the app PRI, compiled XAML, startup and basic navigation in an interactive Windows session. The installer and normal portable ZIP continue to ship the parity baseline during migration. [Windows App SDK unpackaged publish issue](https://github.com/microsoft/WindowsAppSDK/issues/6720)

Proposed workloads are 10,000 then 100,000 measurement rows, 100,000 SOR items, 100,000 then 250,000 DXF entities and 1,000 graph nodes. Record hardware, Windows version, build, dataset shape and run method. Measure cold startup, peak memory, paste latency, incremental recalculation and frame time. Treat simple edits under 100 ms and smooth viewport interaction as targets until measured and accepted.

Release requires applicable tests and Windows UI Automation, known geometry and precision fixtures, dependency scan and version-specific licence inventory, SBOM, documented Windows support, and reproducible NSIS installer with install, upgrade, offline operation and uninstall trials. Verify user projects survive uninstall. Cover migration backup and recovery, approved report reproduction and archive/file-parser limits. Retain required upstream notices, including native libraries, fonts and icons. Code signing remains optional pending distribution needs. See [third-party notices](../THIRD-PARTY-NOTICES.md).

The local candidate passed a per-user isolated install, startup, same-build reinstall and uninstall while preserving a synthetic user file. The installer contains a 31-package CycloneDX inventory and package notices. The NuGet transitive vulnerability query reported no advisories from the configured source. Full native redistribution review, source data redistribution rights, signing, published support coverage and cross-version upgrade testing remain open.
