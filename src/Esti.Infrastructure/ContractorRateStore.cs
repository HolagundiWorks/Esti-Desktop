using System.Globalization;
using System.Text;
using System.Text.Json;
using Esti.Domain;
using Microsoft.VisualBasic.FileIO;

namespace Esti.Infrastructure;

/// <summary>Office-wide contractor rate lists, kept beside the office directory and keyed by the contractor record id.</summary>
public sealed class ContractorRateStore(string path)
{
    /// <summary>The id of the company's own rate list, which ESTI-Builder prices bids from.</summary>
    public const string OwnRates = "self";
    private static readonly string[] Header = ["Code", "Description", "Unit", "RateINR", "ItemId"];

    private Dictionary<string, ContractorRateVersion[]> Load() => !File.Exists(path) ? []
        : JsonData.Read<Dictionary<string, ContractorRateVersion[]>>(path, "contractor rate");

    /// <summary>Every contractor's versions by record id.</summary>
    public Dictionary<string, ContractorRateVersion[]> All() => Load();

    /// <summary>The contractor's versions, oldest first.</summary>
    public IReadOnlyList<ContractorRateVersion> Versions(string contractorId) =>
        contractorId.Length > 0 && Load().TryGetValue(contractorId, out var versions) ? versions : [];

    /// <summary>Adds the next version. <paramref name="seen"/> is the latest number the user was looking at.</summary>
    public ContractorRateVersion Publish(string contractorId, string note, IReadOnlyList<ContractorRateLine> lines, int seen)
    {
        if (string.IsNullOrWhiteSpace(contractorId)) throw new ArgumentException("Save the contractor before adding rates.");
        var checkedLines = ContractorRateVersion.Validate(lines);
        using var gate = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1,
            FileOptions.DeleteOnClose);
        var all = Load();
        var versions = all.TryGetValue(contractorId, out var existing) ? existing : [];
        var latest = versions.Length == 0 ? 0 : versions[^1].Number;
        if (latest != seen) throw new InvalidOperationException("This rate list changed. Reopen it before publishing.");
        var published = new ContractorRateVersion(latest + 1, note.Trim(), DateTimeOffset.UtcNow, checkedLines);
        all[contractorId] = [.. versions, published];
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(all));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
        return published;
    }

    /// <summary>Writes rows to fill in or edit. A null rate is left blank.</summary>
    public static void ExportCsv(string file, IEnumerable<(string Code, string Description, string Unit, decimal? Rate, string ItemId)> rows)
    {
        using var writer = new StreamWriter(file, false, new UTF8Encoding(true));
        writer.WriteLine(string.Join(",", Header));
        foreach (var row in rows)
            writer.WriteLine(string.Join(",", new[] { row.Code, row.Description, row.Unit,
                row.Rate?.ToString(CultureInfo.InvariantCulture) ?? "", row.ItemId }.Select(Quote)));
    }

    /// <summary>Reads rows with a rate; rows whose rate is blank are not part of the list.</summary>
    public static IReadOnlyList<ContractorRateLine> ReadCsv(string file)
    {
        if (new FileInfo(file).Length > 8 * 1024 * 1024) throw new InvalidDataException("The rate CSV exceeds 8 MiB.");
        using var csv = new TextFieldParser(file);
        csv.SetDelimiters(",");
        if (csv.ReadFields()?.SequenceEqual(Header) != true)
            throw new InvalidDataException("Use the columns Code, Description, Unit, RateINR, ItemId.");
        var lines = new List<ContractorRateLine>();
        while (!csv.EndOfData)
        {
            var number = csv.LineNumber;
            if (csv.ReadFields() is not [var code, var description, var unit, var rate, var id])
                throw new InvalidDataException($"Rate row {number} has the wrong number of columns.");
            if (string.IsNullOrWhiteSpace(rate)) continue;
            if (!decimal.TryParse(rate.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
                throw new InvalidDataException($"Enter a nonnegative decimal rate on row {number}.");
            lines.Add(new(Unquote(code), Unquote(description), Unquote(unit), amount, Unquote(id)));
        }
        return ContractorRateVersion.Validate(lines);
    }

    private static bool Formula(string value) => value.Length > 0 && value[0] is '=' or '+' or '-' or '@';
    private static string Quote(string value) => "\"" + (Formula(value) ? "'" + value : value).Replace("\"", "\"\"") + "\"";
    private static string Unquote(string value) => value.StartsWith('\'') && Formula(value[1..]) ? value[1..] : value;
}
