using System.Text;

namespace Esti.Domain;

/// <summary>One pasted line of the measurement book, in table order: Item, Deduct, Nos, then up to three dimensions.</summary>
public sealed record PastedMeasurement(string Description, bool Deduct, string Count, string[] Dimensions);

/// <summary>The outcome of reading pasted spreadsheet text: either rows or the reason none were accepted.</summary>
public sealed record MeasurementPasteResult(IReadOnlyList<PastedMeasurement> Rows, string? Error);

/// <summary>
/// Reads tab-separated text copied from a spreadsheet into measurement rows. Quoted fields may contain tabs and line
/// breaks. Columns are Item, Deduct, Nos, Length, Breadth, Height; a line may stop early and a blank Nos means 1.
/// </summary>
public static class MeasurementPaste
{
    public const int MaximumCharacters = 256_000;
    public const int MaximumRows = 500;
    private const int Columns = 6;

    public static MeasurementPasteResult Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return Fail("There is nothing to paste.");
        if (text.Length > MaximumCharacters) return Fail($"Paste up to {MaximumCharacters.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} characters at a time.");
        List<List<string>> lines;
        try { lines = Split(text); }
        catch (FormatException error) { return Fail(error.Message); }
        var rows = new List<PastedMeasurement>();
        for (var index = 0; index < lines.Count; index++)
        {
            var cells = lines[index];
            if (cells.All(cell => cell.Trim().Length == 0)) continue;
            if (cells.Count > Columns) return Fail($"Paste line {index + 1}: at most {Columns} columns (Item, Deduct, Nos, Length, Breadth, Height).");
            string Cell(int column) => column < cells.Count ? cells[column].Trim() : "";
            if (!TryDeduct(Cell(1), out var deduct))
                return Fail($"Paste line {index + 1}: Deduct accepts Yes, No, True, False, 1 or 0.");
            rows.Add(new PastedMeasurement(Cell(0), deduct, Cell(2).Length == 0 ? "1" : Cell(2), [Cell(3), Cell(4), Cell(5)]));
            if (rows.Count > MaximumRows) return Fail($"Paste up to {MaximumRows} rows at a time.");
        }
        return rows.Count == 0 ? Fail("There is nothing to paste.") : new MeasurementPasteResult(rows, null);
    }

    /// <summary>Accepts the same Yes/No spellings a spreadsheet produces; an empty cell means not a deduction.</summary>
    public static bool TryDeduct(string text, out bool deduct)
    {
        deduct = false;
        switch (text.Trim().ToLowerInvariant())
        {
            case "" or "no" or "false" or "0": return true;
            case "yes" or "true" or "1": deduct = true; return true;
            default: return false;
        }
    }

    private static MeasurementPasteResult Fail(string message) => new([], message);

    private static List<List<string>> Split(string text)
    {
        var lines = new List<List<string>>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '\r') continue;
                else if (c != '"') cell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
                continue;
            }
            switch (c)
            {
                case '"' when cell.Length == 0: quoted = true; break;
                case '\t': cells.Add(cell.ToString()); cell.Clear(); break;
                case '\r': break;
                case '\n': cells.Add(cell.ToString()); cell.Clear(); lines.Add(cells); cells = []; break;
                default: cell.Append(c); break;
            }
        }
        if (quoted) throw new FormatException($"Paste line {lines.Count + 1}: invalid quoted field.");
        if (cell.Length > 0 || cells.Count > 0) { cells.Add(cell.ToString()); lines.Add(cells); }
        return lines;
    }
}
