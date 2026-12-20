using Esti.Domain;
using PDFtoImage;
using SkiaSharp;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;

namespace Esti.Infrastructure;

/// <summary>A drawing page or CAD model drawn to a PNG, with the selectable vector paths in the picture's pixel coordinates.</summary>
public sealed record RenderedDrawing(byte[] Png, int Width, int Height, int PageCount, IReadOnlyList<DrawingPath> Paths);

/// <summary>Renders PDF pages and DXF models for drawing takeoff, independent of any UI framework.</summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public static class DrawingRenderer
{
    public const int MaxPixels = 1400;

    public static int PdfPageCount(byte[] data)
    {
        var count = Conversion.GetPageSizes(data).Count;
        if (count == 0) throw new InvalidDataException("The PDF has no pages.");
        return count;
    }

    /// <param name="page">Zero-based page index.</param>
    public static RenderedDrawing RenderPdf(byte[] data, int page)
    {
        var sizes = Conversion.GetPageSizes(data).ToArray();
        if (sizes.Length == 0) throw new InvalidDataException("The PDF has no pages.");
        if (page < 0 || page >= sizes.Length) throw new ArgumentOutOfRangeException(nameof(page));
        var size = sizes[page];
        if (!float.IsFinite(size.Width) || !float.IsFinite(size.Height) || size.Width <= 0 || size.Height <= 0)
            throw new InvalidDataException("Invalid PDF page size.");
        var options = new RenderOptions(Width: size.Width >= size.Height ? MaxPixels : null,
            Height: size.Width < size.Height ? MaxPixels : null, WithAspectRatio: true);
        using var bitmap = Conversion.ToImage(data, page, options: options);
        return new(Encode(bitmap), bitmap.Width, bitmap.Height, sizes.Length, PdfPaths(data, page, bitmap.Width, bitmap.Height));
    }

    /// <param name="layer">Only paths on this layer, or null for every layer.</param>
    public static RenderedDrawing RenderDxf(DxfTakeoff model, string? layer, SKColor background, SKColor foreground)
    {
        var paths = layer is null ? model.Paths : model.Paths.Where(item => item.Layer == layer).ToArray();
        using var bitmap = new SKBitmap(1200, 800);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(background);
        var points = paths.SelectMany(item => item.Points).ToArray();
        IReadOnlyList<DrawingPath> display = [];
        if (points.Length > 0)
        {
            var left = points.Min(p => p.X);
            var top = points.Max(p => p.Y);
            var factor = Math.Min(1140 / Math.Max(1e-9, points.Max(p => p.X) - left), 740 / Math.Max(1e-9, top - points.Min(p => p.Y)));
            DrawingPoint Project(DrawingPoint p) => new(30 + (p.X - left) * factor, 30 + (top - p.Y) * factor);
            using var paint = new SKPaint { Color = foreground, StrokeWidth = 1, IsAntialias = true };
            foreach (var item in paths)
            {
                var mapped = item.Points.Select(Project).ToArray();
                if (mapped.Length == 1) canvas.DrawCircle((float)mapped[0].X, (float)mapped[0].Y, 2, paint);
                for (var i = 1; i < mapped.Length; i++)
                    canvas.DrawLine((float)mapped[i - 1].X, (float)mapped[i - 1].Y, (float)mapped[i].X, (float)mapped[i].Y, paint);
            }
            display = paths.Select(item => item with { Points = item.Points.Select(Project).ToArray() }).ToArray();
        }
        return new(Encode(bitmap), bitmap.Width, bitmap.Height, 1, display);
    }

    private static byte[] Encode(SKBitmap bitmap)
    {
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    /// <summary>Straight-line vector paths mapped to the raster; empty when the page transform cannot be matched.</summary>
    private static IReadOnlyList<DrawingPath> PdfPaths(byte[] bytes, int index, int width, int height)
    {
        try
        {
            using var doc = PdfDocument.Open(bytes);
            var page = doc.GetPage(index + 1);
            var box = page.CropBox.Bounds;
            if (page.Rotation.Value != 0 || box.Left != 0 || box.Bottom != 0 || page.Width <= 0 || page.Height <= 0)
                return [];
            DrawingPoint Map(PdfPoint p) => new(p.X * width / page.Width, (page.Height - p.Y) * height / page.Height);
            var paths = new List<DrawingPath>();
            foreach (var path in page.Paths.SelectMany(path => path))
            {
                List<DrawingPoint> points = [];
                var closed = false;
                var supported = true;
                foreach (var command in path.Commands)
                {
                    switch (command)
                    {
                        case PdfSubpath.Move move when points.Count == 0: points.Add(Map(move.Location)); break;
                        case PdfSubpath.Line line:
                            if (points.Count == 0) points.Add(Map(line.From));
                            points.Add(Map(line.To));
                            break;
                        case PdfSubpath.Close when points.Count > 0: points.Add(points[0]); closed = true; break;
                        default: supported = false; break;
                    }
                    if (!supported || points.Count > 10000) break;
                }
                if (supported && points.Count > 1 && points.Count <= 10000)
                    paths.Add(new($"PDF path {paths.Count + 1}", "PDF", points, closed));
                if (paths.Count >= 10000) break;
            }
            return paths;
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or ArgumentException
            or NotSupportedException or PdfDocumentFormatException) { return []; }
    }
}
