namespace Esti.Domain;

public enum AreaPlane { LengthBreadth, LengthHeight, BreadthHeight }

public enum MeasuredElementKind
{
    RectangularFooting, MasonryWall, RectangularColumn, RectangularBeam, StairWaist, FabricatedMember, GlazingPanel, AcpPanel,
    StairLanding, StairTreads, StairRisers, RectangularSlab, FoundationExcavation, FoundationBlinding, EarthworkExcavation,
    FoundationFormwork, FoundationBackfill, FoundationDisposal, AreaWall
}

public sealed record MeasuredElementType(string Id, string Name, MeasuredElementKind Kind, decimal Breadth,
    decimal? Depth, decimal? FootingLength)
{
    /// <summary>The ARTO CAD Kit row that sets <see cref="Length"/>. The length must equal the row quantity in metres.</summary>
    public CadRowEvidence? CadLength { get; init; }
    /// <summary>The ARTO CAD Kit row that sets <see cref="Count"/>. The count must equal the row quantity.</summary>
    public CadRowEvidence? CadCount { get; init; }
    public ElementSpecificationSelection? SpecificationOverride { get; init; }

    public MeasuredElementType Validated()
    {
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Name) || !Enum.IsDefined(Kind) || Breadth <= 0
            || (Kind is MeasuredElementKind.MasonryWall or MeasuredElementKind.FabricatedMember
                or MeasuredElementKind.GlazingPanel or MeasuredElementKind.AcpPanel
                or MeasuredElementKind.StairTreads or MeasuredElementKind.StairRisers or MeasuredElementKind.FoundationFormwork
                or MeasuredElementKind.AreaWall
                    ? Depth is not null : Depth is not > 0)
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
    public string? CustomScopeItemId { get; init; }
    public AreaPlane? AreaPlane { get; init; }
    public ReinforcementSet? Reinforcement { get; init; }
    public PreliminarySteelAllowance? SteelAllowance { get; init; }
    public IReadOnlyList<WallOpening>? WallOpenings { get; init; }
    public IReadOnlyList<WallFinish>? Finishes { get; init; }
    public decimal? ApprovedUnitMass { get; init; }
    public DrawingEvidence? LengthEvidence { get; init; }
    /// <summary>A calibrated drawing count that sets <see cref="Count"/>. The count must equal the evidence quantity.</summary>
    public DrawingEvidence? CountEvidence { get; init; }
    /// <summary>The ARTO CAD Kit row that sets <see cref="Length"/>. The length must equal the row quantity in metres.</summary>
    public CadRowEvidence? CadLength { get; init; }
    /// <summary>The ARTO CAD Kit row that sets <see cref="Count"/>. The count must equal the row quantity.</summary>
    public CadRowEvidence? CadCount { get; init; }
    /// <summary>
    /// The ARTO CAD Kit area row (m²) that gives the area of one member of an area element. Length and breadth are then not used by the
    /// calculation, so the row cannot be combined with a length link.
    /// </summary>
    public CadRowEvidence? CadArea { get; init; }
    public ElementSpecificationSelection? SpecificationOverride { get; init; }

    public void ValidateOpeningSchedule()
    {
        if (WallOpenings is null) return;
        if (Kind != MeasuredElementKind.MasonryWall || OpeningArea != 0)
            throw new ArgumentException("A positioned opening schedule requires a masonry wall with no separate opening area.");
        WallOpening.ValidateSchedule(WallOpenings);
    }
    public string FamilyId => CustomScopeItemId ?? StandardFamily(Kind);

    public static string StandardFamily(MeasuredElementKind kind) => kind switch
    {
        MeasuredElementKind.EarthworkExcavation => "earthworks",
        MeasuredElementKind.RectangularFooting or MeasuredElementKind.FoundationExcavation
            or MeasuredElementKind.FoundationBlinding or MeasuredElementKind.FoundationFormwork
            or MeasuredElementKind.FoundationBackfill or MeasuredElementKind.FoundationDisposal => "foundations",
        MeasuredElementKind.RectangularColumn => "rcc-vertical",
        MeasuredElementKind.RectangularBeam => "rcc-horizontal",
        MeasuredElementKind.RectangularSlab => "slabs",
        MeasuredElementKind.StairWaist or MeasuredElementKind.StairLanding or MeasuredElementKind.StairTreads
            or MeasuredElementKind.StairRisers => "stairs",
        MeasuredElementKind.FabricatedMember => "fabrication",
        MeasuredElementKind.GlazingPanel or MeasuredElementKind.AcpPanel => "commercial-envelope",
        _ => "masonry"
    };

    public static bool RequiresActivitySpecification(MeasuredElementKind kind) =>
        kind is MeasuredElementKind.FoundationExcavation or MeasuredElementKind.FoundationBlinding
            or MeasuredElementKind.EarthworkExcavation or MeasuredElementKind.FoundationFormwork
            or MeasuredElementKind.FoundationBackfill or MeasuredElementKind.FoundationDisposal or MeasuredElementKind.AreaWall;

    public static bool SupportsAreaPlane(MeasuredElementKind kind) =>
        kind is MeasuredElementKind.GlazingPanel or MeasuredElementKind.AcpPanel or MeasuredElementKind.StairTreads
            or MeasuredElementKind.StairRisers or MeasuredElementKind.FoundationFormwork or MeasuredElementKind.AreaWall;
}

public sealed record ElementQuantity(string ActivityId, string ElementId, int FormulaVersion,
    decimal Gross, decimal Deductions, decimal Net, string Unit, string Formula,
    string MeasurementSource, EffectiveFamilySpecification? Specification, IReadOnlyList<AssemblyValue> Steps)
{
    public const int CurrentFormulaVersion = 1;
}

public static class MeasuredElementQuantities
{
    public static ElementQuantity Calculate(MeasuredElement element, BuildingSetup? setup, ElementSetup? configuration,
        IReadOnlyList<MeasuredElementType>? types = null)
    {
        if (string.IsNullOrWhiteSpace(element.Id) || string.IsNullOrWhiteSpace(element.Name) ||
            string.IsNullOrWhiteSpace(element.MeasurementSource))
            throw new ArgumentException("Enter an element name and measurement source.");
        if (element.Length <= 0 || (element.Kind != MeasuredElementKind.FabricatedMember && element.BreadthOrThickness <= 0) || element.Count <= 0)
            throw new ArgumentException("Dimensions and count must be positive.");
        if (element.AreaPlane is { } plane && (!Enum.IsDefined(plane) || !MeasuredElement.SupportsAreaPlane(element.Kind)))
            throw new ArgumentException("Choose an area plane for a rectangular area measurement.");
        if (element.LengthEvidence is { } evidence && (evidence.Mode != "Length" || evidence.Unit != "m" ||
            evidence.Quantity() != element.Length))
            throw new ArgumentException("The measured length must match its calibrated drawing evidence.");
        if (element.CountEvidence is { } countEvidence && (countEvidence.Mode != "Count" || countEvidence.Unit != "each" ||
            countEvidence.Quantity() != element.Count))
            throw new ArgumentException("The element count must match its calibrated drawing count.");
        if (element.CadLength is { } cadLength && (element.LengthEvidence is not null || cadLength.Validated(CadRowEvidence.LengthUnit).Quantity != element.Length))
            throw new ArgumentException("The measured length must match its ARTO CAD Kit row and cannot also carry a drawing link.");
        if (element.CadCount is { } cadCount && (element.CountEvidence is not null || cadCount.Validated(CadRowEvidence.CountUnit).Quantity != element.Count))
            throw new ArgumentException("The element count must match its ARTO CAD Kit row and cannot also carry a drawing link.");
        if (element.CadArea is { } cadArea)
        {
            if (!MeasuredElement.SupportsAreaPlane(element.Kind) || element.CadLength is not null || element.LengthEvidence is not null)
                throw new ArgumentException("A CAD area applies only to a panel or area element without a length link.");
            _ = cadArea.Validated(CadRowEvidence.AreaUnit);
        }
        if (element.WallOpenings is not null && (element.Kind != MeasuredElementKind.MasonryWall || element.OpeningArea != 0))
            throw new ArgumentException("Use the positioned opening schedule or one aggregate opening area.");

        var building = setup?.Buildings.FirstOrDefault(candidate => candidate.Id == element.BuildingId)
            ?? throw new ArgumentException("Choose a building for the element.");
        var elevations = building.Resolve(setup!.Datum);
        if (!elevations.TryGetValue(element.BaseLevelId, out var bottom))
            throw new ArgumentException("Choose a base level in the element's building.");
        var specification = element.SpecificationOverride is { } instance
            ? new EffectiveFamilySpecification(instance.SourceId, SpecificationScope.ElementInstance)
            : (types ?? []).FirstOrDefault(type => type.Id == element.TypeId)?.SpecificationOverride is { } typeOverride
                ? new EffectiveFamilySpecification(typeOverride.SourceId, SpecificationScope.ElementType)
                : MeasuredElement.RequiresActivitySpecification(element.Kind)
                    ? null
                    : configuration?.ResolveSpecification(element.FamilyId, element.BuildingId, element.BaseLevelId);
        if (element.Kind == MeasuredElementKind.FabricatedMember || MeasuredElement.SupportsAreaPlane(element.Kind))
            return CalculateLinearOrPanel(element, specification);

        var nodes = new List<AssemblyNode> { Input("length", "Length", "m", element.Length) };
        string activity;
        string formula;
        switch (element.Kind)
        {
            case MeasuredElementKind.RectangularFooting:
            case MeasuredElementKind.FoundationExcavation:
            case MeasuredElementKind.FoundationBlinding:
            case MeasuredElementKind.EarthworkExcavation:
            case MeasuredElementKind.FoundationBackfill:
            case MeasuredElementKind.FoundationDisposal:
                if (element.FootingThickness is not > 0 || element.TopLevelId is not null || element.OpeningArea != 0)
                    throw new ArgumentException("A rectangular volume requires a positive depth and a base level.");
                nodes.AddRange([
                    Input("breadth", "Breadth", "m", element.BreadthOrThickness),
                    Input("thickness", "Measured depth", "m", element.FootingThickness.Value),
                    Input("count", "Count", "scalar", element.Count),
                    Multiply("plan", "Plan area", "m²", "length", "breadth"),
                    Multiply("unit", "Volume per occurrence", "m³", "plan", "thickness"),
                    Multiply("gross", "Gross volume", "m³", "unit", "count"),
                    Input("deductions", "Deductions", "m³", 0)
                ]);
                activity = element.Kind switch
                {
                    MeasuredElementKind.FoundationExcavation => "foundation-excavation",
                    MeasuredElementKind.FoundationBlinding => "foundation-blinding",
                    MeasuredElementKind.EarthworkExcavation => "earthwork-excavation",
                    MeasuredElementKind.FoundationBackfill => "foundation-backfill",
                    MeasuredElementKind.FoundationDisposal => "foundation-disposal",
                    _ => "footing-concrete"
                };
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
            case MeasuredElementKind.StairWaist:
            case MeasuredElementKind.StairLanding:
            case MeasuredElementKind.RectangularSlab:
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
                activity = element.Kind switch
                {
                    MeasuredElementKind.RectangularColumn => "column-concrete",
                    MeasuredElementKind.RectangularBeam => "beam-concrete",
                    MeasuredElementKind.StairWaist => "stair-waist-concrete",
                    MeasuredElementKind.RectangularSlab => "slab-concrete",
                    _ => "stair-landing-concrete"
                };
                formula = element.Kind == MeasuredElementKind.RectangularSlab
                    ? "Clear plan length × plan breadth × slab thickness × count"
                    : "Approved clear length × section breadth × section depth × count";
                break;
            default:
                throw new ArgumentException("Choose a supported element kind.");
        }

        nodes.Add(new("net", "Net geometric volume", "Subtract", "m³", 0, "gross", "deductions"));
        var steps = AssemblyCalculator.Evaluate(new AssemblyGraph(ElementQuantity.CurrentFormulaVersion, nodes, "net"));
        var quantities = steps.ToDictionary(value => value.Id, value => value.Value, StringComparer.Ordinal);
        return new($"{element.Id}:{(element.CustomScopeItemId is null ? activity : "custom-volume")}", element.Id, ElementQuantity.CurrentFormulaVersion,
            quantities["gross"], quantities["deductions"], quantities["net"], "m³", formula, element.MeasurementSource,
            specification, steps);
    }

    private static ElementQuantity CalculateLinearOrPanel(MeasuredElement element, EffectiveFamilySpecification? specification)
    {
        if (element.CadArea is { } cad && element.OpeningArea == 0 && element.FootingThickness is null && element.TopLevelId is null)
        {
            var area = cad.Quantity * element.Count;
            var areaActivity = element.Kind switch
            {
                MeasuredElementKind.GlazingPanel => "glazing-panel-area",
                MeasuredElementKind.StairTreads => "stair-tread-area",
                MeasuredElementKind.StairRisers => "stair-riser-area",
                MeasuredElementKind.FoundationFormwork => "foundation-formwork",
                MeasuredElementKind.AreaWall => "wall-area",
                _ => "acp-panel-area"
            };
            return new($"{element.Id}:{(element.CustomScopeItemId is null ? areaActivity : "custom-area")}", element.Id,
                ElementQuantity.CurrentFormulaVersion, area, 0, area, "m²", "Esti CAD Kit area × count", element.MeasurementSource, specification,
                [new("area", "CAD area", "m²", cad.Quantity), new("count", "Count", "each", element.Count)]);
        }
        if (element.FootingThickness is not null || element.TopLevelId is not null || element.OpeningArea != 0)
            throw new ArgumentException("Measure each clear member or panel independently.");
        var fabricated = element.Kind == MeasuredElementKind.FabricatedMember;
        if (fabricated && element.ApprovedUnitMass is not > 0)
            throw new ArgumentException("Enter a positive approved unit mass in kg/m.");
        var factor = fabricated ? element.ApprovedUnitMass!.Value : element.BreadthOrThickness;
        var unit = fabricated ? "kg" : "m²";
        var total = element.Length * factor * element.Count;
        var activity = element.Kind switch
        {
            MeasuredElementKind.FabricatedMember => "fabricated-member-mass",
            MeasuredElementKind.GlazingPanel => "glazing-panel-area",
            MeasuredElementKind.StairTreads => "stair-tread-area",
            MeasuredElementKind.StairRisers => "stair-riser-area",
            MeasuredElementKind.FoundationFormwork => "foundation-formwork",
            MeasuredElementKind.AreaWall => "wall-area",
            _ => "acp-panel-area"
        };
        var first = element.AreaPlane == AreaPlane.BreadthHeight ? "Breadth" : "Length";
        var second = element.AreaPlane is AreaPlane.LengthHeight or AreaPlane.BreadthHeight ? "Height" : "Breadth";
        return new ElementQuantity($"{element.Id}:{(element.CustomScopeItemId is null ? activity : "custom-area")}", element.Id, ElementQuantity.CurrentFormulaVersion, total, 0,
            total, unit, fabricated ? "Clear length × approved unit mass × count" :
                element.AreaPlane is null ? "Measured face length × breadth × count" : $"{first} × {second.ToLowerInvariant()} × count",
            element.MeasurementSource, specification,
            [new("length", first, "m", element.Length), new("factor", fabricated ? "Approved unit mass" : second,
                fabricated ? "kg/m" : "m", factor), new("count", "Count", "each", element.Count)]);
    }

    private static AssemblyNode Input(string id, string label, string unit, decimal value) => new(id, label, "Input", unit, value);

    private static AssemblyNode Multiply(string id, string label, string unit, string left, string right) =>
        new(id, label, "Multiply", unit, 0, left, right);
}
