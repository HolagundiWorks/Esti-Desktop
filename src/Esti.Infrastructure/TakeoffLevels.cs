using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>A project level with the heights it predefines.</summary>
/// <param name="Height">Floor to the floor above, in metres; null for the top level.</param>
/// <param name="Lintel">Lintel above the finished floor, in metres.</param>
public sealed record TakeoffLevel(string Name, decimal? Height, decimal? Lintel)
{
    public static IReadOnlyList<TakeoffLevel> Of(BuildingSetup? setup)
    {
        if (setup is null) return [];
        var levels = new List<TakeoffLevel>();
        foreach (var building in setup.Buildings)
        {
            var elevations = building.Resolve(setup.Datum);
            var floors = building.Levels.Where(level => !level.IsDatumMarker).OrderBy(level => elevations[level.Id]).ToArray();
            for (var i = 0; i < floors.Length; i++)
                levels.Add(new(setup.Buildings.Count > 1 ? $"{building.Name}, {floors[i].Name}" : floors[i].Name,
                    i + 1 < floors.Length ? elevations[floors[i + 1].Id] - elevations[floors[i].Id] : null,
                    floors[i].LintelHeight ?? setup.DefaultLintelHeight));
        }
        return levels;
    }

    /// <summary>The project's usual size for a field of an item, or null when it has none. An excavation is not as deep as a footing.</summary>
    public static decimal? UsualSize(BuildingSetup? setup, DraftItem item, string field) => (item.Template, field) switch
    {
        ("slab", "Thickness") => setup?.DefaultSlabThickness,
        ("excavation", "Depth") when !new[] { "excavat", "earth work", "earthwork", "trench" }
            .Any(word => item.Description.Contains(word, StringComparison.OrdinalIgnoreCase)) => setup?.DefaultFootingDepth,
        _ => null
    };
}
