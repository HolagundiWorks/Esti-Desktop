using System.Globalization;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>What is drawn over the reference drawing.</summary>
public enum XrefShape { Line, Area, Count }

/// <param name="Field">What the shape supplies: a measurement field of the item, "Area" or "Count".</param>
/// <param name="Sizes">The fields typed by hand, in the order their sizes multiply the measured value.</param>
public sealed record XrefOption(XrefShape Shape, string Field, IReadOnlyList<string> Sizes)
{
    public string Label => Shape == XrefShape.Count ? "Points give the count" : Shape == XrefShape.Area
        ? "Area gives the plan area" : $"Line gives {Field.ToLowerInvariant()}";
}

/// <summary>
/// Turns geometry drawn over an external reference into measurement rows of an estimate item. The row holds the points,
/// the scale and which parameter they supply; the reference drawing itself is never stored.
/// </summary>
public static class XrefMeasure
{
    /// <summary>The ways a shape can measure this item; empty when it cannot be measured on a drawing.</summary>
    public static IReadOnlyList<XrefOption> Options(DraftItem item)
    {
        if (item.Assembly is not null) return [];
        var template = MeasurementTemplate.Find(item.Template);
        var fields = template.Fields.Select(field => field.Label).ToArray();
        var lines = fields.Select(field => new XrefOption(XrefShape.Line, field, fields.Where(other => other != field).ToArray()));
        return template.Unit switch
        {
            "each" => [new(XrefShape.Count, "Count", [])],
            "m" => [.. lines],
            "m²" when fields.Length == 2 => [.. lines, new(XrefShape.Area, "Area", [])],
            "m²" => [new(XrefShape.Area, "Area", [])],
            "m³" when fields.Length == 3 => [.. lines, new(XrefShape.Area, "Area", [fields[2]])],
            "m³" => [new(XrefShape.Area, "Area", ["Depth"])],
            _ => []
        };
    }

    /// <summary>
    /// The shape picked first for an item, from its template and unit: walls and running work are lines along a plan,
    /// floors and every item billed by volume start as areas, and items counted in numbers are points.
    /// </summary>
    public static XrefOption? Default(DraftItem item)
    {
        var options = Options(item);
        var line = item.Template is "length" or "wall" or "breadth-height";
        return options.FirstOrDefault(option => option.Shape == (line ? XrefShape.Line : XrefShape.Area)) ?? options.FirstOrDefault();
    }

    /// <param name="sizes">Metres, one for each of the option's sizes.</param>
    public static MeasurementRow Row(DraftItem item, XrefOption option, IReadOnlyList<decimal> sizes, decimal count, bool deduct,
        string description, IReadOnlyList<DrawingPoint> points, decimal metresPerUnit, string xref, string hash, string? id = null,
        string level = "", IReadOnlyList<DrawingPoint>? copies = null)
    {
        if (!Options(item).Any(other => other.Shape == option.Shape && other.Field == option.Field))
            throw new ArgumentException("This item cannot be measured that way.");
        if (metresPerUnit <= 0) throw new ArgumentException("Confirm the drawing units before measuring.");
        if (count <= 0) throw new ArgumentException("Enter Nos greater than zero.");
        if (sizes.Count != option.Sizes.Count || sizes.Any(size => size <= 0))
            throw new ArgumentException($"Enter {string.Join(" and ", option.Sizes.Select(name => name.ToLowerInvariant()))} in metres.");
        var unit = MeasurementTemplate.Find(item.Template).Unit;
        var vertices = points.ToArray();
        // A picked area is closed for the drawing; the calculation takes each corner once.
        if (option.Shape == XrefShape.Area && vertices.Length > 1 && vertices[0] == vertices[^1]) vertices = vertices[..^1];
        var evidence = new DrawingEvidence(Path.GetFileName(xref), hash, 1,
            option.Shape switch { XrefShape.Line => "Length", XrefShape.Area => "Area", _ => "Count" }, unit, metresPerUnit, vertices)
        { Factors = sizes.Count == 0 ? null : sizes.ToArray(), Xref = xref, Parameter = option.Field, Level = level, Copies = copies };
        var measured = (evidence with { Factors = null, Unit = option.Shape switch { XrefShape.Line => "m", XrefShape.Area => "m²", _ => "each" } })
            .Quantity();
        var notes = $"{option.Field} {Text(Math.Round(measured, 3))} from {Path.GetFileName(xref)}"
            + string.Concat(option.Sizes.Zip(sizes, (name, size) => $" · {name} {Text(size)}"));
        var row = new MeasurementRow(id ?? Guid.NewGuid().ToString("N"),
            Described(description, level), deduct, Text(count), "", "", "", "", notes)
        { Evidence = evidence };
        // The estimate's own calculation decides whether the row is acceptable.
        MeasurementCalculator.Calculate(item with { Rows = [row with { Deduct = false }] });
        return row;
    }

    /// <summary>
    /// What a drawn row shows under each of the item's measurement fields: the drawn value, the sizes typed with it,
    /// and nothing under a field an outline already covers. Display only; the row keeps no typed dimensions.
    /// </summary>
    public static IReadOnlyList<string> Sizes(DraftItem item, MeasurementRow row)
    {
        var fields = MeasurementTemplate.Find(item.Template).Fields.Select(field => field.Label).ToArray();
        var shown = Enumerable.Repeat("", fields.Length).ToArray();
        if (row.Evidence is not { Xref: not null } evidence || evidence.Mode == "Count") return shown;
        var option = Options(item).FirstOrDefault(other => other.Field == evidence.Parameter);
        var factors = evidence.Factors ?? [];
        if (option is null || factors.Count != option.Sizes.Count) return shown;
        for (var size = 0; size < factors.Count; size++)
            if (Array.IndexOf(fields, option.Sizes[size]) is >= 0 and var at) shown[at] = Text(factors[size]);
        var area = evidence.Mode == "Area";
        var measured = (evidence with { Factors = null, Unit = area ? "m²" : "m" }).Quantity();
        var under = area ? Array.FindIndex(fields, field => !option.Sizes.Contains(field)) : Array.IndexOf(fields, option.Field);
        if (under >= 0) shown[under] = Text(Math.Round(measured, 3)) + (area ? " m²" : "");
        return shown;
    }

    private static string Described(string description, string level)
    {
        var text = description.Trim().Length == 0 ? "From drawing" : description.Trim();
        return level.Length == 0 ? text : $"{level} · {text}";
    }

    /// <summary>The description as typed, without the level put in front of it.</summary>
    public static string Typed(MeasurementRow row) => row.Evidence is { Level.Length: > 0 } evidence
        && row.Description.StartsWith(evidence.Level + " · ", StringComparison.Ordinal)
            ? row.Description[(evidence.Level.Length + 3)..] : row.Description;

    /// <summary>One more of the same: the shape placed again, <paramref name="offset"/> from where it was drawn.</summary>
    public static MeasurementRow Copy(MeasurementRow row, DrawingPoint offset)
    {
        if (row.Evidence is not { Xref: not null } evidence)
            throw new ArgumentException("Select a measurement drawn here to copy.");
        var nos = decimal.Parse(row.Count, CultureInfo.InvariantCulture);
        return row with { Count = Text(nos + 1), Evidence = evidence with { Copies = [.. evidence.Copies ?? [], offset] } };
    }

    /// <summary>The draft with the row added or, when its identifier is already there, replaced.</summary>
    public static DraftEstimate Put(DraftEstimate draft, string itemId, MeasurementRow row)
    {
        var item = draft.Items.FirstOrDefault(entry => entry.Id == itemId)
            ?? throw new InvalidOperationException("The item is no longer in the estimate. Choose it again.");
        var rows = item.Rows.Any(held => held.Id == row.Id)
            ? item.Rows.Select(held => held.Id == row.Id ? row : held).ToArray()
            : item.Rows.Append(row).ToArray();
        var changed = item with { Rows = rows };
        if (MeasurementCalculator.Calculate(changed).Net < 0)
            throw new ArgumentException("The deductions are more than the quantity in this item.");
        return draft with { Items = draft.Items.Select(entry => entry.Id == itemId ? changed : entry).ToArray() };
    }

    public static DraftEstimate Remove(DraftEstimate draft, string itemId, string rowId) => draft with
    {
        Items = draft.Items.Select(item => item.Id != itemId ? item
            : item with { Rows = item.Rows.Where(row => row.Id != rowId).ToArray() }).ToArray()
    };

    private static string Text(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
