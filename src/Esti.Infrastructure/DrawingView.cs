using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>Maps drawing coordinates (y up) to the screen (y down): pan, zoom about a point and fit.</summary>
public sealed record DrawingView(double Scale, double OffsetX, double OffsetY)
{
    public const double MinScale = 1e-9, MaxScale = 1e9;

    public DrawingPoint ToScreen(DrawingPoint point) => new(point.X * Scale + OffsetX, OffsetY - point.Y * Scale);
    public DrawingPoint ToDrawing(DrawingPoint point) => new((point.X - OffsetX) / Scale, (OffsetY - point.Y) / Scale);

    public DrawingView Pan(double x, double y) => this with { OffsetX = OffsetX + x, OffsetY = OffsetY + y };

    /// <summary>Zooms so that the drawing point under <paramref name="anchor"/> stays there.</summary>
    public DrawingView ZoomAt(DrawingPoint anchor, double factor)
    {
        var scale = Math.Clamp(Scale * factor, MinScale, MaxScale);
        var held = ToDrawing(anchor);
        return new(scale, anchor.X - held.X * scale, anchor.Y + held.Y * scale);
    }

    public static DrawingView Fit(IEnumerable<DrawingPath> paths, double width, double height, double margin = 24)
    {
        var points = paths.SelectMany(path => path.Points).ToArray();
        if (points.Length == 0 || width <= 2 * margin || height <= 2 * margin) return new(1, width / 2, height / 2);
        double left = points.Min(p => p.X), right = points.Max(p => p.X), bottom = points.Min(p => p.Y), top = points.Max(p => p.Y);
        var scale = Math.Clamp(Math.Min((width - 2 * margin) / Math.Max(right - left, 1e-9),
            (height - 2 * margin) / Math.Max(top - bottom, 1e-9)), MinScale, MaxScale);
        return new(scale, width / 2 - (left + right) / 2 * scale, height / 2 + (bottom + top) / 2 * scale);
    }

    /// <summary>The nearest path within <paramref name="tolerance"/> drawing units, or null.</summary>
    public static DrawingPath? Hit(IEnumerable<DrawingPath> paths, DrawingPoint point, double tolerance)
    {
        DrawingPath? best = null;
        var distance = tolerance;
        foreach (var path in paths)
        {
            var near = path.Points.Count == 1 ? Distance(path.Points[0], point) : double.MaxValue;
            for (var i = 1; i < path.Points.Count; i++)
                near = Math.Min(near, ToSegment(path.Points[i - 1], path.Points[i], point));
            if (near <= distance) (best, distance) = (path, near);
        }
        return best;
    }

    /// <summary>The nearest end or segment middle within <paramref name="tolerance"/> drawing units, or null.</summary>
    public static DrawingPoint? Snap(IEnumerable<DrawingPath> paths, DrawingPoint point, double tolerance)
    {
        DrawingPoint? best = null;
        var distance = tolerance;
        void Consider(DrawingPoint candidate)
        {
            var near = Distance(candidate, point);
            if (near <= distance) (best, distance) = (candidate, near);
        }
        foreach (var path in paths)
            for (var i = 0; i < path.Points.Count; i++)
            {
                Consider(path.Points[i]);
                // Arcs and circles arrive as many short chords; their chord middles are not useful snaps.
                if (i > 0 && path.Points.Count <= 64)
                    Consider(new((path.Points[i - 1].X + path.Points[i].X) / 2, (path.Points[i - 1].Y + path.Points[i].Y) / 2));
            }
        return best;
    }

    /// <summary>Holds the next point level or plumb with the last one.</summary>
    public static DrawingPoint Ortho(DrawingPoint from, DrawingPoint to) =>
        Math.Abs(to.X - from.X) >= Math.Abs(to.Y - from.Y) ? to with { Y = from.Y } : to with { X = from.X };

    public static double Distance(DrawingPoint a, DrawingPoint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static double ToSegment(DrawingPoint a, DrawingPoint b, DrawingPoint point)
    {
        double x = b.X - a.X, y = b.Y - a.Y, length = x * x + y * y;
        if (length == 0) return Distance(a, point);
        var t = Math.Clamp(((point.X - a.X) * x + (point.Y - a.Y) * y) / length, 0, 1);
        return Distance(new(a.X + t * x, a.Y + t * y), point);
    }
}
