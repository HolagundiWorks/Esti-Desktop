# ADR 0013 · Building and level setup

Accepted for the first element-first slice. See the [architecture brief](../reference/ESTI-Developer-Architecture.md).

Store project datum, buildings and named levels as an optional extension to the workbook's existing project profile. Use stable IDs and signed decimal metres. A level holds one offset and optionally references an earlier level in its building. This ordering blocks cycles and cross-building references. Changing the datum or an earlier level changes the resolved elevations without rewriting dependent offsets.

Existing workbooks open without setup or migration. WPF project saves preserve the extension. Project profile saves use the existing transaction and edit version. The measured-element workflow resolves the saved levels for its calculations. Existing estimate snapshots retain the previously saved quantities.

The optional surveyed setup stores Natural Ground, Road and Plinth elevations against a common benchmark. The selected elevation becomes the numeric project datum and LVL 0. Numbered levels keep signed offsets relative to LVL 0. Re-generating counts keeps existing numbered level IDs and protects levels referenced by project records. Lintel heights are measured above the finished floor and can inherit the project default or use a per-level override.

The WinUI editor displays the three references as signed offsets and preserves the stored benchmark when converting them back to elevations. Floor generation accumulates intervals from plinth. Numbered levels follow elevation order through zero. A datum-only row is marked separately so reopening the workbook does not count it as a floor.
