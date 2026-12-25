# Installation and distribution

## Windows packages

ARTO builds self-contained Windows x64 packages. The per-user installer rejects non-x64 systems and versions before Windows 10. Local verification covers Windows 11 x64. The WinUI preview requires Windows build 19041 or later. See [verification and release](../quality-release.md) for platform coverage and the distinction between the WPF installer and WinUI preview.

Use the **ARTO WinUI Beta** or **Hospet Zoning Regulations** Windows x64 setup for the product you want. Each has its own installation directory, Start menu entry and uninstall entry. ARTO owns the .esti file association and includes **Zoning regulations** in its navigation. The standalone tools can be installed alongside ARTO. Selected ARTO releases include offline help, the catalogue CSVs and the hcwCAD-KIT archive under `CAD-KIT`. See the [qualification record](../testing/FINAL_RELEASE_QUALIFICATION.md) for package checks and remaining release gates.

### The two office applications

| Setup | Installs | Data |
| --- | --- | --- |
| ARTO | Estimating, drawing takeoff, tendering, billing checks and administration | `%LOCALAPPDATA%\ESTI` |
| COBIT | The contractor's edition, with its own administration | `%LOCALAPPDATA%\ESTI-Builder` |

ARTO was called ESTI, and COBIT was called ESTI-Builder. The data folders keep those names. Installing over an earlier version keeps your data and replaces its Start menu entry.

ARTO Admin and ARTO Takeoff are now part of ARTO. Close them before you install ARTO: its installer removes both and keeps all company data. If you only use COBIT, uninstall ARTO Admin yourself under Windows Installed apps.

To share projects, start sharing on the PC that holds the company ([how](manual.md#sharing-projects-on-the-office-network)) and allow it in Windows Firewall on private networks. It uses TCP port 47510 unless you change it. Do not forward that port to the internet.

- Run the installer to install per user. It creates a Start menu shortcut and an **Open with** option for `.esti` files. The WinUI candidate uses a separate entry, so you can select either installed host without changing the default.
- For silent installation run `ESTI-WinUI-1.0.2-beta.8-Setup-x64.exe /S`. To specify a folder, place `/D=absolute-path` last, with no quotes. Wait for the process and check its exit code.
- For repair, close ARTO and rerun the same installer into the existing folder. For an upgrade, first back up the workbook, then run the newer installer into the existing folder. Review the [changelog](../../CHANGELOG.md).
- Use Windows Installed apps or `Uninstall.exe /S` to remove the application. Workbooks and settings are held separately. Copy any workbook stored inside the installation folder before changing it.
- For portable mode, extract the entire archive into a writable folder. Move or copy its `Data` folder and any project folder when refreshing the portable app. Open moved workbooks from their new location.

## Verify and roll back

Compare the SHA-256 sidecar from a trusted distribution channel before running a package. For a signed release, verify Authenticode against the approved signer. See [release engineering](../release/build-and-release.md).

Keep the prior installer and a pre-upgrade workbook backup. Rollback means reinstalling the prior binary and restoring a matching workbook copy when its schema is newer than the older build supports. The installer does not downgrade workbook schemas. [Backup and recovery](backup-and-recovery.md)
