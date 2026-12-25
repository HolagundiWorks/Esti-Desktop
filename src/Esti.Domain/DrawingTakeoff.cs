namespace Esti.Domain;

public sealed record DrawingEntry(string Id, string Number, string Label, string FileName, string SourcePath,
    string Hash, long Revision, string ImportedUtc);
public sealed record DrawingPoint(double X, double Y);
public sealed record DrawingEvidence(string DrawingId, string Hash, int Page, string Mode, string Unit,
    decimal Scale, IReadOnlyList<DrawingPoint> Points, string Entity = "",
    IReadOnlyList<DrawingPoint>? CalibrationPoints = null, decimal? KnownMetres = null)
{
    public int ViewWidth { get; init; }
    public int ViewHeight { get; init; }
    /// <summary>Sizes in metres that multiply the measured length, area or count: a wall's thickness and height, a slab's depth.</summary>
    public IReadOnlyList<decimal>? Factors { get; init; }
    /// <summary>
    /// Set when the shape was drawn over an external reference: the path of that drawing, which is not stored in the
    /// workbook. <see cref="DrawingId"/> is then its file name and <see cref="Hash"/> the file as it was measured.
    /// </summary>
    public string? Xref { get; init; }
    /// <summary>The measurement parameter the drawn shape supplies, such as Length or Area.</summary>
    public string Parameter { get; init; } = "";
    /// <summary>The project level the shape was measured on.</summary>
    public string Level { get; init; } = "";
    /// <summary>Offsets, in drawing units, at which the shape was copied; each copy is one more in Nos.</summary>
    public IReadOnlyList<DrawingPoint>? Copies { get; init; }
    public decimal Quantity()
    {
        if (Points.Count == 0 || Points.Count > 10000 || Points.Any(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y)))
            throw new ArgumentException("Select finite drawing coordinates.");
        if (Scale <= 0) throw new ArgumentException("Confirm drawing scale before measuring.");
        var factors = Factors ?? [];
        if (factors.Any(value => value <= 0)) throw new ArgumentException("Enter sizes greater than zero.");
        var dimension = factors.Count + Mode switch { "Length" => 1, "Area" => 2, "Count" => 0, _ => -10 };
        if (Unit != dimension switch { 0 => "each", 1 => "m", 2 => "m²", 3 => "m³", _ => "" })
            throw new ArgumentException("Select enough points for a compatible takeoff type.");
        var measured = Mode switch
        {
            "Count" => Points.Count,
            "Length" when Points.Count >= 2 => (decimal)Points.Zip(Points.Skip(1))
                .Sum(pair => Distance(pair.First, pair.Second)) * Scale,
            "Area" when Points.Count >= 3 => Area() * Scale * Scale,
            _ => throw new ArgumentException("Select enough points for a compatible takeoff type.")
        };
        return factors.Aggregate(measured, (value, factor) => value * factor);
    }

    private decimal Area()
    {
        var vertices = Points.ToList();
        if (vertices[0] == vertices[^1]) vertices.RemoveAt(vertices.Count - 1);
        if (vertices.Count is < 3 or > 2000)
            throw new ArgumentException("Area requires a simple outline with 3 to 2,000 vertices.");
        if (vertices.Distinct().Count() != vertices.Count)
            throw new ArgumentException("Area outline contains repeated vertices.");
        double twiceArea = 0;
        var origin = vertices[0];
        for (var i = 0; i < vertices.Count; i++)
        {
            var a = vertices[i];
            var b = vertices[(i+1)%vertices.Count];
            twiceArea += Cross(origin,a,b);
            for (var j = i+2; j < vertices.Count; j++)
            {
                if (i == 0 && j == vertices.Count-1) continue;
                var c = vertices[j];
                var d = vertices[(j+1)%vertices.Count];
                if (Math.Max(a.X,b.X) < Math.Min(c.X,d.X) || Math.Max(c.X,d.X) < Math.Min(a.X,b.X) ||
                    Math.Max(a.Y,b.Y) < Math.Min(c.Y,d.Y) || Math.Max(c.Y,d.Y) < Math.Min(a.Y,b.Y)) continue;
                if (Math.Sign(Cross(a,b,c))*Math.Sign(Cross(a,b,d)) <= 0 &&
                    Math.Sign(Cross(c,d,a))*Math.Sign(Cross(c,d,b)) <= 0)
                    throw new ArgumentException("Area outline intersects itself.");
            }
        }
        if (twiceArea == 0) throw new ArgumentException("Area outline has zero area.");
        return (decimal)(Math.Abs(twiceArea)/2);
    }

    private static double Cross(DrawingPoint origin, DrawingPoint a, DrawingPoint b) =>
        (a.X-origin.X)*(b.Y-origin.Y)-(a.Y-origin.Y)*(b.X-origin.X);

    public static decimal Calibrate(DrawingPoint a, DrawingPoint b, decimal metres)
    {
        var distance = Distance(a,b);
        if (metres <= 0 || !double.IsFinite(distance) || distance <= 0)
            throw new ArgumentException("Use distinct calibration points and a positive reference length.");
        return metres / (decimal)distance;
    }

    private static double Distance(DrawingPoint a, DrawingPoint b) =>
        Math.Sqrt(Math.Pow(b.X-a.X,2) + Math.Pow(b.Y-a.Y,2));
}
