namespace Esti.Domain;

public sealed record ElementFamily(string Id, string Name, string Group);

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

public sealed record FamilySelection(string FamilyId, bool Enabled, string? SpecificationSourceId);

public sealed record ElementSetup(string CatalogueId, int CatalogueVersion, IReadOnlyList<FamilySelection> Families)
{
    public ElementSetup Validated()
    {
        if (string.IsNullOrWhiteSpace(CatalogueId) || CatalogueVersion < 1 || Families is not { Count: <= 100 })
            throw new ArgumentException("Invalid element catalogue selection.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var family in Families)
            if (family is null || string.IsNullOrWhiteSpace(family.FamilyId) || !ids.Add(family.FamilyId) ||
                family.SpecificationSourceId is { } source && string.IsNullOrWhiteSpace(source))
                throw new ArgumentException("Each family needs a unique ID and a valid specification reference.");
        return this;
    }

}
