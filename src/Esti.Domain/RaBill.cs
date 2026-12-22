using System.Globalization;

namespace Esti.Domain;

/// <summary>Executed work measured in one bill against one agreement item.</summary>
public sealed record BillItem(string SourceId, string Template, IReadOnlyList<MeasurementRow> Rows);

/// <summary>Work outside the agreement, billed at its own rate. <paramref name="Reference"/> records who instructed it.</summary>
public sealed record AdditionalItem(string SourceId, string Code, string Specification, string Unit, decimal Rate, string Reference);

/// <summary>
/// A running account bill for a contractor, priced at one frozen agreement version. A draft can be edited;
/// a final bill keeps the priced <see cref="Lines"/> it was certified with, which later bills use as their
/// previous quantities and amounts.
/// </summary>
public sealed record RaBill(string Id, string Contractor, string AgreementVersion, int Number, string BillDate,
    IReadOnlyList<BillItem> Items)
{
    public long Version { get; init; }
    public bool Final { get; init; }
    public string CertifiedBy { get; init; } = "";
    public DateTimeOffset? FinalisedAt { get; init; }
    public IReadOnlyList<BillLine> Lines { get; init; } = [];
    /// <summary>Additional items first billed here. Later bills carry them on.</summary>
    public IReadOnlyList<AdditionalItem> Additions { get; init; } = [];

    public const string DateFormat = "yyyy-MM-dd";

    public static bool ValidDate(string value) =>
        DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}

/// <summary>One agreement item in a bill abstract. Quantities are in the agreement item's unit.</summary>
public sealed record BillLine(string SourceId, string Code, string Specification, string Unit, decimal? Rate,
    decimal PreviousQuantity, decimal? ThisQuantity, decimal PreviousAmount, decimal? ThisAmount, string Status)
{
    public decimal? UpToDateQuantity() => ThisQuantity is { } value ? PreviousQuantity + value : null;
    public decimal? UpToDateAmount() => ThisAmount is { } value ? PreviousAmount + value : null;

    public decimal? AgreedQuantity { get; init; }
    /// <summary>An additional item, not one of the agreement.</summary>
    public bool Additional { get; init; }
    public string Reference { get; init; } = "";

    /// <summary>The up to date quantity beyond the agreed one.</summary>
    public decimal ExcessQuantity => AgreedQuantity is { } agreed && UpToDateQuantity() is { } done && done > agreed ? done - agreed : 0;
    public decimal ExcessAmount => Rate is { } rate ? MoneyRounding.Round(ExcessQuantity * rate) : 0;
}

public static class BillPricing
{
    /// <summary>A bill item as a measurement sheet, so it uses the same templates and formulas as estimates.</summary>
    public static DraftItem Sheet(BillItem item, string description) =>
        new(item.SourceId, "", "", description, item.Template, null, null, item.Rows);

    /// <summary>
    /// What a bill can measure: the agreement's items, then the additional items of earlier final bills and of this one.
    /// An additional item keeps the rate it was first certified at.
    /// </summary>
    public static IReadOnlyList<AgreementWork> Works(RaBill bill, AgreementSchedule agreement, IEnumerable<RaBill> earlierFinalBills) =>
        agreement.Works.Concat(earlierFinalBills.Where(item => item.Final && item.Number < bill.Number).OrderBy(item => item.Number)
                .SelectMany(item => item.Additions).Concat(bill.Additions)
                .Select(item => new AgreementWork(item.SourceId, item.Code, item.Specification, item.Unit, item.Reference, [], null, item.Rate)))
            .DistinctBy(work => work.SourceId).ToArray();

    /// <summary>
    /// Prices a bill: this bill's measured quantity at the agreed rate, plus the totals of earlier final bills.
    /// Every agreement item appears, measured or not, followed by items only earlier bills carried.
    /// </summary>
    public static IReadOnlyList<BillLine> Calculate(RaBill bill, AgreementSchedule agreement, IEnumerable<RaBill> earlierFinalBills)
    {
        var certified = earlierFinalBills.Where(item => item.Final && item.Number < bill.Number).ToArray();
        var earlier = certified.SelectMany(item => item.Lines).ToLookup(line => line.SourceId);
        var works = Works(bill, agreement, certified);
        var agreedItems = agreement.Works.Select(work => work.SourceId).ToHashSet();
        var references = certified.SelectMany(item => item.Additions).Concat(bill.Additions)
            .DistinctBy(item => item.SourceId).ToDictionary(item => item.SourceId, item => item.Reference);
        var lines = new List<BillLine>();
        foreach (var work in works)
        {
            var previous = earlier[work.SourceId].ToArray();
            var previousQuantity = previous.Sum(line => line.ThisQuantity ?? 0);
            var previousAmount = previous.Sum(line => line.ThisAmount ?? 0);
            var item = bill.Items.FirstOrDefault(entry => entry.SourceId == work.SourceId);
            decimal? quantity = 0;
            var status = "";
            if (item is not null && item.Rows.Count > 0)
            {
                var sheet = MeasurementCalculator.Calculate(Sheet(item, work.Specification));
                if (sheet.Net is not { } net) { quantity = null; status = sheet.Diagnostic ?? "Resolve the invalid or incomplete rows."; }
                else
                {
                    try { quantity = MeasurementCalculator.ConvertQuantity(net, MeasurementTemplate.Find(item.Template).Unit, work.Unit); }
                    catch (ArgumentException error) { quantity = null; status = error.Message; }
                    if (sheet.Diagnostic is { } warning) status = warning;
                }
            }
            if (work.Rate is null) status = "Enter an agreed rate for this item.";
            var amount = quantity is { } measured && work.Rate is { } rate
                ? MoneyRounding.Round(measured * rate) : (decimal?)null;
            lines.Add(new BillLine(work.SourceId, work.Code, work.Specification, work.Unit, work.Rate,
                previousQuantity, quantity, previousAmount, amount, status)
                { AgreedQuantity = work.Quantity, Additional = work.Additional || !agreedItems.Contains(work.SourceId),
                    Reference = work.Additional ? work.Reference : references.GetValueOrDefault(work.SourceId, "") });
        }
        foreach (var group in earlier.Where(group => works.All(work => work.SourceId != group.Key)))
        {
            var last = group.Last();
            lines.Add(last with { PreviousQuantity = group.Sum(line => line.ThisQuantity ?? 0),
                PreviousAmount = group.Sum(line => line.ThisAmount ?? 0), ThisQuantity = 0, ThisAmount = 0,
                Status = "Not in the current agreement version." });
        }
        return lines;
    }

    /// <summary>True when every line has a quantity and amount, so the bill can be finalised.</summary>
    public static bool Ready(IEnumerable<BillLine> lines) =>
        lines.All(line => line.ThisQuantity is not null && line.ThisAmount is not null
            && (line.Status.Length == 0 || line.Status == "Not in the current agreement version."));
}
