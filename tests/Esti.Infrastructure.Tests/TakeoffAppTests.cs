using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class TakeoffAppTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-takeoff-").FullName;
    public void Dispose() => Directory.Delete(directory, true);

    private static CadToolShape Square(string id, double size, double at = 0, string layer = "A-WALL") =>
        new(id, layer, [new(at, at), new(at + size, at), new(at + size, at + size), new(at, at + size), new(at, at)], true);

    private static CadTool Tool(string code) => CadTools.All.First(tool => tool.Code == code);

    private static IReadOnlyList<CadToolLine> Measure(string code, IReadOnlyDictionary<string, decimal> sizes, params CadToolShape[] shapes) =>
        CadTools.Measure(Tool(code), shapes, sizes);

    private static readonly Dictionary<string, decimal> Wall = new() { ["thickness"] = 230, ["height"] = 3000 };

    [Fact]
    public void ASavedScheduleIsReadByTheSameImporterEstiUses()
    {
        var sheet = new TakeoffSheet("plan.dxf");
        sheet.Add(Tool("WL"), Measure("WL", Wall, Square("1", 4000)), 0.001m, "Ground floor, \"outer\"");
        sheet.AddSteel(10, 2500, 0.888m, "");
        var file = Path.Combine(directory, "plan.csv");
        sheet.Save(file);

        var batch = CadTakeoffCsv.Read(file);

        Assert.Equal(TakeoffSheet.IdFor("PLAN.DXF"), batch.DrawingId);
        Assert.Equal(["WL-001", "RB-001"], batch.Rows.Select(row => row.Mark));
        Assert.Equal(11.04m, batch.Rows[0].Quantity);
        Assert.Equal("m3", batch.Rows[0].Unit);
        Assert.Equal("Ground floor, \"outer\"", batch.Rows[0].Floor);
        Assert.Equal(22.2m, batch.Rows[1].Quantity);
        Assert.Equal(2, TakeoffSheet.Open(file).Rows.Count);
    }

    [Fact]
    public void OpeningsComeOffTheChosenWallRowAndCannotExceedIt()
    {
        var sheet = new TakeoffSheet("plan.dxf");
        sheet.Add(Tool("WL"), Measure("WL", Wall, Square("1", 4000)), 0.001m, "");
        var opening = new CadToolShape("9", "A-DOOR", [new(0, 0), new(1000, 0)], false);
        var sizes = new Dictionary<string, decimal> { ["height"] = 2100, ["thickness"] = 230 };

        Assert.Throws<ArgumentException>(() => sheet.Add(Tool("OP"), Measure("OP", sizes, opening), 0.001m, ""));
        Assert.Single(sheet.Rows);

        sheet.Add(Tool("OP"), Measure("OP", sizes, opening), 0.001m, "", "WL-001");

        Assert.Equal(11.04m - 0.483m, sheet.Rows[0].Quantity);
        Assert.Contains("less 0.483", sheet.Rows[0].Inputs);
        Assert.Equal("nr", sheet.Rows[1].Unit);
    }

    [Fact]
    public void FloorCutOutsAreNettedAndTheSameShapeIsNotCountedTwice()
    {
        var sheet = new TakeoffSheet("plan.dxf");
        var sizes = new Dictionary<string, decimal> { ["thickness"] = 150 };
        var lines = Measure("FO", sizes, Square("outer", 5000), Square("shaft", 1000, 1000));

        sheet.Add(Tool("FO"), lines, 0.001m, "");

        Assert.Equal(3.6m, sheet.Rows.First(row => row.Type == "Slab concrete").Quantity);
        Assert.Throws<ArgumentException>(() => sheet.Add(Tool("FO"), lines, 0.001m, ""));
    }

    [Fact]
    public void LayerNamesCannotStartASpreadsheetFormula()
    {
        var sheet = new TakeoffSheet("plan.dxf");
        sheet.Add(Tool("LN"), Measure("LN", new Dictionary<string, decimal>(), new CadToolShape("1", "=cmd", [new(0, 0), new(1, 0)], false)),
            1m, "");
        var file = Path.Combine(directory, "a.csv");
        sheet.Save(file);

        Assert.StartsWith("'=", CadTakeoffCsv.Read(file).Rows[0].Source);
    }

    [Fact]
    public void ViewKeepsThePointUnderThePointerWhenZoomingAndSnapsToEnds()
    {
        var path = new DrawingPath("1", "0", [new(0, 0), new(100, 0)], false);
        var view = DrawingView.Fit([path], 800, 600);
        var anchor = new DrawingPoint(200, 150);
        var held = view.ToDrawing(anchor);

        var zoomed = view.ZoomAt(anchor, 3);

        Assert.Equal(anchor.X, zoomed.ToScreen(held).X, 6);
        Assert.Equal(anchor.Y, zoomed.ToScreen(held).Y, 6);
        Assert.Equal(new DrawingPoint(100, 0), DrawingView.Snap([path], new(98, 1), 5));
        Assert.Equal(new DrawingPoint(50, 0), DrawingView.Snap([path], new(51, 1), 5));
        Assert.Null(DrawingView.Snap([path], new(70, 20), 5));
        Assert.Same(path, DrawingView.Hit([path], new(30, 2), 5));
        Assert.Null(DrawingView.Hit([path], new(30, 20), 5));
        Assert.Equal(new DrawingPoint(10, 0), DrawingView.Ortho(new(0, 0), new(10, 3)));
    }
}
