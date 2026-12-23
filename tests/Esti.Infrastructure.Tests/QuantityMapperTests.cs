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

public sealed class QuantityMapperBuildingTests
{
    private static DraftItem Item(string id, string template) => new(id, "", "", id, template, null, null, []);
    private static MapperNode Node(string id, MapperKind kind, string? item = null) => new(id, kind, 0, 0, "", 0, item);
    private static MapperNode Metres(string id, decimal value) => new(id, MapperKind.Number, 0, 0, "m", value);
    private static MapperNode Opening(string id, decimal width, decimal height, decimal count) =>
        new(id, MapperKind.Opening, 0, 0, "", count) { Width = width, Height = height };

    // The wall of the linked-quantity tests: 10 x 3 with openings of 0.36, 1.89 and 4 m².
    private static MapperGraph Wall(LinkOpenings rule = LinkOpenings.ThisFace, int faces = 1)
    {
        var graph = new MapperGraph(2,
            [Metres("l", 10), Metres("h", 3), Metres("t", 0.23m), Opening("vent", 0.6m, 0.6m, 1), Opening("door", 0.9m, 2.1m, 1),
             Opening("big", 2, 2, 1), Node("wall", MapperKind.Wall), Node("net", MapperKind.Deduct) with { Faces = faces, Rule = rule },
             Node("masonry", MapperKind.Output, "masonry"), Node("plaster", MapperKind.Output, "plaster")], []);
        graph = QuantityMapper.Connect(graph, "l", "wall", 0);
        graph = QuantityMapper.Connect(graph, "h", "wall", 1);
        graph = QuantityMapper.Connect(graph, "t", "wall", 2);
        foreach (var opening in new[] { "vent", "door", "big" })
        {
            graph = QuantityMapper.Connect(graph, opening, "wall", 3);
            graph = QuantityMapper.Connect(graph, opening, "net", 1);
        }
        graph = QuantityMapper.Connect(graph, "wall", "net", 0);
        graph = QuantityMapper.Connect(graph, "wall", "masonry", 0, fromPort: 1);
        return QuantityMapper.Connect(graph, "net", "plaster", 0);
    }

    private static DraftItem[] Items => [Item("masonry", "masonry"), Item("plaster", "wall")];

    [Theory]
    [InlineData(LinkOpenings.ThisFace, 1, 24.11)]
    [InlineData(LinkOpenings.OtherFace, 1, 26.00)]
    [InlineData(LinkOpenings.Half, 1, 25.055)]
    [InlineData(LinkOpenings.Full, 1, 23.75)]
    [InlineData(LinkOpenings.ThisFace, 2, 50.11)]
    public void WallsLoseOpeningsInFullAndPlasterByTheChosenRule(LinkOpenings rule, int faces, double plaster)
    {
        var values = QuantityMapper.Evaluate(Wall(rule, faces), Items);
        Assert.Equal((decimal)plaster, values["plaster"].Value);
        Assert.Equal((30m - 6.25m) * 0.23m, values["masonry"].Value);
    }

    [Fact]
    public void SlabAndColumnGiveAreaAndVolume()
    {
        var graph = new MapperGraph(2, [Metres("l", 0.3m), Metres("b", 0.45m), Metres("h", 3),
            Node("slab", MapperKind.Slab), Node("column", MapperKind.Column)], []);
        foreach (var solid in new[] { "slab", "column" })
            foreach (var (from, port) in new[] { ("l", 0), ("b", 1), ("h", 2) })
                graph = QuantityMapper.Connect(graph, from, solid, port);
        var values = QuantityMapper.Evaluate(graph, []);
        Assert.Equal((0.135m, 0.405m), (values["slab"].Value, values["slab"].Second!.Value));
        Assert.Equal((4.5m, 0.405m), (values["column"].Value, values["column"].Second!.Value));
    }

    [Fact]
    public void GroupsCarryToAnotherEstimateWithoutCountingTwice()
    {
        var group = QuantityMapper.Group(Wall(), "wall", "230 wall", Items);
        Assert.Equal(10, group.Nodes.Count);
        DraftItem[] other = [Item("m2", "masonry") with { Description = "masonry" }, Item("p2", "wall") with { Description = "plaster" }];
        var waiting = new MapperGraph(1, [Node("empty", MapperKind.Output, "p2")], []);
        var once = QuantityMapper.Insert(waiting, group, other, 0, 0);
        Assert.DoesNotContain(once.Nodes, node => node.Id == "empty");
        Assert.Equal(24.11m, MeasurementCalculator.Calculate(QuantityMapper.Apply(once, other)[1]).Net);
        var twice = QuantityMapper.Insert(once, group, other, 0, 400);
        Assert.Equal(24.11m, MeasurementCalculator.Calculate(QuantityMapper.Apply(twice, other)[1]).Net);

        var folder = Directory.CreateTempSubdirectory("esti-groups-").FullName;
        try
        {
            var store = new MapperGroupStore(Path.Combine(folder, "mapper-groups.json"));
            store.Save(group);
            store.Save(group);
            Assert.Equal(LinkOpenings.ThisFace, Assert.Single(store.Read()).Nodes.Single(node => node.Kind == MapperKind.Deduct).Rule);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void ExistingLinksShowAsWiredBoxes()
    {
        DraftItem[] items =
        [
            Item("wall", "wall") with { Rows = [new("r", "", false, "1", "10", "3", "", "", "")] },
            Item("plaster", "area") with { Link = new("wall") }, Item("paint", "area") with { Link = new("plaster") }
        ];
        var linked = LinkedQuantities.Apply(items);
        var graph = QuantityMapper.ShowLinks(MapperGraph.Empty, linked, 0, 0);
        graph = QuantityMapper.ShowLinks(graph, linked, 0, 0);
        Assert.Equal(3, graph.Nodes.Count);
        Assert.Equal(2, graph.Wires.Count);
        Assert.All(QuantityMapper.Evaluate(graph, linked).Values, value => Assert.Equal(30m, value.Value));
    }

    [Fact]
    public void LayersAreTotalledInMetres()
    {
        var drawing = new DxfTakeoff(
        [
            new("1", "SLAB", [new(0, 0), new(6000, 0), new(6000, 4000), new(0, 4000), new(0, 0)], true),
            new("2", "WALL", [new(0, 0), new(4000, 0)], false)
        ], "mm", 0);
        Assert.Equal(24m, drawing.Total("SLAB", "Area", 0.001m));
        Assert.Equal(20m, drawing.Total("SLAB", "Length", 0.001m));
        Assert.Equal(1m, drawing.Total("WALL", "Count", 0.001m));
        Assert.Throws<ArgumentException>(() => drawing.Total("WALL", "Area", 0.001m));
    }
}
