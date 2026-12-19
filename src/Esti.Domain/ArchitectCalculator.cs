using System.Globalization;
using System.Text.RegularExpressions;

namespace Esti.Domain;

public enum MeasureKind { Length, Area, Volume }

/// <summary>A measured result in metric units, with the imperial equivalents derived on demand.</summary>
public sealed record ArchitectMeasure(decimal Metres, decimal SquareMetres, decimal CubicMetres, MeasureKind Kind, bool Imperial)
{
    public decimal Feet() => Metres / ArchitectCalculator.MetresPerFoot;
    public decimal SquareFeet() => SquareMetres / ArchitectCalculator.SquareMetresPerSquareFoot;
    public decimal CubicFeet() => CubicMetres / ArchitectCalculator.CubicMetresPerCubicFoot;

    /// <summary>The headline value: in feet units when the input used feet or inches, otherwise metric.</summary>
    public decimal Value() => Kind switch
    {
        MeasureKind.Area => Imperial ? SquareFeet() : SquareMetres,
        MeasureKind.Volume => Imperial ? CubicFeet() : CubicMetres,
        _ => Imperial ? Feet() : Metres
    };

    public string Unit() => Kind switch
    {
        MeasureKind.Area => Imperial ? "ft²" : "m²",
        MeasureKind.Volume => Imperial ? "ft³" : "m³",
        _ => Imperial ? "ft" : "m"
    };
}

/// <summary>
/// The ARCHICAL architect calculator. Top-level × separates dimensions: one factor is a running length,
/// two an area and three or more a volume. Factors may be expressions, and feet and inches such as
/// <c>10'6"</c> are converted to metres. Arithmetic is decimal, so results are exact.
/// </summary>
public static partial class ArchitectCalculator
{
    public const decimal MetresPerFoot = 0.3048m;
    public const decimal MetresPerInch = 0.0254m;
    public const decimal SquareMetresPerSquareFoot = 0.09290304m;
    public const decimal CubicMetresPerCubicFoot = 0.028316846592m;

    public static ArchitectMeasure Measure(string expression)
    {
        var text = Normalize(expression);
        var imperial = text.Contains('\'') || text.Contains('"');
        var metres = SplitFactors(text).Select(ToMetres).ToArray();
        return metres.Length switch
        {
            >= 3 => new(metres[0], metres[0] * metres[1], metres.Aggregate((left, right) => left * right), MeasureKind.Volume, imperial),
            2 => new(metres[0], metres[0] * metres[1], 0, MeasureKind.Area, imperial),
            _ => new(metres.FirstOrDefault(), 0, 0, MeasureKind.Length, imperial)
        };
    }

    /// <summary>Formats like the Android app: two decimals with thousands separators.</summary>
    public static string Number(decimal value) => value.ToString("#,##0.00", CultureInfo.InvariantCulture);

    /// <summary>Formats decimal feet as feet and inches, rounded to the nearest sixteenth of an inch.</summary>
    public static string FeetAndInches(decimal decimalFeet)
    {
        var magnitude = Math.Abs(decimalFeet);
        var feet = decimal.Truncate(magnitude);
        const int stepsPerInch = 16;
        const int stepsPerFoot = 12 * stepsPerInch;
        var steps = (int)decimal.Round((magnitude - feet) * stepsPerFoot, MidpointRounding.AwayFromZero);
        if (steps == stepsPerFoot)
        {
            feet++;
            steps = 0;
        }

        var wholeInches = steps / stepsPerInch;
        var numerator = steps % stepsPerInch;
        var inches = wholeInches.ToString(CultureInfo.InvariantCulture);
        if (numerator != 0)
        {
            var denominator = stepsPerInch;
            while (numerator % 2 == 0)
            {
                numerator /= 2;
                denominator /= 2;
            }
            var fraction = FormattableString.Invariant($"{numerator}/{denominator}");
            inches = wholeInches == 0 ? fraction : $"{inches} {fraction}";
        }

        var sign = decimalFeet < 0 && (feet != 0 || steps != 0) ? "-" : "";
        return FormattableString.Invariant($"{sign}{feet:#,##0}' {inches}\"");
    }

    /// <summary>Shows an expression with × − ÷ and spacing, as typed dimensions read on site.</summary>
    public static string Pretty(string expression)
    {
        var text = Normalize(expression);
        text = Regex.Replace(text, @"[xX*]", " × ");
        text = text.Replace("/", " ÷ ").Replace("+", " + ");
        text = Regex.Replace(text, @"(?<=[\d)'""])-", " − ");
        return Regex.Replace(text.Replace("'", "′").Replace("\"", "″"), @"\s+", " ").Trim();
    }

    /// <summary>"3 m × 4 m × 5 m  →  60.00 m³", or the imperial expression with its result.</summary>
    public static string Summary(string expression, ArchitectMeasure result) =>
        $"{FormatExpression(expression, result.Imperial)}  →  {Number(result.Value())} {result.Unit()}";

    /// <summary>Shows the expression with the units used to enter it.</summary>
    public static string FormatExpression(string expression, bool imperial)
    {
        if (imperial) return Pretty(expression);
        var factors = SplitFactors(Normalize(expression));
        return factors.Count > 1 ? string.Join(" × ", factors.Select(factor => $"{Pretty(factor)} m"))
            : $"{Pretty(expression)} m";
    }

    private static string Normalize(string expression) => expression
        .Replace('×', 'x').Replace('÷', '/').Replace('−', '-').Replace('′', '\'').Replace('″', '"')
        .Replace('’', '\'').Replace('”', '"').Trim();

    /// <summary>Splits on × outside brackets. Empty input is a single zero factor.</summary>
    private static List<string> SplitFactors(string expression)
    {
        var factors = new List<string>();
        var current = new System.Text.StringBuilder();
        var depth = 0;
        foreach (var character in expression)
        {
            if (character == '(') depth++;
            if (character == ')') depth--;
            if (depth == 0 && character is 'x' or 'X' or '*')
            {
                if (current.ToString().Trim() is { Length: > 0 } factor) factors.Add(factor);
                current.Clear();
            }
            else current.Append(character);
        }
        if (current.ToString().Trim() is { Length: > 0 } last) factors.Add(last);
        return factors.Count > 0 ? factors : [expression.Trim() is { Length: > 0 } whole ? whole : "0"];
    }

    private static decimal ToMetres(string factor)
    {
        var text = Regex.Replace(factor, "[xX]", "*");
        text = FeetAndInches().Replace(text, match =>
        {
            var feet = decimal.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            var inches = match.Groups[2].Success ? decimal.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
            return (feet * MetresPerFoot + inches * MetresPerInch).ToString(CultureInfo.InvariantCulture);
        });
        text = InchesOnly().Replace(text, match =>
            (decimal.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * MetresPerInch).ToString(CultureInfo.InvariantCulture));
        return Arithmetic.Evaluate(text.Trim().Length == 0 ? "0" : text);
    }

    [GeneratedRegex(@"(\d+(?:\.\d+)?)'\s*(?:-?\s*(\d+(?:\.\d+)?)""?)?")]
    private static partial Regex FeetAndInches();

    [GeneratedRegex(@"(\d+(?:\.\d+)?)""")]
    private static partial Regex InchesOnly();
}
