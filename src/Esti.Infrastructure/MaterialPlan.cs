using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>A material of the estimate and the stock item it is bought as, or null when none is linked or their units differ.</summary>
public sealed record MaterialRow(MaterialRequirement Material, StockItem? Item, string Problem);

/// <summary>What one stock item still needs for a project. Stock is everything the company holds, whichever project it was bought for.</summary>
public sealed record MaterialNeed(StockItem Item, decimal Required, decimal Issued, decimal OnOrder, decimal InStock)
{
    public decimal ToOrder => MaterialRequirements.ToOrder(Required, Issued, OnOrder, InStock);
}

public sealed record MaterialPlan(IReadOnlyList<MaterialRow> Materials, IReadOnlyList<MaterialNeed> Needs)
{
    /// <summary>
    /// Matches each material to its linked stock item, or to the one with the same code, and sets what the estimate needs
    /// against what this project was issued and has on order, drafts included, and against the stock in hand.
    /// </summary>
    public static MaterialPlan For(IReadOnlyList<MaterialRequirement> materials, StoresDatabase stores, string projectCode)
    {
        var items = stores.Items();
        var links = stores.MaterialItems();
        var required = new Dictionary<string, decimal>();
        var rows = materials.Select(material =>
        {
            var item = links.TryGetValue(material.ResourceId, out var linked) ? items.FirstOrDefault(value => value.Id == linked)
                : material.Code.Length == 0 ? null : items.FirstOrDefault(value => value.Code.Equals(material.Code, StringComparison.OrdinalIgnoreCase));
            if (item is null) return new MaterialRow(material, null, "Not linked");
            try
            {
                var quantity = MeasurementCalculator.ConvertQuantity(material.Quantity, material.Unit, item.Unit);
                required[item.Id] = required.GetValueOrDefault(item.Id) + quantity;
                return new MaterialRow(material, item, "");
            }
            catch (ArgumentException)
            {
                return new MaterialRow(material, null, $"{item.Code} is kept in {item.Unit}");
            }
        }).ToArray();

        // Without a project code, issues and orders cannot be told apart from those of other projects.
        var issued = projectCode.Length == 0 ? [] : stores.Movements().Where(move => move.Kind == "Issue" && move.ProjectCode == projectCode)
            .GroupBy(move => move.ItemId).ToDictionary(group => group.Key, group => -group.Sum(move => move.Quantity));
        var ordered = projectCode.Length == 0 ? [] : stores.Orders()
            .Where(order => order.ProjectCode == projectCode && order.Status is "Draft" or "Ordered" or "Part received")
            .SelectMany(order => order.Lines).GroupBy(line => line.ItemId).ToDictionary(group => group.Key, group => group.Sum(line => line.Outstanding));
        var stock = stores.Stock().GroupBy(pair => pair.Key.Item).ToDictionary(group => group.Key, group => group.Sum(pair => pair.Value));
        return new(rows, items.Where(item => required.ContainsKey(item.Id)).Select(item => new MaterialNeed(item, required[item.Id],
            issued.GetValueOrDefault(item.Id), ordered.GetValueOrDefault(item.Id), stock.GetValueOrDefault(item.Id))).ToArray());
    }
}