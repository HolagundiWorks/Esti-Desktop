using Esti.Domain;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class WorkBreakdownTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-trades-").FullName;

    private static DraftItem Item(string id, string description, string template = "area") =>
        new(id, "Works", "", description, template, null, null, []);

    [Fact]
    public void EverySubItemCanBeMeasuredAndNamesARealMarketItem()
    {
        var market = MarketRateStore.Defaults.ToDictionary(item => item.Code);
        Assert.Equal(12, WorkBreakdown.Trades.Count);
        foreach (var sub in WorkBreakdown.Trades.SelectMany(trade => trade.MainItems).SelectMany(main => main.SubItems))
        {
            var template = MeasurementTemplate.Find(sub.Template);
            if (sub.Market is { } code) Assert.True(MeasurementCalculator.Compatible(market[code].Unit, template), sub.Name);
        }
    }

    [Theory]
    [InlineData("Cement plaster 12 mm", "Civil works")]
    [InlineData("Painting to doors", "Finishing works")]
    [InlineData("Door frames in teak wood", "Wood works")]
    [InlineData("Vitrified tile flooring", "Flooring works")]
    [InlineData("Gypsum board ceiling", "False ceiling works")]
    [InlineData("uPVC sliding window", "uPVC and system aluminium works")]
    [InlineData("Something unrecognised", "Civil works")]
    [InlineData("Flush door shutter", "Wood works")]
    public void SuggestsTheKindOfWork(string description, string trade) =>
        // A heading such as "Masonry" does not outweigh what the description says.
        Assert.Equal(trade, WorkBreakdown.Suggest(Item("a", description) with { Chapter = "Masonry" }).Name);

    [Fact]
    public void AGeneralPackageNameDoesNotHideTheWorkButAPickedItemStays()
    {
        Assert.Equal("Wood works", WorkBreakdown.Suggest(Item("a", "Flush door shutter") with { Package = "Civil works" }).Name);
        Assert.Equal("Wood works", WorkBreakdown.Suggest(Item("b", "Door hardware glazing") with
            { Package = "Wood works", Chapter = "Doors" }).Name);
    }

    [Fact]
    public void SplitEstimatesSaveAndCoveredItemsStayWithTheirRate()
    {
        var store = new SqliteProjectWorkbook();
        var path = Path.Combine(directory, "site.esti");
        var project = store.Create(path, new("P1", "Synthetic hall", "", ""));
        DraftItem[] items = [Item("a", "Brick masonry", "wall"), Item("b", "Painting"),
            Item("c", "Painting of the same wall") with { CoveredBy = new("a", "Composite rate") }];
        var groups = WorkBreakdown.Split(items, new Dictionary<string, string>
            { ["a"] = "Civil works", ["b"] = "Finishing works", ["c"] = "Finishing works" });
        Assert.Equal(["a", "c"], groups.Single(group => group.Trade.Name == "Civil works").Items.Select(item => item.Id));
        foreach (var (trade, shared) in groups)
        {
            var created = store.CreateEstimate(path, project.Id, new(trade.Name, trade.Type, "Split"));
            var saved = store.SaveDraft(path, project.Id, created.Id, store.ReadDraft(path, project.Id, created.Id) with { Items = shared });
            Assert.All(saved.Items, item => Assert.Equal(trade.Name, item.Package));
        }
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, true);
    }
}
