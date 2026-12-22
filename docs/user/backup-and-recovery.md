# Backup and recovery

## Company backup

In Esti Admin, choose **Back up company…** and a folder outside the company folder, preferably on another drive. The zip holds `company` (records, databases, logos and rate lists) and `projects`. It does not hold this PC's preferences or the network sharing certificate. It is not taken automatically.

There is no restore command yet. To restore, extract the contents of `company` into an empty folder and the contents of `projects` into a `Projects` folder inside it, then open that folder from the company name at the bottom of the side panel.

When a project is sent back over the network, the earlier server copy is kept in `server-backups` in the company folder. These copies are not removed automatically.

## Project backup

Use **Create backup** for a SQLite snapshot of committed workbook data. Restore into a new `.esti` file and verify the project, estimates, and agreements before replacing any working copy.

The WinUI preview makes a retained recovery copy when a workbook is opened for writing. Find recovery copies in the app data folder under `Recovery`. Use **Restore backup** to open one as a new workbook. A failed checkpoint leaves the previous copy intact and displays a status message. Read-only opens do not create recovery copies.

SQLite transactions protect committed writes. Stale versions are rejected and a writable schema upgrade requires a sibling migration backup. Recovery uses committed data. Unsaved edits depend on the editor's save behaviour. Keep separate backups of office data, rate versions and settings when moving installations. [Workbook format](../workbook-format.md)
