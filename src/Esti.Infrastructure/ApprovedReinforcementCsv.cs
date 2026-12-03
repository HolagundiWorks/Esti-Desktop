using System.Globalization;
using Esti.Domain;
using Microsoft.VisualBasic.FileIO;

namespace Esti.Infrastructure;

public static class ApprovedReinforcementCsv
{
    private static readonly string[] Header = ["mark", "grade", "diameter_mm", "shape", "cutting_length_m", "bars_per_member", "unit_mass_kg_m"];

    public static ReinforcementSet Read(string path, string approvedReference, ReinforcementSet? previous)
    {
        using var file = File.OpenRead(path);
        var bytes = new byte[1024 * 1024 + 1];
        var length = file.ReadAtLeast(bytes, bytes.Length, false);
        if (length == bytes.Length) throw new InvalidDataException("The reinforcement CSV exceeds 1 MiB.");
        using var csv = new TextFieldParser(new MemoryStream(bytes, 0, length, writable: false));
        csv.SetDelimiters(",");
        if (csv.ReadFields()?.SequenceEqual(Header) != true)
            throw new InvalidDataException("Use these CSV columns: " + string.Join(", ", Header));
        var existingIds = (previous?.Bars ?? []).ToDictionary(bar => bar.Mark, bar => bar.Id, StringComparer.OrdinalIgnoreCase);
        var bars = new List<ReinforcementBar>();
        while (!csv.EndOfData)
        {
            var line = csv.LineNumber;
            if (bars.Count >= 1_000) throw new InvalidDataException("The reinforcement CSV may contain up to 1,000 bar marks.");
            if (csv.ReadFields() is not [var mark, var grade, var diameter, var shape, var cuttingLength, var count, var mass] ||
                !TryNumber(diameter, out var size) || !TryNumber(cuttingLength, out var cut) ||
                !int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || !TryNumber(mass, out var unitMass))
                throw new InvalidDataException($"Invalid approved reinforcement data on row {line}.");
            var id = existingIds.GetValueOrDefault(mark.Trim()) ?? Guid.NewGuid().ToString("N");
            bars.Add(new(id, mark.Trim(), grade.Trim(), size, shape.Trim(), cut, number, unitMass));
        }
        return new ReinforcementSet(approvedReference.Trim(), bars.ToArray()).Validated();
    }

    private static bool TryNumber(string input, out decimal value) =>
        decimal.TryParse(input.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
}
