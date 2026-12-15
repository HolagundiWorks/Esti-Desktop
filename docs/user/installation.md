# Installation and distribution

## Windows packages

ESTI builds self-contained Windows x64 packages. The per-user installer rejects non-x64 systems and versions before Windows 10. Local verification covers Windows 11 x64. The WinUI preview requires Windows build 19041 or later. See [verification and release](../quality-release.md) for platform coverage and the distinction between the WPF installer and WinUI preview.

The local 1.0.2-beta.8 Windows x64 setup uses the existing **ESTI WinUI Beta** install folder and Start menu entry. It also creates **ESTI Calculator**, a separate Start menu shortcut that opens the standalone calculator. The setup includes offline help, the catalogue CSVs and the hcwCAD-KIT AutoCAD 1.0.0 bundle under `CAD-KIT` in the installation folder. See the [qualification record](../testing/FINAL_RELEASE_QUALIFICATION.md) for package checks and remaining release gates.

- Run the installer to install per user. It creates a Start menu shortcut and an **Open with** option for `.esti` files. The WinUI candidate uses a separate entry, so you can select either installed host without changing the default.
- For silent installation run `ESTI-WinUI-1.0.2-beta.8-Setup-x64.exe /S`. To specify a folder, place `/D=absolute-path` last, with no quotes. Wait for the process and check its exit code.
- For repair, close ESTI and rerun the same installer into the existing folder. For an upgrade, first back up the workbook, then run the newer installer into the existing folder. Review the [changelog](../../CHANGELOG.md).
- Use Windows Installed apps or `Uninstall.exe /S` to remove the application. Workbooks and settings are held separately. Copy any workbook stored inside the installation folder before changing it.
- For portable mode, extract the entire archive into a writable folder. Move or copy its `Data` folder and any project folder when refreshing the portable app. Open moved workbooks from their new location.

## Verify and roll back

Compare the SHA-256 sidecar from a trusted distribution channel before running a package. For a signed release, verify Authenticode against the approved signer. See [release engineering](../release/build-and-release.md).

Keep the prior installer and a pre-upgrade workbook backup. Rollback means reinstalling the prior binary and restoring a matching workbook copy when its schema is newer than the older build supports. The installer does not downgrade workbook schemas. [Backup and recovery](backup-and-recovery.md)
