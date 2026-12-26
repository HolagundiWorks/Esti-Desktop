# Troubleshooting

| Symptom | What to do |
| --- | --- |
| Workbook moved | Select its recent entry and use **Open or locate…**. Choose the original workbook at the new path. |
| Workbook is busy or an editor is stale | Let the other operation finish. Reopen the workbook before retrying stale edits. |
| Unsupported workbook schema | Use a newer ARTO build, or restore a backup created before upgrading. |
| Missing RateCard catalogue | Supply only the catalogue files you have rights to use in the documented source folder. Custom item entry and existing workbook pins remain available through their supported screens. |
| Installer cannot replace files | Close ARTO, then rerun the installer into the installed folder. |
| **No answer** from the office server | On the main PC, keep ARTO open with sharing on. Check the address and port, that both PCs are on the same network, and that Windows Firewall allows ARTO. |
| The server's fingerprint has changed | Compare it with **Administration, Network sharing** on the main PC. It changes if the company was restored from a backup or another company is shared. Cancel if they differ. |
| A project was not replaced on the server | The server copy changed after you took it out. Keep your local copy and compare the two. |
| A project stays taken out by someone who is away | An administrator selects it in **Office server** and chooses **Release**. |
| Unexpected WinUI error | Reopen the last saved workbook or restore a checkpoint. Export the diagnostics bundle from **Support and help** and inspect it before sharing. |

See [backup and recovery](backup-and-recovery.md) and the [support policy](../../SUPPORT.md).
