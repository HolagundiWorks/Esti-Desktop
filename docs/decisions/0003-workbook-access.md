# ADR 0003 Workbook access and recovery

**Status** Implemented for P1.3.

Keep short SQLite write transactions and optimistic edit versions for project and estimate records. Multiple ESTI sessions can open the same file, work on independent records and see conflicts when saving competing edits. A session-wide writer lease would also serialize independent work and require lifecycle and crash-recovery coordination. Reopen to refresh a stale record. Retry a busy write after the competing transaction ends.

Offer an explicit read-only open and automatically use it for a workbook with the Windows read-only file attribute. Read the project and its estimates in one deferred read transaction. Schema 1 is readable as project metadata with an empty estimate list. Reading either supported schema in this mode skips migrations. Backup remains available.

Writable opens of schema 1 still back up the committed data before migration. A failed migration rolls back. Restore to a new path to inspect the saved state. A backup taken before a failed upgrade can carry the same preexisting schema issue as the original.
