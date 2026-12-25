# Backup and recovery

## Company backup

Under **Administration**, choose **Back up company…** and a folder outside the company folder, preferably on another drive. The zip holds `company` (records, databases, logos and rate lists) and `projects`. It does not hold this PC's preferences, the signing and bid keys or the network sharing certificate.

**Daily backup** on the **Database** page: choose a folder and ARTO saves one backup a day while it is open, starting at once. If it was closed for a day, the next backup is made when it opens. The last 14 daily backups are kept; older ones made by the schedule are deleted, and no other file in the folder is touched.

**Restore company…** unpacks a backup into an empty folder you choose and opens it as the company. Nothing already on the PC is replaced. The restored projects are in its `Projects` folder; a bid register from before the restore may still point to the old project files.

When a project is sent back over the network, the earlier server copy is kept in `server-backups` in the company folder. These copies are not removed automatically.

## Project backup

Use **Create backup** for a SQLite snapshot of committed workbook data. Restore into a new `.esti` file and verify the project, estimates, and agreements before replacing any working copy.

The WinUI preview makes a retained recovery copy when a workbook is opened for writing. Find recovery copies in the app data folder under `Recovery`. Use **Restore backup** to open one as a new workbook. A failed checkpoint leaves the previous copy intact and displays a status message. Read-only opens do not create recovery copies.

SQLite transactions protect committed writes. Stale versions are rejected and a writable schema upgrade requires a sibling migration backup. Recovery uses committed data. Unsaved edits depend on the editor's save behaviour. Keep separate backups of office data, rate versions and settings when moving installations. [Workbook format](../workbook-format.md)
