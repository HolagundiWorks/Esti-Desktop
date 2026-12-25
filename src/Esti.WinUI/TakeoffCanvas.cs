using System.Runtime.InteropServices.WindowsRuntime;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using SkiaSharp;
using Windows.Foundation;

namespace Esti.WinUI;

/// <summary>A shape measured over the reference, drawn on top of it.</summary>
/// <param name="Band">The real width of the work in drawing units, such as a wall's thickness; 0 for none.</param>
internal sealed record Measure(string Key, DrawingPath Path, bool Current, bool Deduct, SKColor Color, float Weight, bool Dashed, double Band);

/// <summary>
/// The model view. The reference drawing lies underneath, dimmed and not editable; measured shapes lie on top. The wheel
/// zooms about the pointer, middle or right drag pans, double click fits and a click picks a point or a measured shape.
/// </summary>
internal sealed class TakeoffCanvas : UserControl
{
    private static readonly SKColor Canvas = new(0x16, 0x16, 0x16);
    private static readonly SKColor[] LayerColors =
    [
        new(0xF4, 0xF4, 0xF4), new(0x78, 0xA9, 0xFF), new(0x42, 0xBE, 0x65), new(0xF1, 0xC2, 0x1B), new(0x08, 0xBD, 0xBA),
        new(0xBE, 0x95, 0xFF), new(0xFF, 0x7E, 0xB6), new(0xFF, 0x83, 0x2B), new(0x82, 0xCF, 0xFF), new(0xA8, 0xA8, 0xA8)
    ];

    private readonly Image image = new() { Stretch = Stretch.Fill };
    private readonly Grid root = new() { Background = new SolidColorBrush(Shown(Canvas)) };
    private readonly Dictionary<string, SKColor> colors = new(StringComparer.OrdinalIgnoreCase);
    private WriteableBitmap? bitmap;
    private Point? panFrom;
    private Point pointer;
    private bool queued, fitPending;

    /// <summary>A colour of the drawing, for a control beside it.</summary>
    public static Windows.UI.Color Shown(SKColor color) => Windows.UI.Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue);

    public DrawingView View { get; private set; } = new(1, 0, 0);
    public List<DrawingPath> Paths { get; } = [];
    public HashSet<string> Hidden { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<Measure> Measures { get; } = [];
    public string? Selected { get; set; }
    /// <summary>Points of the outline being picked.</summary>
    public List<DrawingPoint> Picked { get; } = [];
    public bool Picking { get; set; }
    public bool Snap { get; set; } = true;
    public bool Ortho { get; set; }
    private DrawingPoint cursor = new(0, 0);

    public event Action<DrawingPoint>? CursorMoved;
    public event Action<DrawingPoint>? PointPicked;
    public event Action<string?>? MeasurePicked;

    public IEnumerable<DrawingPath> Visible => Paths.Where(path => !Hidden.Contains(path.Layer));

    public TakeoffCanvas()
    {
        root.Children.Add(image);
        Content = root;
        IsTabStop = true;
        AutomationProperties.SetName(this, "Drawing");
        SizeChanged += (_, _) => { if (fitPending) Fit(); else Invalidate(); };
        root.PointerWheelChanged += (_, args) =>
        {
            var at = args.GetCurrentPoint(root);
            View = View.ZoomAt(new(at.Position.X, at.Position.Y), at.Properties.MouseWheelDelta > 0 ? 1.2 : 1 / 1.2);
            args.Handled = true;
            Invalidate();
        };
        root.PointerPressed += Press;
        root.PointerMoved += Move;
        root.PointerReleased += Release;
        root.DoubleTapped += (_, _) => { if (!Picking) Fit(); };
    }

    public void Load(IReadOnlyList<DrawingPath> paths)
    {
        Paths.Clear();
        Paths.AddRange(paths);
        Hidden.Clear();
        Picked.Clear();
        colors.Clear();
        Fit();
    }

    public SKColor ColorOf(string layer)
    {
        if (!colors.TryGetValue(layer, out var color)) colors[layer] = color = LayerColors[colors.Count % LayerColors.Length];
        return color;
    }

    public void Fit()
    {
        fitPending = ActualWidth < 1;
        if (fitPending) return;
        View = DrawingView.Fit(Visible.Concat(Measures.Select(measure => measure.Path)), ActualWidth, ActualHeight);
        Invalidate();
    }

    public void Zoom(double factor)
    {
        View = View.ZoomAt(new(ActualWidth / 2, ActualHeight / 2), factor);
        Invalidate();
    }

    public void Invalidate()
    {
        if (queued) return;
        queued = DispatcherQueue.TryEnqueue(Render);
    }

    private DrawingPoint Cursor(Point position)
    {
        var point = View.ToDrawing(new(position.X, position.Y));
        if (!Picking) return point;
        if (Snap && DrawingView.Snap(Visible.Concat(Measures.Select(measure => measure.Path)), point, 10 / View.Scale) is { } snapped) return snapped;
        return Ortho && Picked.Count > 0 ? DrawingView.Ortho(Picked[^1], point) : point;
    }

    private void Press(object sender, PointerRoutedEventArgs args)
    {
        Focus(FocusState.Pointer);
        var at = args.GetCurrentPoint(root);
        root.CapturePointer(args.Pointer);
        if (at.Properties.IsMiddleButtonPressed || at.Properties.IsRightButtonPressed) panFrom = at.Position;
        else if (Picking)
        {
            var point = Cursor(at.Position);
            PointPicked?.Invoke(point);
            Invalidate();
        }
        else
        {
            var point = View.ToDrawing(new(at.Position.X, at.Position.Y));
            var hit = DrawingView.Hit(Measures.Select(measure => measure.Path), point, 8 / View.Scale);
            MeasurePicked?.Invoke(hit?.Id);
        }
        args.Handled = true;
    }

    private void Move(object sender, PointerRoutedEventArgs args)
    {
        var position = args.GetCurrentPoint(root).Position;
        if (panFrom is { } from)
        {
            View = View.Pan(position.X - from.X, position.Y - from.Y);
            panFrom = position;
        }
        pointer = position;
        cursor = Cursor(position);
        CursorMoved?.Invoke(cursor);
        if (panFrom is not null || Picking) Invalidate();
    }

    private void Release(object sender, PointerRoutedEventArgs args)
    {
        root.ReleasePointerCapture(args.Pointer);
        panFrom = null;
    }

    private void Render()
    {
        queued = false;
        var scale = XamlRoot?.RasterizationScale ?? 1;
        int width = (int)(ActualWidth * scale), height = (int)(ActualHeight * scale);
        if (width < 1 || height < 1) return;
        if (bitmap is null || bitmap.PixelWidth != width || bitmap.PixelHeight != height)
            image.Source = bitmap = new WriteableBitmap(width, height);
        using var surface = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(surface))
        {
            canvas.Clear(Canvas);
            canvas.Scale((float)scale);
            using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1 };
            using var measured = new SKPaint { IsAntialias = true };
            SKPoint Screen(DrawingPoint point)
            {
                var p = View.ToScreen(point);
                return new((float)p.X, (float)p.Y);
            }
            void Draw(IReadOnlyList<DrawingPoint> points, SKPaint with)
            {
                if (points.Count == 1) { canvas.DrawCircle(Screen(points[0]), 2.5f, with); return; }
                using var builder = new SKPathBuilder();
                builder.MoveTo(Screen(points[0]));
                for (var i = 1; i < points.Count; i++) builder.LineTo(Screen(points[i]));
                using var line = builder.Detach();
                canvas.DrawPath(line, with);
            }
            foreach (var path in Visible)
            {
                paint.Color = ColorOf(path.Layer).WithAlpha(0x88);
                Draw(path.Points, paint);
            }
            // The current item's shapes are bright, other items' are quiet and deductions are red.
            foreach (var measure in Measures)
            {
                // Each item keeps its layer's colour; other items' shapes are quieter and deductions are dashed.
                var color = measure.Current ? measure.Color : measure.Color.WithAlpha(0x99);
                var chosen = measure.Key == Selected;
                var closed = measure.Path.Closed;
                if (closed)
                {
                    using var builder = new SKPathBuilder();
                    builder.MoveTo(Screen(measure.Path.Points[0]));
                    foreach (var point in measure.Path.Points.Skip(1)) builder.LineTo(Screen(point));
                    builder.Close();
                    using var region = builder.Detach();
                    measured.Style = SKPaintStyle.Fill;
                    measured.Color = color.WithAlpha((byte)(chosen ? 0x66 : 0x33));
                    canvas.DrawPath(region, measured);
                }
                measured.Style = SKPaintStyle.Stroke;
                if (measure.Band * View.Scale > 2)
                {
                    measured.StrokeWidth = (float)(measure.Band * View.Scale);
                    measured.Color = color.WithAlpha(0x40);
                    Draw(measure.Path.Points, measured);
                }
                measured.StrokeWidth = chosen ? measure.Weight + 2.5f : measure.Weight;
                measured.Color = color;
                using var dash = measure.Dashed || measure.Deduct ? SKPathEffect.CreateDash([9, 6], 0) : null;
                measured.PathEffect = dash;
                Draw(measure.Path.Points, measured);
                measured.PathEffect = null;
                if (measure.Path.Points.Count > 1) continue;
                measured.Style = SKPaintStyle.Fill;
                canvas.DrawCircle(Screen(measure.Path.Points[0]), chosen ? 6 : 4, measured);
            }
            paint.Color = new(0xF1, 0xC2, 0x1B);
            if (Picking)
            {
                if (Picked.Count > 0) Draw([.. Picked, cursor], paint);
                var mark = Screen(cursor);
                canvas.DrawRect(mark.X - 5, mark.Y - 5, 10, 10, paint);
                canvas.DrawLine((float)pointer.X - 16, (float)pointer.Y, (float)pointer.X + 16, (float)pointer.Y, paint);
                canvas.DrawLine((float)pointer.X, (float)pointer.Y - 16, (float)pointer.X, (float)pointer.Y + 16, paint);
            }
        }
        var pixels = surface.Bytes;
        pixels.CopyTo(0, bitmap.PixelBuffer, 0, pixels.Length);
        bitmap.Invalidate();
    }
}
