using Esti.Domain;
using Esti.Infrastructure;
using SkiaSharp;
using Xunit;

namespace Esti.Infrastructure.Tests;

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class DrawingRendererTests
{
    private static byte[] Pdf(int pages)
    {
        using var stream = new MemoryStream();
        using (var document = SKDocument.CreatePdf(stream))
        {
            for (var page = 0; page < pages; page++)
            {
                var canvas = document.BeginPage(400, 300);
                using var paint = new SKPaint { Style = SKPaintStyle.Stroke, Color = SKColors.Black, StrokeWidth = 1 };
                canvas.DrawLine(40, 40, 240, 40, paint);
                canvas.DrawLine(240, 40, 240, 140, paint);
                canvas.DrawLine(240, 140, 40, 140, paint);
                canvas.DrawLine(40, 140, 40, 40, paint);
                document.EndPage();
            }
        }
        return stream.ToArray();
    }

    [Fact]
    public void RendersPdfPagesToPngWithTheirPageCount()
    {
        var data = Pdf(2);
        Assert.Equal(2, DrawingRenderer.PdfPageCount(data));
        var page = DrawingRenderer.RenderPdf(data, 1);
        Assert.Equal(2, page.PageCount);
        Assert.Equal(DrawingRenderer.MaxPixels, page.Width);
        Assert.InRange(page.Height, 1000, 1100);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], page.Png.Take(4).Select(b => (int)b).ToArray());
    }

    [Fact]
    public void RejectsPagesOutsideTheDocumentAndNonPdfBytes()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DrawingRenderer.RenderPdf(Pdf(1), 1));
        Assert.ThrowsAny<Exception>(() => DrawingRenderer.RenderPdf([1, 2, 3], 0));
    }

    [Fact]
    public void ExposesPdfVectorPathsInPictureCoordinates()
    {
        var page = DrawingRenderer.RenderPdf(Pdf(1), 0);
        Assert.Equal(4, page.Paths.Count);
        var points = page.Paths.SelectMany(path => path.Points).ToArray();
        // The 200 × 100 point rectangle scales by 1400 / 400 on both axes.
        var width = points.Max(p => p.X) - points.Min(p => p.X);
        var height = points.Max(p => p.Y) - points.Min(p => p.Y);
        Assert.InRange(width, 695, 705);
        Assert.InRange(height, 345, 355);
    }

    [Fact]
    public void RendersDxfLayersAndMapsPathsIntoTheBitmap()
    {
        var model = new DxfTakeoff(
        [
            new("a", "WALLS", [new(0, 0), new(10, 0), new(10, 5), new(0, 5), new(0, 0)], true),
            new("b", "GRID", [new(0, 0), new(10, 5)], false)
        ], "6", 0);
        var all = DrawingRenderer.RenderDxf(model, null, SKColors.White, SKColors.Black);
        Assert.Equal(2, all.Paths.Count);
        var walls = DrawingRenderer.RenderDxf(model, "WALLS", SKColors.White, SKColors.Black);
        var wall = Assert.Single(walls.Paths);
        Assert.All(wall.Points, point => { Assert.InRange(point.X, 0, 1200); Assert.InRange(point.Y, 0, 800); });
        Assert.Empty(DrawingRenderer.RenderDxf(model, "NONE", SKColors.White, SKColors.Black).Paths);
    }
}
