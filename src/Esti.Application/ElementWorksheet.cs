using System.Globalization;
using Esti.Domain;
using Microsoft.VisualBasic.FileIO;

namespace Esti.Application;

/// <summary>One worksheet row after checking, with every problem found. An element is present only for a valid row.</summary>
public sealed record WorksheetRow(int Line, string Name, string Kind, string Level, MeasuredElement? Element, IReadOnlyList<string> Errors)
{
    public bool Valid => Errors.Count == 0 && Element is not null;
}

public sealed class WorksheetImport
{
    internal WorksheetImport(IReadOnlyList<WorksheetRow> rows, IReadOnlyList<string> fileErrors) => (Rows, FileErrors) = (rows, fileErrors);
    public IReadOnlyList<WorksheetRow> Rows { get; }
    public IReadOnlyList<string> FileErrors { get; }
    /// <summary>Import is all or nothing: one invalid row blocks the whole file.</summary>
    public bool CanImport => FileErrors.Count == 0 && Rows.Count > 0 && Rows.All(row => row.Valid);
    public IReadOnlyList<MeasuredElement> Elements => Rows.Where(row => row.Valid).Select(row => row.Element!).ToArray();
}

/// <summary>
/// Reads a measurement worksheet exported as CSV into measured elements. Columns are found by header name:
/// Name, Kind, Building, Level, Top level, Length, Breadth, Thickness, Count, Opening area, Source, Specification.
/// Each row is checked with the same quantity calculation the element editor uses against the project's building,
/// levels and specifications, so an imported element is one the editor would also have accepted.
/// </summary>
public static class ElementWorksheet
{
    public const int MaxBytes = 4 * 1024 * 1024;
    public const int MaxElements = 10_000;
    public const string SampleHeader = "Name,Kind,Building,Level,Top level,Length,Breadth,Thickness,Count,Opening area,Source,Specification";

    private static readonly string[] Required = ["name", "kind", "level", "length", "breadth"];

    public static WorksheetImport Read(string csv, ProjectProfile profile, string sourceLabel, Func<string> newId)
    {
        var fileErrors = new List<string>();
        var rows = new List<WorksheetRow>();
        if (csv.Length > MaxBytes) return new(rows, ["The worksheet is larger than 4 MiB."]);
        var existing = (profile.MeasuredElements ?? []).ToList();
        List<string[]> records;
        try
        {
            using var parser = new TextFieldParser(new StringReader(csv)) { Delimiters = [","], HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = true };
            records = [];
            while (!parser.EndOfData) records.Add(parser.ReadFields() ?? []);
        }
        catch (MalformedLineException error)
        {
            return new(rows, [$"Line {error.LineNumber} is not valid CSV."]);
        }
        if (records.Count == 0) return new(rows, ["The worksheet is empty."]);
        var headers = records[0].Select((text, index) => (Key: Normalise(text), index)).Where(pair => pair.Key.Length > 0)
            .GroupBy(pair => pair.Key).ToDictionary(group => group.Key, group => group.First().index);
        foreach (var column in Required.Where(column => !headers.ContainsKey(column)))
            fileErrors.Add($"Add a {column} column.");
        if (fileErrors.Count > 0) return new(rows, fileErrors);
        if (records.Count == 1) return new(rows, ["The worksheet has a header but no rows."]);
        if (existing.Count + records.Count - 1 > MaxElements) return new(rows, [$"A project may have up to {MaxElements:N0} measured elements."]);

        string Cell(string[] record, string key) => headers.TryGetValue(key, out var index) && index < record.Length ? record[index].Trim() : "";
        var seen = new HashSet<string>(existing.Select(Identity), StringComparer.OrdinalIgnoreCase);
        for (var index = 1; index < records.Count; index++)
        {
            var record = records[index];
            if (record.All(string.IsNullOrWhiteSpace)) continue;
            var line = index + 1;
            var errors = new List<string>();
            var name = Cell(record, "name");
            var kindText = Cell(record, "kind");
            var levelText = Cell(record, "level");
            MeasuredElement? element = null;
            try { element = Build(record, line); }
            catch (ArgumentException error) { errors.Add(error.Message); }
            if (element is not null && !seen.Add(Identity(element)))
                errors.Add($"An element named {element.Name} of this kind at this level already exists in the project or earlier in the worksheet.");
            rows.Add(new WorksheetRow(line, name, kindText, levelText, errors.Count == 0 ? element : null, errors));
        }
        return new(rows, fileErrors);

        MeasuredElement Build(string[] record, int line)
        {
            var name = Cell(record, "name");
            if (name.Length == 0) throw new ArgumentException("Enter an element name.");
            var kind = ParseKind(Cell(record, "kind"));
            var setup = profile.BuildingSetup ?? throw new ArgumentException("Set up the building and levels first.");
            var buildingText = Cell(record, "building");
            var building = buildingText.Length == 0
                ? setup.Buildings.Count == 1 ? setup.Buildings[0] : throw new ArgumentException("Name the building.")
                : setup.Buildings.FirstOrDefault(item => Matches(item.Id, item.Name, buildingText)) ?? throw new ArgumentException($"Building {buildingText} is not in the project.");
            BuildingLevel Level(string text, string label) => building.Levels.FirstOrDefault(item => Matches(item.Id, item.Name, text))
                ?? throw new ArgumentException($"{label} {text} is not in building {building.Name}.");
            var baseLevel = Level(Cell(record, "level"), "Level");
            var topText = Cell(record, "toplevel");
            var top = topText.Length == 0 ? null : Level(topText, "Top level");
            var thickness = Cell(record, "thickness");
            var countText = Cell(record, "count");
            var specification = Cell(record, "specification");
            var source = Cell(record, "source");
            var element = new MeasuredElement(newId(), name, kind, building.Id, baseLevel.Id, top?.Id,
                Number(record, "length", true), Number(record, "breadth", true),
                thickness.Length == 0 ? null : Number(record, "thickness", true),
                countText.Length == 0 ? 1 : Count(countText), Number(record, "openingarea", false),
                source.Length == 0 ? $"{sourceLabel} line {line}" : source)
            {
                SpecificationOverride = specification.Length == 0 ? null : new ElementSpecificationSelection(specification)
            };
            if (specification.Length > 0 && profile.Specifications?.Any(item => item.SourceId == specification) != true)
                throw new ArgumentException($"Specification {specification} is not selected in this project.");
            // The quantity calculation is the editor's own acceptance check for levels, dimensions and specifications.
            _ = MeasuredElementQuantities.Calculate(element, setup, profile.ElementSetup, profile.MeasuredElementTypes);
            return element;
        }

        decimal Number(string[] record, string key, bool required)
        {
            var text = Cell(record, key);
            if (text.Length == 0) return required && key != "thickness" ? throw new ArgumentException($"Enter {key}.") : 0;
            if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) || value < 0)
                throw new ArgumentException($"{key} must be a nonnegative decimal using a point, not {text}.");
            return value;
        }
    }

    private static int Count(string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var count) && count > 0 ? count
            : throw new ArgumentException($"Count must be a whole number above zero, not {text}.");

    /// <summary>The CSV for blank worksheet, so a user sees the columns the import reads.</summary>
    public static string Template() => SampleHeader + "\r\n";

    public static MeasuredElementKind ParseKind(string text)
    {
        var key = Normalise(text);
        foreach (var kind in Enum.GetValues<MeasuredElementKind>())
            if (Normalise(kind.ToString()) == key) return kind;
        throw new ArgumentException($"Kind {text} is not one of: {string.Join(", ", Enum.GetNames<MeasuredElementKind>())}.");
    }

    private static string Normalise(string text) => new(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    private static bool Matches(string id, string name, string text) =>
        id.Equals(text, StringComparison.OrdinalIgnoreCase) || name.Equals(text, StringComparison.OrdinalIgnoreCase);
    private static string Identity(MeasuredElement element) => $"{element.Name}|{element.Kind}|{element.BuildingId}|{element.BaseLevelId}";
}
