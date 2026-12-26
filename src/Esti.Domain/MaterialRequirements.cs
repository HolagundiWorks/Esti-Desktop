namespace Esti.Domain;

/// <summary>A material an estimate needs, added up over all its priced items.</summary>
public sealed record MaterialRequirement(string ResourceId, string Code, string Name, string Unit, decimal Quantity);

/// <summary>
/// The materials of an estimate. <paramref name="WithoutAnalysis"/> are priced items whose rate has no material
/// breakdown, and <paramref name="NotReady"/> are items without a price; neither is in the quantities.
/// </summary>
public sealed record MaterialList(IReadOnlyList<MaterialRequirement> Materials, IReadOnlyList<PricedLine> WithoutAnalysis,
    IReadOnlyList<PricedLine> NotReady);

public static class MaterialRequirements
{
    /// <summary>Adds up the materials in the rate analyses. Labour and machinery are left out.</summary>
    public static MaterialList For(PricedEstimate estimate, IReadOnlyList<WorkDefinition> resources)
    {
        var known = resources.ToDictionary(item => (item.Id, item.Version));
        var materials = estimate.Lines.SelectMany(line => line.Resources)
            .Where(use => known.GetValueOrDefault((use.ResourceId, use.Version))?.Catalogue == "Materials")
            // Versions of one material differ in rate, not in what has to be bought.
            .GroupBy(use => (use.ResourceId, use.Unit))
            .Select(group =>
            {
                var latest = known[(group.Key.ResourceId, group.Max(use => use.Version))];
                return new MaterialRequirement(group.Key.ResourceId, latest.Code, latest.Name, group.Key.Unit, group.Sum(use => use.Quantity));
            })
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        return new(materials,
            // A line covered by another item's rate has no amount of its own and no materials to list.
            estimate.Lines.Where(line => line.Amount is > 0 && line.Resources.Count == 0).ToArray(),
            estimate.Lines.Where(line => line.Amount is null).ToArray());
    }

    /// <summary>What is still to be bought once issues, open orders and stock in hand are taken off. Never below zero.</summary>
    public static decimal ToOrder(decimal required, decimal issued, decimal onOrder, decimal inStock) =>
        Math.Max(0, Math.Max(0, required - issued) - onOrder - inStock);
}
