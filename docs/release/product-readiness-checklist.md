# Product readiness checklist

Use this checklist with the [audit](product-readiness-audit.md) and [release engineering guide](build-and-release.md). Update evidence for each build.

## 1.0.1 acceptance testing

See the [system qualification record](../testing/FINAL_RELEASE_QUALIFICATION.md) for the current package and test results.

## Beta 8 historical evidence

- [x] Clean checkout, locked restore, warning-free Release build and 149 baseline tests. The expanded suite passed 157 tests, including synthetic workbook fixtures for every historical schema from 1 through 8. Read-only inspection preserved the original bytes, and writable upgrade retained both usable data and a pre-upgrade backup.
- [x] WinUI install, startup, repair, beta 7 upgrade, uninstall and rollback. A real synthetic approved workbook retained its SHA-256 at each stage and reopened read-only in the installed app.
- [x] WPF catalogue-free local installer passed install, startup, repair and uninstall with the approved workbook fixture.
- [x] Verified F1 help, opened all 13 installed WinUI help topics through UI Automation, and matched their displayed content to the bundled files. Verified System, Light and Dark appearance.
- [x] Verified the Windows x64 installer checksum, optional CAD bundle hash, and SBOM licence fields. The configured NuGet sources reported no known vulnerable packages.
- [x] Measured the synthetic workload on Windows x64 build 26300. Pricing 500 items with 3,000 rows took 17.3 ms and the draft read took 22.7 ms, both medians of three runs. These timings cover the console workload. UI latency and larger workloads remain in the platform acceptance matrix.
- [x] Hosted Windows packaging passed for the WPF and WinUI installers and WinUI portable archive. Both installers used the approved synthetic workbook preservation fixture. The hosted review artifacts exclude the local catalogue and CAD bundle. [GitHub Actions run](https://github.com/HolagundiWorks/Esti-Desktop/actions/runs/47062295030)

## Stable promotion

Beta.5 remains a local acceptance candidate. The catalogue- and CAD-free package passed lifecycle checks and reopened an existing approval with its stored amount. The complete package also passed hash and dependency inventory verification. The candidate app, installer and uninstaller are unsigned. [Current qualification](../testing/FINAL_RELEASE_QUALIFICATION.md)

- [ ] Record native runtime and third-party redistribution approval and approved publisher metadata.
- [ ] Confirm rights for any included source catalogue and other optional assets.
- [ ] Provide an approved Authenticode signer and verify the signed application, installer and uninstaller. No valid code-signing identity with a private key was found in the current-user or local-machine personal certificate stores during local testing.
- [ ] Confirm the Windows support matrix, screen reader and keyboard coverage, DPI and high-contrast acceptance, and remote-system acceptance.
- [ ] Verify authority-specific measurement rules and complete the WinUI parity and stable cutover checks in the [roadmap](../roadmap.md#winui-3-migration).

The [audit evidence](product-readiness-audit.md#implementation-and-local-evidence) records the checks completed for each open gate.
