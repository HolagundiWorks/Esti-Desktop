using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Esti.Domain;
using Esti.Infrastructure;
using Esti.Infrastructure.Reports;

internal static class CadQualification
{
    private sealed record Comparison(string Drawing, string Case, string Handle, string Metric, string Unit,
        decimal? Expected, decimal? Actual, decimal? AbsoluteError, decimal? RelativeError, decimal? Tolerance,
        string Status);

    private sealed record ParseRecord(string Drawing, long Bytes, int? Paths, int? Skipped, int? GeneratedEntities,
        double Milliseconds, long AllocatedBytes, string Outcome);

    public static int CreateEstimateFixture(string source, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose a new output directory.");
        Directory.CreateDirectory(output);
        var workbook = Path.Combine(output, "reference.esti");
        var store = new SqliteProjectWorkbook();
        var project = store.Create(workbook, new("CAD-QUAL", "Synthetic drawing qualification", "", ""));
        var estimate = store.CreateEstimate(workbook, project.Id, new("Reference estimate", EstimateType.Detailed, ""));
        var drawing = store.AddDrawing(workbook, project.Id, "A01", "AutoCAD geometry reference", source);
        var areaHandle = File.ReadLines(Path.Combine(Path.GetDirectoryName(source)!, "reference.csv"))
            .Single(line => line.StartsWith("rectangle,", StringComparison.Ordinal)).Split(',')[1];
        var geometry = DxfTakeoff.Read(store.ReadDrawing(workbook, drawing.Id)).Paths.Single(path => path.Id == areaHandle);
        var evidence = new DrawingEvidence(drawing.Id, drawing.Hash, checked((int)drawing.Revision), "Area", "m²", .001m, geometry.Points, geometry.Id);
        var row = new MeasurementRow("area", "Reference slab", false, "1", "", "", "", "", "AutoCAD 4 m by 3 m")
            { Evidence = evidence };
        var item = new DraftItem("slab", "Civil", "Finishes", "Reference slab", "area", null, null, [row])
            { Pricing = new(100m, "Synthetic unit rate", 1m, [], []) };
        var draft = store.ReadDraft(workbook, project.Id, estimate.Id);
        draft = store.SaveDraft(workbook, project.Id, estimate.Id, draft with { Items = [item] });
        store.Approve(workbook, project.Id, estimate.Id, draft.Version, "Qualification");
        var reopened = store.Open(workbook);
        var approved = store.ReadApprovals(workbook, reopened.Id, estimate.Id).Single();
        if (evidence.Quantity() != 12m || approved.Pricing.Total != 1200m ||
            approved.Draft.Items.Single().Rows.Single().Evidence?.Hash != drawing.Hash)
            throw new InvalidDataException("Expected a 12 m² slab, INR 1,200 and the original drawing hash.");
        var context = new EstimateExport.ReportContext(project.Details, estimate.Details, approved.Draft, null,
            EstimateExport.RateBasisOf(approved.Draft, []));
        foreach (var extension in new[] { ".pdf", ".xlsx", ".csv" })
            EstimateExport.Write(Path.Combine(output, "reference" + extension), "Reference estimate", "APPROVED", approved.Pricing, true, context);
        Console.WriteLine("Approved and reopened a 12 m² AutoCAD slab at INR 100/m², INR 1,200 total. Exported PDF, Excel and CSV.");
        return 0;
    }

    public static int Run(string references, string output)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var comparisons = new List<Comparison>();
        var parsing = new List<ParseRecord>();
        foreach (var folder in Directory.GetDirectories(references).Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(folder);
            var source = Path.Combine(folder, "reference.dxf");
            var size = new FileInfo(source).Length;
            int? count = name.StartsWith("stress-", StringComparison.Ordinal) ? int.Parse(name[7..]) : null;
            var watch = Stopwatch.StartNew();
            var allocated = GC.GetTotalAllocatedBytes();
            DxfTakeoff drawing;
            try
            {
                drawing = DxfTakeoff.Read(File.ReadAllBytes(source));
                parsing.Add(new(name, size, drawing.Paths.Count, drawing.Skipped, count, watch.Elapsed.TotalMilliseconds,
                    GC.GetTotalAllocatedBytes() - allocated, count is null || count == drawing.Paths.Count ? "Passed" : "Failed count"));
            }
            catch (InvalidDataException error) when (count is > 30_000 && error.Message.Contains("exceeds", StringComparison.Ordinal))
            {
                parsing.Add(new(name, size, null, null, count, watch.Elapsed.TotalMilliseconds,
                    GC.GetTotalAllocatedBytes() - allocated, "Rejected at documented parser bound"));
                continue;
            }
            if (count is not null) continue;
            var scale = drawing.UnitHint switch
            {
                "mm" => .001m, "cm" => .01m, "m" => 1m, "in" => .0254m, "ft" => .3048m,
                "Unspecified" when name == "units-unitless" => 1m, // Explicit reference calibration.
                _ => throw new InvalidDataException($"Unexpected drawing units for {name}.")
            };
            var paths = drawing.Paths.ToDictionary(path => path.Id, StringComparer.OrdinalIgnoreCase);
            foreach (var row in File.ReadLines(Path.Combine(folder, "reference.csv")).Skip(1))
            {
                var parts = row.Split(',');
                if (parts is not [var key, var handle, var kind, var length, var area])
                    throw new InvalidDataException("Invalid AutoCAD reference row.");
                paths.TryGetValue(handle, out var path);
                if (kind == "unsupported")
                {
                    comparisons.Add(new(name, key, handle, "support status", "", null, null, null, null, null,
                        path is null ? "Skipped as expected" : "Failed: unsupported geometry was exposed"));
                    continue;
                }
                Compare("Length", "m", decimal.Parse(length) * scale);
                if (kind == "closed") Compare("Area", "m²", decimal.Parse(area) * scale * scale);

                void Compare(string mode, string unit, decimal expected)
                {
                    if (path is null)
                    {
                        comparisons.Add(new(name, key, handle, mode, unit, expected, null, null, null, null, "Failed: path missing"));
                        return;
                    }
                    var evidence = new DrawingEvidence("", "", 0, mode, unit, scale, path.Points);
                    var actual = evidence.Quantity();
                    var error = Math.Abs(actual - expected);
                    var relative = expected > 0 ? error / expected : 0;
                    var tolerance = key is "circle" or "arc" or "bulge"
                        ? Math.Max(.000001m, expected * .0001m) : .000001m;
                    comparisons.Add(new(name, key, handle, mode, unit, expected, actual, error, relative, tolerance,
                        error <= tolerance ? "Passed" : "Failed tolerance"));
                }
            }
        }
        File.WriteAllText(output, JsonSerializer.Serialize(new { Comparisons = comparisons, Parsing = parsing },
            new JsonSerializerOptions { WriteIndented = true }));
        var failures = comparisons.Count(item => item.Status.StartsWith("Failed", StringComparison.Ordinal)) +
            parsing.Count(item => item.Outcome.StartsWith("Failed", StringComparison.Ordinal));
        Console.WriteLine($"{comparisons.Count} reference checks, {parsing.Count} drawing parses, {failures} failures.");
        foreach (var item in comparisons.Where(item => item.Status.StartsWith("Failed", StringComparison.Ordinal)))
            Console.WriteLine($"{item.Drawing}/{item.Case}: {item.Status}");
        return failures == 0 ? 0 : 1;
    }
}
