using Esti.Application;
using Esti.Domain;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>Additional quantities and additional items on running bills.</summary>
public sealed class RunningBillTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-running-").FullName;
    private readonly SqliteProjectWorkbook store = new();
    private string WorkbookPath => Path.Combine(directory, "site.esti");

    private static readonly AgreementWork Excavation =
        new("w-ex", "1.6.1", "Excavation for foundations", "m³", "Synthetic", [], 100m, null) { Quantity = 20m };
    private static readonly AdditionalItem Pump = new("x-1", "AD-01", "Dewatering", "m³", 50m, "Site instruction 4");

    private static BillItem Measured(string id, string quantity) =>
        new(id, "volume", [new MeasurementRow($"{id}-{quantity}", "Row", false, "1", quantity, "", "", "", "")]);

    private string Setup()
    {
        var project = store.Create(WorkbookPath, new("P1", "Synthetic hall", "", ""));
        var draft = store.SaveAgreement(WorkbookPath, project.Id, new("Synthetic Builders", "2026-Q1", 0, [Excavation]), false);
        store.SaveAgreement(WorkbookPath, project.Id, draft, true);
        return project.Id;
    }

    [Fact]
    public void AdditionalQuantitiesAndItemsAreShownAndCarriedForward()
    {
        var project = Setup();
        var first = store.CreateBill(WorkbookPath, project, "Synthetic Builders", "2026-11-30");
        first = store.SaveBill(WorkbookPath, project, first with
            { Additions = [Pump], Items = [Measured("w-ex", "18"), Measured("x-1", "4")] });
        var certified = store.FinaliseBill(WorkbookPath, project, first, "Checker");
        var added = certified.Lines.Single(line => line.SourceId == "x-1");
        Assert.True(added.Additional);
        Assert.Equal(200m, added.ThisAmount);
        Assert.Equal(0m, certified.Lines.Single(line => line.SourceId == "w-ex").ExcessQuantity);

        var second = store.CreateBill(WorkbookPath, project, "Synthetic Builders", "2026-12-31");
        second = store.SaveBill(WorkbookPath, project, second with { Items = [Measured("w-ex", "5"), Measured("x-1", "1")] });
        var lines = BillPricing.Calculate(second, store.BillAgreement(WorkbookPath, project, second), store.ReadBills(WorkbookPath, project));
        var excavation = lines.Single(line => line.SourceId == "w-ex");
        Assert.Equal(3m, excavation.ExcessQuantity); // 23 measured against 20 agreed
        Assert.Equal(300m, excavation.ExcessAmount);
        var carried = lines.Single(line => line.SourceId == "x-1");
        Assert.True(carried.Additional);
        Assert.Equal(200m, carried.PreviousAmount);
        Assert.Equal(250m, carried.UpToDateAmount());
        Assert.Equal("Site instruction 4", carried.Reference);
        Assert.True(BillPricing.Ready(lines));

        var report = Reports.ProjectReports.Bill(new ProjectDetails("P1", "Synthetic hall", "", ""), second, lines,
            store.BillAgreement(WorkbookPath, project, second));
        var beyond = report.Tables.Single(table => table.Title == "Additional quantities and items");
        Assert.Equal(2, beyond.Rows.Count);
        Assert.Contains(report.Tables, table => table.Title == "Measurements");

        var notices = Attention.For(new DateOnly(2027, 1, 1), false, [], [], "",
            [(certified, certified.Lines), (second, lines)]);
        Assert.Contains(notices, item => item.Text.Contains("beyond the agreed quantity"));
        Assert.Contains(notices, item => item.Text.Contains("still a draft"));
    }

    [Fact]
    public void AnAdditionalItemCannotReuseAnotherCodeOrBeMeasuredWithoutBeingAdded()
    {
        var project = Setup();
        var bill = store.CreateBill(WorkbookPath, project, "Synthetic Builders", "2026-11-30");
        Assert.Throws<ArgumentException>(() => store.SaveBill(WorkbookPath, project, bill with { Additions = [Pump with { Code = "1.6.1" }] }));
        Assert.Throws<ArgumentException>(() => store.SaveBill(WorkbookPath, project, bill with { Items = [Measured("x-1", "1")] }));
    }

    [Fact]
    public void BidsDueAndLateTasksAreRaised()
    {
        var notices = Attention.For(new DateOnly(2027, 1, 10), true,
            [new TenderState("Works", "2027-01-12", false, false), new TenderState("Later", "2027-03-01", false, false),
             new TenderState("Sent", "2027-01-11", true, false)],
            [new ProjectTask("t", "Footings", "", 3, "", 0, [])], "2027-01-01", []);
        Assert.Equal(2, notices.Count);
        Assert.Contains(notices, item => item.Text == "Bid not submitted for Works: due in 2 day(s).");
        Assert.Contains(notices, item => item.Section == "schedule");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, true);
    }
}
