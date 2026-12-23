using Esti.Application;
using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class MappedItemTests
{
    private static MapperNode Input(string id, string name, string unit, int y) => new(id, MapperKind.Input, 0, y, unit, 0, null, name);
    private static MapperNode Out(string id, string unit, int y) =>
        new(id, MapperKind.Output, 0, y) { Source = new(MappedSourceKind.Own, "", id, unit) };

    // The worked example: a 230 mm wall with a face of plaster on each side, paint following the inner one.
    internal static MappedItem Wall()
    {
        var graph = new MapperGraph(3,
            [Input("l", "Length", "m", 0), Input("h", "Height", "m", 1), Input("o", "Openings", "openings", 2),
             new("t", MapperKind.Number, 0, 3, "m", 0.23m), new("wall", MapperKind.Wall, 0, 4),
             new("inner", MapperKind.Deduct, 0, 5), new("outer", MapperKind.Deduct, 0, 6) { Rule = LinkOpenings.OtherFace },
             Out("masonry", "m³", 7), Out("plasterIn", "m²", 8), Out("paintIn", "m²", 9), Out("plasterOut", "m²", 10)], []);
        foreach (var (from, to, port, result) in new[]
                 {
                     ("l", "wall", 0, 0), ("h", "wall", 1, 0), ("t", "wall", 2, 0), ("o", "wall", 3, 0),
                     ("wall", "inner", 0, 0), ("o", "inner", 1, 0), ("wall", "outer", 0, 0), ("o", "outer", 1, 0),
                     ("wall", "masonry", 0, 1), ("inner", "plasterIn", 0, 0), ("inner", "paintIn", 0, 0), ("outer", "plasterOut", 0, 0)
                 })
            graph = QuantityMapper.Connect(graph, from, to, port, result);
        return new("w", "Brick wall, finished", graph);
    }

    private static MappedRow Row(string id, string nos, string length, string height, string openings) =>
        new(id, "Bedroom", nos, new Dictionary<string, string> { ["l"] = length, ["h"] = height, ["o"] = openings });

    [Fact]
    public void OneRowOfDimensionsGivesEveryRelatedItem()
    {
        var (nos, values) = QuantityMapper.EvaluateRow(Wall(), Row("r", "2", "4", "3", "0.9x2.1"));
        Assert.Equal(2m, nos);
        Assert.Equal(10.11m * 0.23m, values["masonry"].Value);
        Assert.Equal(10.11m, values["plasterIn"].Value);
        Assert.Equal(10.11m, values["paintIn"].Value);
        Assert.Equal(12m, values["plasterOut"].Value);
        Assert.Throws<ArgumentException>(() => QuantityMapper.ReadOpenings("door"));
    }

    [Fact]
    public void ABillTakesTheExecutedDimensionsIntoEveryAgreedItem()
    {
        var wall = Wall();
        var nodes = wall.Graph.Nodes.Select(node => node.Id switch
        {
            "plasterIn" => node with { Source = new(MappedSourceKind.Sor, "plaster", "Plaster", "m²") },
            "masonry" => node with { Source = new(MappedSourceKind.Sor, "brick", "Brickwork", "m³") },
            _ => node
        }).ToArray();
        var item = wall with { Graph = wall.Graph with { Nodes = nodes } };
        AgreementWork[] works =
        [
            new("plaster", "8.1", "Plaster", "Sqm", "SOR", [], 100m, null),
            new("brick", "6.1", "Brickwork", "Cum", "SOR", [], 5000m, null)
        ];
        var typed = new MeasurementRow("manual", "Extra patch", false, "1", "", "", "", "", "");
        var use = new MappedUse("u", item, [Row("r", "2", "4", "3", "0.9x2.1")]);
        var items = BillPricing.ApplyUses([use], works, [new BillItem("plaster", "area", [typed])]);

        Assert.Equal(2, items.Count); // paint and the outer face have no agreement item
        var plaster = items.Single(entry => entry.SourceId == "plaster");
        Assert.Equal(2, plaster.Rows.Count);
        Assert.Equal(10.11m, plaster.Rows.Last().MappedQuantity);
        Assert.Equal(2 * 10.11m * 0.23m,
            MeasurementCalculator.Calculate(BillPricing.Sheet(items.Single(entry => entry.SourceId == "brick"), "Brickwork")).Net);
        // Applying again, or after removing the mapped item, never doubles and keeps what was typed by hand.
        Assert.Equal(2, BillPricing.ApplyUses([use], works, items).Single(entry => entry.SourceId == "plaster").Rows.Count);
        Assert.Equal("manual", Assert.Single(Assert.Single(BillPricing.ApplyUses([], works, items)).Rows).Id);
    }

    [Fact]
    public void CellsCopiedFromASpreadsheetAreReadByLineAndTab()
    {
        var cells = QuantityMapper.ReadCells("Bedroom\t2\t4\r\nPassage\t\t5\r\n");
        Assert.Equal(2, cells.Count);
        Assert.Equal(["Passage", "", "5"], cells[1]);
        Assert.Empty(QuantityMapper.ReadCells("\r\n"));
    }

    [Fact]
    public void AnEstimateKeepsTheItemsAndRowsAndRemovesThemAgain()
    {
        var directory = Directory.CreateTempSubdirectory("esti-mapped-").FullName;
        try
        {
            var library = new MappedItemStore(Path.Combine(directory, "mapped-items.json"));
            library.Save(Wall());
            var definition = Assert.Single(library.Read());

            var store = new SqliteProjectWorkbook();
            var path = Path.Combine(directory, "mapped.esti");
            var project = store.Create(path, new("M1", "Synthetic hall", "", ""));
            var estimate = store.CreateEstimate(path, project.Id, new("Civil", EstimateType.Detailed, "Test"));
            var draft = store.ReadDraft(path, project.Id, estimate.Id);
            var use = new MappedUse("u1", definition, [Row("r1", "2", "4", "3", "0.9x2.1"), Row("r2", "", "5", "3", "")]);
            var add = definition.Outputs.Select(output => new DraftItem(use.ItemId(output), definition.Name, "Mapped",
                output.Source!.Description, output.Source.Unit == "m³" ? "volume" : "area", null, null, [])).ToArray();
            var saved = store.SaveMapper(path, project.Id, estimate.Id, MapperGraph.Empty with { Uses = [use] }, 0, draft.Version,
                new(add, [], []));
            Assert.Equal(4, saved.Items.Count);
            Assert.Equal((2 * 10.11m + 15m), MeasurementCalculator.Calculate(saved.Items.Single(item => item.Id == "u1:plasterIn")).Net);

            // A plain measurement save keeps the rows; an incomplete dimension row is refused by name.
            var again = store.SaveDraft(path, project.Id, estimate.Id, store.ReadDraft(path, project.Id, estimate.Id));
            Assert.All(again.Items, item => Assert.Equal(2, item.Rows.Count));
            var bad = store.ReadMapper(path, project.Id, estimate.Id);
            Assert.Equal(3, bad.Graph.Version);
            Assert.Contains("Bedroom", Assert.Throws<ArgumentException>(() => store.SaveMapper(path, project.Id, estimate.Id,
                bad.Graph with { Uses = [use with { Rows = [Row("r3", "1", "", "3", "")] }] }, bad.Version, again.Version)).Message);

            var removed = store.SaveMapper(path, project.Id, estimate.Id, MapperGraph.Empty, bad.Version, again.Version,
                new([], [], add.Select(item => item.Id).ToArray()));
            Assert.Empty(removed.Items);
        }
        finally { Directory.Delete(directory, true); }
    }
}

