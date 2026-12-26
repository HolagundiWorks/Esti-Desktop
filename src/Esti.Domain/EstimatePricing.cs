using System.Globalization;

namespace Esti.Domain;

/// <summary>ARTO prices in Indian rupees only. The stored code stays INR so existing workbooks and exchange files keep their format.</summary>
public static class Rupee
{
    public const string Code = "INR";
    public const string Symbol = "₹";
    public const string Name = "Indian rupee (₹)";
}

public sealed record PricingPolicy(string Currency = Rupee.Code, int Decimals = 2)
{
    /// <summary>The SOR rate version new work items are priced from, such as 2026-Q1. Empty in older estimates.</summary>
    public string RateVersion { get; init; } = "";
}
/// <summary>
/// The one rounding rule for money: a half rounds up (away from zero). Estimates, agreements, tenders and RA bills all use
/// it, so the same quantity at the same rate gives the same amount everywhere.
/// </summary>
public static class MoneyRounding
{
    public static decimal Round(decimal value, int decimals = 2) => decimal.Round(value, decimals, MidpointRounding.AwayFromZero);
}

public sealed record RateComponent(string ResourceId, long Version, decimal Consumption, string Unit)
{
    public string? NestedItemId { get; init; }
}
public sealed record RateMarkup(string Name, decimal Percent);
public sealed record ItemPricing(decimal? ManualRate, string Reason, decimal Basis, IReadOnlyList<RateComponent> Components,
    IReadOnlyList<RateMarkup> Markups)
{
    public string? ManualUnit { get; init; }
}
public sealed record PricedLine(string ItemId, string Package, string Chapter, string Code, string Description,
    string QuantityUnit, decimal? Quantity, string PricingUnit, decimal? Rate, decimal? Amount, string Status,
    IReadOnlyList<ComponentUse> Resources)
{
    public decimal? PricingQuantity => Amount is not null && Quantity is decimal quantity
        ? MeasurementCalculator.ConvertQuantity(quantity, QuantityUnit, PricingUnit) : null;
}
public sealed record ComponentUse(string ResourceId, long Version, string Description, decimal Quantity, string Unit);
public sealed record PricedEstimate(PricingPolicy Policy, IReadOnlyList<PricedLine> Lines, decimal? Total)
{
    public bool CanApprove => Lines.Count > 0 && Total.HasValue;
}

public static class EstimatePricing
{
    private sealed record Quote(decimal Rate, string Unit, IReadOnlyList<ComponentUse> Resources, IReadOnlySet<string> Markups);
    public static PricedEstimate Calculate(DraftEstimate draft, IReadOnlyList<WorkDefinition> resources)
    {
        var policy = draft.PricingPolicy;
        if (policy.Currency != Rupee.Code)
            throw new ArgumentException($"Prices are in {Rupee.Name} only.");
        if (policy.Decimals is < 0 or > 6)
            throw new ArgumentException("Enter a precision from zero to six.");

        var pinned = resources.ToDictionary(r => (r.Id, r.Version));
        var items = draft.Items.ToDictionary(item => item.Id);
        var active = new HashSet<string>();
        var quotes = new Dictionary<string, Quote>();
        var lines = draft.Items.Select(Price).ToArray();
        decimal? total = null;
        if (lines.Length > 0 && lines.All(line => line.Amount.HasValue))
        {
            try { total = lines.Sum(line => line.Amount!.Value); }
            catch (OverflowException) { }
        }
        return new(policy, lines, total);

        WorkDefinition? Definition(DraftItem item) => item.ResourceId is null ? null :
            pinned.GetValueOrDefault((item.ResourceId, item.ResourceVersion ?? 0));

        PricedLine Price(DraftItem item)
        {
            var unit = MeasurementTemplate.Find(item.Template).Unit;
            var quantity = MeasurementCalculator.Calculate(item);
            var definition = Definition(item);
            var quote = default(Quote);
            PricedLine Line(string status, decimal? amount = null, IReadOnlyList<ComponentUse>? use = null) =>
                new(item.Id, item.Package, item.Chapter, definition?.Code ?? "", item.Description, unit,
                    quantity.Net, quote?.Unit ?? unit, quote?.Rate, amount, status, use ?? []);
            if (quantity.Diagnostic is not null || quantity.Net is not decimal net)
                return Line(quantity.Diagnostic ?? "Incomplete measurements.");
            if (item.CoveredBy is { } coverage)
            {
                if (string.IsNullOrWhiteSpace(coverage.Reference) || string.IsNullOrWhiteSpace(coverage.CoveringItemId) ||
                    coverage.CoveringItemId == item.Id || !items.TryGetValue(coverage.CoveringItemId, out var covering) ||
                    covering.CoveredBy is not null)
                    return Line("Confirm a direct composite rate item and coverage reference.");
                var coveringPrice = Price(covering);
                return coveringPrice.Amount.HasValue
                    ? Line($"Included in {covering.Description} · {coverage.Reference}", 0)
                    : Line($"Resolve the covering rate and quantity for {covering.Description}.");
            }
            if (item.RateType is RateType.WithMaterial or RateType.LabourOnly && definition is not null
                && item.Pricing is not ({ ManualRate: not null } or { Components.Count: > 0 }))
                return Line($"Enter a rate for {item.RateType.Value.Label().ToLowerInvariant()}: the SOR rate is for the complete item.");
            try
            {
                quote = QuoteItem(item);
                var billingQuantity = MeasurementCalculator.ConvertQuantity(net, unit, quote.Unit);
                var amount = MoneyRounding.Round(billingQuantity * quote.Rate, policy.Decimals);
                return Line("Ready", amount, quote.Resources.Select(use => use with
                    { Quantity = use.Quantity * billingQuantity }).ToArray());
            }
            catch (Exception error) when (error is ArgumentException or OverflowException)
            {
                return Line(error is OverflowException ? "Pricing exceeds decimal range." : error.Message);
            }
        }

        Quote QuoteItem(DraftItem item)
        {
            if (quotes.TryGetValue(item.Id, out var known)) return known;
            if (active.Count >= 64) throw new ArgumentException("Rate analysis exceeds 64 levels.");
            if (!active.Add(item.Id)) throw new ArgumentException("Circular rate analysis.");
            try
            {
                var unit = MeasurementTemplate.Find(item.Template).Unit;
                var settings = item.Pricing;
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                decimal rate;
                Dictionary<(string Id,long Version,string Description,string Unit),decimal> use = [];
                if (settings is { Components.Count: > 0 })
                {
                    if (settings.Basis <= 0) throw new ArgumentException("Enter a positive analysis output basis.");
                    if (settings.ManualRate is not null) throw new ArgumentException("Choose either a manual rate or component analysis.");
                    decimal cost = 0;
                    foreach (var component in settings.Components)
                    {
                        if (component.Consumption <= 0) throw new ArgumentException("Component consumption must be positive.");
                        if (component.NestedItemId is { } itemId)
                        {
                            if (!items.TryGetValue(itemId, out var nested))
                                throw new ArgumentException("A nested analysis item is missing.");
                            var sub = QuoteItem(nested);
                            var consumed = MeasurementCalculator.ConvertQuantity(component.Consumption, component.Unit, sub.Unit);
                            cost += consumed * sub.Rate;
                            names.UnionWith(sub.Markups);
                            foreach (var resource in sub.Resources) RecordUse(resource, consumed, settings.Basis);
                        }
                        else
                        {
                            if (!pinned.TryGetValue((component.ResourceId, component.Version), out var resource))
                                throw new ArgumentException("A rate component is no longer pinned.");
                            if (resource.Catalogue is not ("Materials" or "Labour" or "Machinery"))
                                throw new ArgumentException("Select material, labour or machinery for a pinned component.");
                            var billingUnit = string.IsNullOrWhiteSpace(resource.Unit) ? component.Unit : resource.Unit;
                            if (string.IsNullOrWhiteSpace(billingUnit)) throw new ArgumentException("Enter an explicit component billing unit.");
                            var consumed = MeasurementCalculator.ConvertQuantity(component.Consumption, component.Unit, billingUnit);
                            cost += consumed * ReadRate(resource);
                            RecordUse(new(resource.Id, resource.Version, resource.Name, 1, billingUnit), consumed, settings.Basis);
                        }
                    }
                    foreach (var markup in settings.Markups)
                    {
                        if (string.IsNullOrWhiteSpace(markup.Name) || !names.Add(markup.Name.Trim()) || markup.Percent < -100)
                            throw new ArgumentException("Use distinct markup names across the analysis and its nested rates and percentages of at least -100.");
                        cost += cost * markup.Percent / 100;
                    }
                    rate = cost / settings.Basis;
                }
                else if (settings?.ManualRate is decimal manual)
                {
                    if (manual < 0 || string.IsNullOrWhiteSpace(settings.Reason))
                        throw new ArgumentException("Manual rates require a nonnegative amount and a reason.");
                    rate = manual;
                    if (!string.IsNullOrWhiteSpace(settings.ManualUnit))
                    {
                        var manualUnit = settings.ManualUnit.Trim();
                        MeasurementCalculator.ConvertQuantity(1, unit, manualUnit);
                        unit = manualUnit;
                    }
                }
                else if (Definition(item) is { } definition)
                {
                    rate = ReadRate(definition);
                    unit = definition.Unit;
                }
                else throw new ArgumentException("Rate missing.");
                if (rate == 0 && string.IsNullOrWhiteSpace(settings?.Reason))
                    throw new ArgumentException("Zero rate requires a reason.");
                var quote = new Quote(rate, unit, use.Select(pair => new ComponentUse(pair.Key.Id, pair.Key.Version,
                    pair.Key.Description, pair.Value, pair.Key.Unit)).ToArray(), names);
                quotes.Add(item.Id, quote);
                return quote;

                void RecordUse(ComponentUse resource, decimal consumed, decimal basis)
                {
                    var key = (resource.ResourceId, resource.Version, resource.Description, resource.Unit);
                    use[key] = use.GetValueOrDefault(key) + resource.Quantity * consumed / basis;
                }
            }
            finally { active.Remove(item.Id); }
        }

        decimal ReadRate(WorkDefinition resource)
        {
            if (!decimal.TryParse(resource.Rate, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
                throw new ArgumentException("Rate missing.");
            if (!string.Equals(resource.Currency, policy.Currency, StringComparison.Ordinal))
                throw new ArgumentException("The pinned rate currency differs from the estimate currency.");
            return value;
        }
    }
}

public sealed record ApprovedEstimate(string EstimateId, int Revision, string ApprovedBy, DateTimeOffset ApprovedAt,
    Project Project, EstimateDetails Estimate, DraftEstimate Draft, IReadOnlyList<WorkDefinition> Resources, PricedEstimate Pricing);
