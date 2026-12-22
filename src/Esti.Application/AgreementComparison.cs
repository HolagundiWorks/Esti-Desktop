using Esti.Domain;

namespace Esti.Application;

public enum ComparisonStatus { Compared, NoAgreedRate, NotInAgreement, NotInEstimate, CustomItem }

/// <summary>One agreement item set against what the approved estimate priced for the same SOR work.</summary>
public sealed record ComparisonLine(string SourceId, string Code, string Description, string Unit, decimal? EstimateQuantity,
    decimal? EstimateRate, decimal? EstimateAmount, decimal? AgreedRate, decimal? AgreedAmount, ComparisonStatus Status)
{
    /// <summary>Agreed amount less estimate amount. Negative is a saving.</summary>
    public decimal? Difference => AgreedAmount is { } agreed && EstimateAmount is { } estimate ? agreed - estimate : null;
}

public sealed record AgreementComparison(IReadOnlyList<ComparisonLine> Lines)
{
    public decimal EstimateTotal => Lines.Where(line => line.Status == ComparisonStatus.Compared).Sum(line => line.EstimateAmount ?? 0);
    public decimal AgreedTotal => Lines.Where(line => line.Status == ComparisonStatus.Compared).Sum(line => line.AgreedAmount ?? 0);
    public decimal Difference => AgreedTotal - EstimateTotal;
    public int Count(ComparisonStatus status) => Lines.Count(line => line.Status == status);
}

public static class AgreementComparer
{
    /// <summary>
    /// Matches the approved estimate's SOR works to the agreement by catalogue row id. Estimate quantities and rates are
    /// kept as approved; the agreed rate (override or base) is applied to the same quantity so the two totals are comparable.
    /// Custom estimate items have no SOR row and cannot be agreed here, so they are listed apart.
    /// </summary>
    public static AgreementComparison Compare(ApprovedEstimate estimate, AgreementSchedule agreement)
    {
        var agreed = agreement.Works.ToDictionary(work => work.SourceId, StringComparer.Ordinal);
        var items = estimate.Draft.Items.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var grouped = new Dictionary<string, (string Code, string Description, string Unit, decimal Quantity, decimal Amount, bool Complete)>(StringComparer.Ordinal);
        var lines = new List<ComparisonLine>();
        foreach (var priced in estimate.Pricing.Lines)
        {
            var rowId = items.TryGetValue(priced.ItemId, out var item) ? RowId(estimate, item) : null;
            if (rowId is null)
            {
                lines.Add(new ComparisonLine(priced.ItemId, priced.Code, priced.Description, priced.PricingUnit, priced.PricingQuantity,
                    priced.Rate, priced.Amount, null, null, ComparisonStatus.CustomItem));
                continue;
            }
            grouped.TryGetValue(rowId, out var current);
            var complete = (current == default || current.Complete) && priced.PricingQuantity is not null && priced.Amount is not null;
            grouped[rowId] = (priced.Code, priced.Description, priced.PricingUnit, current.Quantity + (priced.PricingQuantity ?? 0),
                current.Amount + (priced.Amount ?? 0), complete);
        }
        foreach (var (rowId, line) in grouped)
        {
            var rate = line.Quantity == 0 ? (decimal?)null : line.Amount / line.Quantity;
            if (!agreed.TryGetValue(rowId, out var work))
            {
                lines.Add(new ComparisonLine(rowId, line.Code, line.Description, line.Unit, line.Quantity, rate,
                    line.Complete ? line.Amount : null, null, null, ComparisonStatus.NotInAgreement));
                continue;
            }
            var agreedAmount = work.Rate is { } agreedRate && line.Complete ? MoneyRounding.Round(agreedRate * line.Quantity, estimate.Pricing.Policy.Decimals) : (decimal?)null;
            lines.Add(new ComparisonLine(rowId, work.Code, work.Specification, work.Unit, line.Quantity, rate,
                line.Complete ? line.Amount : null, work.Rate, agreedAmount,
                work.Rate is null || !line.Complete ? ComparisonStatus.NoAgreedRate : ComparisonStatus.Compared));
        }
        lines.AddRange(agreement.Works.Where(work => !grouped.ContainsKey(work.SourceId))
            .Select(work => new ComparisonLine(work.SourceId, work.Code, work.Specification, work.Unit, null, null, null,
                work.Rate, null, ComparisonStatus.NotInEstimate)));
        return new AgreementComparison(lines);
    }

    /// <summary>A pinned SOR work records its catalogue row as "source · row id".</summary>
    public static string? RowId(ApprovedEstimate estimate, DraftItem item)
    {
        var resource = estimate.Resources.FirstOrDefault(entry => entry.Id == item.ResourceId && entry.Version == item.ResourceVersion);
        var id = resource?.Source.Split(" · ").LastOrDefault();
        return string.IsNullOrWhiteSpace(id) ? null : id;
    }
}
