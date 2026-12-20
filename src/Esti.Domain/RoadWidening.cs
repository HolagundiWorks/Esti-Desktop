namespace Esti.Domain;

public static class RoadWidening
{
    /// <summary>The road widens equally about its centreline, so each boundary loses half the added width.</summary>
    public static decimal Strip(decimal existing, decimal proposed) => Math.Max(0, proposed - existing) / 2;

    public static decimal SetbackStrip(decimal? existing, decimal? proposed, decimal? verifiedCut)
    {
        if (proposed is not null && (existing is null or <= 0 || proposed < existing))
            throw new ArgumentException("Proposed road width requires an existing width and cannot be smaller than it.");
        if (proposed > existing && verifiedCut is null) return Strip(existing!.Value, proposed.Value);
        if (verifiedCut is < 0 || verifiedCut > 0 && proposed is null)
            throw new ArgumentException("A positive road cut requires a proposed road width.");
        return verifiedCut ?? 0;
    }

    public static (decimal NorthSouth, decimal EastWest, decimal Area) Net(decimal northSouth,
        decimal eastWest, decimal north, decimal east, decimal south, decimal west, decimal? recordedArea = null)
    {
        if (northSouth <= 0 || eastWest <= 0 || north < 0 || east < 0 || south < 0 || west < 0)
            throw new ArgumentException("Enter positive site dimensions and nonnegative road cuts.");
        var netNs = northSouth - north - south;
        var netEw = eastWest - east - west;
        var area = (recordedArea ?? northSouth * eastWest) - (northSouth * eastWest - netNs * netEw);
        if (netNs <= 0 || netEw <= 0 || area <= 0)
            throw new ArgumentException("The surveyed road cuts must leave a positive site area and positive site dimensions.");
        return (netNs, netEw, area);
    }
}
