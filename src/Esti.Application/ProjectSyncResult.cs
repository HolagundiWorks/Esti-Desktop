using Esti.Domain;

namespace Esti.Application;

/// <summary>What a sync did: the project as it now is, and what changed in it.</summary>
public sealed record ProjectSyncResult(Project Project, IReadOnlyList<string> Changes, int RowsWritten);
