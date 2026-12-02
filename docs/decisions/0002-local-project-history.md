# ADR 0002 Local preferences and project history

**Status** Implemented for P1.2, 1 December 2026.

Store recent workbook paths, names, project IDs and the remember-history preference in a per-user SQLite file under `%LOCALAPPDATA%/ESTI/preferences.sqlite`. This reuses the existing storage provider and supports transactional changes across running instances. Keeping this data outside the workbook allows projects to move between machines without sharing workstation history.

Remember projects by default. Disabling the preference clears the list atomically. A successful open or save refreshes the entry. Locating a moved workbook checks its project ID before replacing the old entry. Archiving removes only the local entry.

Save As publishes a consistent SQLite snapshot to a new path after assigning a new project identity, relinking estimates and applying the current project details. Restore keeps snapshot identity. This decision covers settings and recent projects. D-01 remains open for the resource library.
