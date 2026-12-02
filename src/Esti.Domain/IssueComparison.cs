namespace Esti.Domain;

public sealed record RevisionDelta(string ItemId, string Description, string Change, decimal? QuantityBefore,
    decimal? QuantityAfter, decimal AmountChange);
public sealed record TenderRate(string ItemId, decimal Rate);
public sealed record TenderLine(string ItemId, string Description, string Status, string Unit, decimal? Rate, decimal? Amount);

public static class IssueComparison
{
    public static IReadOnlyList<RevisionDelta> Compare(ApprovedEstimate before, ApprovedEstimate after)
    {
        if (before.EstimateId != after.EstimateId ||
            before.Pricing.Policy.Currency != after.Pricing.Policy.Currency)
            throw new ArgumentException("Compare revisions of the same estimate and currency.");
        var old = before.Pricing.Lines.ToDictionary(line => line.ItemId);
        var current = after.Pricing.Lines.ToDictionary(line => line.ItemId);
        return old.Keys.Union(current.Keys).Select(id =>
        {
            var a = old.GetValueOrDefault(id);
            var b = current.GetValueOrDefault(id);
            var change = a is null ? "Added" : b is null ? "Removed" :
                a.Description != b.Description || a.Package != b.Package || a.Chapter != b.Chapter || a.QuantityUnit != b.QuantityUnit
                    ? "Scope changed" : a.Quantity != b.Quantity || a.Rate != b.Rate || a.Amount != b.Amount || a.PricingUnit != b.PricingUnit
                        ? "Quantity or pricing changed" : "Unchanged";
            return new RevisionDelta(id,(b ?? a)!.Description,change,a?.Quantity,b?.Quantity,(b?.Amount ?? 0)-(a?.Amount ?? 0));
        }).ToArray();
    }

    public static IReadOnlyList<TenderLine> Tender(ApprovedEstimate issue, IReadOnlyList<TenderRate> returned)
    {
        var rates = new Dictionary<string,decimal>(StringComparer.Ordinal);
        foreach (var row in returned)
            if (string.IsNullOrWhiteSpace(row.ItemId) || row.Rate < 0 || !rates.TryAdd(row.ItemId,row.Rate))
                throw new ArgumentException("Tender rows require unique item IDs and nonnegative rates.");
        var policy = issue.Pricing.Policy;
        var result = issue.Pricing.Lines.Select(line =>
        {
            if (!rates.Remove(line.ItemId,out var rate))
                return new TenderLine(line.ItemId,line.Description,"Missing return",line.PricingUnit,null,null);
            var quantity = MeasurementCalculator.ConvertQuantity(line.Quantity!.Value,line.QuantityUnit,line.PricingUnit);
            return new TenderLine(line.ItemId,line.Description,"Matched",line.PricingUnit,rate,
                decimal.Round(quantity*rate,policy.Decimals,policy.RoundAwayFromZero ? MidpointRounding.AwayFromZero : MidpointRounding.ToEven));
        }).ToList();
        result.AddRange(rates.Select(pair => new TenderLine(pair.Key,"","Unmatched return","",pair.Value,null)));
        return result;
    }
}
