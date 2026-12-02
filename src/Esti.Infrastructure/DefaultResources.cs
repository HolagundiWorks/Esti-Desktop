using System.Globalization;
using Esti.Domain;
using Microsoft.VisualBasic.FileIO;

namespace Esti.Infrastructure;

internal static class DefaultResources
{
    public const string Edition = "00-Default";

    public static IEnumerable<WorkDefinition> Read(string folder)
    {
        var used = new HashSet<(string Catalogue, string Code)>();
        foreach (var file in new[] { "Materials.csv", "Works1.csv", "Works2.csv", "Wages.csv", "Machinery.csv" })
        {
            using var csv = new TextFieldParser(Path.Combine(folder, file)) { TrimWhiteSpace = false };
            csv.SetDelimiters(",");
            var headers = csv.ReadFields() ?? throw new InvalidDataException($"{file} has no header.");
            while (!csv.EndOfData)
            {
                var line = csv.LineNumber;
                var fields = csv.ReadFields()!;
                if (fields.Length != headers.Length)
                    throw new InvalidDataException($"{file}, line {line}: incorrect column count.");
                var row = headers.Zip(fields).ToDictionary(pair => pair.First, pair => pair.Second);
                string Get(string key) => row.GetValueOrDefault(key, "").Trim();
                var catalogue = file switch
                {
                    "Materials.csv" => "Materials", "Wages.csv" => "Labour",
                    "Machinery.csv" => "Machinery", _ => "Works"
                };
                var originalCode = Get("item_code");
                if (catalogue != "Works")
                    originalCode = Get("serial_no");
                var description = row["description"];
                if (string.IsNullOrWhiteSpace(description))
                    throw new InvalidDataException($"{file}, line {line}: missing description.");
                var page = Get("source_page");
                var document = Get("source_document");
                var source = (document.Length == 0 ? file : document) + (page.Length == 0 ? "" : $", page {page}")
                    + $" · {file}, line {line}";
                source += catalogue switch
                {
                    "Materials" => $" · {Get("category")} · HSN {Get("hsn_code")} · GST {Get("gst")}",
                    "Works" => $" · {Get("row_type")}",
                    _ => ""
                };
                var unit = Get("unit");
                WorkDefinition Item(string code, string rate, string provenance)
                {
                    var numericRate = rate switch
                    {
                        "" or "Rate Rs." or "Prevailing rates from MRPL to be considered" => "",
                        _ when decimal.TryParse(rate, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands,
                            CultureInfo.InvariantCulture, out var amount) => amount.ToString(CultureInfo.InvariantCulture),
                        _ => null
                    };
                    if (numericRate is null)
                        throw new InvalidDataException($"{file}, line {line}: invalid source rate.");
                    var unique = code;
                    if (!used.Add((catalogue, unique)))
                    {
                        unique = $"{code} [{Path.GetFileNameWithoutExtension(file)}:{line}]";
                        if (!used.Add((catalogue, unique)))
                            throw new InvalidDataException($"{file}, line {line}: duplicate resource identifier.");
                    }
                    var normalized = NormalizeUnit(unit);
                    return new WorkDefinition(Guid.NewGuid().ToString("D"), 1, description, normalized, catalogue,
                        Edition, provenance, "User-supplied source", DateTimeOffset.UtcNow.ToString("O"))
                    { Code = unique, Currency = "INR", Rate = numericRate, OriginalRate = rate, OriginalUnit = unit };
                }
                if (catalogue == "Labour")
                {
                    var employment = Get("employment_class");
                    for (var zone = 1; zone <= 3; zone++)
                        yield return Item($"{employment} {originalCode} Z{zone}", Get($"zone_{zone}_total"),
                            $"{source} · {employment} · Zone {zone} · Basic INR {Get($"zone_{zone}_basic")} · DA INR {Get($"zone_{zone}_da")}");
                }
                else
                {
                    var code = originalCode.Length == 0 ? $"{Path.GetFileNameWithoutExtension(file)}:{line}" : originalCode;
                    yield return Item(code, Get(catalogue switch
                    {
                        "Materials" => "market_rate_inr", "Machinery" => "operating_cost_inr", _ => "rate_inr"
                    }), source);
                }
            }
        }
    }

    internal static string NormalizeUnit(string unit) => unit.ToLowerInvariant() switch
    {
        "m2" => "m²", "m3" => "m³", "hr" => "h", "nos" or "nos." or "unit" => "each",
        "per t km" or "t.km" => "t·km", _ => unit
    };
}
