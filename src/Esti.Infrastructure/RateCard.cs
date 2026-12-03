using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Esti.Domain;
using Microsoft.VisualBasic.FileIO;

namespace Esti.Infrastructure;

public sealed record RateCardRow(string Id, string Category, string File, IReadOnlyDictionary<string, string> Fields)
{
    public string Get(string field) => Fields.GetValueOrDefault(field, "");
    public string Code => Category == "Works" ? Get("item_code") : Get("serial_no");
    public string Description => Get("description");
    public string SourceDocument => Get("source_document") is { Length: > 0 } name ? name : File;
    public string SourceReference => Get("source_page") is { Length: > 0 } page ? $"{SourceDocument} · p. {page}" : SourceDocument;
    public string Chapter { get; internal set; } = "";
    public IReadOnlyList<string> Parents { get; internal set; } = [];
    internal bool HasChildren { get; set; }
    public bool DisplayWorkItem => Get("row_type") == "item" && (!HasChildren || Get("unit").Length > 0 || Get("rate_inr").Length > 0);
}

public sealed record RateCardReview(string Name, string BaseVersion, int ChangedRows,
    Dictionary<string, Dictionary<string, string>> Overrides);

public sealed class RateCard(string source, string versionsFolder)
{
    public const string BundledVersion = "2026-Q1";
    public static string BillingUnit(string sourceUnit) => DefaultResources.NormalizeUnit(sourceUnit.Trim());
    private const string LegacyBundledVersion = "2026-27-Q1";
    public static IReadOnlyDictionary<string, string[]> RateFields { get; } = new Dictionary<string, string[]>
    {
        ["Works"] = ["rate_inr"],
        ["Materials"] = ["market_rate_inr"],
        ["Labour"] = Enumerable.Range(1, 3).SelectMany(zone => new[] { "basic", "da", "total" }.Select(part => $"zone_{zone}_{part}")).ToArray(),
        ["Hire charges"] = ["operating_cost_inr"]
    };
    private static readonly string[] Editable = RateFields.Values.SelectMany(fields => fields).ToArray();
    private static readonly string[] Header = ["row_id", "category", "code", "description", "unit", "source_file", .. Editable];
    private static readonly Regex Quarterly = new(@"\A[0-9]{4}-Q[1-4]\z", RegexOptions.CultureInvariant);
    private static readonly Regex LegacyQuarterly = new(@"\A([0-9]{4})-([0-9]{2})-Q[1-3]\z", RegexOptions.CultureInvariant);
    private static readonly Regex DecimalRate = new(@"^[0-9]+(\.[0-9]+)?$", RegexOptions.CultureInvariant);
    private readonly Lazy<(RateCardRow[] Rows, Dictionary<string, string> Chapters)> catalogue = new(() => ReadSource(source));

    public IReadOnlyDictionary<string, string> Chapters => catalogue.Value.Chapters;

    public static bool IsMainVersion(string name)
    {
        if (Quarterly.IsMatch(name)) return true;
        var match = LegacyQuarterly.Match(name);
        return match.Success && (int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) + 1) % 100
            == int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
    }

    public IReadOnlyList<string> Versions() => (Directory.Exists(versionsFolder)
        ? Directory.EnumerateFiles(versionsFolder, "*.json").Select(file => Path.GetFileNameWithoutExtension(file)!).Where(IsMainVersion)
        : []).Prepend(BundledVersion).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

    public IReadOnlyList<RateCardRow> Rows(string version)
    {
        var overrides = Load(version);
        return catalogue.Value.Rows.Select(row => overrides.TryGetValue(row.Id, out var replacement)
            ? row with { Fields = row.Fields.Concat(replacement).GroupBy(pair => pair.Key).ToDictionary(group => group.Key, group => group.Last().Value) }
            : row).ToArray();
    }

    public bool HasVersion(string version) => version is BundledVersion or LegacyBundledVersion ||
        (IsMainVersion(version) && File.Exists(VersionPath(version)));

    public IReadOnlyList<RateCardRow> Rows(AgreementSchedule agreement, bool allowMissingBase = false)
    {
        if (!agreement.IsFrozen) throw new ArgumentException("Choose a frozen agreement.");
        var works = agreement.Works.ToDictionary(work => work.SourceId);
        var rows = allowMissingBase && !HasVersion(agreement.BaseVersion)
            ? catalogue.Value.Rows.Where(row => works.ContainsKey(row.Id))
            : Rows(agreement.BaseVersion);
        var result = rows.Select(row => row.Category == "Works" && works.TryGetValue(row.Id, out var work)
            ? row with { Fields = new Dictionary<string, string>(row.Fields)
                {
                    ["item_code"] = work.Code, ["description"] = work.Specification, ["unit"] = work.Unit,
                    ["rate_inr"] = work.Rate?.ToString(CultureInfo.InvariantCulture) ?? ""
                }, Parents = work.ParentSpecifications }
            : row);
        return result.Concat(agreement.Works.Where(work => work.SourceId.StartsWith("custom:", StringComparison.Ordinal))
            .Select(work => new RateCardRow(work.SourceId, "Works", work.Source, new Dictionary<string, string>
            {
                ["item_code"] = work.Code, ["description"] = work.Specification, ["unit"] = work.Unit,
                ["rate_inr"] = work.Rate?.ToString(CultureInfo.InvariantCulture) ?? "", ["row_type"] = "item"
            }) { Parents = work.ParentSpecifications })).ToArray();
    }

    public void Export(string version, string path, AgreementSchedule? agreement = null)
    {
        var rows = agreement is null ? Rows(version) : Rows(agreement);
        using var file = new StreamWriter(path, append: false, new UTF8Encoding(true));
        file.WriteLine(Csv(Header));
        foreach (var row in rows)
            file.WriteLine(Csv([row.Id, row.Category, SpreadsheetText(row.Code), SpreadsheetText(row.Description), SpreadsheetText(row.Get("unit")),
                row.File, .. Editable.Select(field => EditableValue(row.Get(field)))]));
    }

    public static WorkDefinition EstimateWork(RateCardRow row, string version)
    {
        if (row.Category != "Works" || !row.DisplayWorkItem || string.IsNullOrWhiteSpace(row.Get("unit")))
            throw new ArgumentException("Select a work item with a unit.");
        if (!IsMainVersion(version)) throw new ArgumentException("Select a main rate version for estimates.");
        var identity = SHA256.HashData(Encoding.UTF8.GetBytes($"{version}:{row.Id}"));
        var unit = row.Get("unit").Trim();
        var rate = row.Get("rate_inr");
        return new WorkDefinition(new Guid(identity.AsSpan(0, 16)).ToString("D"), 1,
            string.Join(Environment.NewLine, row.Parents.Append(row.Description)), DefaultResources.NormalizeUnit(unit),
            "Works", version, $"{row.SourceReference} · {row.Id}",
            "User-supplied source", "")
        {
            Code = row.Code, Currency = "INR", Rate = EditableValue(rate), OriginalRate = rate, OriginalUnit = unit
        };
    }

    public RateCardReview Review(string name, string baseVersion, string path)
    {
        name = name.Trim().ToUpperInvariant();
        CheckNewVersion(name);
        if (new FileInfo(path).Length > 8 * 1024 * 1024) throw new InvalidDataException("The CSV exceeds 8 MiB.");
        var raw = catalogue.Value.Rows.ToDictionary(row => row.Id);
        var baseline = Rows(baseVersion).ToDictionary(row => row.Id);
        using var csv = OpenCsv(path);
        var headers = csv.ReadFields() ?? [];
        if (headers.Length != Header.Length || !headers.ToHashSet().SetEquals(Header))
            throw new InvalidDataException("Use the exported CSV template and retain every column header.");
        var positions = headers.Select((key, index) => (key, index)).ToDictionary(entry => entry.key, entry => entry.index);
        var seen = new HashSet<string>();
        var overrides = new Dictionary<string, Dictionary<string, string>>();
        var changed = 0;
        while (!csv.EndOfData)
        {
            var line = csv.LineNumber;
            var fields = csv.ReadFields()!;
            string Cell(string field) => fields[positions[field]].Trim();
            if (fields.Length != headers.Length || !raw.TryGetValue(Cell("row_id"), out var row)
                || !seen.Add(row.Id) || Cell("category") != row.Category || Cell("source_file") != row.File)
                throw new InvalidDataException($"Line {line} contains an invalid, duplicate, or mismatched row ID.");
            var edits = new Dictionary<string, string>();
            var rowChanged = false;
            foreach (var field in Editable)
            {
                var value = Cell(field);
                var allowed = RateFields[row.Category].Contains(field);
                if (value.Length > 0 && (!allowed || !ValidRate(value)))
                    throw new InvalidDataException($"Line {line}, {field}: enter a nonnegative decimal in a rate column for this category.");
                if (!allowed) continue;
                var prior = baseline[row.Id].Get(field);
                if (value == EditableValue(prior)) value = prior;
                rowChanged |= value != prior;
                if (value != row.Get(field)) edits.Add(field, value);
            }
            if (rowChanged) changed++;
            if (edits.Count > 0) overrides.Add(row.Id, edits);
        }
        if (seen.Count != raw.Count) throw new InvalidDataException($"Keep every exported record. Found {seen.Count} of {raw.Count}.");
        return new RateCardReview(name, baseVersion, changed, overrides);
    }

    public void Create(RateCardReview review)
    {
        CheckNewVersion(review.Name);
        Directory.CreateDirectory(versionsFolder);
        var path = VersionPath(review.Name);
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(review));
            File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private void CheckNewVersion(string name)
    {
        if (!Quarterly.IsMatch(name)) throw new ArgumentException("Use a four-digit year and Q1 through Q4, such as 2026-Q2.");
        if (name == BundledVersion || File.Exists(VersionPath(name))) throw new InvalidOperationException("That rate version already exists.");
    }

    private string VersionPath(string name) => Path.Combine(versionsFolder, name + ".json");

    private Dictionary<string, Dictionary<string, string>> Load(string version)
    {
        if (version is BundledVersion or LegacyBundledVersion) return [];
        if (!IsMainVersion(version)) throw new ArgumentException("Choose a main rate version.");
        return JsonSerializer.Deserialize<RateCardReview>(File.ReadAllText(VersionPath(version)))?.Overrides
            ?? throw new InvalidDataException("Invalid rate version.");
    }

    private static bool ValidRate(string value) => DecimalRate.IsMatch(value) &&
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _);

    private static string EditableValue(string value)
    {
        var normalized = value.Trim().Replace(",", "", StringComparison.Ordinal);
        return ValidRate(normalized) ? normalized : "";
    }

    private static string SpreadsheetText(string value) => value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@' ? "'" + value : value;
    private static string Csv(IEnumerable<string> values) => string.Join(",", values.Select(value => $"\"{value.Replace("\"", "\"\"")}\""));

    private static TextFieldParser OpenCsv(string path)
    {
        var reader = new TextFieldParser(path) { TrimWhiteSpace = false };
        reader.SetDelimiters(",");
        return reader;
    }

    private static (RateCardRow[], Dictionary<string, string>) ReadSource(string folder)
    {
        var sources = new (string File, string Category)[] { ("Materials.csv", "Materials"), ("Works1.csv", "Works"),
            ("Works2.csv", "Works"), ("Wages.csv", "Labour"), ("Machinery.csv", "Hire charges") };
        var rows = new List<RateCardRow>();
        var chapters = new Dictionary<string, string> { ["1"] = "1 · Earthwork", ["2"] = "2 · Concrete work" };
        foreach (var (file, category) in sources)
        {
            using var csv = OpenCsv(Path.Combine(folder, file));
            var headers = csv.ReadFields() ?? throw new InvalidDataException($"{file} has no header.");
            var chapter = "";
            var previous = new Dictionary<string, RateCardRow>();
            var index = 0;
            while (!csv.EndOfData)
            {
                var line = csv.LineNumber;
                var fields = csv.ReadFields()!;
                if (fields.Length != headers.Length) throw new InvalidDataException($"{file}, line {line}: incorrect column count.");
                var row = new RateCardRow($"{file}:{++index}", category, file,
                    headers.Zip(fields).ToDictionary(pair => pair.First, pair => pair.Second));
                if (category == "Works")
                {
                    var parts = row.Code.Trim().Split('.');
                    var heading = Regex.Match(row.Description, @"^([0-9]+)\.0\s");
                    if (row.Get("row_type") == "heading" && heading.Success)
                        chapters[chapter = heading.Groups[1].Value] = row.Description;
                    if (row.Get("row_type") == "item" && int.TryParse(parts[0], out _))
                    {
                        chapter = parts[0];
                        chapters.TryAdd(chapter, $"Chapter {chapter}");
                        var parents = new List<string>();
                        for (var length = 1; length < parts.Length; length++)
                        {
                            if (!previous.TryGetValue(string.Join(".", parts.Take(length)), out var parent)) continue;
                            parent.HasChildren = true;
                            if (parent.Description != row.Description) parents.Add(parent.Description);
                        }
                        row.Parents = parents.Distinct().ToArray();
                        previous[row.Code.Trim()] = row;
                    }
                    row.Chapter = chapter;
                }
                rows.Add(row);
            }
        }
        return ([.. rows], chapters);
    }
}
