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

namespace Esti.Takeoff;

/// <summary>
/// The model view: wheel zooms about the pointer, middle or right drag pans, double middle click fits, left click picks
/// and left drag selects by window (left to right) or crossing (right to left). Drawn with Skia at screen resolution.
/// </summary>
internal sealed class DrawingCanvas : UserControl
{
    private static readonly SKColor Canvas = new(0x16, 0x16, 0x16);
    private static readonly SKColor[] LayerColors =
    [
        new(0xF4, 0xF4, 0xF4), new(0x78, 0xA9, 0xFF), new(0x42, 0xBE, 0x65), new(0xF1, 0xC2, 0x1B), new(0x08, 0xBD, 0xBA),
        new(0xBE, 0x95, 0xFF), new(0xFF, 0x7E, 0xB6), new(0xFF, 0x83, 0x2B), new(0x82, 0xCF, 0xFF), new(0xA8, 0xA8, 0xA8)
    ];

    private readonly Image image = new() { Stretch = Stretch.Fill };
    private readonly Grid root = new() { Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x16, 0x16, 0x16)) };
    private readonly Dictionary<string, SKColor> colors = new(StringComparer.OrdinalIgnoreCase);
    private WriteableBitmap? bitmap;
    private Point? panFrom, boxFrom;
    private Point pointer;
    private bool queued, fitPending;

    public DrawingView View { get; private set; } = new(1, 0, 0);
    public List<DrawingPath> Paths { get; } = [];
    public HashSet<string> Hidden { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<DrawingPath> Selected { get; } = [];
    /// <summary>Points of the outline being picked.</summary>
    public List<DrawingPoint> Picked { get; } = [];
    public bool Picking { get; set; }
    public bool Snap { get; set; } = true;
    public bool Ortho { get; set; }
    private DrawingPoint cursor = new(0, 0);

    public event Action<DrawingPoint>? CursorMoved;
    public event Action<DrawingPoint>? PointPicked;
    public event Action? SelectionChanged;

    public IEnumerable<DrawingPath> Visible => Paths.Where(path => !Hidden.Contains(path.Layer));

    public DrawingCanvas()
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
        root.DoubleTapped += (_, _) => { if (!Picking && Selected.Count == 0) Fit(); };
    }

    public void Load(IReadOnlyList<DrawingPath> paths)
    {
        Paths.Clear();
        Paths.AddRange(paths);
        Hidden.Clear();
        Selected.Clear();
        Picked.Clear();
        colors.Clear();
        Fit();
        SelectionChanged?.Invoke();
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
        View = DrawingView.Fit(Visible, ActualWidth, ActualHeight);
        Invalidate();
    }

    public void Zoom(double factor)
    {
        View = View.ZoomAt(new(ActualWidth / 2, ActualHeight / 2), factor);
        Invalidate();
    }

    public void SelectAll()
    {
        foreach (var path in Visible) Selected.Add(path);
        SelectionChanged?.Invoke();
        Invalidate();
    }

    public void SelectLayer(string layer)
    {
        Hidden.Remove(layer);
        foreach (var path in Paths.Where(path => path.Layer == layer)) Selected.Add(path);
        ClearSelectionNotice();
        Invalidate();
    }

    public void ClearSelectionNotice() => SelectionChanged?.Invoke();

    public void ClearSelection()
    {
        Selected.Clear();
        SelectionChanged?.Invoke();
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
        if (Snap && DrawingView.Snap(Visible, point, 10 / View.Scale) is { } snapped) return snapped;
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
        else boxFrom = at.Position;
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
        if (panFrom is not null || boxFrom is not null || Picking) Invalidate();
    }

    private void Release(object sender, PointerRoutedEventArgs args)
    {
        root.ReleasePointerCapture(args.Pointer);
        panFrom = null;
        if (boxFrom is not { } from) return;
        boxFrom = null;
        var to = args.GetCurrentPoint(root).Position;
        if (Math.Abs(to.X - from.X) < 4 && Math.Abs(to.Y - from.Y) < 4)
        {
            // A click toggles the shape under the pointer; a click on nothing clears.
            var point = View.ToDrawing(new(to.X, to.Y));
            if (DrawingView.Hit(Visible, point, 6 / View.Scale) is { } hit)
            {
                if (!Selected.Remove(hit)) Selected.Add(hit);
            }
            else Selected.Clear();
        }
        else
        {
            var a = View.ToDrawing(new(Math.Min(from.X, to.X), Math.Max(from.Y, to.Y)));
            var b = View.ToDrawing(new(Math.Max(from.X, to.X), Math.Min(from.Y, to.Y)));
            bool Inside(DrawingPoint p) => p.X >= a.X && p.X <= b.X && p.Y >= a.Y && p.Y <= b.Y;
            var window = to.X > from.X;
            foreach (var path in Visible.Where(path => window ? path.Points.All(Inside) : path.Points.Any(Inside)))
                Selected.Add(path);
        }
        SelectionChanged?.Invoke();
        Invalidate();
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
            using var chosen = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 3, Color = new(0x45, 0x89, 0xFF) };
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
                paint.Color = ColorOf(path.Layer);
                Draw(path.Points, Selected.Contains(path) ? chosen : paint);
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
            else if (boxFrom is { } from)
            {
                // Solid blue window, dashed green crossing, as in CAD.
                paint.Color = pointer.X > from.X ? new(0x45, 0x89, 0xFF) : new(0x42, 0xBE, 0x65);
                if (pointer.X <= from.X) paint.PathEffect = SKPathEffect.CreateDash([5, 4], 0);
                canvas.DrawRect(new SKRect((float)Math.Min(from.X, pointer.X), (float)Math.Min(from.Y, pointer.Y),
                    (float)Math.Max(from.X, pointer.X), (float)Math.Max(from.Y, pointer.Y)), paint);
                paint.PathEffect = null;
            }
        }
        var pixels = surface.Bytes;
        pixels.CopyTo(0, bitmap.PixelBuffer, 0, pixels.Length);
        bitmap.Invalidate();
    }
}
