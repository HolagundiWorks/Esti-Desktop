using Esti.Domain;
using Esti.Infrastructure;
using Esti.Infrastructure.Reports;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>
/// One synthetic project taken through the whole estimating-to-billing workflow: setup, pinned rates, measured items,
/// pricing, reports, approval, stale-edit protection, copy and reopen, agreement, running-account bills and their reports.
/// Every expected value is worked out by hand in the comments.
/// </summary>
public sealed class WorkflowTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-workflow-").FullName;
    private readonly SqliteProjectWorkbook store = new();

    private static WorkDefinition Pin(string id, string name, string unit, string rate) =>
        new(id, 1, name, unit, "Works", "Synthetic", "Fixture", "Synthetic", "") { Currency = "INR", Rate = rate, Code = id };

    private static MeasurementRow Row(string id, string count, string a, string b, string c, bool deduct = false) =>
        new(id, id, deduct, count, a, b, c, "", "Synthetic measurement");

    [Fact]
    public void EstimateToApprovalToBillingWorkflow()
    {
        var path = Path.Combine(directory, "hall.esti");
        var copy = Path.Combine(directory, "hall-copy.esti");

        // 1. Project and pinned rates.
        var project = store.Create(path, new("PRJ-1", "Synthetic hall", "Test town", "Synthetic client"));
        var brick = Pin("w-brick", "Brick masonry", "m³", "6000");
        var plaster = Pin("w-plaster", "12 mm plaster", "m²", "200");
        store.PinResources(path, project.Id, [brick, plaster]);
        Assert.Equal("Synthetic hall", store.Open(path).Details.Name);

        // 2. Estimate with three measured items.
        var estimate = store.CreateEstimate(path, project.Id, new("Civil works", EstimateType.Detailed, "Workflow test"));
        Assert.Contains(store.ListEstimates(path, project.Id), item => item.Id == estimate.Id);
        var masonry = new DraftItem("i1", "Shell", "Masonry", "Brick masonry", "masonry", brick.Id, brick.Version,
            [Row("wall", "2", "10", "230 mm", "3"), Row("door", "1", "1", "230 mm", "2.1", deduct: true)]);
        var finish = new DraftItem("i2", "Shell", "Finishes", "12 mm plaster", "wall", plaster.Id, plaster.Version,
            [Row("sides", "2", "10", "3", ""), Row("door", "1", "1", "2.1", "", deduct: true)]);
        var lump = new DraftItem("i3", "Shell", "Services", "Electrical allowance", "lump", null, null, [Row("ls", "1", "", "", "")])
            { Pricing = new ItemPricing(50000m, "Written quotation", 1m, [], []) };
        var draft = store.SaveDraft(path, project.Id, estimate.Id, store.ReadDraft(path, project.Id, estimate.Id)
            with { Items = [masonry, finish, lump] });

        // 3. Pricing, by hand:
        //    masonry 2 x 10 x 0.23 x 3 = 13.8 less 1 x 1 x 0.23 x 2.1 = 0.483 -> 13.317 m3 x 6000 = 79,902.00
        //    plaster 2 x 10 x 3 = 60 less 1 x 1 x 2.1 = 2.1 -> 57.9 m2 x 200 = 11,580.00
        //    lump sum 1 x 50,000 = 50,000.00
        var resources = store.OpenReadOnly(path).Resources;
        var priced = EstimatePricing.Calculate(draft, resources);
        Assert.True(priced.CanApprove);
        Assert.Equal(79902m, priced.Lines.Single(line => line.ItemId == "i1").Amount);
        Assert.Equal(11580m, priced.Lines.Single(line => line.ItemId == "i2").Amount);
        Assert.Equal(50000m, priced.Lines.Single(line => line.ItemId == "i3").Amount);
        Assert.Equal(141482m, priced.Total);

        // 4. Reports are produced and non-empty.
        var context = new EstimateExport.ReportContext(project.Details, estimate.Details, draft, null, EstimateExport.RateBasisOf(draft, resources));
        foreach (var extension in new[] { ".xlsx", ".pdf" })
        {
            var report = Path.Combine(directory, "estimate" + extension);
            EstimateExport.Write(report, "Synthetic hall", "DRAFT", priced, true, context);
            Assert.True(new FileInfo(report).Length > 1000, $"{extension} report is empty");
        }

        // 5. Approval freezes the draft: a stale save is rejected and the approval reproduces the total.
        var approved = store.Approve(path, project.Id, estimate.Id, draft.Version, "Synthetic QS");
        Assert.Equal(141482m, approved.Pricing.Total);
        Assert.Throws<InvalidOperationException>(() => store.SaveDraft(path, project.Id, estimate.Id, draft with { Items = [masonry] }));

        // 6. Copy and reopen keeps the approval and the totals.
        store.Duplicate(path, copy, project);
        var reopened = store.Open(copy);
        var copied = Assert.Single(store.ReadApprovals(copy, reopened.Id, estimate.Id));
        Assert.Equal(141482m, copied.Pricing.Total);
        Assert.Equal(141482m, EstimatePricing.Calculate(store.ReadDraft(copy, reopened.Id, estimate.Id), store.OpenReadOnly(copy).Resources).Total);

        // 7. A new revision opens for editing while the approval stays untouched.
        store.StartNextRevision(path, project.Id, estimate.Id, draft.Version);
        Assert.Equal(2, store.ReadDraft(path, project.Id, estimate.Id).RevisionNumber);
        Assert.Equal(141482m, Assert.Single(store.ReadApprovals(path, project.Id, estimate.Id)).Pricing.Total);

        // 8. Agreement from the same works, frozen, then two running-account bills at the agreed rates.
        var works = new[]
        {
            new AgreementWork("w-brick", "B1", "Brick masonry", "m³", "Synthetic", [], 6000m, 5500m),
            new AgreementWork("w-plaster", "P1", "12 mm plaster", "m²", "Synthetic", [], 200m, null)
        };
        var agreement = store.SaveAgreement(path, project.Id, new("Synthetic Builders", "2026-Q4", 0, works), false);
        agreement = store.SaveAgreement(path, project.Id, agreement, true);

        var first = store.CreateBill(path, project.Id, "Synthetic Builders", "2026-12-01");
        first = store.SaveBill(path, project.Id, first with { Items =
            [new BillItem("w-brick", "masonry", [Row("a", "1", "10", "230 mm", "3")]),   // 6.9 m3 x 5,500 = 37,950.00
             new BillItem("w-plaster", "wall", [Row("b", "1", "10", "3", "")])] });       // 30 m2 x 200 = 6,000.00
        var firstFinal = store.FinaliseBill(path, project.Id, first, "Synthetic Engineer");
        Assert.Equal(37950m, firstFinal.Lines.Single(line => line.SourceId == "w-brick").ThisAmount);
        Assert.Equal(6000m, firstFinal.Lines.Single(line => line.SourceId == "w-plaster").ThisAmount);
        Assert.Throws<InvalidOperationException>(() => store.SaveBill(path, project.Id, firstFinal));

        var second = store.CreateBill(path, project.Id, "Synthetic Builders", "2026-12-31");
        second = store.SaveBill(path, project.Id, second with { Items = [new BillItem("w-brick", "masonry", [Row("c", "1", "5", "230 mm", "3")])] }); // 3.45 m3
        var lines = BillPricing.Calculate(second, store.BillAgreement(path, project.Id, second), store.ReadBills(path, project.Id));
        var brickLine = lines.Single(line => line.SourceId == "w-brick");
        Assert.Equal(6.9m, brickLine.PreviousQuantity);
        Assert.Equal(3.45m, brickLine.ThisQuantity);
        Assert.Equal(10.35m, brickLine.UpToDateQuantity());
        Assert.Equal(37950m + 18975m, brickLine.UpToDateAmount()); // 3.45 x 5,500 = 18,975.00
        Assert.True(BillPricing.Ready(lines));

        // 9. The bill abstract can be written.
        var billPdf = Path.Combine(directory, "bill.pdf");
        ReportWriter.Write(billPdf, ProjectReports.Bill(project.Details, second, lines, agreement));
        Assert.True(new FileInfo(billPdf).Length > 1000);
    }

    public void Dispose() => Directory.Delete(directory, true);
}
