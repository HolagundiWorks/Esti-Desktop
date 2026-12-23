using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class QuantityMapperTests
{
    private static DraftItem Item(string id, string template) => new(id, "", "", id, template, null, null, []);

    private static MapperNode Number(string id, decimal value, string unit = "m") => new(id, MapperKind.Number, 0, 0, unit, value);
    private static MapperNode Node(string id, MapperKind kind, string? item = null, decimal value = 0) =>
        new(id, kind, 0, 0, "", value, item);

    private static MapperGraph Wall()
    {
        var graph = new MapperGraph(1,
            [Number("l", 10), Number("h", 3), Number("t", 0.23m), Node("area", MapperKind.Multiply), Node("vol", MapperKind.Multiply),
             Node("waste", MapperKind.Waste, value: 5), Node("plaster", MapperKind.Output, "plaster"), Node("masonry", MapperKind.Output, "masonry")], []);
        foreach (var (from, to) in new[] { ("l", "area"), ("h", "area"), ("area", "vol"), ("t", "vol"), ("area", "waste"),
                     ("waste", "plaster"), ("vol", "masonry") })
            graph = QuantityMapper.Connect(graph, from, to, 0);
        return graph;
    }

    [Fact]
    public void ValuesCarryUnitsIntoTheItemsAndApplyingTwiceChangesNothing()
    {
        DraftItem[] items = [Item("plaster", "wall"), Item("masonry", "masonry")];
        var filled = QuantityMapper.Apply(Wall(), QuantityMapper.Apply(Wall(), items));
        Assert.Equal(31.5m, MeasurementCalculator.Calculate(filled[0]).Net);
        Assert.Equal(6.9m, MeasurementCalculator.Calculate(filled[1]).Net);
        Assert.Single(filled[1].Rows);
        // An area item can feed a linked paint item.
        var chain = LinkedQuantities.Apply([.. filled, Item("paint", "area") with { Link = new("plaster") }]);
        Assert.Equal(31.5m, MeasurementCalculator.Calculate(chain[2]).Net);
    }

    [Fact]
    public void SavingKeepsTheGraphFillsTheDraftAndRefusesStaleVersions()
    {
        var directory = Directory.CreateTempSubdirectory("esti-mapper-").FullName;
        try
        {
            var store = new SqliteProjectWorkbook();
            var path = Path.Combine(directory, "mapper.esti");
            var project = store.Create(path, new("M1", "Synthetic hall", "", ""));
            var estimate = store.CreateEstimate(path, project.Id, new("Civil", EstimateType.Detailed, "Test"));
            var draft = store.SaveDraft(path, project.Id, estimate.Id, store.ReadDraft(path, project.Id, estimate.Id) with
                { Items = [Item("plaster", "wall"), Item("masonry", "masonry")] });
            Assert.False(store.HasMappedQuantities(path));

            var saved = store.SaveMapper(path, project.Id, estimate.Id, Wall(), 0, draft.Version);
            Assert.Equal(31.5m, MeasurementCalculator.Calculate(saved.Items[0]).Net);
            Assert.Equal(1, store.ReadMapper(path, project.Id, estimate.Id).Version);
            Assert.Equal(8, store.ReadMapper(path, project.Id, estimate.Id).Graph.Nodes.Count);
            Assert.True(store.HasMappedQuantities(path));
            Assert.Throws<InvalidOperationException>(() => store.SaveMapper(path, project.Id, estimate.Id, Wall(), 0, saved.Version));

            // A later measurement save keeps the mapped rows.
            var again = store.SaveDraft(path, project.Id, estimate.Id, store.ReadDraft(path, project.Id, estimate.Id));
            Assert.Equal(6.9m, MeasurementCalculator.Calculate(again.Items[1]).Net);
            var cleared = store.SaveMapper(path, project.Id, estimate.Id, MapperGraph.Empty, 1, again.Version);
            Assert.All(cleared.Items, item => Assert.Empty(item.Rows));
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public void AWrongUnitLeavesARowThatReportsItself()
    {
        var graph = QuantityMapper.Connect(Wall(), "area", "masonry", 0);
        Assert.Contains("needs m³", QuantityMapper.Evaluate(graph, [Item("plaster", "wall"), Item("masonry", "masonry")])["masonry"].Error);
        var rows = QuantityMapper.Apply(graph, [Item("masonry", "masonry")]);
        Assert.Null(MeasurementCalculator.Calculate(rows[0]).Net);
    }

    [Fact]
    public void CircularWiresAreRefusedAndUnwiredOutputsAddNothing()
    {
        Assert.Throws<ArgumentException>(() => QuantityMapper.Connect(Wall(), "vol", "area", 0));
        var graph = new MapperGraph(1, [Node("o", MapperKind.Output, "plaster")], []);
        Assert.Empty(QuantityMapper.Apply(graph, [Item("plaster", "wall")])[0].Rows);
    }
}
