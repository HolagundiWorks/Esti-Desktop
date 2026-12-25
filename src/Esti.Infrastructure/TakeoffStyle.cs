using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>
/// The CAD layer an item's measurements are drawn on, styled as an AutoCAD drawing would be: a colour from the colour
/// index to tell items apart, and a lineweight and linetype by the kind of work. Derived from the estimate, never stored.
/// </summary>
/// <param name="Rgb">0xRRGGBB.</param>
/// <param name="Weight">Lineweight in millimetres.</param>
public sealed record TakeoffStyle(string Layer, int Rgb, decimal Weight, bool Dashed)
{
    // AutoCAD colour index 1 to 6, then 30, 140, 210, 70, 40 and 150.
    private static readonly int[] Colors =
        [0xFF0000, 0xFFFF00, 0x00FF00, 0x00FFFF, 0x4C7DFF, 0xFF00FF, 0xFF7F00, 0x00BFFF, 0xBF00FF, 0x7FFF00, 0xFFBF00, 0x007FFF];

    public static TakeoffStyle For(IReadOnlyList<DraftItem> items, string itemId)
    {
        var index = 0;
        while (index < items.Count && items[index].Id != itemId) index++;
        if (index == items.Count) throw new ArgumentException("The item is not in this estimate.");
        var (prefix, weight, dashed) = items[index].Template switch
        {
            "column" => ("S-COLS", 0.70m, false),
            "masonry" or "wall" or "breadth-height" => ("A-WALL", 0.50m, false),
            "beam" => ("S-BEAM", 0.35m, true),
            "excavation" => ("S-FNDN", 0.35m, true),
            "slab" or "volume" => ("S-SLAB", 0.25m, false),
            "floor" or "area" => ("A-FLOR", 0.18m, false),
            "count" => ("A-SYMB", 0.25m, false),
            _ => ("A-DETL", 0.25m, false)
        };
        return new($"{prefix}-{index + 1:00}", Colors[index % Colors.Length], weight, dashed);
    }
}
