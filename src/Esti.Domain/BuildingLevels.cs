namespace Esti.Domain;

public sealed record BuildingLevel(string Id, string Name, decimal ElevationOrOffset, string? ReferenceLevelId);

public sealed record BuildingLevels(string Id, string Name, IReadOnlyList<BuildingLevel> Levels)
{
    public IReadOnlyDictionary<string, decimal> Resolve(decimal datum)
    {
        var resolved = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var level in Levels)
        {
            if (string.IsNullOrWhiteSpace(level.Id) || string.IsNullOrWhiteSpace(level.Name) || resolved.ContainsKey(level.Id))
                throw new ArgumentException("Every level needs a unique ID and a name.");
            if (level.ReferenceLevelId is { } reference && !resolved.ContainsKey(reference))
                throw new ArgumentException($"The reference for {level.Name} must be an earlier level in the same building.");
            resolved.Add(level.Id, level.ReferenceLevelId is { } id
                ? resolved[id] + level.ElevationOrOffset
                : datum + level.ElevationOrOffset);
        }
        return resolved;
    }
}

public sealed record BuildingSetup(decimal Datum, IReadOnlyList<BuildingLevels> Buildings)
{
    public BuildingSetup Validated()
    {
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
