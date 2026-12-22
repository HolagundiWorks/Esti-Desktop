namespace Esti.Domain;

/// <summary>
/// The Esti CAD Kit drawing linked to a project. The kit's Push command writes <see cref="PushFile"/> next to the drawing,
/// and applying it keeps the estimate <see cref="EstimateId"/> in step with the drawing.
/// </summary>
public sealed record CadDrawingLink(string DrawingPath, bool OpenWithProject = true, string? EstimateId = null,
    string? AppliedHash = null)
{
    public const string PushSuffix = ".esti-push.csv";

    public string PushFile => Path.ChangeExtension(DrawingPath, null) + PushSuffix;

    public CadDrawingLink Validated()
    {
        var path = DrawingPath?.Trim() ?? "";
        if (path.Length is 0 or > 1000 || !Path.IsPathFullyQualified(path)
            || !path.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Link a .dwg drawing by its full path.");
        return this with { DrawingPath = path };
    }
}
