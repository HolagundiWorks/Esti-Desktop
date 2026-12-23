using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Esti.Application;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>
/// The schedule Esti Takeoff builds from one drawing. It is saved as the takeoff CSV that ESTI imports, so the two apps
/// share a file and nothing else.
/// </summary>
public sealed class TakeoffSheet
{
    private const string Basis = "Measured in Esti Takeoff from a DXF drawing";
    private readonly List<CadTakeoffRow> rows = [];

    public TakeoffSheet(string drawingName) => DrawingId = IdFor(drawingName);
    private TakeoffSheet(Guid id) => DrawingId = id;

    public Guid DrawingId { get; private set; }
    public IReadOnlyList<CadTakeoffRow> Rows => rows;

    /// <summary>A later revision saved under the same file name keeps the same identity, so ESTI reviews it as a revision.</summary>
    public static Guid IdFor(string drawingName) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes(drawingName.Trim().ToUpperInvariant())).AsSpan(0, 16));

    public static TakeoffSheet Open(string path)
    {
        var batch = CadTakeoffCsv.Read(path);
        var sheet = new TakeoffSheet(batch.DrawingId);
        sheet.rows.AddRange(batch.Rows);
        return sheet;
    }

    /// <summary>
    /// Adds a tool's quantities. A deduction comes off the quantity of the same output measured with it (a floor
    /// cut-out), or else off the row named by <paramref name="deductFrom"/> (an opening in a wall): the CSV carries net
    /// quantities only, and each row records what was taken out.
    /// </summary>
    public IReadOnlyList<string> Add(CadTool tool, IReadOnlyList<CadToolLine> lines, decimal metresPerUnit, string description,
        string? deductFrom = null)
    {
        if (metresPerUnit <= 0) throw new ArgumentException("Confirm the drawing units before measuring.");
        var added = new List<CadTakeoffRow>();
        var changed = new List<(int Index, CadTakeoffRow Row)>();
        var measured = lines.Select(line => (line, evidence: Evidence(line, metresPerUnit)))
            .Select(pair => (pair.line, pair.evidence, quantity: Math.Round(pair.evidence.Quantity(), 4))).ToArray();
        var name = description.Trim().Length == 0 ? tool.Name : description.Trim();
        var number = rows.Count(row => row.Mark.StartsWith(tool.Code + "-", StringComparison.Ordinal)) == 0 ? 0
            : rows.Where(row => row.Mark.StartsWith(tool.Code + "-", StringComparison.Ordinal))
                .Max(row => int.TryParse(row.Mark[(tool.Code.Length + 1)..], out var value) ? value : 0);
        foreach (var output in tool.Outputs)
        {
            var mine = measured.Where(item => item.line.Output == output.Key).ToArray();
            var takenOut = mine.Where(item => item.line.Deduct).Sum(item => item.quantity);
            var positive = mine.Where(item => !item.line.Deduct).ToArray();
            if (takenOut > 0 && positive.Length == 0)
            {
                var index = rows.FindIndex(row => row.Mark == deductFrom);
                if (index < 0) throw new ArgumentException($"Choose the row to deduct {output.Label.ToLowerInvariant()} from.");
                var target = rows[index];
                if (target.Unit != Unit(output.Unit)) throw new ArgumentException($"Choose a row measured in {output.Unit}.");
                var net = target.Quantity - takenOut;
                if (net <= 0) throw new ArgumentException($"The deductions are more than the quantity in {target.Mark}.");
                changed.Add((index, target with { Quantity = net, Inputs = $"{target.Inputs}; less {Number(takenOut)} {output.Unit} openings" }));
                continue;
            }
            foreach (var (item, first) in positive.Select((item, i) => (item, i == 0)))
            {
                var quantity = item.quantity - (first ? takenOut : 0);
                if (quantity <= 0) throw new ArgumentException($"The deductions are more than the {output.Label.ToLowerInvariant()}.");
                var geometry = Hash(item.line);
                if (rows.Any(row => row.GeometryHash == geometry && row.Work == $"{tool.Name} · {output.Label}"))
                    throw new ArgumentException($"{item.line.Source} is already measured as {output.Label.ToLowerInvariant()}.");
                var inputs = item.line.Factors.Count == 0 ? "" : "sizes " + string.Join(" × ", item.line.Factors.Select(Number)) + " m";
                if (first && takenOut > 0) inputs += $"; less {Number(takenOut)} {output.Unit} cut-outs";
                added.Add(new CadTakeoffRow($"{tool.Code}-{++number:000}", name, $"{tool.Name} · {output.Label}", output.Label,
                    Unit(output.Unit), quantity, item.line.Source, geometry, "", inputs.TrimStart(';', ' '), Basis));
            }
        }
        if (added.Count == 0 && changed.Count == 0) throw new ArgumentException("These shapes give no quantity.");
        foreach (var (index, row) in changed) rows[index] = row;
        rows.AddRange(added);
        return added.Select(row => row.Mark).Concat(changed.Select(item => item.Row.Mark)).ToArray();
    }

    /// <summary>Reinforcement from a bar bending schedule: no drawing shape.</summary>
    public string AddSteel(decimal count, decimal cutLengthMillimetres, decimal kilogramsPerMetre, string description)
    {
        if (count <= 0 || count != decimal.Truncate(count)) throw new ArgumentException("Enter a whole bar count.");
        if (cutLengthMillimetres <= 0 || kilogramsPerMetre <= 0) throw new ArgumentException("Enter the cut length and mass per metre.");
        var number = rows.Count(row => row.Mark.StartsWith("RB-", StringComparison.Ordinal)) == 0 ? 0
            : rows.Where(row => row.Mark.StartsWith("RB-", StringComparison.Ordinal)).Max(row => int.TryParse(row.Mark[3..], out var v) ? v : 0);
        var length = cutLengthMillimetres / 1000;
        var mark = $"RB-{number + 1:000}";
        var inputs = $"{Number(count)} bars × {Number(length)} m × {Number(kilogramsPerMetre)} kg/m";
        rows.Add(new(mark, description.Trim().Length == 0 ? "Reinforcement" : description.Trim(), "Reinforcement bar · Reinforcement",
            "Reinforcement", "kg", Math.Round(count * length * kilogramsPerMetre, 4), "Bar bending schedule",
            Text($"{mark} {inputs}"), "", inputs, Basis));
        return mark;
    }

    public void Remove(string mark) => rows.RemoveAll(row => row.Mark == mark);

    public void Save(string path)
    {
        if (rows.Count == 0) throw new ArgumentException("Measure at least one quantity before saving.");
        var text = new StringBuilder("drawing_id,mark,floor,work,type,unit,quantity,source,geometry_sha256,parent,inputs,basis\r\n");
        foreach (var row in rows)
            text.Append(string.Join(",", new[]
            {
                DrawingId.ToString("D"), row.Mark, row.Floor, row.Work, row.Type, row.Unit, Number(row.Quantity), row.Source,
                row.GeometryHash, row.Parent, row.Inputs, row.Basis
            }.Select(Cell))).Append("\r\n");
        // Replace only once the whole file is written.
        var temporary = path + ".part";
        File.WriteAllText(temporary, text.ToString(), new UTF8Encoding(false));
        File.Move(temporary, path, true);
    }

    // Layer names come from the drawing; a spreadsheet must not run them as formulas.
    private static string Cell(string value) =>
        "\"" + (value.Length > 0 && "=+-@\t\r".Contains(value[0]) ? "'" + value : value).Replace("\"", "\"\"") + "\"";

    private static string Number(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Unit(string unit) => unit switch
    { "m" => "m", "m²" => "m2", "m³" => "m3", "kg" => "kg", "each" => "nr", _ => throw new ArgumentException($"Unsupported unit {unit}.") };

    private static DrawingEvidence Evidence(CadToolLine line, decimal metresPerUnit)
    {
        var dimension = line.Factors.Count + (line.Mode == "Length" ? 1 : line.Mode == "Area" ? 2 : 0);
        var unit = dimension == 0 ? "each" : dimension == 1 ? "m" : dimension == 2 ? "m²" : "m³";
        return new DrawingEvidence("sheet", "", 1, line.Mode, unit, metresPerUnit, line.Points, line.Entity)
        { Factors = line.Factors.Count == 0 ? null : line.Factors };
    }

    private static string Hash(CadToolLine line) => Text(line.Output + "|" +
        string.Join(";", line.Points.Select(point => FormattableString.Invariant($"{point.X:R},{point.Y:R}"))));

    private static string Text(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}
