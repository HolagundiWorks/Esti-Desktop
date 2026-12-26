namespace Esti.Domain;

public enum ProjectDatumReference { NaturalGround, Road, Plinth }

public sealed record ProjectDatumLevels(ProjectDatumReference Reference, decimal NaturalGround, decimal Road, decimal Plinth)
{
    public decimal Elevation(ProjectDatumReference reference) => reference switch
    {
        ProjectDatumReference.NaturalGround => NaturalGround,
        ProjectDatumReference.Road => Road,
        ProjectDatumReference.Plinth => Plinth,
        _ => throw new ArgumentOutOfRangeException(nameof(reference))
    };

    public decimal Datum => Elevation(Reference);
}

public sealed record BuildingLevel(string Id, string Name, decimal ElevationOrOffset, string? ReferenceLevelId)
{
    public int? LevelNumber { get; init; }
    public decimal? LintelHeight { get; init; }
    public bool IsDatumMarker { get; init; }
}

public sealed record BuildingLevels(string Id, string Name, IReadOnlyList<BuildingLevel> Levels)
{
    public static IReadOnlyList<(int Number, decimal Offset, decimal? LintelHeight, bool IsDatumMarker)> GenerateFromPlinth(
        decimal plinthOffset, decimal? plinthLintel, IReadOnlyList<(decimal Height, decimal? Lintel)> above,
        IReadOnlyList<(decimal Height, decimal? Lintel)> below)
    {
        if (plinthLintel is <= 0) throw new ArgumentException("Enter a positive plinth lintel height.");
        var floors = new SortedDictionary<decimal, decimal?> { [plinthOffset] = plinthLintel };
        Add(above, 1);
        Add(below, -1);
        var separateDatum = floors.TryAdd(0, null);
        var zero = floors.Keys.Count(offset => offset < 0);
        return floors.Select((floor, index) => (index - zero, floor.Key, floor.Value, separateDatum && floor.Key == 0)).ToArray();

        void Add(IReadOnlyList<(decimal Height, decimal? Lintel)> steps, int direction)
        {
            var offset = plinthOffset;
            foreach (var (height, lintel) in steps)
            {
                if (height <= 0 || lintel is <= 0)
                    throw new ArgumentException("Enter positive floor-to-floor and lintel heights.");
                offset += direction * height;
                floors.Add(offset, lintel);
            }
        }
    }

    public IReadOnlyDictionary<string, decimal> Resolve(decimal datum)
    {
        var resolved = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var numbered = new SortedDictionary<int, decimal>();
        foreach (var level in Levels)
        {
            if (string.IsNullOrWhiteSpace(level.Id) || string.IsNullOrWhiteSpace(level.Name) || resolved.ContainsKey(level.Id))
                throw new ArgumentException("Every level needs a unique ID and a name.");
            if (level.ReferenceLevelId is { } reference && !resolved.ContainsKey(reference))
                throw new ArgumentException($"The reference for {level.Name} must be an earlier level in the same building.");
            if (level.LintelHeight is <= 0)
                throw new ArgumentException($"The lintel height for {level.Name} must be above its finished floor.");
            if (level.LevelNumber is { } number &&
                (level.ReferenceLevelId is not null || Math.Sign(level.ElevationOrOffset) != Math.Sign(number) ||
                    !numbered.TryAdd(number, level.ElevationOrOffset)))
                throw new ArgumentException($"LVL {number} needs a unique number and an offset on the correct side of the datum.");
            resolved.Add(level.Id, level.ReferenceLevelId is { } id
                ? resolved[id] + level.ElevationOrOffset
                : datum + level.ElevationOrOffset);
        }
        if (numbered.Count > 0)
        {
            if (!numbered.ContainsKey(0) || numbered.Count != (long)numbered.Keys.Last() - numbered.Keys.First() + 1)
                throw new ArgumentException("Numbered levels must be continuous through LVL 0.");
            var offsets = numbered.Values.ToArray();
            if (offsets.Zip(offsets.Skip(1)).Any(pair => pair.First >= pair.Second))
                throw new ArgumentException("Each numbered level must be higher than the level below it.");
        }
        return resolved;
    }
}

public sealed record BuildingSetup(decimal Datum, IReadOnlyList<BuildingLevels> Buildings)
{
    public ProjectDatumLevels? DatumLevels { get; init; }
    public decimal? DefaultLintelHeight { get; init; }
    /// <summary>Sizes a takeoff starts with, in metres. Each measurement can change them.</summary>
    public decimal? DefaultSlabThickness { get; init; }
    public decimal? DefaultFootingDepth { get; init; }

    public BuildingSetup Validated()
    {
        if (DatumLevels is { } references && Datum != references.Datum)
            throw new ArgumentException("The project datum must match the selected survey reference.");
        if (DefaultLintelHeight is <= 0)
            throw new ArgumentException("The default lintel height must be above the finished floor.");
        if (DefaultSlabThickness is <= 0 || DefaultFootingDepth is <= 0)
            throw new ArgumentException("The default slab thickness and footing depth must be above zero.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var building in Buildings)
        {
            if (string.IsNullOrWhiteSpace(building.Id) || string.IsNullOrWhiteSpace(building.Name) || !ids.Add(building.Id))
                throw new ArgumentException("Every building needs a unique ID and a name.");
            building.Resolve(Datum);
        }
        return this;
    }
}
