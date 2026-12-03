namespace Esti.Domain;

public enum RoomFinishSurface { Floor, Ceiling }

public sealed record RoomFinish(string Id, string Room, string BuildingId, string LevelId, RoomFinishSurface Surface,
    decimal GrossArea, decimal ExcludedArea, string SpecificationSourceId, string Source)
{
    public decimal NetArea => GrossArea - ExcludedArea;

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
                string.IsNullOrWhiteSpace(finish.SpecificationSourceId) || string.IsNullOrWhiteSpace(finish.Source))
                throw new ArgumentException("Enter one finish per room surface, an existing location, valid areas, and a specification and source.");
        return finishes;
    }
}
