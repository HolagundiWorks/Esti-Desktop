namespace Esti.Domain;

/// <summary>
/// Names each side of a plot from its roads. The widest road is Front 1 and the next widest Front 2, and so on; roads of
/// equal width are numbered clockwise starting from North. Sides without a road are named from Front 1 as seen from
/// the road looking into the plot: Rear is opposite, Left is on the left hand and Right on the right hand.
/// </summary>
public static class SiteSides
{
    private static readonly string[] Clockwise = ["North", "East", "South", "West"];

    /// <summary>Label for every compass side, or an empty label for each side when no road is entered.</summary>
    public static IReadOnlyDictionary<string, string> Labels(IEnumerable<(string Side, decimal Width)> roads)
    {
        var labels = Clockwise.ToDictionary(side => side, _ => "", StringComparer.Ordinal);
        var fronts = roads.Where(road => road.Width > 0 && Array.IndexOf(Clockwise, road.Side) >= 0)
            .OrderByDescending(road => road.Width).ThenBy(road => Array.IndexOf(Clockwise, road.Side)).ToArray();
        if (fronts.Length == 0) return labels;
        for (var number = 0; number < fronts.Length; number++) labels[fronts[number].Side] = $"Front {number + 1}";
        var first = Array.IndexOf(Clockwise, fronts[0].Side);
        // Looking into the plot from Front 1, the clockwise neighbour is on the left and the other neighbour on the right.
        foreach (var (offset, name) in new[] { (2, "Rear"), (1, "Left"), (3, "Right") })
        {
            var side = Clockwise[(first + offset) % 4];
            if (labels[side].Length == 0) labels[side] = name;
        }
        return labels;
    }

    /// <summary>The side of Front 1, or an empty string when no road is entered.</summary>
    public static string PrimaryFront(IEnumerable<(string Side, decimal Width)> roads) =>
        Labels(roads).FirstOrDefault(pair => pair.Value == "Front 1").Key ?? "";
}
