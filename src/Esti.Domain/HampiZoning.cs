namespace Esti.Domain;

public enum HampiArea { Core, Settlement, KondanayakanahalliCluster, HosaMalapanagudiCluster, Agriculture, TourismHub }
public enum HampiLandUse { Residential, Commercial, Institutional, Utility, Transport, OpenSpace, Restricted }
public enum HampiControl { Ordinary, RegulatedMonument, ProhibitedMonument, HeritageOrEcological, Unconfirmed }
public enum HampiRoadClass { Other, RuralHighway, RuralMajorDistrict, RuralOtherDistrict, Village, UrbanHighway, UrbanMajorDistrict }
public enum HampiBuildingGroup { Residential, Commercial, Public }

public sealed record HampiBuilding(string Name, HampiBuildingGroup Group, decimal MinimumPlot = 0,
    decimal Corridor = 1.5m, string? ParkingInput = null, decimal ParkingDivisor = 0,
    bool DwellingParking = false, bool HospitalMinimum = false, decimal? MaximumFootprint = null, bool Mixed = false);

public static class HampiZoning
{
    // Part A, Table 1. The taluk distinguishes the two Krishnapura entries.
    public static IReadOnlyList<string> Villages { get; } = Array.AsReadOnly(new[]
    {
        "Hampi", "Krishnapura (Hospet)", "Singanathanahalli", "Nimbapura", "Kaddirampura", "Danapura",
        "Malapanagudi", "Nagenahalli", "Gudiobalapura", "Kamalapura", "Bukkasagara", "Venkatapura",
        "Kalagatta", "Kondanayakanahalli", "Anegundi", "Thirumalapura", "Sanapura", "Virupapuragudda",
        "Hanumanahalli", "Anjanahalli", "Chikkarampura", "Lakshmipura", "Rampura", "Krishnapura (Gangavati)",
        "Ramadurga", "Mallapura", "Basavanadurga", "Singanagunda", "Rangapura"
    }.Order(StringComparer.Ordinal).ToArray());

    internal static readonly HampiBuilding Dwelling = new("Dwelling", HampiBuildingGroup.Residential, Corridor: 1);
    internal static readonly HampiBuilding[] Residential =
    [
        Dwelling,
        new("Multi-family dwellings", HampiBuildingGroup.Residential, Corridor: 1,
            ParkingInput: "Dwellings with 75–150 m² carpet area", DwellingParking: true),
        new("Old-age home", HampiBuildingGroup.Public),
        new("Educational hostel", HampiBuildingGroup.Public, ParkingInput: "Hostel rooms", ParkingDivisor: 15),
        new("Orphanage", HampiBuildingGroup.Public),
        new("Anganwadi", HampiBuildingGroup.Public, Corridor: 2),
        new("Nursery school", HampiBuildingGroup.Public, 500, 2, "Administrative and public-service carpet area (m²)", 200),
        new("Lower primary school", HampiBuildingGroup.Public, 1000, 2, "Administrative and public-service carpet area (m²)", 200),
        new("Milk booth", HampiBuildingGroup.Commercial),
        new("Telephone booth", HampiBuildingGroup.Commercial)
    ];

    internal static readonly HampiBuilding[] Commercial =
    [
        new("Shop", HampiBuildingGroup.Commercial, Corridor: 2, ParkingInput: "Shop carpet area (m²)", ParkingDivisor: 100),
        new("Service establishment", HampiBuildingGroup.Commercial, Corridor: 2),
        new("Office", HampiBuildingGroup.Commercial, Corridor: 2, ParkingInput: "Office floor area (m²)", ParkingDivisor: 100),
        new("Bank", HampiBuildingGroup.Commercial, Corridor: 2),
        new("Hostel", HampiBuildingGroup.Commercial, Corridor: 2, ParkingInput: "Hostel rooms", ParkingDivisor: 15),
        new("Restaurant or canteen", HampiBuildingGroup.Commercial, Corridor: 2, ParkingInput: "Restaurant floor area (m²)", ParkingDivisor: 75),
        new("Computer training centre", HampiBuildingGroup.Commercial, Corridor: 2)
    ];

    // A shop with dwellings. Commercial and residential rows are both listed for the commercial land use, so the
    // combined use takes the stricter value of each.
    internal static readonly HampiBuilding MixedUse = new("Mixed development (shop with dwellings)", HampiBuildingGroup.Commercial,
        Corridor: 2, ParkingInput: "Shop carpet area (m²)", ParkingDivisor: 100, DwellingParking: true, Mixed: true);

    internal static readonly HampiBuilding[] Institutional =
    [
        new("Government or institutional office", HampiBuildingGroup.Public, Corridor: 2,
            ParkingInput: "Office carpet area (m²)", ParkingDivisor: 150),
        new("Educational institution", HampiBuildingGroup.Public, Corridor: 2,
            ParkingInput: "Administrative and public-service carpet area (m²)", ParkingDivisor: 200),
        new("Government hospital", HampiBuildingGroup.Public, Corridor: 2.4m, ParkingInput: "Beds", ParkingDivisor: 15, HospitalMinimum: true),
        new("Library or reading room", HampiBuildingGroup.Public),
        new("Place of worship", HampiBuildingGroup.Public, Corridor: 2),
        new("Cultural institution", HampiBuildingGroup.Public),
        new("Essential staff quarters", HampiBuildingGroup.Public),
        .. Residential.Where(use => use.Name is "Educational hostel" or "Old-age home" or "Orphanage")
    ];

    public static IReadOnlyList<HampiArea> Areas(string village) => village switch
    {
        "Kondanayakanahalli" => [HampiArea.KondanayakanahalliCluster],
        "Malapanagudi" => [HampiArea.KondanayakanahalliCluster, HampiArea.HosaMalapanagudiCluster, HampiArea.Settlement,
            HampiArea.Agriculture, HampiArea.TourismHub],
        "Hampi" or "Anegundi" or "Kaddirampura" or "Kamalapura" =>
            [HampiArea.Core, HampiArea.Settlement, HampiArea.Agriculture, HampiArea.TourismHub],
        _ when Villages.Contains(village) => [HampiArea.Settlement, HampiArea.Agriculture, HampiArea.TourismHub],
        _ => []
    };

    public static IReadOnlyList<HampiBuilding> EligibleUses(string village, HampiArea area, HampiLandUse landUse,
        HampiControl control, decimal plotArea, decimal? settlementDistance, decimal? monumentHeight)
    {
        if (!Areas(village).Contains(area) || plotArea <= 0 ||
            control is not (HampiControl.Ordinary or HampiControl.RegulatedMonument) ||
            control == HampiControl.RegulatedMonument && monumentHeight is not > 0)
            return [];

        IReadOnlyList<HampiBuilding> uses = area switch
        {
            HampiArea.Settlement when landUse == HampiLandUse.Residential && settlementDistance is >= 0 and <= 100 => [Dwelling],
            HampiArea.KondanayakanahalliCluster or HampiArea.HosaMalapanagudiCluster when landUse == HampiLandUse.Residential => [Dwelling],
            HampiArea.Core => CoreUses(village, landUse),
            _ => []
        };
        return uses.Where(use => plotArea >= use.MinimumPlot).ToArray();
    }

    private static HampiBuilding[] CoreUses(string village, HampiLandUse landUse) => landUse switch
    {
        HampiLandUse.Residential => Residential,
        HampiLandUse.Commercial when village == "Kamalapura" =>
            [.. Commercial, MixedUse, .. Residential, new("Hotel", HampiBuildingGroup.Commercial, Corridor: 2,
                ParkingInput: "Guest rooms", ParkingDivisor: 8)],
        HampiLandUse.Commercial when village != "Hampi" => [.. Commercial, MixedUse, .. Residential],
        HampiLandUse.Institutional when village == "Kamalapura" =>
            [.. Institutional, new("Interpretation centre", HampiBuildingGroup.Public)],
        HampiLandUse.Institutional when village != "Hampi" => Institutional,
        HampiLandUse.Utility when village == "Kamalapura" =>
            [new("Water supply installation", HampiBuildingGroup.Public), new("Sanitation installation", HampiBuildingGroup.Public),
             new("Electrical substation", HampiBuildingGroup.Public)],
        HampiLandUse.Transport => [new("Bus station or depot", HampiBuildingGroup.Public),
            new("Bus shelter", HampiBuildingGroup.Public), Kiosk()],
        HampiLandUse.OpenSpace => [new("Public toilet", HampiBuildingGroup.Public), Kiosk()],
        _ => []
    };

    private static HampiBuilding Kiosk() => new("Kiosk", HampiBuildingGroup.Public, MaximumFootprint: 15);

    internal static readonly decimal[,] FrontRear =
    {
        { 1, 0, 1, 0, 1.5m, 0 }, { 1, 1, 1.5m, 0, 1.5m, 1.5m }, { 1, 1, 1.5m, 1, 2, 1.5m },
        { 1.5m, 1, 2, 1.5m, 2.5m, 1.5m }, { 2, 1.5m, 3, 2.5m, 3, 2 }, { 2.5m, 2, 3.5m, 3, 4, 3 }
    };

    internal static readonly decimal[,] LeftRight =
    {
        { 0, 1, 0, 0, 0, 1 }, { 1, 1, 0, 1, 1, 1.5m }, { 1, 1, 1, 1.5m, 1.5m, 1.75m },
        { 1.5m, 2, 1.5m, 2, 1.75m, 2.5m }, { 2, 3, 2, 2.5m, 2.5m, 3 }, { 2.5m, 3, 2.5m, 3, 3, 4 }
    };

    internal static readonly (decimal Coverage, decimal Far, decimal RoadThreshold)[,] Table5 =
    {
        { (80, 1.50m, 0),  (80, 1.25m, 9),  (60, 1.25m, 0) },
        { (70, 1.40m, 9),  (70, 1.30m, 9),  (60, 1.25m, 9) },
        { (65, 1.30m, 12), (60, 1.40m, 9),  (55, 1.10m, 9) },
        { (60, 1.20m, 12), (55, 1.45m, 9),  (55, 1.10m, 12) },
        { (60, 1.10m, 12), (50, 1.50m, 12), (50, 1.00m, 12) }
    };

    public static (decimal? Far, decimal Coverage, decimal Height, int? Floors, decimal RoadThreshold) Limits(
        HampiBuilding use, HampiArea area, decimal plotArea, decimal roadWidth, decimal? regulatedMonumentHeight)
    {
        if (plotArea <= 0 || roadWidth <= 0) throw new ArgumentException("Enter a positive plot area and road width.");
        if (use.Mixed)
        {
            var commercial = Limits(use with { Mixed = false }, area, plotArea, roadWidth, regulatedMonumentHeight);
            var residential = Limits(Dwelling, area, plotArea, roadWidth, regulatedMonumentHeight);
            return (commercial.Far is { } shopFar && residential.Far is { } homeFar ? Math.Min(shopFar, homeFar) : null,
                Math.Min(commercial.Coverage, residential.Coverage), commercial.Height, commercial.Floors, commercial.RoadThreshold);
        }
        var band = plotArea switch { <= 240 => 0, <= 500 => 1, <= 750 => 2, <= 1000 => 3, _ => 4 };
        var column = (int)use.Group;
        var (coverage, baseFar, threshold) = Table5[band, column];
        decimal? far = baseFar;
        var height = area == HampiArea.KondanayakanahalliCluster ? 15 : 8;
        int? floors = area == HampiArea.Core ? null : area == HampiArea.KondanayakanahalliCluster ? 4 : 2;
        if (area != HampiArea.Core)
            far = area == HampiArea.KondanayakanahalliCluster ? 2 : 1.5m;
        else if (use.Group != HampiBuildingGroup.Residential && roadWidth <= threshold)
        {
            var compatible = Enumerable.Range(0, band + 1).Select(row => Table5[row, column])
                .Where(row => roadWidth > row.RoadThreshold).Select(row => row.Far).Distinct().ToArray();
            far = compatible.Length == 1 ? Math.Min(baseFar, compatible[0]) : null;
        }
        if (regulatedMonumentHeight is decimal monument)
            return (far, coverage, Math.Min(8, monument), 2, threshold);
        return (far, coverage, height, floors, threshold);
    }

    public static (decimal Front, decimal Rear, decimal Left, decimal Right) Setbacks(HampiBuilding use,
        decimal depth, decimal width, bool garage)
    {
        if (!use.Mixed) return Setbacks(use.Group, depth, width, garage);
        var home = Setbacks(HampiBuildingGroup.Residential, depth, width, garage);
        var shop = Setbacks(HampiBuildingGroup.Commercial, depth, width, garage);
        return (Math.Max(home.Front, shop.Front), Math.Max(home.Rear, shop.Rear),
            Math.Max(home.Left, shop.Left), Math.Max(home.Right, shop.Right));
    }

    public static (decimal Front, decimal Rear, decimal Left, decimal Right) Setbacks(HampiBuildingGroup group,
        decimal depth, decimal width, bool garage)
    {
        if (depth <= 0 || width <= 0) throw new ArgumentException("Enter positive site dimensions.");
        var d = Band(depth);
        var w = Band(width);
        var c = (int)group * 2;
        return (FrontRear[d, c], FrontRear[d, c + 1], LeftRight[w, c], Math.Max(LeftRight[w, c + 1], garage ? 3 : 0));
    }

    private static int Band(decimal size) => size switch { <= 6 => 0, <= 9 => 1, <= 12 => 2, <= 18 => 3, <= 24 => 4, _ => 5 };

    public static decimal? BuildingLine(HampiRoadClass road) => road switch
    {
        HampiRoadClass.RuralHighway => 40, HampiRoadClass.RuralMajorDistrict => 25,
        HampiRoadClass.RuralOtherDistrict => 15, HampiRoadClass.Village => 12.5m,
        HampiRoadClass.UrbanHighway => 21, HampiRoadClass.UrbanMajorDistrict => 13, _ => null
    };

    public static (decimal Spaces, decimal CarArea, decimal TwoWheelerArea)? Parking(
        HampiBuilding use, decimal amount, decimal largeDwellings, decimal dwellings = 0)
    {
        if (use.ParkingInput is null) return null;
        if (use.Mixed)
        {
            if (amount < 0 || largeDwellings < 0 || dwellings < 0 || dwellings != decimal.Truncate(dwellings) ||
                largeDwellings != decimal.Truncate(largeDwellings))
                throw new ArgumentException("Enter valid parking quantities and whole counts for dwellings.");
            var shop = amount <= 100 ? 0 : decimal.Ceiling(amount / use.ParkingDivisor);
            var homes = dwellings + largeDwellings == 0 ? 0 : decimal.Ceiling(dwellings / 2 + largeDwellings);
            var total = (shop + homes) * 13.75m;
            return (shop + homes, total, total / 4);
        }
        if (amount < 0 || largeDwellings < 0 ||
            (use.DwellingParking || use.ParkingInput is "Beds" or "Guest rooms" or "Hostel rooms") && amount != decimal.Truncate(amount) ||
            use.DwellingParking && largeDwellings != decimal.Truncate(largeDwellings))
            throw new ArgumentException("Enter valid parking quantities and whole counts for dwellings, beds or rooms.");
        var spaces = use.DwellingParking ? decimal.Ceiling(amount / 2 + largeDwellings) :
            use.Name == "Shop" && amount <= 100 ? 0 : decimal.Ceiling(amount / use.ParkingDivisor);
        if (use.HospitalMinimum) spaces = Math.Max(spaces, decimal.Ceiling(195m / 13.75m));
        var area = spaces * 13.75m;
        return (spaces, area, area / 4);
    }
}
