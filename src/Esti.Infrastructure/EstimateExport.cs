using System.Globalization;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Esti.Domain;
using SkiaSharp;

namespace Esti.Infrastructure;

public static class EstimateExport
{
    /// <param name="RateBasis">SOR catalogues and editions used by the estimate; see <see cref="RateBasisOf"/>.</param>
    public sealed record ReportContext(ProjectDetails Project, EstimateDetails Estimate, DraftEstimate Draft,
        string? ApprovedBy = null, string? RateBasis = null);

    /// <summary>Distinct "catalogue edition" labels of the pinned resources an estimate's items use.</summary>
    public static string RateBasisOf(DraftEstimate draft, IEnumerable<WorkDefinition> resources)
    {
        var used = draft.Items.Where(item => item.ResourceId is not null)
            .Select(item => (item.ResourceId, item.ResourceVersion)).ToHashSet();
        return string.Join("; ", resources.Where(resource => used.Contains((resource.Id, resource.Version)))
            .Select(resource => $"{resource.Catalogue} {resource.Edition}".Trim())
            .Where(label => label.Length > 0).Distinct().Order(StringComparer.Ordinal));
    }

    public static void Write(string path, string title, string issue, PricedEstimate estimate, bool priced,
        ReportContext? context = null)
    {
        var format = Path.GetExtension(path).ToLowerInvariant();
        if (format is not (".csv" or ".json" or ".xlsx" or ".pdf"))
            throw new ArgumentException("Choose PDF, Excel, CSV or JSON.");
        if (priced && !estimate.CanApprove)
            throw new InvalidOperationException("Resolve all diagnostics before exporting priced totals.");
        if (estimate.Lines.Any(line => line.Quantity is null || line.Quantity < 0))
            throw new InvalidOperationException("Resolve measurement diagnostics before exporting.");
        if (format is ".xlsx" or ".pdf")
        {
            Reports.ReportWriter.Write(path, Reports.ProjectReports.Estimate(title, issue, estimate, priced, context));
            return;
        }
        string Number(decimal? amount) => amount?.ToString(CultureInfo.InvariantCulture) ?? "";
        string Money(decimal? amount) => amount?.ToString($"F{estimate.Policy.Decimals}",CultureInfo.InvariantCulture) ?? "";
        var headers = new List<string> { "Package", "Chapter", "Code", "Description", "Unit", "Quantity", "Item ID" };
        if (priced) headers.AddRange(["Pricing unit", "Billing quantity", "Rate", "Amount", "Currency"]);
        var rows = new List<string[]>();
        foreach (var line in estimate.Lines)
        {
            var cells = new List<string> { line.Package, line.Chapter, line.Code, line.Description, line.QuantityUnit, Number(line.Quantity), line.ItemId };
            if (priced) cells.AddRange([line.PricingUnit, Number(line.PricingQuantity), Number(line.Rate), Money(line.Amount), estimate.Policy.Currency]);
            rows.Add(cells.ToArray());
        }
        var abstractRows = priced
            ? estimate.Lines.GroupBy(line => (line.Package, line.Chapter))
                .Select(group => new[] {group.Key.Package, group.Key.Chapter, Money(group.Sum(line => line.Amount)), estimate.Policy.Currency}).ToArray()
            : [];
        var total = priced ? Money(estimate.Total) : null;
        var cover = context is null ? [] : Cover(context,priced);
        var detailHeaders = new[] { "Item ID", "Description", "Deduction", "Count", "Input A", "Input B", "Input C",
            "Formula", "Signed quantity", "Unit", "Reference", "Notes" };
        var details = context?.Draft.Items.SelectMany(item =>
        {
            var quantities = MeasurementCalculator.Calculate(item);
            var unit = MeasurementTemplate.Find(item.Template).Unit;
            return item.Rows.Select(row => new[] { item.Id, row.Description, row.Deduct ? "Yes" : "No", row.Count,
                row.A, row.B, row.C, row.Formula, Number(quantities.Rows[row.Id].Quantity), unit, row.Reference, row.Notes });
        }).ToArray() ?? [];
        var destination = Path.GetFullPath(path);
        var temp = Path.Combine(Path.GetDirectoryName(destination)!, $".esti-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                switch (format)
                {
                    case ".json":
                        var payload = new Dictionary<string, object> { ["title"] = title, ["issue"] = issue, ["columns"] = headers, ["rows"] = rows };
                        if (context is not null)
                        {
                            payload["cover"] = cover.ToDictionary(field => field[0],field => field[1]);
                            payload["measurements"] = new { Columns = detailHeaders, Rows = details };
                        }
                        if (priced) { payload["abstract"] = abstractRows; payload["total"] = total!; payload["currency"] = estimate.Policy.Currency; }
                        JsonSerializer.Serialize(stream, payload);
                        break;
                    case ".csv":
                        using (var writer = new StreamWriter(stream, new UTF8Encoding(true), leaveOpen:true))
                        {
                            Csv(writer, [title, issue]);
                            foreach (var field in cover) Csv(writer,field);
                            Csv(writer, headers);
                            foreach (var row in rows) Csv(writer, row);
                            if (context is not null)
                            {
                                Csv(writer, ["Measurement detail"]);
                                Csv(writer,detailHeaders);
                                foreach (var row in details) Csv(writer,row);
                            }
                            if (priced)
                            {
                                Csv(writer, ["Abstract", "Chapter", "Amount", "Currency"]);
                                foreach (var row in abstractRows) Csv(writer, row);
                                Csv(writer, ["Total", "", total!, estimate.Policy.Currency]);
                            }
                        }
                        break;
                    case ".xlsx":
                        using (var workbook = new XLWorkbook())
                        {
                            if (context is not null)
                            {
                                Sheet(workbook.AddWorksheet("Cover"),title,issue,["Field","Detail"],cover,[]);
                                workbook.Worksheet("Cover").Column(2).Width = 64;
                                Sheet(workbook.AddWorksheet("Measurements"),title,issue,detailHeaders,details,[9]);
                            }
                            var boq = workbook.AddWorksheet("BOQ");
                            Sheet(boq, title, issue, headers, rows, [6,9,10,11]);
                            if (priced)
                            {
                                var summary = workbook.AddWorksheet("Abstract");
                                Sheet(summary, title, issue, ["Package","Chapter","Amount","Currency"],
                                    abstractRows.Append(["Total", "", total!, Rupee.Symbol]), [3]);
                            }
                            workbook.SaveAs(stream);
                        }
                        break;
                    case ".pdf":
                        Pdf(stream, title, issue, headers, rows, abstractRows, total, Rupee.Symbol,
                            cover,detailHeaders,details);
                        break;
                }
                stream.Flush(true);
            }
            File.Move(temp, destination, overwrite:true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal static string[][] Cover(ReportContext context,bool priced)
    {
        var project = context.Project;
        var p = project.Profile;
        string[][] fields =
        [
            ["Project code",project.Number], ["Builder code",p.BuilderCode],
            ["Document",DocumentReference.For(project.Number,"EST",$"R{context.Draft.RevisionNumber}")], ["Site",project.Location], ["Site address",p.SiteAddress],
            ["Scope and exclusions",p.Scope], ["Client",project.Client], ["Client address",p.ClientAddress],
            ["Client reference",p.ClientReference], ["Preparing office",p.Company], ["Office address",p.CompanyAddress],
            ["Prepared by",p.Engineer], ["Designation",p.Designation], ["Registration",p.Registration],
            ["Checked by",p.CheckedBy], ["Checker designation",p.CheckedByDetails?.Role() ?? ""],
            ["Standards adopted",string.Join("; ",p.AdoptedStandards ?? [])],
            ["Estimate purpose",context.Estimate.Purpose], ["Approved by",context.ApprovedBy ?? ""],
            // The estimate's own SOR editions; older projects without pinned editions fall back to the project text.
            ["Rate basis",priced ? (string.IsNullOrWhiteSpace(context.RateBasis) ? p.RateBasis : context.RateBasis) : ""]
        ];
        return fields.Where(field => !string.IsNullOrWhiteSpace(field[1])).ToArray();
    }

    private static void Csv(TextWriter writer, IEnumerable<string> cells) =>
        writer.WriteLine(string.Join(",", cells.Select(cell =>
        {
            var trimmed = cell.TrimStart();
            if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0])) cell = "'" + cell;
            return "\"" + cell.Replace("\"", "\"\"") + "\"";
        })));

    private static void Sheet(IXLWorksheet sheet, string title, string issue, IReadOnlyList<string> header,
        IEnumerable<string[]> rows, int[] numericColumns)
    {
        sheet.Cell(1,1).Value = title;
        sheet.Cell(2,1).Value = issue;
        for (var col = 0; col < header.Count; col++) sheet.Cell(4,col+1).Value = header[col];
        sheet.Row(4).Style.Font.Bold = true;
        var row = 5;
        foreach (var values in rows)
        {
            for (var col = 0; col < values.Length; col++)
            {
                var cell = sheet.Cell(row,col+1);
                // Keep high-precision decimals as text to preserve the issued decimal snapshot.
                if (numericColumns.Contains(col+1) && decimal.TryParse(values[col], NumberStyles.Number,
                        CultureInfo.InvariantCulture, out var number) &&
                    decimal.TryParse(((double)number).ToString("G15", CultureInfo.InvariantCulture), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out var roundTrip) && roundTrip == number)
                    cell.Value = (double)number;
                else cell.Value = values[col];
            }
            row++;
        }
        sheet.Columns(1,header.Count).Width = 20;
        if (header.Count >= 6) { sheet.Column(4).Width = 58; sheet.Column(4).Style.Alignment.WrapText = true; }
        sheet.SheetView.FreezeRows(4);
    }

    private static void Pdf(Stream stream, string title, string issue, IReadOnlyList<string> headers, List<string[]> rows,
        string[][] abstractRows, string? total, string currency, string[][] cover, string[] detailHeaders, string[][] details)
    {
        using var document = SKDocument.CreatePdf(stream, new SKDocumentPdfMetadata { Title = title, Subject = issue, Creator = "ESTI", Producer = "ESTI", Creation = DateTime.UtcNow }) ?? throw new IOException("Could not create the PDF.");
        using var type = SKTypeface.FromFamilyName("Segoe UI");
        using var font = new SKFont(type, 10);
        using var paint = new SKPaint { IsAntialias = true, Color = SKColors.Black };
        SKCanvas? page = null;
        float y = 0;
        void Draw(string text)
        {
            if (page is null || y > 795)
            {
                if (page is not null) document.EndPage();
                page = document.BeginPage(595,842);
                page.DrawText(title, 30, 34, SKTextAlign.Left,font,paint);
                page.DrawText(issue, 30, 50, SKTextAlign.Left,font,paint);
                y = 74;
            }
            page.DrawText(text,30,y,SKTextAlign.Left,font,paint);
            y += 15;
        }
        void Wrap(string text)
        {
            var line = new StringBuilder();
            foreach (var character in text.Replace('\r',' ').Replace('\n',' '))
            {
                line.Append(character);
                if (font.MeasureText(line.ToString()) <= 525) continue;
                line.Length--;
                Draw(line.ToString());
                line.Clear().Append(character);
            }
            if (line.Length > 0) Draw(line.ToString());
        }
        foreach (var field in cover) Wrap(string.Join(" · ",field));
        if (cover.Length > 0) Draw("");
        foreach (var row in rows)
        {
            Wrap(string.Join("  |  ", row.Select((value,index) => $"{headers[index]} {value}")));
            Draw("");
        }
        if (total is not null)
        {
            Draw("Abstract");
            foreach (var row in abstractRows) Wrap(string.Join("  |  ",row));
            Draw($"Total {currency} {total}");
        }
        if (details.Length > 0)
        {
            Draw("Measurement detail");
            foreach (var row in details)
                Wrap(string.Join("  |  ",row.Select((value,index) => $"{detailHeaders[index]} {value}")));
        }
        if (page is null) Draw("No items");
        document.EndPage();
        document.Close();
    }
}
