namespace Esti.Domain;

/// <summary>One priced line of a tender: the work, the billing quantity and the engineer's measurement sheet. No rates.</summary>
public sealed record TenderItem(DraftItem Sheet, string Code, string Specification, string Unit, decimal Quantity);

public sealed record TenderPackage(string TenderId, string ProjectName, string EstimateId, string EstimateName, int Revision,
    string IssuedBy, string DueDate, string Instructions, IReadOnlyList<TenderItem> Items)
{
    /// <summary>The project code shared by the issuer and bidders. Older tender files have none.</summary>
    public string ProjectCode { get; init; } = "";

    /// <summary>How an imported tender arrived: who signed its file, or that it was unsigned. Empty when made here.</summary>
    public string FileSource { get; init; } = "";

    /// <summary>The issuer's public key that bids are encrypted for, from a signed tender file. Empty when there is none.</summary>
    public string BidKey { get; init; } = "";

    /// <summary>What a bidder needs to set up the project: the client, the site and the scope. Older files have none.</summary>
    public string ClientName { get; init; } = "";
    public string Location { get; init; } = "";
    public string Description { get; init; } = "";

    /// <summary>Builds the tender from an approved estimate. Rates, resources and drawing links are left out.</summary>
    public static TenderPackage From(ApprovedEstimate issue, string issuedBy, string dueDate, string instructions)
    {
        var drafts = issue.Draft.Items.ToDictionary(item => item.Id);
        var items = issue.Pricing.Lines.Select(line =>
        {
            var source = drafts[line.ItemId];
            var quantity = line.Quantity ?? throw new ArgumentException($"{line.Description} has no quantity.");
            var sheet = source with { ResourceId = null, ResourceVersion = null, Pricing = null, Assembly = null,
                SourceDrawing = null, CoveredBy = null, ElementActivityId = null, Link = null,
                Rows = source.Rows.Select(row => row with { Evidence = null, AssemblyOutput = false, LinkedFrom = null, MappedFrom = null, MappedQuantity = null }).ToArray() };
            // Rows that depended on an assembly or a drawing cannot be recalculated by a bidder, so their result is stated.
            if (MeasurementCalculator.Calculate(sheet).Net != quantity)
                sheet = sheet with { Rows = [new MeasurementRow("1", "Quantity as issued", false, "1", "", "", "",
                    $"{quantity.ToString(System.Globalization.CultureInfo.InvariantCulture)} {MeasurementTemplate.Find(sheet.Template).Unit}", "")] };
            return new TenderItem(sheet, line.Code, line.Description, line.PricingUnit,
                decimal.Round(MeasurementCalculator.ConvertQuantity(quantity, line.QuantityUnit, line.PricingUnit), 3, MidpointRounding.AwayFromZero));
        }).ToArray();
        return new TenderPackage(Guid.NewGuid().ToString("D"), issue.Project.Details.Name, issue.EstimateId, issue.Estimate.Name,
            issue.Revision, issuedBy.Trim(), dueDate.Trim(), instructions.Trim(), items)
        {
            ProjectCode = issue.Project.Details.Number, ClientName = issue.Project.Details.Client,
            Location = issue.Project.Details.Location, Description = issue.Project.Details.Profile.Scope
        };
    }
}

/// <summary>
/// A bidder's answer to one item. <see cref="Sheet"/> holds the bidder's measurement rows; a line whose sheet id is not
/// in the tender is an item the bidder added.
/// </summary>
public sealed record BidLine(DraftItem Sheet, string Unit, decimal? Rate, string Remarks, string ProposedSpecification,
    bool ProposeOmission, IReadOnlyDictionary<string, string> RowRemarks)
{
    public string ItemId => Sheet.Id;

    /// <summary>The bidder's measured quantity in the billing unit, or null while a row is incomplete.</summary>
    public decimal? Quantity()
    {
        if (MeasurementCalculator.Calculate(Sheet).Net is not decimal net) return null;
        return decimal.Round(MeasurementCalculator.ConvertQuantity(net, MeasurementTemplate.Find(Sheet.Template).Unit, Unit),
            3, MidpointRounding.AwayFromZero);
    }
}

public sealed record TenderBid(string TenderId, string Bidder, DateTimeOffset? SubmittedAt, string Remarks, IReadOnlyList<BidLine> Lines)
{
    /// <summary>Rises by one each time the bidder submits, so the issuer can tell a later bid from an earlier one.</summary>
    public int Version { get; init; }

    /// <summary>How an imported bid arrived: who signed its file, or that it was unsigned. Empty when made here.</summary>
    public string FileSource { get; init; } = "";

    public const int MaximumLines = 5_000;
    public const int MaximumRows = 500;
    public const int MaximumText = 4_000;

    public static TenderBid Blank(TenderPackage tender) => new(tender.TenderId, "", null, "", tender.Items
        .Select(item => new BidLine(item.Sheet, item.Unit, null, "", "", false, new Dictionary<string, string>())).ToArray());

    /// <summary>Checks a bid, which arrives as an outside file, against the tender it answers.</summary>
    public TenderBid Validated(TenderPackage tender)
    {
        static bool Long(string? text) => text is null || text.Length > MaximumText;
        if (TenderId != tender.TenderId) throw new InvalidDataException("This bid answers a different tender.");
        if (string.IsNullOrWhiteSpace(Bidder) || Long(Bidder)) throw new InvalidDataException("The bid has no bidder name.");
        if (Long(Remarks) || Lines is null || Lines.Count > MaximumLines) throw new InvalidDataException("The bid is incomplete or too large.");
        var issued = tender.Items.ToDictionary(item => item.Sheet.Id);
        var seen = new HashSet<string>();
        foreach (var line in Lines)
        {
            if (line?.Sheet?.Rows is null || string.IsNullOrWhiteSpace(line.ItemId) || !seen.Add(line.ItemId))
                throw new InvalidDataException("The bid repeats or damages an item.");
            if (line.Rate < 0 || Long(line.Remarks) || Long(line.ProposedSpecification) || Long(line.Sheet.Description)
                || line.RowRemarks is null || line.RowRemarks.Values.Any(Long) || line.Sheet.Rows.Count > MaximumRows
                || line.Sheet.Rows.Any(row => row is null || string.IsNullOrEmpty(row.Id) || Long(row.Description) || row.Evidence is not null || row.AssemblyOutput)
                || line.Sheet.Rows.Select(row => row.Id).Distinct().Count() != line.Sheet.Rows.Count || line.Sheet.Assembly is not null)
                throw new InvalidDataException($"The bid has invalid values for {line.Sheet.Description}.");
            _ = MeasurementTemplate.Find(line.Sheet.Template);
            // A bidder may change measurements, not the billing unit or the kind of measurement of an issued item.
            if (issued.TryGetValue(line.ItemId, out var item) && (line.Unit != item.Unit || line.Sheet.Template != item.Sheet.Template))
                throw new InvalidDataException($"The bid changed the unit of {item.Specification}.");
            if (string.IsNullOrWhiteSpace(line.Unit) || !MeasurementCalculator.Compatible(line.Unit, MeasurementTemplate.Find(line.Sheet.Template)))
                throw new InvalidDataException($"The bid unit does not suit the measurements of {line.Sheet.Description}.");
        }
        return this;
    }
}

public sealed record TenderCriterion(string Name, decimal Weight);

/// <summary>Price weight plus named criteria, totalling 100. Marks are out of 100, by bidder then criterion.</summary>
public sealed record TenderScoring(decimal PriceWeight, IReadOnlyList<TenderCriterion> Criteria,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> Marks)
{
    public static TenderScoring PriceOnly { get; } = new(100, [], new Dictionary<string, IReadOnlyDictionary<string, decimal>>());

    public TenderScoring Validated()
    {
        if (PriceWeight < 0 || Criteria.Any(item => string.IsNullOrWhiteSpace(item.Name) || item.Weight < 0)
            || Criteria.Select(item => item.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Criteria.Count
            || PriceWeight + Criteria.Sum(item => item.Weight) != 100)
            throw new ArgumentException("Price and criteria weights must be distinct, nonnegative and total 100.");
        if (Marks.Values.SelectMany(marks => marks.Values).Any(mark => mark is < 0 or > 100))
            throw new ArgumentException("Marks are from 0 to 100.");
        return this;
    }
}

public sealed record TenderRecord(TenderPackage Package, long Version, IReadOnlyList<TenderBid> Bids, TenderScoring Scoring);

/// <summary>
/// One bidder's totals. <paramref name="Comparable"/> prices the issued quantities and alone is scored;
/// <paramref name="Proposed"/> prices the bidder's own quantities, omissions and added items.
/// </summary>
public sealed record BidStanding(string Bidder, decimal Comparable, decimal Proposed, int Unpriced, decimal PriceScore,
    decimal CriteriaScore, decimal Total, int? Rank);

/// <summary>Something a bidder recorded against an item: a remark, a specification change or a measurement change.</summary>
public sealed record BidChange(string Bidder, string Item, string Kind, string Issued, string Bid, string Remark);

public static class TenderEvaluation
{
    /// <summary>Everything the bidder changed or wrote, in tender item order, followed by added items.</summary>
    public static IReadOnlyList<BidChange> Changes(TenderPackage tender, TenderBid bid)
    {
        var changes = new List<BidChange>();
        var issued = tender.Items.ToDictionary(item => item.Sheet.Id);
        void Add(string item, string kind, string before, string after, string remark) =>
            changes.Add(new BidChange(bid.Bidder, item, kind, before, after, remark));
        if (bid.Remarks.Length > 0) Add("General", "Remark", "", "", bid.Remarks);
        foreach (var line in bid.Lines)
        {
            var original = issued.GetValueOrDefault(line.ItemId);
            var name = original is null ? line.Sheet.Description : $"{original.Code} {original.Specification}".Trim();
            if (original is null) Add(name, "Item added", "", $"{line.Quantity()} {line.Unit}", line.Remarks);
            else if (line.ProposeOmission) Add(name, "Omission proposed", $"{original.Quantity} {original.Unit}", "", line.Remarks);
            else if (line.Remarks.Length > 0) Add(name, "Remark", "", "", line.Remarks);
            if (line.ProposedSpecification.Length > 0)
                Add(name, "Specification change", original?.Specification ?? "", line.ProposedSpecification, "");
            var before = (original?.Sheet.Rows ?? []).ToDictionary(row => row.Id);
            var number = 0;
            foreach (var row in line.Sheet.Rows)
            {
                number++;
                var label = row.Description.Length > 0 ? row.Description : $"Row {number}";
                var remark = line.RowRemarks.GetValueOrDefault(row.Id) ?? "";
                var kind = !before.Remove(row.Id, out var old) ? "Measurement added"
                    : Sizes(old) != Sizes(row) || old.Description != row.Description ? "Measurement changed"
                    : remark.Length > 0 ? "Measurement remark" : null;
                if (kind is not null) Add(name, kind, old is null ? "" : $"{label}: {Sizes(old)}", $"{label}: {Sizes(row)}", remark);
            }
            foreach (var row in before.Values)
                Add(name, "Measurement removed", $"{row.Description}: {Sizes(row)}", "", line.RowRemarks.GetValueOrDefault(row.Id) ?? "");
        }
        return changes;

        static string Sizes(MeasurementRow row) => (row.Deduct ? "less " : "") + (row.Formula.Length > 0 ? row.Formula
            : string.Join(" × ", new[] { row.Count, row.A, row.B, row.C }.Where(value => value.Length > 0)));
    }

    public static decimal Money(decimal value) => MoneyRounding.Round(value);

    public static IReadOnlyList<BidStanding> Rank(TenderRecord tender)
    {
        var scoring = tender.Scoring.Validated();
        var priced = tender.Bids.Select(bid =>
        {
            var lines = bid.Lines.ToDictionary(line => line.ItemId);
            decimal comparable = 0, proposed = 0;
            var unpriced = 0;
            foreach (var item in tender.Package.Items)
                if (lines.GetValueOrDefault(item.Sheet.Id)?.Rate is decimal rate) comparable += Money(rate * item.Quantity);
                else unpriced++;
            foreach (var line in bid.Lines)
                if (!line.ProposeOmission && line.Rate is decimal rate && line.Quantity() is decimal quantity)
                    proposed += Money(rate * quantity);
            return (bid.Bidder, comparable, proposed, unpriced);
        }).ToArray();
        // An incomplete bid is not comparable, so it neither earns a price score nor sets the lowest price.
        var complete = priced.Where(bid => bid.unpriced == 0 && bid.comparable > 0).ToArray();
        var lowest = complete.Length == 0 ? 0 : complete.Min(bid => bid.comparable);
        var standings = priced.Select(bid =>
        {
            var full = bid.unpriced == 0 && bid.comparable > 0;
            var price = full ? Money(lowest / bid.comparable * scoring.PriceWeight) : 0;
            var marks = scoring.Marks.GetValueOrDefault(bid.Bidder);
            var criteria = Money(scoring.Criteria.Sum(item => (marks?.GetValueOrDefault(item.Name) ?? 0) * item.Weight / 100));
            return new BidStanding(bid.Bidder, bid.comparable, bid.proposed, bid.unpriced, price, criteria, price + criteria, null);
        }).OrderByDescending(item => item.Unpriced == 0).ThenByDescending(item => item.Total).ThenBy(item => item.Comparable).ToArray();
        return standings.Select((item, index) => item with { Rank = item.Unpriced == 0 ? index + 1 : null }).ToArray();
    }
}
