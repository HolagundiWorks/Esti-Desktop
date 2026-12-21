namespace Esti.Domain;

/// <summary>One stretch of a member and the approved centre-to-centre spacing of a bar along it.</summary>
public sealed record SpacingZone(decimal LengthMetres, decimal SpacingMetres);

public sealed record ReinforcementBar(string Id, string Mark, string Grade, decimal DiameterMillimetres,
    string ShapeReference, decimal CuttingLengthMetres, int CountPerMember, decimal UnitMassKgPerMetre)
{
    public IReadOnlyList<decimal>? ApprovedSegmentsMetres { get; init; }
    public decimal? ApprovedLengthAdjustmentMetres { get; init; }
    /// <summary>Approved spacing zones along one member. When present, they must give <see cref="CountPerMember"/>.</summary>
    public IReadOnlyList<SpacingZone>? ApprovedSpacingZones { get; init; }

    /// <summary>
    /// Bars along zones that each run at their own spacing: every zone takes its length divided by its spacing, rounded up, and one
    /// closing bar is added for the member. This counting rule is a proposal until the decision register resolves it.
    /// </summary>
    public static int SpacingCount(IReadOnlyList<SpacingZone> zones)
    {
        if (zones.Count is < 1 or > 16 || zones.Any(zone => zone.LengthMetres <= 0 || zone.SpacingMetres <= 0))
            throw new ArgumentException("Enter between 1 and 16 spacing zones with positive lengths and spacings.");
        var count = zones.Sum(zone => decimal.Ceiling(zone.LengthMetres / zone.SpacingMetres)) + 1;
        return count > 100_000 ? throw new ArgumentException("The spacing zones give too many bars for one member.") : (int)count;
    }

    public static decimal SegmentCuttingLength(IReadOnlyList<decimal> segments, decimal adjustment)
    {
        if (segments.Count is < 1 or > 64 || segments.Any(segment => segment <= 0))
            throw new ArgumentException("Enter between 1 and 64 positive approved segments.");
        var length = segments.Sum() + adjustment;
        if (length <= 0) throw new ArgumentException("The adjusted cutting length must be positive.");
        return length;
    }
}

public sealed record PreliminarySteelAllowance(decimal KilogramsPerCubicMetre, string Source)
{
    public void Validate(MeasuredElement element)
    {
        if (!ReinforcementTakeoff.Supports(element.Kind) || KilogramsPerCubicMetre <= 0 ||
            string.IsNullOrWhiteSpace(Source) || element.Reinforcement is not null)
            throw new ArgumentException("Enter a sourced positive allowance for a structural member without an approved bar schedule.");
    }
}

public sealed record ReinforcementSet(string ApprovedReference, IReadOnlyList<ReinforcementBar> Bars)
{
    public ReinforcementSet Validated()
    {
        if (string.IsNullOrWhiteSpace(ApprovedReference) || Bars is not { Count: > 0 and <= 1_000 })
            throw new ArgumentException("Enter an approved drawing or BBS revision and between 1 and 1,000 bar marks.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var marks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var bar in Bars)
        {
            if (bar is null || string.IsNullOrWhiteSpace(bar.Id) || !ids.Add(bar.Id) ||
                string.IsNullOrWhiteSpace(bar.Mark) || !marks.Add(bar.Mark.Trim()))
                throw new ArgumentException("Each bar needs a unique mark.");
            if (string.IsNullOrWhiteSpace(bar.Grade) || string.IsNullOrWhiteSpace(bar.ShapeReference) ||
                bar.DiameterMillimetres <= 0 || bar.CuttingLengthMetres <= 0 || bar.CountPerMember <= 0 || bar.UnitMassKgPerMetre <= 0)
                throw new ArgumentException($"Enter the approved grade, shape, diameter, cutting length, count and unit mass for {bar.Mark}.");
            if (bar.ApprovedSegmentsMetres is { } segments)
            {
                if (bar.ApprovedLengthAdjustmentMetres is not { } adjustment ||
                    ReinforcementBar.SegmentCuttingLength(segments, adjustment) != bar.CuttingLengthMetres)
                    throw new ArgumentException($"The approved segments and adjustment must reconcile to the cutting length for {bar.Mark}.");
            }
            if (bar.ApprovedSpacingZones is { } zones && ReinforcementBar.SpacingCount(zones) != bar.CountPerMember)
                throw new ArgumentException($"The approved spacing zones must give the bars per member for {bar.Mark}.");
            if (bar.ApprovedSegmentsMetres is null && bar.ApprovedLengthAdjustmentMetres is not null)
                throw new ArgumentException($"Enter approved segments before applying an adjustment to {bar.Mark}.");
        }
        return this;
    }
}

public sealed record ReinforcementQuantity(string ActivityId, ReinforcementBar Bar, long TotalCount,
    decimal TotalLengthMetres, decimal TotalMassKg, string ApprovedReference);

public static class ReinforcementTakeoff
{
    public static bool Supports(MeasuredElementKind kind) =>
        kind is MeasuredElementKind.RectangularFooting or MeasuredElementKind.RectangularColumn or MeasuredElementKind.RectangularBeam
            or MeasuredElementKind.StairWaist or MeasuredElementKind.StairLanding;

    public static IReadOnlyList<ReinforcementQuantity> Calculate(MeasuredElement element)
    {
        if (element.Reinforcement is not { } set) return [];
        if (!Supports(element.Kind) || element.Count <= 0)
            throw new ArgumentException("Reinforcement requires a supported structural member and a positive member count.");
        return set.Validated().Bars.Select(bar =>
        {
            var count = (long)bar.CountPerMember * element.Count;
            var length = count * bar.CuttingLengthMetres;
            return new ReinforcementQuantity($"{element.Id}:reinforcement:{bar.Id}", bar,
                count, length, length * bar.UnitMassKgPerMetre, set.ApprovedReference);
        }).ToArray();
    }
}
