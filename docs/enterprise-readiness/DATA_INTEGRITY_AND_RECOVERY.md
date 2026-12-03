# Data integrity and recovery

The workbook format and migrations are specified in [Workbook format](../workbook-format.md).

## How data is written

| Store | Write method | Crash behaviour |
| --- | --- | --- |
| Project workbook (`.esti`) | SQLite transaction per operation, with foreign keys on and SQLite's default rollback journal and full sync | An interrupted write rolls back on next open; committed data survives power loss |
| Concurrent edits | Optimistic versions on project, drafts, agreements and bills | A stale save is rejected with "reopen" instead of overwriting newer work |
| Schema upgrade | Sibling `.schema<N>.<id>.estibak` copy before upgrade, then one transaction | Failed upgrade leaves the original and the backup |
| `office.json` | Temporary file, then atomic move | Old or new file, never a partial one |
| Reports and packages | Temporary file beside the destination, then move | No half-written outputs |
| Approved estimates and final RA bills | Immutable snapshots with their priced lines | Later edits cannot change certified figures |

## Damage handling

- **Integrity check:** a workbook that fails `PRAGMA quick_check`, has the wrong application ID or uses an unknown schema is refused before editing.
- **Damaged payloads:** a stored JSON payload that is malformed or null raises a "damaged" error naming the part. Before ER-08 this surfaced as a crash later on.
- **Unexpected errors:** these are logged and shown without closing ESTI (ER-02). An unsaved editor stays on screen so the user can save again.

## Recovery options

- **Create backup:** saves a consistent SQLite backup, even while the project is open.
- **Restore backup:** creates a new project file from a backup.
- **Project packages:** copy a workbook between machines with a hash check.
- **Upgrade backups:** keep the pre-upgrade state of every older project opened for writing.

## Verified by tests

| Behaviour | Test |
| --- | --- |
| Upgrade from schemas 1, 2, 6, 7 and 8 with backup | `ProjectWorkbookTests`, `RaBillTests.UpgradesSchemaEightBeforeBilling` |
| Stale save rejection | `ProjectWorkbookTests.RejectsSavingAStaleCopy`, bill and agreement revision tests |
| Final bill immutability | `RaBillTests.RejectsInvalidBillsAndKeepsFinalBillsIntact` |
| Damaged payload reporting | `ProjectWorkbookTests.DamagedStoredPayloads…`, `DamagedDraftPayload…` |
| Atomic export (an output kept on validation failure) | `IssueAndTakeoffTests.ExportsReconcileAndUnpricedFormatsOmitPricing` |

## Not verified

- **Power-cut and disk-full behaviour:** relies on SQLite's documented guarantees and was not simulated.
- **Office directory recovery:** a damaged `office.json` has no automatic recovery (ER-20).
