using System.Globalization;
using System.Text.RegularExpressions;

namespace Esti.Domain;

public sealed record MeasurementResult(decimal? Quantity, string? Diagnostic);
public sealed record MeasurementSheetResult(IReadOnlyDictionary<string, MeasurementResult> Rows, decimal? Net, string? Diagnostic);

public static class MeasurementCalculator
{
    private readonly record struct Dimension(int Length, int Mass, int Time, int Count, int Lump)
    {
        public static Dimension operator +(Dimension a, Dimension b) =>
            new(a.Length+b.Length, a.Mass+b.Mass, a.Time+b.Time, a.Count+b.Count, a.Lump+b.Lump);
        public static Dimension operator -(Dimension a, Dimension b) =>
            a + new Dimension(-b.Length,-b.Mass,-b.Time,-b.Count,-b.Lump);
    }

    private readonly record struct Quantity(decimal Value, Dimension Dimension);

    private static readonly Dictionary<string, Quantity> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        ["m"] = new(1,new(1,0,0,0,0)), ["mm"] = new(.001m,new(1,0,0,0,0)),
        ["cm"] = new(.01m,new(1,0,0,0,0)), ["ft"] = new(.3048m,new(1,0,0,0,0)),
        ["in"] = new(.0254m,new(1,0,0,0,0)), ["m²"] = new(1,new(2,0,0,0,0)),
        ["ft²"] = new(.09290304m,new(2,0,0,0,0)), ["m³"] = new(1,new(3,0,0,0,0)),
        ["ft³"] = new(.028316846592m,new(3,0,0,0,0)), ["kg"] = new(1,new(0,1,0,0,0)),
        ["t"] = new(1000,new(0,1,0,0,0)), ["100 kg"] = new(100,new(0,1,0,0,0)), ["50kg"] = new(50,new(0,1,0,0,0)),
        ["kg/m"] = new(1,new(-1,1,0,0,0)), ["l"] = new(.001m,new(3,0,0,0,0)), ["kl"] = new(1,new(3,0,0,0,0)),
        ["s"] = new(1,new(0,0,1,0,0)), ["h"] = new(3600,new(0,0,1,0,0)),
        ["each"] = new(1,new(0,0,0,1,0)), ["pair"] = new(2,new(0,0,0,1,0)), ["LS"] = new(1,new(0,0,0,0,1))
    };
    private static readonly Regex Input = new(@"^([0-9]+(?:\.[0-9]+)?)\s*([^\s]*)$", RegexOptions.CultureInvariant);
    private static string Canonical(string unit) => unit.Trim().ToLowerInvariant() switch
    {
        "m2" or "sqm" or "sq m" => "m²", "m3" or "cum" or "cu m" => "m³",
        "ft2" or "sqft" or "sq ft" or "sq. ft." => "ft²", "ft3" or "cuft" or "cu ft" => "ft³",
        "no" or "nos" or "nos." or "unit" or "ea" => "each",
        "hr" or "hrs" or "hour" or "hours" => "h", _ => unit.Trim()
    };
    public static bool Compatible(string unit, MeasurementTemplate template) =>
        Units.TryGetValue(Canonical(unit), out var actual) && actual.Dimension == Units[template.Unit].Dimension;

    public static decimal ConvertQuantity(decimal value, string from, string to)
    {
        if (from.Length > 0 && string.Equals(from, to, StringComparison.OrdinalIgnoreCase)) return value;
        if (!Units.TryGetValue(Canonical(from), out var input) || !Units.TryGetValue(Canonical(to), out var output)
            || input.Dimension != output.Dimension)
            throw new ArgumentException($"Cannot convert {from} to {to}.");
        return value * input.Value / output.Value;
    }

    public static MeasurementSheetResult Calculate(DraftItem item)
    {
        if (item.TemplateVersion != MeasurementTemplate.Version)
            throw new InvalidDataException("This measurement template version is unsupported.");
        var template = MeasurementTemplate.Find(item.Template);
        var expected = Units[template.Unit].Dimension;
        var rows = item.Rows.ToDictionary(row => row.Id, StringComparer.Ordinal);
        var signed = new Dictionary<string, MeasurementResult>(StringComparer.Ordinal);
        var active = new HashSet<string>(StringComparer.Ordinal);
        AssemblyValue? generated = null;

        Quantity Evaluate(string id)
        {
            if (!rows.TryGetValue(id, out var row)) throw new FormatException($"Missing row reference ${id}.");
            if (signed.TryGetValue(id, out var cached))
                return cached.Quantity is decimal value ? new(value, expected) : throw new FormatException(cached.Diagnostic);
            if (active.Contains(id)) throw new FormatException("Circular row reference.");
            if (active.Count >= 64) throw new FormatException("Row dependency depth exceeds 64.");
            active.Add(id);
            try
            {
                var count = Parse(row.Count, "");
                if (count.Value <= 0 || template.Key == "lump" && count.Value != 1)
                    throw new FormatException("Enter a positive count, or exactly 1 for lump sum.");
                var inputs = new[] { row.A, row.B, row.C };
                Quantity Field(int index) => index < template.Fields.Length
                    ? Parse(inputs[index], template.Fields[index].Unit)
                    : throw new FormatException("This template does not contain that input.");
                Quantity result;
                if (row.AssemblyOutput)
                {
                    if (item.Assembly is not { } graph || row.Deduct || count.Value != 1)
                        throw new FormatException("The generated row requires its assembly and a positive output.");
                    generated ??= AssemblyCalculator.Evaluate(graph).Single(value => value.Id == graph.Output);
                    if (generated.Unit != template.Unit)
                        throw new FormatException("Assembly output unit does not match the template.");
                    result = new(generated.Value, expected);
                }
                else if (row.MappedFrom is not null)
                {
                    if (row.MappedQuantity is not decimal mapped)
                        throw new FormatException("The quantity mapper has no value for this row.");
                    result = new(mapped * count.Value, expected);
                }
                else if (row.Evidence is { } evidence)
                {
                    if (evidence.Unit != template.Unit)
                        throw new FormatException("Drawing quantity does not match the template unit.");
                    if (count.Value != 1 && row.LinkedFrom is null && evidence.Xref is null || !string.IsNullOrWhiteSpace(row.Formula))
                        throw new FormatException("Use the drawing viewer to replace this linked quantity.");
                    result = new(evidence.Quantity() * count.Value, expected);
                }
                else if (string.IsNullOrWhiteSpace(row.Formula))
                {
                    result = count;
                    for (var i = 0; i < template.Fields.Length; i++)
                    {
                        var field = Field(i);
                        result = new(result.Value * field.Value, result.Dimension + field.Dimension);
                    }
                    if (template.Fields.Length == 0) result = new(count.Value, expected);
                }
                else
                {
                    result = new Parser(row.Formula.Trim().TrimStart('='), token => token switch
                    {
                        "N" => count, "A" => Field(0), "B" => Field(1), "C" => Field(2),
                        _ when token.StartsWith('$') => Evaluate(token[1..]),
                        _ => throw new FormatException($"Unknown input {token}.")
                    }).Read();
                    if (result.Dimension == default && template.Fields.Length == 0)
                        result = new(result.Value, expected);
                }
                if (result.Dimension != expected) throw new FormatException($"Formula must yield {template.Unit}.");
                if (result.Value < 0) throw new FormatException("Use the deduction flag for negative contributions.");
                if (template.Key == "lump" && result.Value != 1)
                    throw new FormatException("A lump-sum row must yield exactly 1 LS.");
                var contribution = row.Deduct ? -result.Value : result.Value;
                signed[id] = new(contribution, null);
                return new(contribution, expected);
            }
            catch (Exception error) when (error is FormatException or OverflowException or DivideByZeroException or ArgumentException)
            {
                var message = error is OverflowException ? "Quantity exceeds decimal range."
                    : error is DivideByZeroException ? "Division by zero." : error.Message;
                signed[id] = new(null, message);
                throw new FormatException(message);
            }
            finally { active.Remove(id); }
        }

        foreach (var row in item.Rows)
        {
            try { Evaluate(row.Id); }
            catch (FormatException) { }
        }
        if (item.Rows.Count == 0) return new(signed, null, "Add a measurement row.");
        if (signed.Values.Any(result => result.Quantity is null)) return new(signed, null, "Resolve the invalid or incomplete rows.");
        try
        {
            var net = signed.Values.Sum(result => result.Quantity!.Value);
            return new(signed, net, net < 0 ? "Net quantity is negative. Review deductions." : null);
        }
        catch (OverflowException) { return new(signed, null, "Net quantity exceeds decimal range."); }
    }

    private static Quantity Parse(string text, string defaultUnit)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new FormatException("Required input is blank.");
        if (text.Length > 128) throw new FormatException("Input exceeds 128 characters.");
        var match = Input.Match(text.Trim());
        if (!match.Success || !decimal.TryParse(match.Groups[1].Value, NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value)
            || Normalize(match.Groups[1].Value) != Normalize(value.ToString(CultureInfo.InvariantCulture)))
            throw new FormatException("Enter a nonnegative decimal with an optional unit, using a decimal point.");
        if (match.Groups[2].Length == 0 && defaultUnit.Length == 0) return new(value, default);
        var actual = Canonical(match.Groups[2].Length == 0 ? defaultUnit : match.Groups[2].Value);
        if (!Units.TryGetValue(actual, out var unit) || !Units.TryGetValue(defaultUnit, out var expected)
            || unit.Dimension != expected.Dimension)
            throw new FormatException(defaultUnit.Length == 0 ? "Count must be unitless." : $"Expected a unit compatible with {defaultUnit}.");
        return new(value * unit.Value, unit.Dimension);
    }

    private static string Normalize(string value)
    {
        var parts = value.Split('.', 2);
        return parts[0].TrimStart('0') + "." + (parts.Length == 2 ? parts[1].TrimEnd('0') : "");
    }

    private sealed class Parser(string text, Func<string,Quantity> resolve)
    {
        private int position;
        public Quantity Read()
        {
            if (text.Length is 0 or > 512) throw new FormatException("Enter a formula of up to 512 characters.");
            var value = Sum(0);
            Skip();
            if (position != text.Length) throw new FormatException("Unexpected formula text.");
            return value;
        }

        private Quantity Sum(int depth)
        {
            var value = Product(depth);
            while (true)
            {
                if (Take('+')) value = Add(value, Product(depth), false);
                else if (Take('-')) value = Add(value, Product(depth), true);
                else return value;
            }
        }

        private static Quantity Add(Quantity left, Quantity right, bool subtract)
        {
            if (left.Dimension != right.Dimension) throw new FormatException("Addition and subtraction require matching dimensions.");
            return new(subtract ? left.Value-right.Value : left.Value+right.Value, left.Dimension);
        }

        private Quantity Product(int depth)
        {
            var left = Atom(depth);
            while (true)
            {
                if (Take('*'))
                {
                    var right = Atom(depth);
                    left = new(left.Value*right.Value, left.Dimension+right.Dimension);
                }
                else if (Take('/'))
                {
                    var right = Atom(depth);
                    left = new(left.Value/right.Value, left.Dimension-right.Dimension);
                }
                else return left;
            }
        }

        private Quantity Atom(int depth)
        {
            if (depth >= 32) throw new FormatException("Formula nesting exceeds 32.");
            if (Take('+')) return Atom(depth+1);
            if (Take('-'))
            {
                var value = Atom(depth+1);
                return value with { Value = -value.Value };
            }
            if (Take('('))
            {
                var value = Sum(depth+1);
                if (!Take(')')) throw new FormatException("Missing closing parenthesis.");
                return value;
            }
            Skip();
            var start = position;
            if (position < text.Length && (char.IsAsciiLetter(text[position]) || text[position] == '$'))
            {
                position++;
                while (position < text.Length && char.IsAsciiLetterOrDigit(text[position])) position++;
                var name = text[start..position];
                return Take('(') ? Function(name, depth+1) : resolve(name);
            }
            while (position < text.Length && (char.IsAsciiDigit(text[position]) || text[position] == '.')) position++;
            return Parse(text[start..position], "");
        }

        private Quantity Function(string name, int depth)
        {
            var first = Sum(depth);
            if (name == "ABS" && Take(')'))
                return first with { Value = Math.Abs(first.Value) };
            if (!Take(',')) throw new FormatException($"Invalid arguments for {name}.");
            var second = Sum(depth);
            if (!Take(')')) throw new FormatException("Missing closing parenthesis.");
            if (name == "ROUND" && second.Dimension == default && second.Value is >= 0 and <= 28
                && decimal.Truncate(second.Value) == second.Value)
                return first with { Value = decimal.Round(first.Value, (int)second.Value, MidpointRounding.ToEven) };
            if (first.Dimension == second.Dimension)
            {
                if (name == "MIN") return first.Value <= second.Value ? first : second;
                if (name == "MAX") return first.Value >= second.Value ? first : second;
            }
            throw new FormatException($"Invalid arguments for {name}.");
        }

        private bool Take(char marker)
        {
            Skip();
            if (position == text.Length || text[position] != marker) return false;
            position++;
            return true;
        }
        private void Skip()
        {
            while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
        }
    }
}
