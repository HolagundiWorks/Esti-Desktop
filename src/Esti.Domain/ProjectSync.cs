namespace Esti.Domain;

/// <summary>A wall type used on drawings. Sizes are in millimetres.</summary>
public sealed record StandardWall(string Code, string Material, decimal Core, decimal Finish, decimal Height, string Spec = "");

/// <summary>A door, window, column or beam type. Sizes are in millimetres.</summary>
public sealed record StandardType(string Code, string Kind, decimal Width, decimal Height, decimal Sill, string Spec = "");

/// <summary>What a code on a drawing stands for.</summary>
public sealed record CodeSpecification(string Code, string Description, string Material = "", string Finish = "", string Make = "");

/// <summary>The sizes and specifications ARTO CAD draws to, held for the project.</summary>
public sealed record DrawingStandards(IReadOnlyDictionary<string, decimal> Heights, IReadOnlyList<StandardWall> Walls,
    IReadOnlyDictionary<string, IReadOnlyList<StandardType>> Types, IReadOnlyList<CodeSpecification> Specifications)
{
    public static DrawingStandards Empty { get; } = new(new Dictionary<string, decimal>(), [],
        new Dictionary<string, IReadOnlyList<StandardType>>(), []);

    public DrawingStandards Validated()
    {
        if (Heights is null || Walls is null || Types is null || Specifications is null || Heights.Count > 20 ||
            Walls.Count > 200 || Types.Count > 10 || Types.Values.Any(list => list is null || list.Count > 200) || Specifications.Count > 2_000)
            throw new ArgumentException("The drawing standards are incomplete or too long.");
        if (Heights.Values.Any(value => value is < 0 or > 100_000))
            throw new ArgumentException("Each height must be from 0 to 100,000 mm.");
        foreach (var wall in Walls)
            if (wall is null || !Code(wall.Code) || wall.Core is <= 0 or > 10_000 || wall.Finish is < 0 or > 1_000 || wall.Height is < 0 or > 100_000)
                throw new ArgumentException("Each wall type needs a code and sizes in millimetres.");
        foreach (var type in Types.Values.SelectMany(list => list))
            if (type is null || !Code(type.Code) || type.Width is <= 0 or > 100_000 || type.Height is <= 0 or > 100_000 || type.Sill is < 0 or > 100_000)
                throw new ArgumentException("Each component type needs a code, a width and a height in millimetres.");
        if (Specifications.Any(spec => spec is null || !Code(spec.Code)))
            throw new ArgumentException("Each specification needs a code.");
        return this;
    }

    private static bool Code(string? code) => !string.IsNullOrWhiteSpace(code) && code.Length <= 16;
}

/// <summary>A drawing whose quantities are kept in an estimate.</summary>
public sealed record SyncedDrawing(string DrawingId, string Drawing, string EstimateId, string AppliedHash);

/// <summary>The project's link to the database ARTO CAD makes beside its drawings. See ADR 0053.</summary>
public sealed record ProjectSync(string File)
{
    public const string Extension = ".artodb";
    public DrawingStandards? Standards { get; init; }
    /// <summary>What both applications agreed on at the last sync, to tell which of them has changed since.</summary>
    public IReadOnlyDictionary<string, string>? Base { get; init; }
    public IReadOnlyList<SyncedDrawing>? Drawings { get; init; }

    public ProjectSync Validated()
    {
        var path = File?.Trim() ?? "";
        if (path.Length is 0 or > 1000 || !Path.IsPathFullyQualified(path) || !path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Link an .artodb file by its full path.");
        if (Drawings is { Count: > 500 } || Drawings?.Any(d => d is null || string.IsNullOrWhiteSpace(d.DrawingId)) == true)
            throw new ArgumentException("The linked drawings are incomplete or too many.");
        return this with { File = path, Standards = Standards?.Validated() };
    }
}
