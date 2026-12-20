namespace Esti.Domain;

/// <summary>
/// Road widths offered for each planning authority. Each list holds the widths at which that authority's regulation
/// changes a rule (FAR band, setback, building line or minimum width), plus one width above the last band, so every
/// band can be selected. Any other width is entered as a custom value. Sources are the tables checked in
/// RoadSourceVerificationTests and AuthorityRoadTableTests.
/// </summary>
public static class RoadWidthCatalogue
{
    private static readonly decimal[] General = [3, 4.5m, 6, 7.5m, 9, 10, 12, 15, 18, 20, 24, 30, 40, 45, 60];
    private static readonly decimal[] Hospet = [3, 4.5m, 6, 7.5m, 9, 10, 12, 13, 15, 18, 20, 21, 24, 25, 30, 40, 45, 60];

    private static readonly Dictionary<string, decimal[]> Widths = new(StringComparer.Ordinal)
    {
        ["hospet"] = Hospet,                                   // HUDA Master Plan Tables 3 and 18
        ["hampi"] = [6, 9, 12, 15, 20, 25, 30],               // Hampi Master Plan Tables 5 and 15
        ["belagavi"] = [6, 9, 12, 15, 18],                    // Belgaum Master Plan 2021 Rev. II Table 4
        ["hubballi-dharwad"] = [9, 12, 15],                   // Hubballi–Dharwad Tables 11-1, 11-3
        ["kalaburagi"] = [9, 12, 15, 18, 24, 30],             // Draft zonal regulations 2041
        ["mysuru"] = [9, 12, 18, 24, 30, 36],                 // Mysuru DCR 2031 Table 6-1
        ["mangaluru"] = [6, 7.5m, 9, 12, 18, 24, 30, 45, 60], // Mangaluru ZR Table 3
        ["tumakuru"] = [9, 12, 18, 24],                       // Tumakuru Table 4
        ["bidar"] = [9, 12, 18, 24, 30],                      // Bidar Table 3
        ["karwar"] = [6, 9, 12, 15],                          // Karwar Table IV(a)
        ["gadag-betageri"] = [6, 9, 12, 15, 18],              // Gadag–Betageri Table 6
        ["ballari"] = [6, 9, 12, 18, 24],                     // Ballari Table 4a
        ["vijayapura"] = [9, 12, 15, 18],                     // Vijayapura Table 4.1
        ["karnataka"] = [9, 12, 15, 18, 24, 30, 40],          // Karnataka TCP Regulations 2025 Tables 4, 5, 6, 9
    };

    public static IReadOnlyList<decimal> For(string authority) =>
        Widths.TryGetValue(authority, out var widths) ? widths : General;
}
