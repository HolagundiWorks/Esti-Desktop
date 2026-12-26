// ARTO performance harness. Builds synthetic workloads in a temporary folder and prints median timings.
// Usage: dotnet run --project tools/Esti.Benchmarks -c Release [-- --items 500 --rows 6 --bills 20 --runs 5]
using System.Diagnostics;
using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Esti.Infrastructure.Reports;

if (args is ["--release-fixture", var fixture]) return CreateReleaseFixture(fixture);
if (args is ["--cad-qualification", var references, var reportPath]) return CadQualification.Run(references, reportPath);
if (args is ["--cad-estimate-fixture", var drawingPath, var fixtureOutput])
    return CadQualification.CreateEstimateFixture(drawingPath, fixtureOutput);
var options = Options.Parse(args);
if (args.Length >= 2 && args[0] == "--seed-app") return SeedApp(args[1], options);
var folder = Directory.CreateTempSubdirectory("esti-bench-").FullName;
var results = new List<(string Name, double Ms, string Note)>();
try
{
    void Time(string name, int runs, Action action, string note = "")
    {
        var samples = new List<double>();
        for (var run = 0; run < runs; run++)
        {
            var clock = Stopwatch.StartNew();
            action();
            samples.Add(clock.Elapsed.TotalMilliseconds);
        }
        samples.Sort();
        results.Add((name, samples[samples.Count / 2], note));
    }

    // Catalogue: first parse is a cold read of the bundled CSVs; later reads reuse it.
    var csv = Path.Combine(AppContext.BaseDirectory, "Esti_SOR_CSV");
    RateCard card = null!;
    Time("RateCard first load (cold parse)", 1, () => { card = new RateCard(csv, Path.Combine(folder, "RateCards")); _ = card.Rows(RateCard.BundledVersion).Count; });
    Time("RateCard.Rows(version) repeat", options.Runs, () => _ = card.Rows(RateCard.BundledVersion).Count);
    var works = card.Rows(RateCard.BundledVersion).Where(row => row.Category == "Works" && row.DisplayWorkItem
        && row.Get("unit") is "m³" or "m3" && row.Get("rate_inr").Length > 0).Take(40).ToArray();

    // Large estimate: N items of M rows each, priced from pinned SOR works.
    var store = new SqliteProjectWorkbook();
    var path = Path.Combine(folder, "large.esti");
    var project = store.Create(path, new ProjectDetails("BENCH", "Benchmark project", "", ""));
    var pins = works.Select(row => RateCard.EstimateWork(row, RateCard.BundledVersion)).ToArray();
    foreach (var pin in pins) store.PinResource(path, project.Id, pin);
    var estimate = store.CreateEstimate(path, project.Id, new("Large estimate", EstimateType.Detailed, "Benchmark"));
    var items = Enumerable.Range(0, options.Items).Select(index =>
    {
        var pin = pins[index % pins.Length];
        return new DraftItem($"i{index}", "Civil", $"Chapter {index % 12}", $"Item {index}", "column", pin.Id, pin.Version,
            Enumerable.Range(0, options.Rows).Select(row => new MeasurementRow($"r{row}", $"Row {row}", row == options.Rows - 1,
                (1 + row % 4).ToString(CultureInfo.InvariantCulture), "2.5", "0.45", "3.15", "", "")).ToArray());
    }).ToArray();
    var draft = store.ReadDraft(path, project.Id, estimate.Id);
    Time($"SaveDraft {options.Items} items x {options.Rows} rows", 1, () => draft = store.SaveDraft(path, project.Id, estimate.Id, draft with { Items = items }));
    Time("ReadDraft", options.Runs, () => _ = store.ReadDraft(path, project.Id, estimate.Id));
    Time("Open workbook", options.Runs, () => _ = store.Open(path));
    Time("OpenReadOnly (with resources)", options.Runs, () => _ = store.OpenReadOnly(path).Resources.Count);
    var resources = store.OpenReadOnly(path).Resources;
    PricedEstimate priced = null!;
    Time("EstimatePricing.Calculate (whole estimate)", options.Runs, () => priced = EstimatePricing.Calculate(draft, resources));
    Time("MeasurementCalculator, one item", options.Runs * 20, () => _ = MeasurementCalculator.Calculate(items[0]));
    var report = Path.Combine(folder, "report");
    var context = new EstimateExport.ReportContext(project.Details, estimate.Details, draft, null, EstimateExport.RateBasisOf(draft, resources));
    Time("Estimate report to Excel", options.Runs, () => EstimateExport.Write(report + ".xlsx", "Bench", "DRAFT", priced, true, context),
        $"{options.Items} items");
    Time("Estimate report to PDF", options.Runs, () => EstimateExport.Write(report + ".pdf", "Bench", "DRAFT", priced, true, context));
    var pdfBytes = new FileInfo(report + ".pdf").Length;
    var xlsxBytes = new FileInfo(report + ".xlsx").Length;

    // Billing: an agreement with the pinned works and a series of final bills.
    var agreementWorks = works.Select(row => new AgreementWork(row.Id, row.Code, row.Description, row.Get("unit"), row.File, row.Parents,
        decimal.Parse(row.Get("rate_inr"), CultureInfo.InvariantCulture), null)).ToArray();
    var agreement = store.SaveAgreement(path, project.Id, new AgreementSchedule("Bench Builders", RateCard.BundledVersion, 0, agreementWorks), false);
    agreement = store.SaveAgreement(path, project.Id, agreement, true);
    for (var number = 0; number < options.Bills; number++)
    {
        var bill = store.CreateBill(path, project.Id, "Bench Builders", "2026-11-30");
        bill = store.SaveBill(path, project.Id, bill with { Items = agreementWorks.Select(work =>
            new BillItem(work.SourceId, "column", [new MeasurementRow("r", "Row", false, "2", "1.5", "0.3", "1.2", "", "")])).ToArray() });
        store.FinaliseBill(path, project.Id, bill, "Bench");
    }
    var bills = store.ReadBills(path, project.Id);
    Time($"ReadBills ({options.Bills} final bills)", options.Runs, () => _ = store.ReadBills(path, project.Id).Count);
    Time("Price bill list, one BillAgreement per bill", options.Runs, () =>
    {
        foreach (var bill in bills) _ = BillPricing.Calculate(bill, store.BillAgreement(path, project.Id, bill), bills);
    });
    Time("Price bill list, agreement read once", options.Runs, () =>
    {
        var frozen = store.ReadAgreements(path, project.Id).SelectMany(item => item.FrozenVersions()).ToDictionary(item => item.FrozenVersion!);
        foreach (var bill in bills) _ = BillPricing.Calculate(bill, frozen[bill.AgreementVersion], bills);
    });
    var last = bills[^1];
    Time("RA bill report to PDF", options.Runs, () => ReportWriter.Write(report + "-bill.pdf",
        ProjectReports.Bill(project.Details, last, last.Lines, agreement)));

    Console.WriteLine($"ARTO benchmarks · {DateTime.Now:yyyy-MM-dd HH:mm} · .NET {Environment.Version} · {Environment.ProcessorCount} logical CPUs");
    Console.WriteLine($"Workload: {options.Items} items x {options.Rows} rows, {options.Bills} bills, median of {options.Runs} runs");
    Console.WriteLine($"Workbook {new FileInfo(path).Length / 1024:N0} KiB · Excel {xlsxBytes / 1024:N0} KiB · PDF {pdfBytes / 1024:N0} KiB");
    foreach (var (name, ms, note) in results) Console.WriteLine($"| {name} | {ms,10:N1} ms | {note} |");
    Console.WriteLine($"Managed heap after run: {GC.GetTotalMemory(true) / 1024 / 1024:N1} MiB");
    return 0;
}
finally
{
    try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
}

static int CreateReleaseFixture(string path)
{
    var store = new SqliteProjectWorkbook();
    var project = store.Create(path, new ProjectDetails("RELEASE-FIXTURE", "Synthetic release workbook", "", ""));
    var estimate = store.CreateEstimate(path, project.Id, new("Release fixture estimate", EstimateType.Detailed, ""));
    var draft = store.ReadDraft(path, project.Id, estimate.Id);
    var row = new MeasurementRow("fixture-row", "Synthetic masonry", false, "1", "3.0153", "", "", "", "Release verification");
    var item = new DraftItem("fixture-item", "", "Masonry", "Synthetic masonry", "volume", null, null, [row])
        { Pricing = new ItemPricing(100m, "Synthetic release fixture", 1m, [], []) };
    draft = store.SaveDraft(path, project.Id, estimate.Id, draft with { Items = [item] });
    store.Approve(path, project.Id, estimate.Id, draft.Version, "Release verification");
    var approved = store.ReadApprovals(path, project.Id, estimate.Id).Single();
    if (approved.Pricing.Total != 301.53m) throw new InvalidDataException("Synthetic approval did not reproduce.");
    Console.WriteLine("Created a synthetic workbook with one approved INR 301.53 estimate.");
    return 0;
}

/// <summary>Writes a portable app data folder holding one large estimate, for timing the UI against it.</summary>
static int SeedApp(string app, Options options)
{
    var unitIndex = Array.IndexOf(Environment.GetCommandLineArgs(), "--unit");
    var unit = unitIndex >= 0 ? Environment.GetCommandLineArgs()[unitIndex + 1] : "m³";
    var template = unit == "m²" ? "wall" : "column";
    var data = Path.Combine(app, "Data");
    var projects = Path.Combine(app, "Bench projects");
    Directory.CreateDirectory(data);
    Directory.CreateDirectory(projects);
    File.WriteAllText(Path.Combine(app, "ESTI.portable"), "");
    var card = new RateCard(Path.Combine(AppContext.BaseDirectory, "Esti_SOR_CSV"), Path.Combine(data, "RateCards"));
    var pins = card.Rows(RateCard.BundledVersion).Where(row => row.Category == "Works" && row.DisplayWorkItem
        && (row.Get("unit") == unit || unit == "m³" && row.Get("unit") == "m3") && row.Get("rate_inr").Length > 0).Take(40)
        .Select(row => RateCard.EstimateWork(row, RateCard.BundledVersion)).ToArray();
    var store = new SqliteProjectWorkbook();
    var path = Path.Combine(projects, "Benchmark project.esti");
    if (File.Exists(path)) File.Delete(path);
    var project = store.Create(path, new ProjectDetails("BENCH", "Benchmark project", "", ""));
    foreach (var pin in pins) store.PinResource(path, project.Id, pin);
    var estimate = store.CreateEstimate(path, project.Id, new("Large estimate", EstimateType.Detailed, "Benchmark"));
    var draft = store.ReadDraft(path, project.Id, estimate.Id);
    store.SaveDraft(path, project.Id, estimate.Id, draft with { Items = Enumerable.Range(0, options.Items).Select(index =>
    {
        var pin = pins[index % pins.Length];
        return new DraftItem($"i{index}", "Civil", $"Chapter {index % 12}", $"Item {index}", template, pin.Id, pin.Version,
            Enumerable.Range(0, options.Rows).Select(row => new MeasurementRow($"r{row}", $"Row {row}", false, "1", "2.5", "0.45", "3.15", "", "")).ToArray());
    }).ToArray() });
    new SqliteProjectHistory(Path.Combine(data, "preferences.sqlite")).Record(new Esti.Application.RecentProject(path, project.Id, project.Details.Name));
    Console.WriteLine($"Seeded {path}: {options.Items} items x {options.Rows} rows");
    return 0;
}

internal sealed record Options(int Items, int Rows, int Bills, int Runs)
{
    public static Options Parse(string[] args)
    {
        int Value(string name, int fallback)
        {
            var index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out var value) && value > 0 ? value : fallback;
        }
        return new(Value("--items", 500), Value("--rows", 6), Value("--bills", 20), Value("--runs", 5));
    }
}
