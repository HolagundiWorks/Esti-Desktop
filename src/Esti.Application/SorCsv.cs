using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace Esti.Application;

public sealed record SorCatalogue(string Name, string Edition, string Currency, string Source, string Rights);
public sealed record SorMapping(int Code, int Description, int Unit, int Rate);
public sealed record SorRow(int Line, string Code, string Description, string OriginalUnit, string Unit,
    string OriginalRate, string Rate, string Error);
public sealed class SorPreview
{
    internal SorPreview(SorCatalogue catalogue, IReadOnlyList<SorRow> rows) => (Catalogue, Rows) = (catalogue, rows);
    public SorCatalogue Catalogue { get; }
    public IReadOnlyList<SorRow> Rows { get; }
    public bool CanImport => Rows.Count > 0 && Rows.All(r => r.Error.Length == 0);
}

public sealed class SorCsv
{
    private readonly List<(int Line, string[] Fields)> records = [];
    public string[] Headers { get; }

    private SorCsv(TextFieldParser parser, CancellationToken token)
    {
        Headers = parser.ReadFields() ?? throw new InvalidDataException("The CSV is empty.");
        if (Headers.Any(string.IsNullOrWhiteSpace) || Headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != Headers.Length)
            throw new InvalidDataException("Use unique, nonblank column headers.");
        while (!parser.EndOfData)
        {
            token.ThrowIfCancellationRequested();
            var line = checked((int)parser.LineNumber);
            records.Add((line, parser.ReadFields()!));
        }
    }

    public static SorCsv Read(string path, CancellationToken token)
    {
        using var file = File.OpenRead(path);
        if (file.Length > 32 * 1024 * 1024)
            throw new InvalidDataException("Split CSV files larger than 32 MiB before import.");
        using var parser = new TextFieldParser(file, new UTF8Encoding(false, true), true)
        {
            TextFieldType = FieldType.Delimited, TrimWhiteSpace = false, HasFieldsEnclosedInQuotes = true
        };
        parser.SetDelimiters(",");
        try { return new SorCsv(parser, token); }
        catch (MalformedLineException e) { throw new InvalidDataException($"Invalid CSV quoting at line {e.LineNumber}.", e); }
    }

    public SorPreview Preview(SorCatalogue catalogue, SorMapping map, CultureInfo culture,
        IEnumerable<string> existingCodes, CancellationToken token)
    {
        var columns = new[] { map.Code, map.Description, map.Unit, map.Rate };
        if (columns.Any(i => i < 0 || i >= Headers.Length) || columns.Distinct().Count() != 4)
            throw new ArgumentException("Map four different columns.");
        if (new[] { catalogue.Name, catalogue.Edition, catalogue.Source, catalogue.Rights }.Any(string.IsNullOrWhiteSpace)
            || catalogue.Currency.Length != 3 || catalogue.Currency.Any(c => c is < 'A' or > 'Z'))
            throw new ArgumentException("Enter catalogue, edition, source, rights and a three-letter uppercase currency.");
        var seen = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        var rows = new List<SorRow>();
        foreach (var (line, values) in records)
        {
            token.ThrowIfCancellationRequested();
            string Field(int i) => i < values.Length ? values[i] : "";
            var code = Field(map.Code).Trim();
            var description = Field(map.Description);
            var originalUnit = Field(map.Unit);
            var unit = originalUnit.Trim().ToLowerInvariant() switch
            {
                "m" or "metre" or "meter" => "m", "m²" or "m2" or "sqm" => "m²",
                "m³" or "m3" or "cum" => "m³", "kg" => "kg", "t" or "tonne" => "t",
                "no" or "nos" or "each" or "ea" => "each", "ls" => "LS", "h" or "hour" => "h",
                _ => ""
            };
            var rawRate = Field(map.Rate);
            var errors = new List<string>();
            if (values.Length != Headers.Length) errors.Add("Column count differs from header");
            if (code.Length == 0 || string.IsNullOrWhiteSpace(description)) errors.Add("Missing code or description");
            if (!seen.Add(code)) errors.Add("Duplicate code in this catalogue edition");
            if (unit.Length == 0) errors.Add("Unknown unit");
            var rateText = rawRate.Trim();
            if (!decimal.TryParse(rateText, NumberStyles.AllowDecimalPoint, culture, out var price)
                || NormalizeDecimal(rateText.Replace(culture.NumberFormat.NumberDecimalSeparator, ".")) !=
                    NormalizeDecimal(price.ToString(CultureInfo.InvariantCulture)))
                errors.Add("Enter an exact nonnegative rate using the selected decimal format");
            rows.Add(new(line, code, description, originalUnit, unit, rawRate,
                price.ToString(CultureInfo.InvariantCulture), string.Join(". ", errors)));
        }
        return new(catalogue, rows.AsReadOnly());
    }

    private static string NormalizeDecimal(string text)
    {
        var parts = text.Split('.', 2);
        var integer = parts[0].TrimStart('0');
        var fraction = parts.Length == 2 ? parts[1].TrimEnd('0') : "";
        return (integer.Length == 0 ? "0" : integer) + "." + fraction;
    }
}
