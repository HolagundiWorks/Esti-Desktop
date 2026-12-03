namespace Esti.Domain;

public enum MeasuredElementKind { RectangularFooting, MasonryWall, RectangularColumn, RectangularBeam }

public sealed record MeasuredElementType(string Id, string Name, MeasuredElementKind Kind, decimal Breadth,
    decimal? Depth, decimal? FootingLength)
{
    public MeasuredElementType Validated()
    {
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Name) || !Enum.IsDefined(Kind) || Breadth <= 0
            || (Kind == MeasuredElementKind.MasonryWall ? Depth is not null : Depth is not > 0)
            || (Kind == MeasuredElementKind.RectangularFooting ? FootingLength is not > 0 : FootingLength is not null))
            throw new ArgumentException("Enter a type name and positive dimensions for its element kind.");
        return this;
    }
}

public sealed record MeasuredElement(string Id, string Name, MeasuredElementKind Kind, string BuildingId,
    string BaseLevelId, string? TopLevelId, decimal Length, decimal BreadthOrThickness,
    decimal? FootingThickness, int Count, decimal OpeningArea, string MeasurementSource)
{
    public string? TypeId { get; init; }
    public ReinforcementSet? Reinforcement { get; init; }
    public IReadOnlyList<WallOpening>? WallOpenings { get; init; }

    public void ValidateOpeningSchedule()
    {
        if (WallOpenings is null) return;
        if (Kind != MeasuredElementKind.MasonryWall || OpeningArea != 0)
            throw new ArgumentException("A positioned opening schedule requires a masonry wall with no separate opening area.");
        WallOpening.ValidateSchedule(WallOpenings);
    }
    public string FamilyId => Kind switch
    {
        MeasuredElementKind.RectangularFooting => "foundations",
        MeasuredElementKind.RectangularColumn => "rcc-vertical",
        MeasuredElementKind.RectangularBeam => "rcc-horizontal",
        _ => "masonry"
    };
}

public sealed record ElementQuantity(string ActivityId, string ElementId, int FormulaVersion,
    decimal Gross, decimal Deductions, decimal Net, string Unit, string Formula,
    string MeasurementSource, EffectiveFamilySpecification? Specification, IReadOnlyList<AssemblyValue> Steps)
{
    public const int CurrentFormulaVersion = 1;
}

public static class MeasuredElementQuantities
{
    public static ElementQuantity Calculate(MeasuredElement element, BuildingSetup? setup, ElementSetup? configuration)
    {
        if (string.IsNullOrWhiteSpace(element.Id) || string.IsNullOrWhiteSpace(element.Name) ||
            string.IsNullOrWhiteSpace(element.MeasurementSource))
            throw new ArgumentException("Enter an element name and measurement source.");
        if (element.Length <= 0 || element.BreadthOrThickness <= 0 || element.Count <= 0)
            throw new ArgumentException("Dimensions and count must be positive.");
        if (element.WallOpenings is not null && (element.Kind != MeasuredElementKind.MasonryWall || element.OpeningArea != 0))
            throw new ArgumentException("Use the positioned opening schedule or one aggregate opening area.");

        var building = setup?.Buildings.FirstOrDefault(candidate => candidate.Id == element.BuildingId)
            ?? throw new ArgumentException("Choose a building for the element.");
        var elevations = building.Resolve(setup!.Datum);
        if (!elevations.TryGetValue(element.BaseLevelId, out var bottom))
            throw new ArgumentException("Choose a base level in the element's building.");

        var nodes = new List<AssemblyNode> { Input("length", "Length", "m", element.Length) };
        string activity;
        string formula;
        switch (element.Kind)
        {
            case MeasuredElementKind.RectangularFooting:
                if (element.FootingThickness is not > 0 || element.TopLevelId is not null || element.OpeningArea != 0)
                    throw new ArgumentException("A footing requires positive thickness and a base level.");
                nodes.AddRange([
                    Input("breadth", "Breadth", "m", element.BreadthOrThickness),
                    Input("thickness", "Footing thickness", "m", element.FootingThickness.Value),
                    Input("count", "Count", "scalar", element.Count),
                    Multiply("plan", "Plan area", "m²", "length", "breadth"),
                    Multiply("unit", "Volume per footing", "m³", "plan", "thickness"),
                    Multiply("gross", "Gross concrete", "m³", "unit", "count"),
                    Input("deductions", "Deductions", "m³", 0)
                ]);
                activity = "footing-concrete";
                formula = "Length × breadth × thickness × count";
                break;
            case MeasuredElementKind.MasonryWall:
                if (element.TopLevelId is not { } topId || !elevations.TryGetValue(topId, out var top) || top <= bottom)
                    throw new ArgumentException("Choose a top level above the wall's base level.");
                if (element.Count != 1 || element.FootingThickness is not null || element.OpeningArea < 0
                    || element.OpeningArea > element.Length * (top - bottom))
                    throw new ArgumentException("Opening area must fit within one measured wall face.");
                var openingArea = element.WallOpenings is { } schedule
                    ? WallOpening.DeductionArea(schedule, element.Length, top - bottom)
                    : element.OpeningArea;
                nodes.AddRange([
                    Input("bottom", "Base elevation", "m", bottom),
                    Input("top", "Top elevation", "m", top),
                    new("height", "Wall height", "Subtract", "m", 0, "top", "bottom"),
                    Input("thickness", "Wall thickness", "m", element.BreadthOrThickness),
                    Input("openings", element.WallOpenings is not null ? "Scheduled rough opening area" : "Measured opening area", "m²", openingArea),
                    Multiply("face", "Wall face area", "m²", "length", "height"),
                    Multiply("gross", "Gross masonry", "m³", "face", "thickness"),
                    Multiply("deductions", "Opening deductions", "m³", "openings", "thickness")
                ]);
                activity = "wall-masonry";
                formula = "(Length × (top elevation − base elevation) − opening area) × thickness";
                break;
            case MeasuredElementKind.RectangularColumn:
            case MeasuredElementKind.RectangularBeam:
                if (element.FootingThickness is not > 0 || element.TopLevelId is not null || element.OpeningArea != 0)
                    throw new ArgumentException("A rectangular member requires an approved clear length and two positive section dimensions.");
                nodes.AddRange([
                    Input("breadth", "Section breadth", "m", element.BreadthOrThickness),
                    Input("depth", "Section depth", "m", element.FootingThickness.Value),
                    Input("count", "Count", "scalar", element.Count),
                    Multiply("section", "Section area", "m²", "breadth", "depth"),
                    Multiply("unit", "Volume per member", "m³", "section", "length"),
                    Multiply("gross", "Gross concrete", "m³", "unit", "count"),
                    Input("deductions", "Deductions", "m³", 0)
                ]);
                activity = element.Kind == MeasuredElementKind.RectangularColumn ? "column-concrete" : "beam-concrete";
                formula = "Approved clear length × section breadth × section depth × count";
                break;
            default:
                throw new ArgumentException("Choose a supported element kind.");
        }

        nodes.Add(new("net", "Net geometric volume", "Subtract", "m³", 0, "gross", "deductions"));
        var steps = AssemblyCalculator.Evaluate(new AssemblyGraph(ElementQuantity.CurrentFormulaVersion, nodes, "net"));
        var quantities = steps.ToDictionary(value => value.Id, value => value.Value, StringComparer.Ordinal);
        return new($"{element.Id}:{activity}", element.Id, ElementQuantity.CurrentFormulaVersion,
            quantities["gross"], quantities["deductions"], quantities["net"], "m³", formula, element.MeasurementSource,
            configuration?.ResolveSpecification(element.FamilyId, element.BuildingId, element.BaseLevelId), steps);
    }

    private static AssemblyNode Input(string id, string label, string unit, decimal value) => new(id, label, "Input", unit, value);

    private static AssemblyNode Multiply(string id, string label, string unit, string left, string right) =>
        new(id, label, "Multiply", unit, 0, left, right);
}
