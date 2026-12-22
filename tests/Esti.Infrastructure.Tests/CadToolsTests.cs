using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class CadToolsTests
{
    private static CadToolShape Box(string id, double x, double y, double width, double height) => new(id, "A", 
        [new(x, y), new(x + width, y), new(x + width, y + height), new(x, y + height), new(x, y)], true);

    private static decimal Quantity(CadToolLine line, string unit) =>
        new DrawingEvidence("d", "h", 1, line.Mode, unit, 0.001m, line.Points, line.Entity) { Factors = line.Factors }.Quantity();

    private static CadTool Tool(string code) => CadTools.All.Single(tool => tool.Code == code);

    [Fact]
    public void WallIsLengthByThicknessByHeightAndOpeningDeducts()
    {
        var wall = new CadToolShape("1", "W", [new(0, 0), new(4000, 0)], false);
        var masonry = Assert.Single(CadTools.Measure(Tool("WL"), [wall],
            new Dictionary<string, decimal> { ["thickness"] = 230, ["height"] = 3000 }));
        Assert.Equal(2.76m, Quantity(masonry, "m³"));

        var door = new CadToolShape("2", "D", [new(500, 0), new(1500, 0)], false);
        var sizes = new Dictionary<string, decimal> { ["width"] = 0, ["height"] = 2100, ["thickness"] = 230 };
        var deduct = CadTools.Measure(Tool("OP"), [door], sizes).First(line => line.Output == "deduct");
        Assert.True(deduct.Deduct);
        Assert.Equal(0.483m, Quantity(deduct, "m³"));
        sizes["width"] = 900;
        var typed = CadTools.Measure(Tool("OP"), [door], sizes).First(line => line.Output == "deduct");
        Assert.Equal(0.4347m, Quantity(typed, "m³"));
    }

    [Fact]
    public void FloorOutlineGivesNetAreaEdgeFormworkAndRejectsACutOutOutside()
    {
        var sizes = new Dictionary<string, decimal> { ["thickness"] = 150 };
        var lines = CadTools.Measure(Tool("FO"), [Box("hole", 1000, 1000, 1000, 1000), Box("slab", 0, 0, 5000, 4000)], sizes);
        decimal Net(string output, string unit) => lines.Where(line => line.Output == output)
            .Sum(line => (line.Deduct ? -1 : 1) * Quantity(line, unit));
        Assert.Equal(2.85m, Net("con", "m³"));
        Assert.Equal(19m, Net("soffit", "m²"));
        Assert.Equal(3.3m, Net("edge", "m²"));
        Assert.Equal(19m, Net("floor", "m²"));
        Assert.Throws<ArgumentException>(() => CadTools.Measure(Tool("FO"), [Box("a", 0, 0, 5000, 4000), Box("b", 9000, 0, 100, 100)], sizes));
    }

    [Fact]
    public void SizesAreRequiredAndUnitsMustMatch()
    {
        var column = Box("c", 0, 0, 300, 450);
        Assert.Throws<ArgumentException>(() => CadTools.Measure(Tool("CL"), [column], new Dictionary<string, decimal>()));
        var line = Assert.Single(CadTools.Measure(Tool("CL"), [column], new Dictionary<string, decimal> { ["height"] = 3000 }));
        Assert.Equal(0.405m, Quantity(line, "m³"));
        Assert.Throws<ArgumentException>(() => Quantity(line, "m²"));
    }
}
