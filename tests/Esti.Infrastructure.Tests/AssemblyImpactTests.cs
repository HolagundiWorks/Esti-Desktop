using Esti.Application;
using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class AssemblyImpactTests
{
    [Theory]
    [InlineData("masonry")]
    [InlineData("area")]
    public void An_assembly_opens_as_nodes_with_the_same_result_and_fills_no_item(string template)
    {
        var assembly = AssemblyGraph.Wall(template);
        var graph = QuantityMapper.OpenAssembly(MapperGraph.Empty, assembly, 0, 0);
        var item = Item(false);
        var values = QuantityMapper.Evaluate(graph, [item]);
        foreach (var expected in AssemblyCalculator.Evaluate(assembly))
        {
            var value = values[graph.Nodes.Single(node => node.Label == expected.Name).Id];
            Assert.Equal((expected.Value, expected.Unit), (value.Value, value.Unit));
        }
        Assert.Equal(item.Rows, Assert.Single(QuantityMapper.Apply(graph, [item])).Rows);

        // One node may feed both sides of another, and plain numbers have no unit.
        var square = new AssemblyGraph(1, [new("a", "Side", "Input", "m", 3), new("n", "Count", "Input", "scalar", 2),
            new("s", "Square", "Multiply", "m²", 0, "a", "a"), new("t", "Total", "Multiply", "m²", 0, "s", "n")], "t");
        var opened = QuantityMapper.OpenAssembly(MapperGraph.Empty, square, 0, 0);
        Assert.Equal(18m, QuantityMapper.Evaluate(opened, [])[opened.Nodes[^1].Id].Value);
        Assert.Throws<ArgumentException>(() => QuantityMapper.OpenAssembly(MapperGraph.Empty,
            new(1, [new("a", "Offset", "Input", "m", -1), new("b", "Zero", "Input", "m", 1), new("c", "Sum", "Add", "m", 0, "a", "b")], "c"), 0, 0));
    }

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
