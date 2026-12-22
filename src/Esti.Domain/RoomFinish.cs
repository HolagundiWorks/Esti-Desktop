namespace Esti.Domain;

public enum RoomFinishSurface { Floor, Ceiling }

/// <summary>A further layer laid over the same net area as its room finish, such as screed or waterproofing under tiling.</summary>
public sealed record RoomFinishLayer(string Id, string Name, string SpecificationSourceId);

public sealed record RoomFinish(string Id, string Room, string BuildingId, string LevelId, RoomFinishSurface Surface,
    decimal GrossArea, decimal ExcludedArea, string SpecificationSourceId, string Source)
{
    public decimal NetArea => GrossArea - ExcludedArea;
    public const int MaximumLayers = 10;
    /// <summary>Layers beyond the main specification. Each is measured over <see cref="NetArea"/> and billed separately.</summary>
    public IReadOnlyList<RoomFinishLayer>? Layers { get; init; }

    private bool ValidLayers()
    {
        if (Layers is null) return true;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return Layers.Count <= MaximumLayers && Layers.All(layer => layer is not null && !string.IsNullOrWhiteSpace(layer.Id) &&
            ids.Add(layer.Id) && !string.IsNullOrWhiteSpace(layer.Name) && names.Add(layer.Name.Trim()) &&
            !string.IsNullOrWhiteSpace(layer.SpecificationSourceId));
    }

    public static IReadOnlyList<RoomFinish>? Validate(IReadOnlyList<RoomFinish>? finishes, BuildingSetup? setup)
    {
        if (finishes is null) return null;
        if (finishes.Count > 10_000) throw new ArgumentException("A project may have up to 10,000 room finishes.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var slots = new HashSet<(string Building, string Level, string Room, RoomFinishSurface Surface)>();
        var levels = (setup?.Buildings ?? []).SelectMany(building => building.Levels.Select(level => (building.Id, level.Id))).ToHashSet();
        foreach (var finish in finishes)
            if (finish is null || string.IsNullOrWhiteSpace(finish.Id) || !ids.Add(finish.Id) ||
                string.IsNullOrWhiteSpace(finish.Room) || !Enum.IsDefined(finish.Surface) ||
                !levels.Contains((finish.BuildingId, finish.LevelId)) ||
                !slots.Add((finish.BuildingId, finish.LevelId, finish.Room.Trim().ToUpperInvariant(), finish.Surface)) ||
                finish.GrossArea <= 0 || finish.ExcludedArea < 0 || finish.ExcludedArea > finish.GrossArea ||
                string.IsNullOrWhiteSpace(finish.SpecificationSourceId) || string.IsNullOrWhiteSpace(finish.Source) || !finish.ValidLayers())
                throw new ArgumentException("Enter one finish per room surface, an existing location, valid areas, a specification and source, and uniquely named layers.");
        return finishes;
    }
}
