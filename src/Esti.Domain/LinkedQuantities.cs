using System.Globalization;

namespace Esti.Domain;

/// <summary>Which openings a linked finish deducts from the wall it follows.</summary>
public enum LinkOpenings
{
    /// <summary>IS 1200: openings from 0.5 to 3 m² are deducted on this face.</summary>
    ThisFace,
    /// <summary>IS 1200: openings from 0.5 to 3 m² are deducted on the other face.</summary>
    OtherFace,
    /// <summary>IS 1200: the two faces differ and their reveals are equal, so each takes half.</summary>
    Half,
    /// <summary>Every opening is deducted in full, as the masonry does.</summary>
    Full
}

/// <summary>Takes an item's measurement rows from another item of the same estimate.</summary>
/// <param name="Faces">1 for one face, 2 for both faces with the same finish.</param>
public sealed record ItemLink(string SourceItemId, int Faces = 1, LinkOpenings Openings = LinkOpenings.ThisFace);

/// <summary>
/// Linked quantities: a wall measured once gives its plaster, and the plaster gives its paint. An item linked to a wall
/// takes length × height of each wall row; an item linked to another linked item takes the same rows. Rows entered by
/// hand in a linked item are kept beside the linked ones.
/// </summary>
public static class LinkedQuantities
{
    /// <summary>IS 1200 (Part 12) 1976, clause 3.8: smaller openings are not deducted; larger ones are deducted on each face.</summary>
    public const decimal SmallOpening = 0.5m, LargeOpening = 3m;

    public static bool CanSupply(DraftItem item) => MeasurementTemplate.Find(item.Template).Unit is "m²" or "m³";
    public static bool CanFollow(DraftItem item) => MeasurementTemplate.Find(item.Template).Unit == "m²";

    /// <summary>Rebuilds every linked row. A link whose source item is gone is dropped and its rows stay as typed rows.</summary>
    public static IReadOnlyList<DraftItem> Apply(IReadOnlyList<DraftItem> items)
    {
        if (items.All(item => item.Link is null && item.Rows.All(row => row.LinkedFrom is null))) return items;
        var byId = items.ToDictionary(item => item.Id);
        var done = new Dictionary<string, DraftItem>();
        var active = new HashSet<string>();
        return items.Select(item => Resolve(item.Id)).ToArray();

        DraftItem Resolve(string id)
        {
            if (done.TryGetValue(id, out var ready)) return ready;
            var item = byId[id];
            if (item.Link is not { } link || !byId.ContainsKey(link.SourceItemId))
                return done[id] = item with { Link = null, Rows = item.Rows.Select(row => row with { LinkedFrom = null }).ToArray() };
            if (!active.Add(id)) throw new ArgumentException($"The links of {item.Description} go round in a circle.");
            if (!CanFollow(item)) throw new ArgumentException($"Only an item measured in m² can be linked: {item.Description}.");
            if (link.Faces is not (1 or 2)) throw new ArgumentException("Choose one face or both faces.");
            var source = Resolve(link.SourceItemId);
            if (!CanSupply(source)) throw new ArgumentException($"{source.Description} has no area to link from.");
            var rows = source.Rows.Select(row => Follow(source, item, row, link)).OfType<MeasurementRow>()
                .Concat(item.Rows.Where(row => row.LinkedFrom is null)).ToArray();
            active.Remove(id);
            return done[id] = item with { Rows = rows };
        }
    }

    /// <summary>How many times one opening's area comes off a plaster area of one or both faces.</summary>
    public static decimal OpeningFactor(decimal opening, int faces, LinkOpenings rule) =>
        rule == LinkOpenings.Full ? faces
        : opening <= SmallOpening ? 0
        : opening > LargeOpening ? faces
        : faces == 2 ? 1 : rule == LinkOpenings.ThisFace ? 1 : rule == LinkOpenings.Half ? 0.5m : 0;

    private static MeasurementRow? Follow(DraftItem source, DraftItem target, MeasurementRow row, ItemLink link)
    {
        var template = MeasurementTemplate.Find(source.Template);
        if (row.MappedFrom is not null)
        {
            // A mapped quantity has no dimensions, so only an area can be passed on.
            if (template.Unit != "m²") throw new InvalidOperationException(
                $"{source.Description} cannot supply linked quantities: it comes from the quantity mapper as {template.Unit}. Unlink it in Linked quantities.");
            return row with { Id = $"L-{row.Id}", LinkedFrom = row.Id };
        }
        var blank = row.Evidence is null && string.IsNullOrWhiteSpace(row.A) && string.IsNullOrWhiteSpace(row.B)
            && string.IsNullOrWhiteSpace(row.C) && string.IsNullOrWhiteSpace(row.Formula);
        if (blank) return null;
        InvalidOperationException Refuse(string why) =>
            new($"{source.Description} cannot supply linked quantities: {why}. Unlink it in Linked quantities.");
        if (row.AssemblyOutput) throw Refuse("it uses an assembly");
        if (!decimal.TryParse(row.Count, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var count) || count <= 0)
            return null;
        // A linked source already holds face areas; a wall measurement has to give one.
        var fromWall = source.Link is null;
        DrawingEvidence? evidence = null;
        string a = "", b = "";
        if (row.Evidence is { } held)
        {
            var factors = held.Factors ?? [];
            evidence = held.Unit switch
            {
                "m²" => held,
                // Wall: length × thickness × height keeps the height. Opening by count: width × height × thickness.
                "m³" when held.Mode == "Length" && factors.Count == 2 => held with { Unit = "m²", Factors = [factors[1]] },
                "m³" when held.Mode == "Count" && factors.Count == 3 => held with { Unit = "m²", Factors = [factors[0], factors[1]] },
                _ => throw Refuse("a drawing row in it is not a wall")
            };
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(row.Formula)) throw Refuse("a row uses a formula");
            var fields = template.Fields.Length;
            if (template.Unit == "m³")
            {
                if (fields != 3 || template.Fields[2].Label is not ("Height" or "Depth")) throw Refuse("it is not measured as length × thickness × height");
                (a, b) = (row.A, row.C);
            }
            else if (fields == 2) (a, b) = (row.A, row.B);
            else (a, b) = (row.A, "1");
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return null;
        }

        var factor = (decimal)link.Faces;
        if (fromWall && row.Deduct && link.Openings != LinkOpenings.Full)
        {
            if (One(evidence, template, a, b) is not { } opening) return null;
            factor = OpeningFactor(opening, link.Faces, link.Openings);
        }
        if (!fromWall) factor = 1;
        if (factor == 0) return null;

        var made = new MeasurementRow($"L-{row.Id}", row.Description, row.Deduct, (count * factor).ToString(CultureInfo.InvariantCulture),
            "", "", "", "", "") { LinkedFrom = row.Id };
        if (evidence is not null) return made with { Evidence = evidence };
        var fieldsOut = MeasurementTemplate.Find(target.Template).Fields.Length;
        if (fieldsOut >= 2) return made with { A = a, B = b };
        return One(null, template, a, b) is { } area ? made with { A = area.ToString(CultureInfo.InvariantCulture) } : null;
    }

    // The area of one of a row, without its count.
    private static decimal? One(DrawingEvidence? evidence, MeasurementTemplate source, string a, string b)
    {
        if (evidence is not null) return evidence.Quantity();
        var one = source.Fields.Length == 1
            ? new MeasurementRow("1", "", false, "1", a, "", "", "", "")
            : new MeasurementRow("1", "", false, "1", a, b, "", "", "");
        return MeasurementCalculator.Calculate(new DraftItem("1", "", "", "area", source.Fields.Length == 1 ? "area" : "wall",
            null, null, [one])).Rows["1"].Quantity;
    }
}
