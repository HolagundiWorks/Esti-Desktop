using System.Globalization;
using System.Security.Cryptography;
using Esti.Application;
using Esti.Domain;
using Microsoft.VisualBasic.FileIO;

namespace Esti.Infrastructure;

public static class CadTakeoffCsv
{
    private const int MaxBytes = 4 * 1024 * 1024;
    private static readonly string[] Header = ["drawing_id", "mark", "floor", "work", "type", "unit", "quantity", "source",
        "geometry_sha256", "parent", "inputs", "basis"];

    public static CadTakeoffBatch Read(string path)
    {
        using var file = File.OpenRead(path);
        var payload = new byte[MaxBytes + 1];
        var length = file.ReadAtLeast(payload, payload.Length, false);
        if (length > MaxBytes) throw new InvalidDataException("The CAD takeoff CSV exceeds 4 MiB.");
        var hash = Convert.ToHexString(SHA256.HashData(payload.AsSpan(0, length))).ToLowerInvariant();
        using var csv = new TextFieldParser(new MemoryStream(payload, 0, length, writable: false));
        csv.SetDelimiters(",");
        if (csv.ReadFields()?.SequenceEqual(Header) != true)
            throw new InvalidDataException("Choose a takeoff CSV from the Esti CAD Kit or Esti Takeoff.");
        var rows = new List<CadTakeoffRow>();
        Guid drawing = default;
        while (!csv.EndOfData)
        {
            var line = csv.LineNumber;
            if (csv.ReadFields() is not [var id, var mark, var floor, var work, var type, var unit, var quantity,
                var source, var geometry, var parent, var inputs, var basis] ||
                !Guid.TryParseExact(id, "D", out var current) || current == Guid.Empty || (drawing != Guid.Empty && drawing != current) ||
                !decimal.TryParse(quantity, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
                throw new InvalidDataException($"Invalid CAD takeoff information on row {line}.");
            if (rows.Count >= 5_000) throw new InvalidDataException("Use up to 5,000 CAD takeoff rows per import.");
            drawing = current;
            rows.Add(new(mark, floor, work, type, unit, value, source, geometry, parent, inputs, basis));
        }
        var batch = new CadTakeoffBatch(drawing, hash, rows.ToArray());
        Validate(batch);
        return batch;
    }

    internal static DraftItem[] CreateItems(CadTakeoffBatch batch)
    {
        Validate(batch);
        return batch.Rows.Select(row =>
        {
            var template = Template(row.Unit);
            var quantity = row.Quantity.ToString(CultureInfo.InvariantCulture);
            var description = $"{row.Work} · {row.Mark} · {row.Type}";
            var notes = $"{batch.DrawingId:D} · CSV SHA-256 {batch.ContentHash} · Source {row.Source} · " +
                $"Geometry SHA-256 {row.GeometryHash} · Parent {row.Parent} · {row.Inputs} · {row.Basis}";
            var measurement = new MeasurementRow(Guid.NewGuid().ToString("N"), row.Mark, false,
                template == "count" ? quantity : "1", template == "count" ? "" : quantity, "", "", "", notes);
            return new DraftItem(Guid.NewGuid().ToString("N"), "CAD takeoff", row.Floor, description, template, null, null, [measurement]);
        }).ToArray();
    }

    private static void Validate(CadTakeoffBatch batch)
    {
        if (batch.DrawingId == Guid.Empty || !Hash(batch.ContentHash) || batch.Rows is not { Count: > 0 and <= 5_000 })
            throw new InvalidDataException("The CAD takeoff must contain one drawing identity and at least one valid row.");
        var marks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in batch.Rows)
        {
            if (row is null || string.IsNullOrWhiteSpace(row.Mark) || !marks.Add(row.Mark.Trim()) ||
                string.IsNullOrWhiteSpace(row.Work) || string.IsNullOrWhiteSpace(row.Source) || !Hash(row.GeometryHash) ||
                string.IsNullOrWhiteSpace(row.Basis) || row.Quantity <= 0)
                throw new InvalidDataException("Each CAD row requires a unique mark, positive quantity, source, geometry hash and basis.");
            if (Template(row.Unit) == "count" && row.Quantity != decimal.Truncate(row.Quantity))
                throw new InvalidDataException($"CAD takeoff mark {row.Mark} requires a whole count.");
        }
    }

    private static bool Hash(string value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);

    private static string Template(string unit) => unit switch
    {
        "m3" => "volume", "m2" => "area", "m" => "length", "kg" => "weight", "nr" => "count",
        _ => throw new InvalidDataException($"Unsupported CAD takeoff unit '{unit}'.")
    };
}
