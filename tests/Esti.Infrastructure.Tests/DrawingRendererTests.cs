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

    /// <summary>The same 200 × 100 point rectangle on a page whose /Page dictionary gets extra entries (rotation, crop box).</summary>
    private static byte[] PdfWith(string entries)
    {
        var text = System.Text.Encoding.Latin1.GetString(Pdf(1));
        var marker = text.IndexOf("/Type /Page\n", StringComparison.Ordinal);
        if (marker < 0) marker = text.IndexOf("/Type /Page ", StringComparison.Ordinal);
        Assert.True(marker >= 0, "The generated PDF has a page dictionary to extend.");
        return System.Text.Encoding.Latin1.GetBytes(text.Insert(marker, entries + " "));
    }

    /// <summary>Dark-pixel bounding box of the rendered page: the rectangle as it appears in the picture.</summary>
    private static (int Left, int Top, int Right, int Bottom) Ink(byte[] png)
    {
        using var bitmap = SKBitmap.Decode(png);
        int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
        for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++)
                if (bitmap.GetPixel(x, y).Red < 128)
                {
                    left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
        return (left, top, right, bottom);
    }

    // The long side of the rectangle is 2.00 m and the short side 1.00 m. Calibrating on the long side must give 2.00 m²
    // for the whole outline, however the page is rotated or cropped.
    private static void AssertCalibratedAreaIsTwoSquareMetres(byte[] pdf, bool expectPortrait)
    {
        var page = DrawingRenderer.RenderPdf(pdf, 0);
        Assert.Equal(expectPortrait, page.Height > page.Width);
        var box = Ink(page.Png);
        var width = box.Right - box.Left;
        var height = box.Bottom - box.Top;
        Assert.Equal(expectPortrait, height > width);
        var a = new Esti.Domain.DrawingPoint(box.Left, box.Top);
        var b = height > width ? new Esti.Domain.DrawingPoint(box.Left, box.Bottom) : new Esti.Domain.DrawingPoint(box.Right, box.Top);
        var scale = Esti.Domain.DrawingEvidence.Calibrate(a, b, 2m);
        var outline = new[] { a, new(box.Right, box.Top), new(box.Right, box.Bottom), new(box.Left, box.Bottom) };
        var area = new Esti.Domain.DrawingEvidence("d", "h", 1, "Area", "m²", scale, outline).Quantity();
        Assert.InRange(area, 1.96m, 2.04m);
    }

    [Fact]
    public void CalibratedAreaAgreesOnAnUnrotatedPage() => AssertCalibratedAreaIsTwoSquareMetres(Pdf(1), expectPortrait: false);

    [Fact]
    public void CalibratedAreaAgreesThroughPageRotation()
    {
        AssertCalibratedAreaIsTwoSquareMetres(PdfWith("/Rotate 90"), expectPortrait: true);
        AssertCalibratedAreaIsTwoSquareMetres(PdfWith("/Rotate 180"), expectPortrait: false);
    }

    [Fact]
    public void CalibratedAreaAgreesThroughACropBox()
    {
        var cropped = PdfWith("/CropBox [20 20 380 280]");
        // 360 × 260 points rather than 400 × 300, so the picture proves the crop was applied.
        var page = DrawingRenderer.RenderPdf(cropped, 0);
        Assert.InRange(page.Height, 1000, 1020);
        Assert.InRange(DrawingRenderer.RenderPdf(Pdf(1), 0).Height, 1040, 1060);
        AssertCalibratedAreaIsTwoSquareMetres(cropped, expectPortrait: false);
    }

    [Fact]
    public void VectorPathsAreWithheldWhenThePageIsRotatedOrCroppedSoTheyCannotBeMisplaced()
    {
        Assert.Empty(DrawingRenderer.RenderPdf(PdfWith("/Rotate 90"), 0).Paths);
        Assert.Empty(DrawingRenderer.RenderPdf(PdfWith("/CropBox [20 20 380 280]"), 0).Paths);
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
