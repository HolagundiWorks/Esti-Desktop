using System.Globalization;
using System.Text;

namespace Esti.Domain;

/// <summary>Reads a contractor's tender return: a CSV that begins <c>ItemId,Rate</c>, with decimal-point rates in the issue currency.</summary>
public static class TenderCsv
{
    public const int MaximumBytes = 4 * 1024 * 1024;

    public static IReadOnlyList<TenderRate> Read(Stream stream)
    {
        if (stream.CanSeek && stream.Length > MaximumBytes) throw new InvalidDataException("Tender CSV must be at most 4 MiB.");
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 4096, leaveOpen: true);
        var text = reader.ReadToEnd();
        if (text.Length > MaximumBytes) throw new InvalidDataException("Tender CSV must be at most 4 MiB.");
        return Parse(text);
    }

    public static IReadOnlyList<TenderRate> Parse(string text)
    {
        var lines = Split(text);
        if (lines.Count == 0 || lines[0].Count != 2 || !lines[0][0].Equals("ItemId", StringComparison.OrdinalIgnoreCase) ||
            !lines[0][1].Equals("Rate", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Tender CSV must begin with ItemId,Rate.");
        var rates = new List<TenderRate>();
        for (var index = 1; index < lines.Count; index++)
        {
            var cells = lines[index];
            if (cells.Count == 1 && cells[0].Length == 0) continue;
            if (cells.Count != 2 || cells[0].Length == 0 ||
                !decimal.TryParse(cells[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
                throw new InvalidDataException($"Invalid tender rate on line {index + 1}.");
            rates.Add(new TenderRate(cells[0], value));
        }
        return rates;
    }

    private static List<List<string>> Split(string text)
    {
        var lines = new List<List<string>>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        var wasQuoted = false;
        void EndCell() { cells.Add(wasQuoted ? cell.ToString() : cell.ToString().Trim()); cell.Clear(); wasQuoted = false; }
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (i == 0 && c == '\uFEFF') continue;
            if (quoted)
            {
                if (c != '"') cell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
                continue;
            }
            switch (c)
            {
                case '"' when cell.ToString().Trim().Length == 0: cell.Clear(); quoted = wasQuoted = true; break;
                case ',': EndCell(); break;
                case '\r': break;
                case '\n': EndCell(); lines.Add(cells); cells = []; break;
                default: cell.Append(c); break;
            }
        }
        if (quoted) throw new InvalidDataException($"Tender CSV line {lines.Count + 1} has an unclosed quote.");
        if (cell.Length > 0 || cells.Count > 0) { EndCell(); lines.Add(cells); }
        return lines;
    }
}
