using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class XrefMeasureTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-takeoff-").FullName;
    public void Dispose() => Directory.Delete(directory, true);

    private static DraftItem Item(string template) => new("i-" + template, "P", "C", "Synthetic " + template, template, null, null, []);
    private static readonly DrawingPoint[] Line = [new(0, 0), new(8000, 0)];
    private static readonly DrawingPoint[] Square = [new(0, 0), new(4000, 0), new(4000, 4000), new(0, 4000), new(0, 0)];

    private static XrefOption Option(DraftItem item, XrefShape shape, string field) =>
        XrefMeasure.Options(item).First(option => option.Shape == shape && option.Field == field);

    private static MeasurementRow Row(DraftItem item, XrefShape shape, string field, DrawingPoint[] points, decimal nos = 1,
        bool deduct = false, params decimal[] sizes) =>
        XrefMeasure.Row(item, Option(item, shape, field), sizes, nos, deduct, "", points, 0.001m, "plan.dxf", "ABC");

    private static decimal Net(DraftEstimate draft) => MeasurementCalculator.Calculate(draft.Items[0]).Net!.Value;

    [Fact]
    public void ADrawnLineSuppliesTheChosenFieldAndNosAndDeductionsApply()
    {
        var item = Item("masonry");
        var draft = new DraftEstimate(1, [item]);

        draft = XrefMeasure.Put(draft, item.Id, Row(item, XrefShape.Line, "Length", Line, 2, false, 0.23m, 3m));
        Assert.Equal(11.04m, Net(draft));

        var opening = Row(item, XrefShape.Line, "Length", [new(0, 0), new(1000, 0)], 1, true, 0.23m, 2.1m);
        draft = XrefMeasure.Put(draft, item.Id, opening);
        Assert.Equal(11.04m - 0.483m, Net(draft));
        Assert.Equal("Length", draft.Items[0].Rows[0].Evidence!.Parameter);

        Assert.Equal(11.04m, Net(XrefMeasure.Remove(draft, item.Id, opening.Id)));
        Assert.Throws<ArgumentException>(() => XrefMeasure.Put(draft, item.Id,
            Row(item, XrefShape.Line, "Length", Line, 9, true, 0.23m, 3m)));
    }

    [Fact]
    public void AnAreaTakesItsDepthAndAnItemOffersOnlyWhatItCanMeasure()
    {
        var slab = Item("slab");
        var row = Row(slab, XrefShape.Area, "Area", Square, 1, false, 0.15m);
        Assert.Equal(2.4m, MeasurementCalculator.Calculate(slab with { Rows = [row] }).Net);

        Assert.Equal(["Area"], XrefMeasure.Options(Item("area")).Select(option => option.Field));
        Assert.Equal(["Count"], XrefMeasure.Options(Item("count")).Select(option => option.Field));
        Assert.Equal(["Length", "Height", "Area"], XrefMeasure.Options(Item("wall")).Select(option => option.Field));
        Assert.Empty(XrefMeasure.Options(Item("steel")));
        Assert.Empty(XrefMeasure.Options(Item("lump")));
        Assert.Throws<ArgumentException>(() => Row(slab, XrefShape.Area, "Area", Square));
    }

    [Theory]
    [InlineData("masonry", XrefShape.Line)]
    [InlineData("wall", XrefShape.Line)]
    [InlineData("length", XrefShape.Line)]
    [InlineData("floor", XrefShape.Area)]
    [InlineData("slab", XrefShape.Area)]
    [InlineData("count", XrefShape.Count)]
    public void TheFirstPickToolFollowsTheItem(string template, XrefShape shape) =>
        Assert.Equal(shape, XrefMeasure.Default(Item(template))!.Shape);

    [Fact]
    public void ADrawnRowIsSavedInTheWorkbookWithoutStoringTheDrawing()
    {
        var store = new SqliteProjectWorkbook();
        var path = Path.Combine(directory, "synthetic.esti");
        var project = store.Create(path, new("T1", "Synthetic", "", ""));
        var estimate = store.CreateEstimate(path, project.Id, new("Civil", EstimateType.Detailed, "Test"));
        var item = Item("wall");
        var draft = store.SaveDraft(path, project.Id, estimate.Id, store.ReadDraft(path, project.Id, estimate.Id) with { Items = [item] });

        var row = Row(item, XrefShape.Line, "Length", Line, 2, false, 3m);
        store.SaveDraft(path, project.Id, estimate.Id, XrefMeasure.Put(draft, item.Id, row));

        var saved = store.ReadDraft(path, project.Id, estimate.Id);
        var held = saved.Items[0].Rows.Single().Evidence!;
        Assert.Equal(48m, MeasurementCalculator.Calculate(saved.Items[0]).Net);
        Assert.Equal(("plan.dxf", "Length", 2), (held.Xref, held.Parameter, held.Points.Count));
        Assert.Empty(store.ListDrawings(path));
        // A stale copy cannot overwrite what was added since it was read.
        Assert.Throws<InvalidOperationException>(() => store.SaveDraft(path, project.Id, estimate.Id, draft));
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
