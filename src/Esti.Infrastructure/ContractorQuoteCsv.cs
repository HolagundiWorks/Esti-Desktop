using System.Globalization;
using System.Text;
using Esti.Domain;
using Microsoft.VisualBasic.FileIO;

namespace Esti.Infrastructure;

public static class ContractorQuoteCsv
{
    private static readonly string[] Header = ["ProjectId", "Contractor", "ItemId", "Code", "Specification", "Unit", "RateINR"];

    public static void Export(string path, string projectId, string contractor, IReadOnlyList<AgreementWork> works)
    {
        using var file = new StreamWriter(path, false, new UTF8Encoding(true));
        file.WriteLine(string.Join(",", Header));
        foreach (var work in works)
            file.WriteLine(string.Join(",", new[] { projectId, contractor, work.SourceId, work.Code,
                string.Join(Environment.NewLine, work.ParentSpecifications.Append(work.Specification)), work.Unit, "" }.Select(Quote)));
    }

    public static IReadOnlyDictionary<string, decimal> Read(string path, string projectId, string contractor, IReadOnlyList<AgreementWork> works)
    {
        if (new FileInfo(path).Length > 8 * 1024 * 1024) throw new InvalidDataException("Quote CSV exceeds 8 MiB.");
        using var csv = new TextFieldParser(path) { TrimWhiteSpace = false };
        csv.SetDelimiters(",");
        if (csv.ReadFields()?.SequenceEqual(Header) != true) throw new InvalidDataException("Use the exported quotation template.");
        var scope = works.ToDictionary(work => work.SourceId);
        var quoted = new Dictionary<string, decimal>();
        var seen = new HashSet<string>();
        while (!csv.EndOfData)
        {
            var line = csv.LineNumber;
            if (csv.ReadFields() is not [var owner, var party, var id, var code, _, var unit, var rate]
                || owner != projectId || party != Safe(contractor) || !scope.TryGetValue(id, out var work)
                || code != Safe(work.Code) || unit != Safe(work.Unit) || !seen.Add(id))
                throw new InvalidDataException($"Quote row {line} does not match this project, contractor or item, or is duplicated.");
            if (string.IsNullOrWhiteSpace(rate)) continue;
            if (!decimal.TryParse(rate.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount < 0)
                throw new InvalidDataException($"Enter a nonnegative decimal rate on quote row {line}.");
            quoted.Add(id, amount);
        }
        if (quoted.Count == 0) throw new InvalidDataException("The CSV contains no quoted rates.");
        return quoted;
    }

    private static string Safe(string value) => value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@' ? "'" + value : value;
    private static string Quote(string value) => "\"" + Safe(value).Replace("\"", "\"\"") + "\"";
}
