using System.Globalization;
using Esti.Domain;

namespace Esti.Infrastructure.Reports;

/// <summary>Builds the estimate, RA bill and agreement schedule reports.</summary>
public static partial class ProjectReports
{
    private static readonly ReportColumn Sl = new("Sl", 4, ReportAlign.Right);
    private static readonly string Money = "#,##0.00";
    private static readonly string Qty = "0.00";

    // ---------------------------------------------------------------------------------------------- Estimate

    public static ReportDocument Estimate(string title, string issue, PricedEstimate estimate, bool priced,
        EstimateExport.ReportContext? context)
    {
        var cover = context is null ? [] : EstimateExport.Cover(context, priced).Select(field => (field[0], field[1])).ToList();
        var tables = new List<ReportTable>();

        // Bill of quantities, grouped by package / chapter.
        var columns = new List<ReportColumn> { Sl, new("Code", 9), new("Description", 46), new("Unit", 6), new("Quantity", 11, ReportAlign.Right, Qty) };
        var showBillingQuantity = priced && estimate.Lines.Any(line =>
            !string.Equals(line.QuantityUnit, line.PricingUnit, StringComparison.OrdinalIgnoreCase));
        if (showBillingQuantity)
            columns.AddRange([new("Billing unit", 12), new("Billing quantity", 16, ReportAlign.Right, Qty)]);
        if (priced) columns.AddRange([new("Rate", 11, ReportAlign.Right, Money), new("Amount", 14, ReportAlign.Right, Money)]);
        var rows = new List<ReportRow>();
        var number = 0;
        foreach (var group in estimate.Lines.GroupBy(line => (line.Package, line.Chapter)))
        {
            var heading = string.Join(" / ", new[] { group.Key.Package, group.Key.Chapter }.Where(part => part.Length > 0));
            if (heading.Length > 0) rows.Add(ReportRow.Group(heading));
            foreach (var line in group)
            {
                var cells = new List<ReportCell> { (++number).ToString(CultureInfo.InvariantCulture), line.Code, line.Description,
                    line.QuantityUnit, ReportCell.Quantity(line.Quantity) };
                if (showBillingQuantity)
                    cells.AddRange([line.PricingUnit, ReportCell.Quantity(line.PricingQuantity is { } billing
                        ? Math.Round(billing, 2, MidpointRounding.AwayFromZero) : null, Qty)]);
                if (priced) cells.AddRange([ReportCell.Money(line.Rate), ReportCell.Money(line.Amount)]);
                rows.Add(new ReportRow(cells));
            }
        }
        if (priced)
        {
            var total = Enumerable.Repeat<ReportCell>("", columns.Count).ToArray();
            total[2] = "Total (₹)";
            total[^1] = ReportCell.Money(estimate.Total);
            rows.Add(new ReportRow(total, ReportRowKind.Total));
        }
        tables.Add(new ReportTable("Bill of quantities", columns, rows));

        if (priced)
        {
            var abstractRows = estimate.Lines.GroupBy(line => (line.Package, line.Chapter)).Select((group, index) => new ReportRow(
                [(index + 1).ToString(CultureInfo.InvariantCulture), group.Key.Package, group.Key.Chapter, ReportCell.Money(group.Sum(line => line.Amount))])).ToList();
            abstractRows.Add(new ReportRow(["", "Total", "₹", ReportCell.Money(estimate.Total)], ReportRowKind.Total));
            tables.Add(new ReportTable("Abstract", [Sl, new("Package", 30), new("Chapter", 30), new("Amount", 16, ReportAlign.Right, Money)], abstractRows));
        }

        if (context is not null)
        {
            var codes = estimate.Lines.ToDictionary(line => line.ItemId, line => line.Code);
            tables.Add(Measurements("Measurements", context.Draft.Items.Select(item =>
                (codes.GetValueOrDefault(item.Id, ""), item))));
        }

        return new ReportDocument(title, issue, cover, tables)
        {
            Logo = Logo(context?.Project.Profile.CompanyDirectoryDetails)
        };
    }

    // ---------------------------------------------------------------------------------------------- Tender comparison

    public static ReportDocument Tender(TenderRecord tender)
    {
        var package = tender.Package;
        var standings = TenderEvaluation.Rank(tender);
        var bids = standings.Select(standing => tender.Bids.Single(bid => bid.Bidder == standing.Bidder)).ToArray();
        static ReportCell Number(decimal value) => new(value.ToString("N2", CultureInfo.GetCultureInfo("en-IN")), value);
        var tables = new List<ReportTable>
        {
            new("Ranking", [new("Rank", 6, ReportAlign.Right), new("Bidder", 26), new("Amount on issued quantities", 18, ReportAlign.Right, Money),
                    new("Price score", 10, ReportAlign.Right, Money), new("Criteria score", 10, ReportAlign.Right, Money),
                    new("Total score", 10, ReportAlign.Right, Money), new("Amount as proposed", 16, ReportAlign.Right, Money),
                    new("Unpriced items", 8, ReportAlign.Right)],
                standings.Select(item => new ReportRow([item.Rank?.ToString(CultureInfo.InvariantCulture) ?? "Incomplete", item.Bidder,
                    Number(item.Comparable), Number(item.PriceScore), Number(item.CriteriaScore), Number(item.Total), Number(item.Proposed),
                    item.Unpriced.ToString(CultureInfo.InvariantCulture)])).ToList())
        };
        if (tender.Scoring.Criteria.Count > 0)
            tables.Add(new ReportTable("Criteria marks (out of 100)",
                [new("Criterion", 30), new("Weight", 10, ReportAlign.Right), .. bids.Select(bid => new ReportColumn(bid.Bidder, 16, ReportAlign.Right))],
                tender.Scoring.Criteria.Select(criterion => new ReportRow([criterion.Name, Number(criterion.Weight),
                    .. bids.Select(bid => tender.Scoring.Marks.GetValueOrDefault(bid.Bidder) is { } marks
                        && marks.TryGetValue(criterion.Name, out var mark) ? Number(mark) : (ReportCell)"")])).ToList()));

        var priced = bids.Select(bid => bid.Lines.ToDictionary(line => line.ItemId)).ToArray();
        tables.Add(new ReportTable("Rate comparison",
            [Sl, new("Code", 8), new("Specification", 34), new("Unit", 6), new("Quantity", 9, ReportAlign.Right, Qty),
                .. bids.SelectMany(bid => new ReportColumn[] { new($"{bid.Bidder} rate", 11, ReportAlign.Right, Money),
                    new($"{bid.Bidder} amount", 13, ReportAlign.Right, Money) })],
            package.Items.Select((item, index) => new ReportRow([(index + 1).ToString(CultureInfo.InvariantCulture), item.Code,
                item.Specification, item.Unit, ReportCell.Quantity(item.Quantity),
                .. priced.SelectMany(lines => lines.GetValueOrDefault(item.Sheet.Id)?.Rate is decimal rate
                    ? new ReportCell[] { Number(rate), Number(TenderEvaluation.Money(rate * item.Quantity)) }
                    : ["—", "—"])])).ToList()));

        var changes = bids.SelectMany(bid => TenderEvaluation.Changes(package, bid)).ToArray();
        tables.Add(new ReportTable("Remarks and proposed changes",
            [new("Bidder", 14), new("Item", 24), new("Record", 14), new("As issued", 16), new("As proposed", 16), new("Remark", 30)],
            changes.Select(change => new ReportRow([change.Bidder, change.Item, change.Kind, change.Issued, change.Bid, change.Remark])).ToList()));

        return new ReportDocument("Tender comparison", package.EstimateName,
            [("Project code", package.ProjectCode), ("Document", DocumentReference.For(package.ProjectCode, "TDR", $"R{package.Revision}")),
                ("Project", package.ProjectName), ("Estimate revision", package.Revision.ToString(CultureInfo.InvariantCulture)),
                ("Bid versions", string.Join(" · ", bids.Select(bid => bid.Version > 0 ? $"{bid.Bidder} V{bid.Version}" : bid.Bidder))),
                ("Bids received", bids.Length.ToString(CultureInfo.InvariantCulture)),
                ("Scoring", $"Price {tender.Scoring.PriceWeight:0.##}" + string.Concat(tender.Scoring.Criteria.Select(item => $" · {item.Name} {item.Weight:0.##}")))],
            tables);
    }

    // ---------------------------------------------------------------------------------------------- RA bill

    public static ReportDocument Bill(ProjectDetails project, RaBill bill, IReadOnlyList<BillLine> lines, AgreementSchedule agreement)
    {
        var contractor = project.Profile.Contractor.Equals(bill.Contractor, StringComparison.OrdinalIgnoreCase)
            ? project.Profile.ContractorDirectoryDetails : null;
        var cover = new List<(string, string)>
        {
            ("Project", project.Name), ("Project code", project.Number), ("Our code", project.Profile.BuilderCode),
            ("Document", DocumentReference.For(project.Number, "RA", bill.Number.ToString(CultureInfo.InvariantCulture))), ("Client", project.Client),
            ("Contractor", bill.Contractor), ("Contractor GSTIN", contractor?.Gstin ?? ""),
            ("Contractor registration", string.Join(", ", new[] { contractor?.Registration, contractor?.RegistrationClass }.Where(part => !string.IsNullOrWhiteSpace(part)))),
            ("Agreement version", bill.AgreementVersion), ("Base SOR", agreement.BaseVersion),
            ("Bill", $"RA bill {bill.Number}"), ("Bill date", Date(bill.BillDate)),
            ("Status", bill.Final ? "Final" : "Draft"),
            ("Certified by", bill.Final ? $"{bill.CertifiedBy}{(bill.FinalisedAt is { } at ? $" on {at.ToLocalTime():d MMM yyyy}" : "")}" : ""),
            ("Preparing office", project.Profile.Company)
        }.Where(field => !string.IsNullOrWhiteSpace(field.Item2)).ToList();

        static decimal? Sum(IEnumerable<decimal?> values) => values.Aggregate((decimal?)0m, (total, value) => total is { } a && value is { } b ? a + b : null);
        var abstractRows = lines.Select((line, index) => new ReportRow(
        [
            (index + 1).ToString(CultureInfo.InvariantCulture), line.Code, Clean(line.Specification) + (line.Status.Length > 0 ? $" ({line.Status})" : ""),
            Unit(line.Unit), ReportCell.Money(line.Rate),
            ReportCell.Quantity(line.PreviousQuantity), ReportCell.Quantity(line.ThisQuantity), ReportCell.Quantity(line.UpToDateQuantity()),
            ReportCell.Money(line.PreviousAmount), ReportCell.Money(line.ThisAmount), ReportCell.Money(line.UpToDateAmount())
        ])).ToList();
        abstractRows.Add(new ReportRow(["", "", "Total (₹)", "", "", "", "", "",
            ReportCell.Money(Sum(lines.Select(line => (decimal?)line.PreviousAmount))), ReportCell.Money(Sum(lines.Select(line => line.ThisAmount))),
            ReportCell.Money(Sum(lines.Select(line => line.UpToDateAmount())))], ReportRowKind.Total));
        var tables = new List<ReportTable>
        {
            new("Abstract", [Sl, new("Code", 8), new("Item", 30), new("Unit", 5), new("Rate", 9, ReportAlign.Right, Money),
                new("Previous qty", 9, ReportAlign.Right, Qty), new("This bill qty", 9, ReportAlign.Right, Qty), new("Up to date qty", 9, ReportAlign.Right, Qty),
                new("Previous amount", 11, ReportAlign.Right, Money), new("This bill amount", 11, ReportAlign.Right, Money),
                new("Up to date amount", 11, ReportAlign.Right, Money)], abstractRows)
        };
        // What goes beyond the agreement, set out on its own for whoever checks the bill.
        var beyond = lines.Where(line => line.Additional || line.ExcessQuantity > 0).ToArray();
        if (beyond.Length > 0)
            tables.Add(new("Additional quantities and items",
                [new("Code", 8), new("Item", 34), new("Unit", 5), new("Kind", 14), new("Reference", 18), new("Agreed qty", 9, ReportAlign.Right, Qty),
                    new("Up to date qty", 9, ReportAlign.Right, Qty), new("Additional qty", 9, ReportAlign.Right, Qty),
                    new("Rate", 9, ReportAlign.Right, Money), new("Additional amount", 11, ReportAlign.Right, Money)],
                beyond.Select(line => new ReportRow(
                [
                    line.Code, Clean(line.Specification), Unit(line.Unit), line.Additional ? "Additional item" : "Additional quantity", line.Reference,
                    ReportCell.Quantity(line.AgreedQuantity), ReportCell.Quantity(line.UpToDateQuantity()),
                    ReportCell.Quantity(line.Additional ? line.UpToDateQuantity() : line.ExcessQuantity), ReportCell.Money(line.Rate),
                    ReportCell.Money(line.Additional ? line.UpToDateAmount() : line.ExcessAmount)
                ])).ToList()));
        var works = BillPricing.Works(bill, agreement, []).ToDictionary(work => work.SourceId);
        // Items added by earlier bills are known only from the lines.
        foreach (var line in lines.Where(line => !works.ContainsKey(line.SourceId)))
            works[line.SourceId] = new(line.SourceId, line.Code, line.Specification, line.Unit, "", [], null, line.Rate);
        var measured = bill.Items.Where(item => item.Rows.Count > 0 && works.ContainsKey(item.SourceId))
            .Select(item => (works[item.SourceId].Code, BillPricing.Sheet(item, Clean(works[item.SourceId].Specification)))).ToArray();
        if (measured.Length > 0) tables.Add(Measurements("Measurements", measured));
        return new ReportDocument($"{project.Name} · RA bill {bill.Number}",
            $"{(bill.Final ? "FINAL" : "DRAFT")} · {bill.Contractor} · {Date(bill.BillDate)}", cover, tables)
        {
            Logo = Logo(project.Profile.CompanyDirectoryDetails)
        };
    }

    // ---------------------------------------------------------------------------------------------- Agreement

    public static ReportDocument Agreement(ProjectDetails project, AgreementSchedule agreement)
    {
        var contractor = project.Profile.Contractor.Equals(agreement.Contractor, StringComparison.OrdinalIgnoreCase)
            ? project.Profile.ContractorDirectoryDetails : null;
        var cover = new List<(string, string)>
        {
            ("Project", project.Name), ("Project code", project.Number), ("Our code", project.Profile.BuilderCode),
            ("Document", DocumentReference.For(project.Number, "AGR", agreement.FrozenVersion ?? $"DRAFT{agreement.Revision}")), ("Client", project.Client),
            ("Contractor", agreement.Contractor), ("Contractor code", agreement.ContractorCode ?? ""),
            ("Contractor GSTIN", contractor?.Gstin ?? ""), ("Contractor registration", contractor?.Registration ?? ""),
            ("Base SOR", agreement.BaseVersion), ("Agreement version", agreement.FrozenVersion ?? $"Draft revision {agreement.Revision}"),
            ("Preparing office", project.Profile.Company)
        }.Where(field => !string.IsNullOrWhiteSpace(field.Item2)).ToList();
        var rows = agreement.Works.Select((work, index) => new ReportRow(
        [
            (index + 1).ToString(CultureInfo.InvariantCulture), work.Code,
            Clean(string.Join(" ", work.ParentSpecifications.Append(work.Specification))), Unit(work.Unit),
            ReportCell.Quantity(work.Quantity), ReportCell.Money(work.BaseRate), ReportCell.Money(work.Rate)
        ])).ToList();
        return new ReportDocument($"{project.Name} · Agreement schedule",
            $"{(agreement.IsFrozen ? "FROZEN" : "DRAFT")} · {agreement.Contractor} · {agreement.FrozenVersion ?? agreement.BaseVersion}", cover,
            [new ReportTable("Agreement schedule", [Sl, new("Code", 8), new("Specification", 52), new("Unit", 6), new("Agreed quantity", 10, ReportAlign.Right, Qty),
                new("SOR rate", 11, ReportAlign.Right, Money), new("Agreed rate", 11, ReportAlign.Right, Money)], rows)])
        {
            Logo = Logo(project.Profile.CompanyDirectoryDetails)
        };
    }

    // ---------------------------------------------------------------------------------------------- Shared

    /// <summary>Measurement book table: an item heading, then Sl, description, Nos, L, B, H and signed quantity rows, then the net.</summary>
    private static ReportTable Measurements(string title, IEnumerable<(string Code, DraftItem Item)> items)
    {
        var rows = new List<ReportRow>();
        foreach (var (code, item) in items)
        {
            var template = MeasurementTemplate.Find(item.Template);
            var sheet = MeasurementCalculator.Calculate(item);
            var dimensions = string.Join(" × ", template.Fields.Select(field => field.Label));
            rows.Add(ReportRow.Group($"{(code.Length > 0 ? $"{code} · " : "")}{item.Description} ({template.Unit}{(dimensions.Length > 0 ? $"; {dimensions}" : "")})"));
            foreach (var (row, index) in item.Rows.Select((row, index) => (row, index + 1)))
            {
                IReadOnlyList<string> values = row.Evidence is { Xref: not null } ? XrefMeasure.Sizes(item, row) : [row.A, row.B, row.C];
                var slots = Slots(template);
                var placed = new string[3];
                for (var field = 0; field < slots.Length; field++) placed[slots[field]] = values[field];
                rows.Add(new ReportRow(
                [
                    index.ToString(CultureInfo.InvariantCulture), (row.Deduct ? "Less: " : "") + row.Description, row.Count,
                    placed[0] ?? "", placed[1] ?? "", placed[2] ?? "",
                    ReportCell.Quantity(sheet.Rows.GetValueOrDefault(row.Id)?.Quantity, Qty)
                ]));
            }
            rows.Add(new ReportRow(["", $"Net quantity ({template.Unit})", "", "", "", "", ReportCell.Quantity(sheet.Net)], ReportRowKind.Total));
        }
        return new ReportTable(title, [Sl, new("Description", 40), new("Nos", 7, ReportAlign.Right), new("Length", 10, ReportAlign.Right),
            new("Breadth", 10, ReportAlign.Right), new("Height / depth", 10, ReportAlign.Right), new("Quantity", 12, ReportAlign.Right, Qty)], rows);
    }

    /// <summary>Places template fields in the Length, Breadth and Height columns, as the measurement book does.</summary>
    private static int[] Slots(MeasurementTemplate template)
    {
        var hasHeight = template.Fields.Any(field => field.Label is "Height" or "Depth");
        var used = new bool[3];
        return template.Fields.Select(field =>
        {
            int? slot = field.Label switch
            {
                "Length" => 0, "Breadth" or "Width" => 1, "Height" or "Depth" => 2, "Thickness" => hasHeight ? 1 : 2, _ => null
            };
            if (slot is null || used[slot.Value]) slot = Array.IndexOf(used, false);
            used[slot.Value] = true;
            return slot.Value;
        }).ToArray();
    }

    /// <summary>Shows SOR units consistently, as m³ and m² rather than m3 and m2.</summary>
    private static string Unit(string unit) => unit.Trim() switch
    {
        "m3" or "cum" => "m³", "m2" or "sqm" => "m²", var other => other
    };

    private static byte[]? Logo(ProjectPartyDetails? party)
    {
        if (party is not { LogoData.Length: > 0 }) return null;
        try { return Convert.FromBase64String(party.LogoData); }
        catch (FormatException) { return null; }
    }

    private static string Date(string iso) =>
        DateOnly.TryParseExact(iso, RaBill.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : iso;

    /// <summary>Joins the line breaks and hyphenation the SOR text carries over from its PDF source.</summary>
    private static string Clean(string text) =>
        System.Text.RegularExpressions.Regex.Replace(
            System.Text.RegularExpressions.Regex.Replace(text.Replace("\r", ""), @"(?<=[a-z])-\n(?=[a-z])", ""), @"\s*\n\s*", " ").Trim();
}
