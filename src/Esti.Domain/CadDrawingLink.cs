namespace Esti.Domain;

/// <summary>
/// The ARTO CAD Kit takeoff linked to a project: the file the kit's Push command writes beside its drawing. Applying it
/// keeps the estimate <see cref="EstimateId"/> in step. ARTO never opens the drawing itself.
/// </summary>
/// <param name="DrawingPath">The push file. Projects saved by earlier versions hold the DWG path the file sits beside.</param>
/// <param name="OpenWithProject">No longer used; kept so that earlier projects read unchanged.</param>
public sealed record CadDrawingLink(string DrawingPath, bool OpenWithProject = false, string? EstimateId = null,
    string? AppliedHash = null)
{
    public const string PushSuffix = ".esti-push.csv";

    public string PushFile => DrawingPath.EndsWith(PushSuffix, StringComparison.OrdinalIgnoreCase)
        ? DrawingPath : Path.ChangeExtension(DrawingPath, null) + PushSuffix;

    public CadDrawingLink Validated()
    {
        var path = DrawingPath?.Trim() ?? "";
        if (path.Length is 0 or > 1000 || !Path.IsPathFullyQualified(path)
            || !(path.EndsWith(PushSuffix, StringComparison.OrdinalIgnoreCase) || path.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Link the CAD Kit push file (.esti-push.csv) by its full path.");
        return this with { DrawingPath = path };
    }
}
