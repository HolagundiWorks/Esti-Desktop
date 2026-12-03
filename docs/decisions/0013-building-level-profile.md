# ADR 0013 · Building and level setup

Accepted for the first element-first slice. See the [architecture brief](../../ESTI_Developer_Architecture.md).

Store project datum, buildings and named levels as an optional extension to the workbook's existing project profile. Use stable IDs and signed decimal metres. A level holds one offset and optionally references an earlier level in its building. This ordering blocks cycles and cross-building references. Changing the datum or an earlier level changes the resolved elevations without rewriting dependent offsets.

Existing workbooks open without setup or migration. WPF project saves preserve the extension. Project profile saves use the existing transaction and edit version. The WinUI screen edits setup separately from manual estimates or the specification list. Level records do not yet drive estimate quantities. Confirm the element and approval snapshot contracts before adding that dependency.
