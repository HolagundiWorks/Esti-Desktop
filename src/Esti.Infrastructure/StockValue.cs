namespace Esti.Infrastructure;

/// <summary>
/// What stock is worth at the weighted average of the rates it came in at. The average is for the item across the company,
/// so a transfer between warehouses does not change it. It is a planning figure, not an entry in any accounts.
/// </summary>
public static class StockValue
{
    /// <param name="movements">In the order they were entered.</param>
    public static IReadOnlyDictionary<string, decimal?> AverageRates(IEnumerable<StockMovement> movements)
    {
        var held = new Dictionary<string, (decimal Quantity, decimal? Average)>();
        foreach (var move in movements)
        {
            var (quantity, average) = held.GetValueOrDefault(move.ItemId);
            var after = quantity + move.Quantity;
            // Stock already held at no known rate takes the first rate that becomes known.
            if (move.Quantity > 0 && move.Rate is decimal rate)
                average = average is decimal known ? (quantity * known + move.Quantity * rate) / after : rate;
            held[move.ItemId] = (after, average);
        }
        return held.ToDictionary(pair => pair.Key, pair => pair.Value.Average);
    }
}