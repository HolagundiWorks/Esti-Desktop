namespace Esti.Domain;

public sealed record ElementFamily(string Id, string Name, string Group);
public sealed record CustomScopeItem(string Id, string Name, MeasuredElementKind Geometry)
{
    public const string Group = "Custom project items";
    public string Template => Geometry == MeasuredElementKind.RectangularSlab ? "volume" : "area";
}

public sealed record ElementCatalogue(int SchemaVersion, string Id, int Version, string Source,
    string Licence, IReadOnlyList<ElementFamily> Families)
{
    public ElementCatalogue Validated()
    {
        if (SchemaVersion != 1 || Version < 1 || string.IsNullOrWhiteSpace(Id) ||
            string.IsNullOrWhiteSpace(Source) || string.IsNullOrWhiteSpace(Licence) ||
            Families is not { Count: > 0 and <= 100 })
            throw new ArgumentException("Invalid element catalogue metadata or family count.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var family in Families)
            if (family is null || string.IsNullOrWhiteSpace(family.Id) || string.IsNullOrWhiteSpace(family.Name) ||
                string.IsNullOrWhiteSpace(family.Group) || !ids.Add(family.Id))
                throw new ArgumentException("Element families need unique IDs, names and groups.");
        return this;
    }
}

public sealed record FamilySelection(string FamilyId, bool Enabled, string? SpecificationSourceId)
{
    public IReadOnlyList<string>? AllowedSpecificationSourceIds { get; init; }

    public bool AllowsSpecification(string sourceId) =>
        AllowedSpecificationSourceIds is null || AllowedSpecificationSourceIds.Contains(sourceId, StringComparer.Ordinal);
}

public sealed record FamilySpecificationOverride(string FamilyId, string BuildingId, string? LevelId, string? SourceId);

public enum SpecificationScope { Project, Building, Level, ElementType, ElementInstance }

public sealed record ElementSpecificationSelection(string? SourceId);

public sealed record EffectiveFamilySpecification(string? SourceId, SpecificationScope Scope);

public sealed record ElementSetup(string CatalogueId, int CatalogueVersion, IReadOnlyList<FamilySelection> Families)
{
    public IReadOnlyList<FamilySpecificationOverride>? SpecificationOverrides { get; init; }
    public IReadOnlyList<CustomScopeItem>? CustomItems { get; init; }

    public ElementSetup Upgrade(ElementCatalogue current, ElementCatalogue target)
    {
        if (CatalogueId != current.Id || CatalogueVersion != current.Version || target.Id != CatalogueId ||
            target.Version != CatalogueVersion + 1 ||
            current.Families.Any(family => target.Families.All(item => item.Id != family.Id)) ||
            Families.Any(family => current.Families.All(item => item.Id != family.FamilyId) &&
                (CustomItems ?? []).All(item => item.Id != family.FamilyId)))
            throw new InvalidOperationException("The selected catalogue cannot preserve the project's existing element families.");
        return this with { CatalogueVersion = target.Version };
    }

    public ElementSetup Validated(BuildingSetup? buildingSetup)
    {
        if (string.IsNullOrWhiteSpace(CatalogueId) || CatalogueVersion < 1 || Families is not { Count: <= 100 })
            throw new ArgumentException("Invalid element catalogue selection.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var family in Families)
            if (family is null || string.IsNullOrWhiteSpace(family.FamilyId) || !ids.Add(family.FamilyId) ||
                family.SpecificationSourceId is { } source &&
                    (string.IsNullOrWhiteSpace(source) || !family.AllowsSpecification(source)) ||
                family.AllowedSpecificationSourceIds is { } allowed &&
                    (allowed.Any(string.IsNullOrWhiteSpace) || allowed.Distinct(StringComparer.Ordinal).Count() != allowed.Count))
                throw new ArgumentException("Each family needs a unique ID and a valid specification reference.");
        var customIds = new HashSet<string>(StringComparer.Ordinal);
        var customNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in CustomItems ?? [])
            if (item is null || string.IsNullOrWhiteSpace(item.Id) || !item.Id.StartsWith("custom-item-", StringComparison.Ordinal) ||
                !ids.Contains(item.Id) || !customIds.Add(item.Id) || string.IsNullOrWhiteSpace(item.Name) ||
                !customNames.Add(item.Name) ||
                item.Geometry is not (MeasuredElementKind.RectangularSlab or MeasuredElementKind.AcpPanel))
                throw new ArgumentException("Custom items require unique names, linked scope records and a supported measurement basis.");
        if (SpecificationOverrides is { Count: > 10_000 })
            throw new ArgumentException("A project may have up to 10,000 specification overrides.");
        var scopes = new HashSet<(string Family, string Building, string? Level)>();
        var buildings = (buildingSetup?.Buildings ?? []).ToDictionary(building => building.Id, StringComparer.Ordinal);
        foreach (var entry in SpecificationOverrides ?? [])
        {
            if (entry is null || !ids.Contains(entry.FamilyId) || string.IsNullOrWhiteSpace(entry.BuildingId) ||
                !buildings.TryGetValue(entry.BuildingId, out var building) ||
                (entry.LevelId is { } level && !building.Levels.Any(candidate => candidate.Id == level)) ||
                (entry.SourceId is { } source && string.IsNullOrWhiteSpace(source)) ||
                !scopes.Add((entry.FamilyId, entry.BuildingId, entry.LevelId)))
                throw new ArgumentException("Specification overrides must reference unique, existing family and building scopes.");
        }
        return this;
    }

    public EffectiveFamilySpecification ResolveSpecification(string familyId, string? buildingId, string? levelId)
    {
        var entries = SpecificationOverrides ?? [];
        if (buildingId is not null)
        {
            if (levelId is not null && entries.FirstOrDefault(entry =>
                entry.FamilyId == familyId && entry.BuildingId == buildingId && entry.LevelId == levelId) is { } level)
                return new(level.SourceId, SpecificationScope.Level);
            if (entries.FirstOrDefault(entry =>
                entry.FamilyId == familyId && entry.BuildingId == buildingId && entry.LevelId is null) is { } building)
                return new(building.SourceId, SpecificationScope.Building);
        }
        return new(Families.FirstOrDefault(family => family.FamilyId == familyId)?.SpecificationSourceId, SpecificationScope.Project);
    }
}
