using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class TenderTests
{
    private static ApprovedEstimate Approved()
    {
        WorkDefinition[] resources = [new("res", 1, "res", "m²", "Fixture", "Fixture", "Synthetic", "Synthetic", "")
            { Currency = "INR", Rate = "100", Code = "P1" }];
        var draft = new DraftEstimate(0, [new("a", "Shell", "Walls", "Plaster", "wall", "res", 1,
            [new("r", "North", false, "1", "10", "3", "", "", "")])]);
        return new("e", 2, "Synthetic approver", DateTimeOffset.UnixEpoch,
            new Project("p", new ProjectDetails("N", "Synthetic", "", ""), 1), new EstimateDetails("Estimate", EstimateType.Tender, ""),
            draft, resources, EstimatePricing.Calculate(draft, resources));
    }

    private static TenderBid Bid(TenderPackage tender, string bidder, decimal rate, string length = "10")
    {
        var blank = TenderBid.Blank(tender);
        var line = blank.Lines[0];
        return blank with { Bidder = bidder, SubmittedAt = DateTimeOffset.UnixEpoch, Lines = [line with { Rate = rate,
            Sheet = line.Sheet with { Rows = [line.Sheet.Rows[0] with { A = length }] } }] };
    }

    [Fact]
    public void TenderAndBidFilesRoundTripWithoutEngineerRatesAndRankBidders()
    {
        var tender = TenderPackage.From(Approved(), "Office", "2027-01-31", "Quote all items.");
        var item = Assert.Single(tender.Items);
        Assert.Equal((30m, "m²", "Plaster"), (item.Quantity, item.Unit, item.Specification));
        Assert.Null(item.Sheet.ResourceId);
        Assert.Null(item.Sheet.Pricing);

        var root = Directory.CreateTempSubdirectory("esti-tender-");
        try
        {
            var tenderPath = Path.Combine(root.FullName, "t.estitender");
            TenderFiles.WriteTender(tenderPath, tender);
            var opened = TenderFiles.ReadTender(tenderPath);
            var bidPath = Path.Combine(root.FullName, "b.estibid");
            TenderFiles.WriteBid(bidPath, opened, Bid(opened, "B", 120));
            var returned = TenderFiles.ReadBid(bidPath).Bid.Validated(tender);

            var scoring = new TenderScoring(80, [new("Experience", 20)], new Dictionary<string, IReadOnlyDictionary<string, decimal>>
                { ["B"] = new Dictionary<string, decimal> { ["Experience"] = 100 } });
            var added = returned.Lines.Append(new BidLine(new DraftItem("x", "", "", "Extra", "count", null, null,
                [new("1", "", false, "2", "", "", "", "", "")]), "each", 50, "Needed", "", false, new Dictionary<string, string>())).ToArray();
            var record = new TenderRecord(tender, 0, [Bid(tender, "A", 100, "12"), returned with { Lines = added },
                Bid(tender, "C", 1) with { Lines = [] }], scoring);
            var ranked = TenderEvaluation.Rank(record);

            // B is dearer but scores on experience: 80×(3000/3600)+20 = 86.67 against A's 80.
            Assert.Equal(["B", "A", "C"], ranked.Select(standing => standing.Bidder));
            Assert.Equal((3600m, 3700m, 86.67m), (ranked[0].Comparable, ranked[0].Proposed, ranked[0].Total));
            Assert.Equal((3000m, 3600m, 80m), (ranked[1].Comparable, ranked[1].Proposed, ranked[1].PriceScore));
            Assert.Null(ranked[2].Rank);
            Assert.Equal(1, ranked[2].Unpriced);

            var change = TenderEvaluation.Changes(tender, record.Bids[0]).Single();
            Assert.Equal(("Measurement changed", "North: 1 × 10 × 3", "North: 1 × 12 × 3"), (change.Kind, change.Issued, change.Bid));
            Assert.Contains(TenderEvaluation.Changes(tender, record.Bids[1]), item => item.Kind == "Item added");
            var report = Path.Combine(root.FullName, "r.xlsx");
            Reports.ReportWriter.Write(report, Reports.ProjectReports.Tender(record));
            Reports.ReportWriter.Write(Path.ChangeExtension(report, ".pdf"), Reports.ProjectReports.Tender(record));

            var workbook = new SqliteProjectWorkbook();
            var project = workbook.Create(Path.Combine(root.FullName, "p.esti"), new ProjectDetails("N", "Synthetic", "", ""));
            var path = Path.Combine(root.FullName, "p.esti");
            var saved = workbook.SaveTender(path, project.Id, record with { Bids = [record.Bids[0], record.Bids[1]] });
            Assert.Equal(2, Assert.Single(workbook.ReadTenders(path, project.Id)).Bids.Count);
            Assert.Throws<InvalidOperationException>(() => workbook.SaveTender(path, project.Id, saved with { Version = 0 }));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void ABidForAnotherTenderOrWithAChangedUnitIsRejected()
    {
        var tender = TenderPackage.From(Approved(), "Office", "", "");
        var bid = Bid(tender, "A", 100);
        Assert.Throws<InvalidDataException>(() => (bid with { TenderId = "other" }).Validated(tender));
        Assert.Throws<InvalidDataException>(() => (bid with { Lines = [bid.Lines[0] with { Unit = "ft²" }] }).Validated(tender));
        Assert.Throws<InvalidDataException>(() => (bid with { Lines = [bid.Lines[0] with { Rate = -1 }] }).Validated(tender));
        Assert.Throws<ArgumentException>(() => new TenderScoring(90, [], TenderScoring.PriceOnly.Marks).Validated());
    }
}
