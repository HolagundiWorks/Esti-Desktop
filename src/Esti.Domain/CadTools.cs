namespace Esti.Domain;

public sealed record CadToolShape(string Id, string Layer, IReadOnlyList<DrawingPoint> Points, bool Closed);

/// <summary>A size a tool asks for, in millimetres unless it says otherwise.</summary>
public sealed record CadToolField(string Key, string Label, string Default = "", bool Optional = false);

/// <summary>One quantity a tool gives. Each output goes to a work item measured in its unit.</summary>
public sealed record CadToolOutput(string Key, string Label, string Unit, bool Required = true);

/// <param name="Code">Prefix of the row mark, as the CAD Kit writes it.</param>
public sealed record CadTool(string Code, string Name, string Menu, string Hint,
    IReadOnlyList<CadToolField> Fields, IReadOnlyList<CadToolOutput> Outputs);

/// <summary>A measurement row a tool wants added: the shape it came from and what multiplies it.</summary>
public sealed record CadToolLine(string Output, string Source, bool Deduct, string Mode,
    IReadOnlyList<DrawingPoint> Points, IReadOnlyList<decimal> Factors, string Entity);

/// <summary>
/// The Esti CAD Kit's take-off tools, applied to shapes picked from a DXF drawing. The quantity rules follow the kit:
/// wall length × thickness × height with openings deducted, gross concrete volumes, plan areas for finishes, and one
/// floor outline giving concrete, soffit and edge formwork and finishes.
/// </summary>
public static class CadTools
{
    private static readonly CadToolOutput Concrete = new("con", "Concrete", "m³");

    public static IReadOnlyList<CadTool> All { get; } =
    [
        new("LN", "Length", "Measure", "Select lines or outlines. Each gives one row.", [],
            [new("qty", "Length", "m")]),
        new("AR", "Area", "Measure", "Select closed shapes. Each gives one row.", [],
            [new("qty", "Area", "m²")]),
        new("NR", "Count", "Measure", "Select shapes or points. The selection gives one row.", [],
            [new("qty", "Count", "each")]),
        new("WL", "Wall", "Walls and frame", "Select wall centre lines.",
            [new("thickness", "Wall thickness (mm)", "230"), new("height", "Clear wall height (mm)")],
            [new("masonry", "Masonry", "m³")]),
        new("BM", "Beam", "Walls and frame", "Select beam centre lines.",
            [new("width", "Beam width (mm)"), new("depth", "Beam depth (mm)")], [Concrete]),
        new("CL", "Column", "Walls and frame", "Select closed column outlines.",
            [new("height", "Column height (mm)")], [Concrete]),
        new("FT", "Footing", "Concrete", "Select closed footing boundaries.",
            [new("thickness", "Uniform thickness (mm)")], [Concrete]),
        new("SL", "Slab", "Concrete", "Select closed slab boundaries.",
            [new("thickness", "Slab thickness (mm)")], [Concrete]),
        new("FO", "Floor outline", "Concrete",
            "Select one floor outline and any stair, lift or shaft cut-outs inside it. Leave out a finish if rooms carry it.",
            [new("thickness", "Slab thickness (mm)")],
            [new("con", "Slab concrete", "m³", false), new("soffit", "Soffit formwork", "m²", false),
             new("edge", "Edge formwork", "m²", false), new("floor", "Floor finish", "m²", false),
             new("ceiling", "Ceiling finish", "m²", false)]),
        new("OP", "Opening", "Openings and rooms",
            "Select one shape for each opening. It is deducted from the wall item you choose. Leave the width blank to use the length of the selected line.",
            [new("width", "Opening width (mm)", Optional: true), new("height", "Opening height (mm)"),
             new("thickness", "Wall thickness (mm)", "230")],
            [new("deduct", "Deduct from wall item", "m³", false), new("count", "Count of openings", "each", false)]),
        new("RM", "Room", "Openings and rooms", "Select closed room outlines.", [],
            [new("floor", "Floor finish", "m²", false), new("ceiling", "Ceiling finish", "m²", false)])
    ];

    /// <summary>The bar tool needs no drawing shapes, so it is listed apart from the geometry tools.</summary>
    public static CadTool Steel { get; } = new("RB", "Reinforcement bar", "Steel",
        "Enter the bar count and cut length from the approved bar bending schedule.",
        [new("count", "Bar count"), new("length", "Cut length of each bar, with bends and laps (mm)"),
         new("mass", "Nominal mass (kg/m)")],
        [new("steel", "Reinforcement", "kg")]);

    public static IReadOnlyList<CadToolLine> Measure(CadTool tool, IReadOnlyList<CadToolShape> shapes,
        IReadOnlyDictionary<string, decimal> sizes)
    {
        if (shapes.Count == 0) throw new ArgumentException("Select one or more shapes.");
        decimal Metres(string key) => sizes.TryGetValue(key, out var value) && value > 0
            ? value / 1000
            : throw new ArgumentException($"Enter {tool.Fields.First(field => field.Key == key).Label} greater than zero.");
        void Closed()
        {
            if (shapes.Any(shape => !shape.Closed)) throw new ArgumentException($"{tool.Name} needs closed shapes only.");
        }
        CadToolLine Line(string output, CadToolShape shape, string mode, bool deduct = false, params decimal[] factors) =>
            new(output, $"{shape.Layer} {shape.Id}", deduct, mode, mode == "Count" ? [shape.Points[0]] : shape.Points, factors, shape.Id);
        CadToolLine[] Each(string output, string mode, params decimal[] factors) =>
            shapes.Select(shape => Line(output, shape, mode, false, factors)).ToArray();

        switch (tool.Code)
        {
            case "LN": return Each("qty", "Length");
            case "AR": Closed(); return Each("qty", "Area");
            case "NR":
                return [new("qty", shapes[0].Layer, false, "Count", shapes.Select(shape => shape.Points[0]).ToArray(), [], shapes[0].Id)];
            case "WL": return Each("masonry", "Length", Metres("thickness"), Metres("height"));
            case "BM": return Each("con", "Length", Metres("width"), Metres("depth"));
            case "CL": Closed(); return Each("con", "Area", Metres("height"));
            case "FT" or "SL": Closed(); return Each("con", "Area", Metres("thickness"));
            case "RM": Closed(); return [.. Each("floor", "Area"), .. Each("ceiling", "Area")];
            case "OP":
                var (height, thickness) = (Metres("height"), Metres("thickness"));
                var width = sizes.TryGetValue("width", out var typed) && typed > 0 ? typed / 1000 : 0;
                return
                [
                    .. shapes.Select(shape => width > 0
                        ? Line("deduct", shape, "Count", true, width, height, thickness)
                        : Line("deduct", shape, "Length", true, thickness, height)),
                    .. Each("count", "Count")
                ];
            case "FO":
                Closed();
                var depth = Metres("thickness");
                // The largest shape is the floor outline; every other one must be a cut-out inside it.
                var ordered = shapes.OrderByDescending(shape => PlanArea(shape.Points)).ToArray();
                CheckCutouts(Open(ordered[0].Points), ordered.Skip(1).Select(shape => Open(shape.Points)).ToArray());
                var lines = new List<CadToolLine>();
                for (var i = 0; i < ordered.Length; i++)
                {
                    lines.Add(Line("con", ordered[i], "Area", i > 0, depth));
                    lines.Add(Line("soffit", ordered[i], "Area", i > 0));
                    lines.Add(Line("edge", ordered[i], "Length", false, depth));
                    lines.Add(Line("floor", ordered[i], "Area", i > 0));
                    lines.Add(Line("ceiling", ordered[i], "Area", i > 0));
                }
                return lines;
            default: throw new ArgumentException("Choose a tool.");
        }
    }

    private static List<DrawingPoint> Open(IReadOnlyList<DrawingPoint> points)
    {
        var list = points.ToList();
        if (list.Count > 1 && list[0] == list[^1]) list.RemoveAt(list.Count - 1);
        return list;
    }

    private static double Cross(DrawingPoint a, DrawingPoint b, DrawingPoint c) =>
        (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static double PlanArea(IReadOnlyList<DrawingPoint> points) =>
        Math.Abs(Enumerable.Range(0, points.Count).Sum(i => Cross(points[0], points[i], points[(i + 1) % points.Count]))) / 2;

    private static bool Inside(IReadOnlyList<DrawingPoint> polygon, DrawingPoint p)
    {
        var inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var (a, b) = (polygon[i], polygon[j]);
            if (a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }

    private static bool Touches(IReadOnlyList<DrawingPoint> first, IReadOnlyList<DrawingPoint> second)
    {
        for (var i = 0; i < first.Count; i++)
            for (var j = 0; j < second.Count; j++)
            {
                DrawingPoint a = first[i], b = first[(i + 1) % first.Count], c = second[j], d = second[(j + 1) % second.Count];
                if (Math.Max(a.X, b.X) < Math.Min(c.X, d.X) || Math.Max(c.X, d.X) < Math.Min(a.X, b.X)
                    || Math.Max(a.Y, b.Y) < Math.Min(c.Y, d.Y) || Math.Max(c.Y, d.Y) < Math.Min(a.Y, b.Y)) continue;
                if (Math.Sign(Cross(a, b, c)) * Math.Sign(Cross(a, b, d)) <= 0 &&
                    Math.Sign(Cross(c, d, a)) * Math.Sign(Cross(c, d, b)) <= 0) return true;
            }
        return false;
    }

    private static void CheckCutouts(IReadOnlyList<DrawingPoint> outline, IReadOnlyList<List<DrawingPoint>> cutouts)
    {
        for (var i = 0; i < cutouts.Count; i++)
        {
            if (Touches(outline, cutouts[i]) || !Inside(outline, cutouts[i][0]))
                throw new ArgumentException("Each cut-out must lie inside the floor outline without touching it.");
            for (var j = 0; j < i; j++)
                if (Touches(cutouts[j], cutouts[i]) || Inside(cutouts[j], cutouts[i][0]) || Inside(cutouts[i], cutouts[j][0]))
                    throw new ArgumentException("Cut-outs must not overlap, touch or contain one another.");
        }
    }
}
