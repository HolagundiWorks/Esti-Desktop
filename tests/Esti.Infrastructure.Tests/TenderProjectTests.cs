using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class TenderProjectTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-tender-project").FullName;
    private readonly SqliteProjectWorkbook workbook = new();

    private static TenderPackage Package() => new("t1", "Synthetic works", "e1", "Civil", 1, "Synthetic office", "2027-01-31", "",
        [new TenderItem(new DraftItem("a", "Shell", "Walls", "Plaster", "wall", null, null,
            [new MeasurementRow("r", "North", false, "1", "10", "3", "", "", "")]), "P1", "Plaster", "m²", 30)])
    { ProjectCode = "PRJ-TEST-1", ClientName = "Synthetic client", Location = "Synthetic town", Description = "Plastering" };

    [Fact]
    public void AReceivedPackageBecomesAProjectWithTheSameCodeHoldingTheTenderAndBid()
    {
        var file = Path.Combine(directory, "works.esti");
        var package = Package();
        var project = TenderProjects.Create(workbook, file, package, "Synthetic builder");
        Assert.Equal(("PRJ-TEST-1", "Synthetic works", "Synthetic client", "Synthetic town"),
            (project.Details.Number, project.Details.Name, project.Details.Client, project.Details.Location));
        Assert.Equal("Synthetic builder", project.Details.Profile.Contractor);

        var record = TenderProjects.Add(workbook, file, project.Id, package);
        Assert.Empty(record.Bids);
        var bid = TenderBid.Blank(package) with { Bidder = "Synthetic builder" };
        bid = bid with { Lines = [bid.Lines[0] with { Rate = 100 }] };
        record = workbook.SaveTender(file, project.Id, record with { Bids = [bid] });

        // Opening the package again keeps the bid being priced.
        Assert.Equal(100, TenderProjects.Add(workbook, file, project.Id, package).Bids.Single().Lines[0].Rate);
        Assert.Equal(3000m, TenderProjects.Amount(package, record.Bids[0]));

        var summary = ProjectOverview.Read(workbook, file);
        Assert.Equal((1, 1, "PRJ-TEST-1", "2027-01-31", 0), (summary.Tenders.Count, summary.Bids, summary.Code, summary.NextDue, summary.Unanswered));
        Assert.True(summary.Stages > 0 && summary.NextStep.Length > 0);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }
}
