namespace Esti.Domain;

public enum BarSurface { Plain, Deformed }

public enum LapCondition { FlexuralTension, DirectTension, Compression }

/// <summary>A reinforcing steel grade: its name, characteristic yield strength (N/mm²) and surface.</summary>
public sealed record SteelGrade(string Name, decimal YieldStrength, BarSurface Surface, string Standard);

/// <summary>
/// Reinforcement detailing rules from IS 456:2000 (development and lap lengths), IS 1786:2008 (bar sizes and mass) and the
/// SP 34 / IS 2502 bending allowances. These are the rules a bar schedule is detailed with; they are proposals until independent
/// acceptance fixtures resolve decision D-13. Every result is in millimetres or kilograms and can be overridden by approved detailing.
/// </summary>
public static class IsReinforcementDetailing
{
    public const string RuleSet = "IS 456:2000 cl 26.2, IS 1786:2008, SP 34 and IS 2502 bending allowances (awaiting an engineer's review)";

    public static readonly IReadOnlyList<decimal> StandardDiameters = [6m, 8m, 10m, 12m, 16m, 20m, 25m, 28m, 32m, 36m, 40m, 45m, 50m];

    public static readonly IReadOnlyList<SteelGrade> SteelGrades =
    [
        new("Fe 250 (plain)", 250m, BarSurface.Plain, "IS 432 (Part 1)"),
        new("Fe 415", 415m, BarSurface.Deformed, "IS 1786:2008"),
        new("Fe 500", 500m, BarSurface.Deformed, "IS 1786:2008"),
        new("Fe 500D", 500m, BarSurface.Deformed, "IS 1786:2008"),
        new("Fe 550", 550m, BarSurface.Deformed, "IS 1786:2008"),
        new("Fe 550D", 550m, BarSurface.Deformed, "IS 1786:2008")
    ];

    /// <summary>Concrete grades with a tabulated design bond stress (M20 and above).</summary>
    public static readonly IReadOnlyList<int> ConcreteGrades = [20, 25, 30, 35, 40, 45, 50, 55, 60];

    /// <summary>Mass of a bar in kg per metre: d² / 162 with d in millimetres.</summary>
    public static decimal UnitMass(decimal diameter) =>
        diameter > 0 ? diameter * diameter / 162m : throw new ArgumentException("Enter a positive bar diameter.");

    /// <summary>Design bond stress (N/mm²) for plain bars in tension, IS 456 cl 26.2.1.1.</summary>
    public static decimal PlainBondStress(int concreteGrade) => concreteGrade switch
    {
        20 => 1.2m, 25 => 1.4m, 30 => 1.5m, 35 => 1.7m, >= 40 and <= 60 => 1.9m,
        _ => throw new ArgumentException("Choose a concrete grade from M20 to M60.")
    };

    /// <summary>Design bond stress with the 60 % increase for deformed bars and 25 % for bars in compression.</summary>
    public static decimal BondStress(int concreteGrade, BarSurface surface, bool compression) =>
        PlainBondStress(concreteGrade) * (surface == BarSurface.Deformed ? 1.6m : 1m) * (compression ? 1.25m : 1m);

    /// <summary>Development length Ld = 0.87 fy φ / (4 τbd), IS 456 cl 26.2.1, in millimetres.</summary>
    public static decimal DevelopmentLength(decimal diameter, SteelGrade grade, int concreteGrade, bool compression = false)
    {
        UnitMass(diameter);
        return 0.87m * grade.YieldStrength * diameter / (4m * BondStress(concreteGrade, grade.Surface, compression));
    }

    /// <summary>
    /// Lap length, IS 456 cl 26.2.5.1: flexural tension is the greater of Ld and 30φ, direct tension the greater of 2Ld and 30φ, and
    /// compression the greater of Ld (compression) and 24φ. Bars over 36 mm are not lapped.
    /// </summary>
    public static decimal LapLength(decimal diameter, SteelGrade grade, int concreteGrade, LapCondition condition)
    {
        if (diameter > 36m) throw new ArgumentException("Bars larger than 36 mm are welded or coupled, not lapped.");
        var tension = DevelopmentLength(diameter, grade, concreteGrade);
        return condition switch
        {
            LapCondition.FlexuralTension => Math.Max(tension, 30m * diameter),
            LapCondition.DirectTension => Math.Max(2m * tension, 30m * diameter),
            LapCondition.Compression => Math.Max(DevelopmentLength(diameter, grade, concreteGrade, compression: true), 24m * diameter),
            _ => throw new ArgumentException("Choose a lap condition.")
        };
    }

    /// <summary>Length deducted where a bar is bent through 45°, 90°, 135° or 180° (1d, 2d, 3d and 4d).</summary>
    public static decimal BendDeduction(decimal diameter, int degrees) => degrees switch
    {
        45 => diameter, 90 => 2m * diameter, 135 => 3m * diameter, 180 => 4m * diameter,
        _ => throw new ArgumentException("A bend is 45, 90, 135 or 180 degrees.")
    };

    /// <summary>Length added by a standard 180° hook (9d).</summary>
    public static decimal StandardHook(decimal diameter) => 9m * diameter;

    /// <summary>The stirrup hook extension: 10d, never less than 75 mm.</summary>
    public static decimal StirrupHookExtension(decimal diameter) => Math.Max(10m * diameter, 75m);

    /// <summary>
    /// Cutting length of a closed rectangular stirrup with two 135° hooks: 2(a + b) + 2 × hook extension − 3 × the 90° bend deduction
    /// − 2 × the 135° bend deduction, where a and b are the outside dimensions (the member size less twice the clear cover).
    /// </summary>
    public static decimal StirrupCuttingLength(decimal memberWidth, decimal memberDepth, decimal clearCover, decimal diameter)
    {
        var a = memberWidth - 2m * clearCover;
        var b = memberDepth - 2m * clearCover;
        if (a <= 0 || b <= 0 || clearCover < 0) throw new ArgumentException("The clear cover must leave a positive stirrup size.");
        return 2m * (a + b) + 2m * StirrupHookExtension(diameter) - 3m * BendDeduction(diameter, 90) - 2m * BendDeduction(diameter, 135);
    }

    /// <summary>Straight length of a bar with a 45° crank of the given height: the extra length is 0.42 × the crank height per crank.</summary>
    public static decimal CrankedCuttingLength(decimal straightLength, decimal crankHeight, int cranks) =>
        straightLength > 0 && crankHeight > 0 && cranks is >= 1 and <= 4
            ? straightLength + cranks * 0.42m * crankHeight
            : throw new ArgumentException("Enter a positive length, crank height and 1 to 4 cranks.");

    /// <summary>Straight bar with a 180° hook at both ends.</summary>
    public static decimal HookedBarCuttingLength(decimal straightLength, decimal diameter) =>
        straightLength > 0 ? straightLength + 2m * StandardHook(diameter) : throw new ArgumentException("Enter a positive bar length.");
}
