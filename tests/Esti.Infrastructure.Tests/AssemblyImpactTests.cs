using Esti.Application;
using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class AssemblyImpactTests
{
    private static DraftItem Item(bool withManualRow)
    {
        List<MeasurementRow> rows = [new("generated", "Wall", false, "1", "", "", "", "", "") { AssemblyOutput = true }];
        if (withManualRow) rows.Add(new("manual", "Extra", false, "1", "2", "3", "1", "", ""));
        return new("work", "Building", "Wall", "Brick work", "masonry", null, null, rows) { Assembly = AssemblyGraph.Wall("masonry") };
    }

    [Fact]
    public void RemovingTheOnlyRowLeavesZeroAndSaysSo()
    {
        var impact = AssemblyImpact.OfRemoving(Item(false));

        Assert.Equal(7.4106m, impact.Before);
        Assert.Equal(0m, impact.After);
        Assert.Equal(0, impact.ManualRows);
        Assert.Contains("7.41", impact.Describe());
        Assert.Contains("new measurements", impact.Describe());
    }

    [Fact]
    public void ManualRowsStayAndTheirQuantityRemains()
    {
        var item = Item(true);
        var impact = AssemblyImpact.OfRemoving(item);

        Assert.Equal(1, impact.ManualRows);
        Assert.Equal(6m, impact.After);
        Assert.Equal(7.4106m + 6m, impact.Before);
        Assert.Contains("1 manual measurement row", impact.Describe());
        Assert.NotNull(item.Assembly);
        Assert.Equal(2, item.Rows.Count);
    }
}
