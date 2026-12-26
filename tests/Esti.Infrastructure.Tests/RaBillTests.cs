using Esti.Domain;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class RaBillTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-bills-").FullName;
    private readonly SqliteProjectWorkbook store = new();
    private string WorkbookPath => Path.Combine(directory, "site.esti");

    private static readonly AgreementWork Excavation = new("w-ex", "1.6.1", "Excavation for foundations", "m³", "Synthetic", [], 186m, 180m);
    private static readonly AgreementWork Plaster = new("w-pl", "8.1.1", "12 mm cement plaster", "m²", "Synthetic", [], 218m, null);

    private static MeasurementRow Row(string id, string count, string a, string b = "", string c = "", bool deduct = false) =>
        new(id, id, deduct, count, a, b, c, "", "");

    private (string ProjectId, AgreementSchedule Agreement) Setup()
    {
        var project = store.Create(WorkbookPath, new("P1", "Synthetic hall", "", ""));
        var draft = store.SaveAgreement(WorkbookPath, project.Id, new("Synthetic Builders", "2026-Q1", 0, [Excavation, Plaster]), false);
        return (project.Id, store.SaveAgreement(WorkbookPath, project.Id, draft, true));
    }

    [Fact]
    public void BillsCarryPreviousQuantitiesAndAmountsAtTheAgreedRates()
    {
        var (projectId, agreement) = Setup();
        var first = store.CreateBill(WorkbookPath, projectId, "synthetic builders", "2026-11-30");
        Assert.Equal(1, first.Number);
        Assert.Equal(agreement.FrozenVersion, first.AgreementVersion);
        Assert.Throws<InvalidOperationException>(() => store.CreateBill(WorkbookPath, projectId, "Synthetic Builders", "2026-12-01"));

        first = store.SaveBill(WorkbookPath, projectId, first with
        {
            Items = [new BillItem("w-ex", "excavation", [Row("f1", "4", "2", "2", "1.5")]),
                     new BillItem("w-pl", "wall", [Row("w1", "2", "10", "3"), Row("d1", "1", "1", "2", deduct: true)])]
        });
        var final = store.FinaliseBill(WorkbookPath, projectId, first, "Synthetic Checker");
        Assert.True(final.Final);
        var excavation = final.Lines.Single(line => line.SourceId == "w-ex");
        Assert.Equal(24m, excavation.ThisQuantity);
        Assert.Equal(4320m, excavation.ThisAmount); // agreed 180, not SOR 186
        Assert.Equal(58m * 218m, final.Lines.Single(line => line.SourceId == "w-pl").ThisAmount);
        Assert.Throws<InvalidOperationException>(() => store.SaveBill(WorkbookPath, projectId, final));

        var second = store.CreateBill(WorkbookPath, projectId, "Synthetic Builders", "2026-12-31");
        Assert.Equal(2, second.Number);
        second = store.SaveBill(WorkbookPath, projectId, second with
            { Items = [new BillItem("w-ex", "excavation", [Row("f2", "2", "2", "2", "1.5")])] });
        var lines = BillPricing.Calculate(second, store.BillAgreement(WorkbookPath, projectId, second), store.ReadBills(WorkbookPath, projectId));
        var line = lines.Single(item => item.SourceId == "w-ex");
        Assert.Equal(24m, line.PreviousQuantity);
        Assert.Equal(12m, line.ThisQuantity);
        Assert.Equal(36m, line.UpToDateQuantity());
        Assert.Equal(4320m + 2160m, line.UpToDateAmount());
        Assert.Equal(0m, lines.Single(item => item.SourceId == "w-pl").ThisQuantity);
    }

    [Fact]
    public void NewBillsUseTheRevisedAgreementWhileEarlierBillsKeepTheirRates()
    {
        var (projectId, agreement) = Setup();
        var first = store.CreateBill(WorkbookPath, projectId, "Synthetic Builders", "2026-11-30");
        var mapped = new MappedUse("u", MappedItemTests.Wall(), [new MappedRow("r", "Hall", "1",
            new Dictionary<string, string> { ["l"] = "1", ["h"] = "1", ["o"] = "" })]);
        first = store.SaveBill(WorkbookPath, projectId, first with { Items = [new BillItem("w-ex", "volume", [Row("v", "1", "10")])], Uses = [mapped] });
        store.FinaliseBill(WorkbookPath, projectId, first, "Checker");

        var revision = store.SaveAgreement(WorkbookPath, projectId, agreement, freeze: false, beginRevision: true);
        var revised = store.SaveAgreement(WorkbookPath, projectId,
            revision with { Works = [Excavation with { OverrideRate = 200m }, Plaster] }, true);
        Assert.NotEqual(agreement.FrozenVersion, revised.FrozenVersion);

        var second = store.CreateBill(WorkbookPath, projectId, "Synthetic Builders", "2026-12-31");
        // The mapped item comes along to the next bill without last time's dimensions.
        Assert.Empty(Assert.Single(second.Uses).Rows);
        Assert.Equal(revised.FrozenVersion, second.AgreementVersion);
        second = store.SaveBill(WorkbookPath, projectId, second with { Items = [new BillItem("w-ex", "volume", [Row("v", "1", "5")])] });
        var final = store.FinaliseBill(WorkbookPath, projectId, second, "Checker");
        var line = final.Lines.Single(item => item.SourceId == "w-ex");
        Assert.Equal(1800m, line.PreviousAmount);
        Assert.Equal(1000m, line.ThisAmount);
        Assert.Equal(180m, store.ReadBills(WorkbookPath, projectId).Single(bill => bill.Number == 1).Lines.Single(item => item.SourceId == "w-ex").Rate);
    }

    [Fact]
    public void RejectsInvalidBillsAndKeepsFinalBillsIntact()
    {
        var project = store.Create(WorkbookPath, new("P1", "Synthetic hall", "", ""));
        var draftAgreement = store.SaveAgreement(WorkbookPath, project.Id, new("Synthetic Builders", "2026-Q1", 0, [Excavation]), false);
        Assert.Throws<InvalidOperationException>(() => store.CreateBill(WorkbookPath, project.Id, "Synthetic Builders", "2026-11-30"));
        store.SaveAgreement(WorkbookPath, project.Id, draftAgreement, true);
        Assert.Throws<ArgumentException>(() => store.CreateBill(WorkbookPath, project.Id, "Synthetic Builders", "30-11-2026"));

        var bill = store.CreateBill(WorkbookPath, project.Id, "Synthetic Builders", "2026-11-30");
        Assert.Throws<ArgumentException>(() => store.SaveBill(WorkbookPath, project.Id, bill with { Items = [new BillItem("other", "volume", [])] }));
        Assert.Throws<ArgumentException>(() => store.SaveBill(WorkbookPath, project.Id, bill with { Items = [new BillItem("w-ex", "floor", [])] }));
        var incomplete = store.SaveBill(WorkbookPath, project.Id, bill with { Items = [new BillItem("w-ex", "excavation", [Row("f", "1", "2", "", "")])] });
        Assert.Throws<InvalidOperationException>(() => store.FinaliseBill(WorkbookPath, project.Id, incomplete, "Checker"));
        Assert.Throws<InvalidOperationException>(() => store.SaveBill(WorkbookPath, project.Id, bill));

        store.DiscardBill(WorkbookPath, project.Id, incomplete);
        Assert.Empty(store.ReadBills(WorkbookPath, project.Id));
    }

    [Fact]
    public void BillAndAgreementReportsExportToExcelAndPdf()
    {
        var (projectId, agreement) = Setup();
        var bill = store.CreateBill(WorkbookPath, projectId, "Synthetic Builders", "2026-11-30");
        bill = store.SaveBill(WorkbookPath, projectId, bill with
            { Items = [new BillItem("w-ex", "excavation", [Row("=SUM(1)", "4", "2", "2", "1.5")])] });
        var final = store.FinaliseBill(WorkbookPath, projectId, bill, "Synthetic Checker");
        var details = store.Open(WorkbookPath).Details;

        var billReport = Reports.ProjectReports.Bill(details, final, final.Lines, agreement);
        var agreementReport = Reports.ProjectReports.Agreement(details, agreement);
        Assert.Contains(agreementReport.Tables[0].Columns, column => column.Header == "Agreed quantity");
        Assert.All(agreementReport.Tables[0].Rows, row => Assert.Equal(agreementReport.Tables[0].Columns.Count, row.Cells.Count));
        foreach (var report in new[] { billReport, agreementReport })
        {
            var pdf = Path.Combine(directory, $"{report.Tables[0].Title}.pdf");
            Reports.ReportWriter.Write(pdf, report);
            Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(pdf), 0, 5));
            // The document title is embedded for assistive technology and the window caption of PDF readers.
            Assert.Contains("/Title", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(pdf)));
        }

        var excel = Path.Combine(directory, "bill.xlsx");
        Reports.ReportWriter.Write(excel, billReport);
        using (var workbook = new ClosedXML.Excel.XLWorkbook(excel))
        {
            Assert.Equal(["Cover", "Abstract", "Measurements"], workbook.Worksheets.Select(sheet => sheet.Name));
            var summary = workbook.Worksheet("Abstract");
            Assert.Equal("1.6.1", summary.Cell(5, 2).GetString());
            Assert.Equal(4320d, summary.Cell(5, 10).GetDouble());           // this bill amount at the agreed rate
            Assert.Equal(4320d, summary.Cell(7, 11).GetDouble());           // total row, up to date
            var measurements = workbook.Worksheet("Measurements");
            Assert.Equal("=SUM(1)", measurements.Cell(6, 2).GetString());
            Assert.False(measurements.Cell(6, 2).HasFormula);
        }

        var schedule = Path.Combine(directory, "agreement.xlsx");
        Reports.ReportWriter.Write(schedule, agreementReport);
        using (var workbook = new ClosedXML.Excel.XLWorkbook(schedule))
        {
            var sheet = workbook.Worksheet("Agreement schedule");
            Assert.Equal(186d, sheet.Cell(5, 6).GetDouble());
            Assert.Equal(180d, sheet.Cell(5, 7).GetDouble());
            Assert.Equal(218d, sheet.Cell(6, 7).GetDouble());                // blank override pays the SOR rate
        }
        Assert.Throws<ArgumentException>(() => Reports.ReportWriter.Write(Path.Combine(directory, "bill.docx"), billReport));
    }

    [Fact]
    public void UpgradesSchemaEightBeforeBilling()
    {
        var (projectId, _) = Setup();
        Execute("DROP INDEX ra_bill_one_draft; DROP TABLE ra_bill; PRAGMA user_version = 8;");
        Assert.Empty(store.ReadBills(WorkbookPath, projectId));
        Assert.Throws<InvalidDataException>(() => store.CreateBill(WorkbookPath, projectId, "Synthetic Builders", "2026-11-30"));
        store.Open(WorkbookPath);
        Assert.Equal(12L, Execute("PRAGMA user_version;"));
        Assert.Single(Directory.GetFiles(directory, "site.schema8.*.estibak"));
        Assert.Equal(1, store.CreateBill(WorkbookPath, projectId, "Synthetic Builders", "2026-11-30").Number);
    }

    private object? Execute(string sql)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = WorkbookPath, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);
}
