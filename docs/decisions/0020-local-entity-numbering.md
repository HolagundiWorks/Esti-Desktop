# ADR 0020 · Local entity numbering

WinUI allocates display numbers for new projects, clients and contractors. A project uses `PRJ-YYYY-NNNN` and restarts at the beginning of the local calendar year. Clients and contractors use lifetime sequences `CLT-NNNNN` and `CTR-NNNNN`. Projects keep their workbook ID. New office records receive a UUID independently of the display number. Directory snapshots retain the UUID, number and external reference.

The local numbering database records series configuration, scope, counters and allocations. An immediate SQLite transaction reserves a unique number before the separately stored workbook or office directory is written. A failed save can leave an unused reservation, which is retained to prevent reuse. Successful saves attach the record UUID to the allocation. Opening an existing project registers its known `PRJ-` reference without changing it.

The registry is local to the installation's data folder. Independent offline copies can produce the same display number. Archive or exchange keeps the UUID and existing reference. A distributed reconciliation mechanism, a protected configuration editor and migration of remaining master entity workflows require separate implementation. Existing records keep their current reference fields.
