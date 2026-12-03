namespace Esti.Domain;

public sealed record WallOpeningType(string Id, string Name, decimal RoughWidthMetres, decimal RoughHeightMetres)
{
    public WallOpeningType Validated()
    {
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Name) || RoughWidthMetres <= 0 || RoughHeightMetres <= 0)
            throw new ArgumentException("Enter a type name and positive rough dimensions.");
        return this;
    }
}

public sealed record WallOpening(string Id, string Mark, decimal OffsetMetres, decimal SillMetres,
    decimal RoughWidthMetres, decimal RoughHeightMetres, string MeasurementSource)
{
    public const int MaximumPerWall = 250;
    public string? TypeId { get; init; }

    public static void ValidateSchedule(IReadOnlyList<WallOpening> openings)
    {
        if (openings.Count > MaximumPerWall)
            throw new ArgumentException($"A wall may have up to {MaximumPerWall} positioned openings.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var marks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in openings)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id)
                || string.IsNullOrWhiteSpace(item.Mark) || !marks.Add(item.Mark.Trim())
                || string.IsNullOrWhiteSpace(item.MeasurementSource))
                throw new ArgumentException("Each opening needs a unique mark and a measurement source.");
            if (item.OffsetMetres < 0 || item.SillMetres < 0 || item.RoughWidthMetres <= 0 || item.RoughHeightMetres <= 0)
                throw new ArgumentException($"Opening {item.Mark} requires nonnegative offsets and positive rough dimensions.");
        }
    }

    public static decimal DeductionArea(IReadOnlyList<WallOpening> openings, decimal wallLength, decimal wallHeight)
    {
        ValidateSchedule(openings);
        decimal area = 0;
        for (var index = 0; index < openings.Count; index++)
        {
            var item = openings[index];
            if (item.OffsetMetres > wallLength - item.RoughWidthMetres || item.SillMetres > wallHeight - item.RoughHeightMetres)
                throw new ArgumentException($"Opening {item.Mark} extends beyond the host wall.");
            var right = item.OffsetMetres + item.RoughWidthMetres;
            var head = item.SillMetres + item.RoughHeightMetres;
            for (var earlier = 0; earlier < index; earlier++)
            {
                var other = openings[earlier];
                if (item.OffsetMetres < other.OffsetMetres + other.RoughWidthMetres && other.OffsetMetres < right
                    && item.SillMetres < other.SillMetres + other.RoughHeightMetres && other.SillMetres < head)
                    throw new ArgumentException($"Openings {other.Mark} and {item.Mark} overlap.");
            }
            area += item.RoughWidthMetres * item.RoughHeightMetres;
        }
        return area;
    }
}
