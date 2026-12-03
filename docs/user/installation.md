# Installation and distribution

## Windows packages

ESTI builds self-contained Windows x64 packages. The per-user installer rejects non-x64 systems and versions before Windows 10. Local verification covers Windows 11 x64. The WinUI preview requires Windows build 19041 or later. See [verification and release](../quality-release.md) for platform coverage and the distinction between the WPF installer and WinUI preview.

Beta 0.1.0-beta.1 offers the standard ESTI setup and a separate ESTI WinUI Beta setup. WinUI Beta has its own install folder and Start menu entry and includes the calculator and SOR reference UI changes. Both can include the AutoCAD companion ZIP when it is supplied at packaging. The beta keeps the shipped workbook format and existing app data location.

- Run the installer to install per user. It creates a Start menu shortcut and registers ESTI as an **Open with** option for `.esti` files. Choose the default app in Windows if desired.
- For silent installation run `ESTI-Setup.exe /S`. To specify a folder, place `/D=absolute-path` last, with no quotes. Wait for the process and check its exit code.
- For repair, close ESTI and rerun the same installer into the existing folder. For an upgrade, first back up the workbook, then run the newer installer into the existing folder. Review the [changelog](../../CHANGELOG.md).
- Use Windows Installed apps or `Uninstall.exe /S` to remove the application. Workbooks and settings are held separately. Copy any workbook stored inside the installation folder before changing it.
- For portable mode, extract the entire archive into a writable folder. Move or copy its `Data` folder and any project folder when refreshing the portable app. Open moved workbooks from their new location.

## Verify and roll back

Compare the SHA-256 sidecar from a trusted distribution channel before running a package. For a signed release, verify Authenticode against the approved signer. See [release engineering](../release/build-and-release.md).

Keep the prior installer and a pre-upgrade workbook backup. Rollback means reinstalling the prior binary and restoring a matching workbook copy when its schema is newer than the older build supports. The installer does not downgrade workbook schemas. [Backup and recovery](backup-and-recovery.md)
