namespace Esti.Domain;

public enum HospetUse { Residential, Commercial, PublicAndUtility, Mixed }
public enum HospetSide { North, East, South, West }
public enum HospetRoadLine { ByWidth, National21, National40, State21, State40, District13, District25 }
public enum HospetCorridorUse { Residential, Assembly, GovernmentOffice, GovernmentHospital, Educational, Commercial, Other }
public sealed record HospetRoad(HospetSide Side, decimal Width, HospetRoadLine Line = HospetRoadLine.ByWidth,
    decimal? BoundaryFromCentre = null)
{
    public string Name { get; init; } = "";
}
public sealed record HospetBoundary(HospetSide Side, string Role, decimal Setback, decimal? BuildingLine,
    decimal EffectiveSetback, bool AssumesCentredRoad);
public enum HospetParkingUse
{
    Multifamily, Lodging, Educational, Hospital, NursingHome, Assembly, Government,
    Retail, Shop, Industrial, Storage, KalyanaMantapa, Office, Restaurant, Hostel, Mixed
}

public static class HospetZoning
{
    public static decimal Corridor(HospetCorridorUse use) => use switch
    {
        HospetCorridorUse.Residential => 1,
        HospetCorridorUse.GovernmentHospital => 2.4m,
        HospetCorridorUse.Other => 1.5m,
        HospetCorridorUse.Assembly or HospetCorridorUse.GovernmentOffice or HospetCorridorUse.Educational
            or HospetCorridorUse.Commercial => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(use))
    };

    public static decimal? BuildingLine(HospetRoad road) => road.Line switch
    {
        HospetRoadLine.National21 or HospetRoadLine.State21 => 21,
        HospetRoadLine.National40 or HospetRoadLine.State40 => 40,
        HospetRoadLine.District13 => 13,
        HospetRoadLine.District25 => 25,
        HospetRoadLine.ByWidth => road.Width switch { 18 => 11, 20 => 13, 24 => 15, 30 => 21, _ => null },
        _ => throw new ArgumentOutOfRangeException(nameof(road))
    };

    /// <summary>The classification rows that apply to a road of this width. A 21 m road can only be the 21 m row of
    /// National or State highway, and so on; every other width is classified by width alone.</summary>
    public static HospetRoadLine[] LinesFor(decimal width) => width switch
    {
        21 => [HospetRoadLine.ByWidth, HospetRoadLine.National21, HospetRoadLine.State21],
        40 => [HospetRoadLine.ByWidth, HospetRoadLine.National40, HospetRoadLine.State40],
        13 => [HospetRoadLine.ByWidth, HospetRoadLine.District13],
        25 => [HospetRoadLine.ByWidth, HospetRoadLine.District25],
        _ => [HospetRoadLine.ByWidth]
    };

    public static HospetRoad[] OrderRoads(IReadOnlyList<HospetRoad> roads, HospetSide? tiedFront = null)
    {
        if (roads.Count == 0) throw new ArgumentException("Select at least one road frontage.");
        if (roads.Select(road => road.Side).Distinct().Count() != roads.Count ||
            roads.Any(road => !Enum.IsDefined(road.Side) || road.Width <= 0 || road.BoundaryFromCentre is <= 0))
            throw new ArgumentException("Road sides must be distinct, with positive widths and centreline distances.");
        if (roads.FirstOrDefault(road => !LinesFor(road.Width).Contains(road.Line)) is { } mismatch)
            throw new ArgumentException($"The {mismatch.Side} road classification does not apply to a {mismatch.Width:0.##} m road. Choose a classification of the same width, or width-based.");
        var widest = roads.Max(road => road.Width);
        if (roads.Count(road => road.Width == widest) > 1 &&
            !roads.Any(road => road.Width == widest && road.Side == tiedFront))
            throw new ArgumentException("Choose the primary front among the tied widest roads.");
        return roads.OrderByDescending(road => road.Width).ThenByDescending(road => road.Side == tiedFront)
            .ThenBy(road => road.Side).ToArray();
    }

    public static (decimal Frontage, decimal Depth) SiteDimensions(
        decimal northSouth, decimal eastWest, HospetSide front) =>
        front is HospetSide.North or HospetSide.South ? (eastWest, northSouth) : (northSouth, eastWest);

    public static HospetBoundary[] SiteSetbacks(HospetUse use, decimal lengthNorthSouth, decimal breadthEastWest,
        decimal height, IReadOnlyList<HospetRoad> roads, HospetSide? tiedFront = null, bool rightGarage = false)
    {
        var ordered = OrderRoads(roads, tiedFront);
        var primary = ordered[0].Side;
        var (frontage, depth) = SiteDimensions(lengthNorthSouth, breadthEastWest, primary);
        var main = Setbacks(use, depth, frontage, height);
        return Enum.GetValues<HospetSide>().Select(side =>
        {
            var relative = ((int)side - (int)primary + 4) % 4;
            var rank = Array.FindIndex(ordered, road => road.Side == side);
            if (rank < 0)
            {
                var (role, setback) = relative switch
                {
                    1 => ("Left", main.Left), 2 => ("Rear", main.Rear),
                    _ => ("Right", Math.Max(main.Right, rightGarage && main.Table == 1 ? 3 : 0))
                };
                return new HospetBoundary(side, role, setback, null, setback, false);
            }

            var road = ordered[rank];
            var (roadFrontage, roadDepth) = SiteDimensions(lengthNorthSouth, breadthEastWest, side);
            var front = Setbacks(use, roadDepth, roadFrontage, height).Front;
            if (relative == 3 && rightGarage && main.Table == 1) front = Math.Max(front, 3);
            var line = BuildingLine(road);
            var effective = line.HasValue ? Math.Max(front, line.Value - (road.BoundaryFromCentre ?? road.Width / 2)) : front;
            return new HospetBoundary(side, rank switch { 0 => "Front", 1 => "Front 2", _ => "Road front" },
                front, line, effective, line.HasValue && !road.BoundaryFromCentre.HasValue);
        }).ToArray();
    }
    // Table 1 uses independent depth and width bands. Each row lists the pairs
    // in residential, commercial, and public/utility order.
    internal static readonly decimal[,] DepthPairs =
    {
        { 1, 0, 1, 0, 1.5m, 0 }, { 1, 1, 1.5m, 0, 1.5m, 1.5m },
        { 1, 1, 1.5m, 1, 2, 1.5m }, { 1.5m, 1, 2, 1.5m, 2.5m, 1.5m },
        { 2, 1.5m, 2.5m, 2, 3, 2 }, { 2.5m, 2, 3, 2.5m, 3.5m, 2.5m }
    };
    internal static readonly decimal[,] WidthPairs =
    {
        { 0, 1, 0, 0, 0, 1 }, { 1, 1, 0, 1, 1, 1.5m },
        { 1, 1, 1, 1.5m, 1.5m, 1.75m }, { 1.5m, 2, 1.5m, 2, 1.75m, 2.5m },
        { 2, 3, 2, 2.5m, 2.5m, 3 }, { 2.5m, 3, 2.5m, 3, 3, 4 }
    };
    internal static readonly decimal[,] Far =
    {
        { 1.50m, 1.25m, 1.25m }, { 1.75m, 1.50m, 1.50m }, { 2, 1.75m, 1.75m },
        { 2.25m, 2, 2 }, { 2.50m, 2.25m, 2.25m }
    };
    internal static readonly decimal[,] Coverage =
    {
        { 70, 65, 60 }, { 70, 65, 55 }, { 65, 60, 55 }, { 60, 55, 50 }, { 60, 55, 50 }
    };

    public static (decimal Front, decimal Rear, decimal Left, decimal Right, int Table) Setbacks(
        HospetUse use, decimal depth, decimal width, decimal height, bool rightGarage = false)
    {
        if (use == HospetUse.Mixed)
        {
            // Commercial with dwellings: the larger of the residential and commercial distance on every side.
            var home = Setbacks(HospetUse.Residential, depth, width, height, rightGarage);
            var shop = Setbacks(HospetUse.Commercial, depth, width, height, rightGarage);
            return (Math.Max(home.Front, shop.Front), Math.Max(home.Rear, shop.Rear),
                Math.Max(home.Left, shop.Left), Math.Max(home.Right, shop.Right), home.Table);
        }
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(depth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var column = UseIndex(use) * 2;
        if (height > 15)
        {
            var allSides = height switch
            {
                <= 18 => 4.5m, <= 21 => 5, <= 24 => 6, <= 27 => 7, <= 30 => 8,
                <= 35 => 9, <= 40 => 10, <= 45 => 11, <= 50 => 12, _ => 13
            };
            return (allSides, allSides, allSides, allSides, 2);
        }

        var frontRear = DimensionBand(depth);
        var sides = DimensionBand(width);
        return (DepthPairs[frontRear, column], DepthPairs[frontRear, column + 1],
            WidthPairs[sides, column], Math.Max(WidthPairs[sides, column + 1], rightGarage ? 3 : 0), 1);
    }

    public static (decimal Far, decimal CoveragePercent, decimal FloorArea, decimal Footprint,
        int FarRow, int CoverageRow) Development(HospetUse use, decimal area, decimal roadWidth)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(area);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(roadWidth);
        var row = area switch { <= 240 => 0, <= 500 => 1, <= 750 => 2, <= 1000 => 3, _ => 4 };
        var roadRow = roadWidth switch { <= 6 => 0, <= 9 => 1, < 12 => 2, < 18 => 3, _ => 4 };
        var farRow = Math.Min(row, roadRow);
        // Commercial with dwellings takes the lower of the residential and commercial FAR and coverage.
        var columns = use == HospetUse.Mixed ? new[] { 0, 1 } : [UseIndex(use)];
        var far = columns.Min(column => Far[farRow, column]);
        var coverage = columns.Min(column => Coverage[row, column]);
        return (far, coverage, area * far, area * (coverage / 100), farRow + 1, row + 1);
    }

    /// <summary>Compares the Table 3 values with the requested relative-increase scenario.</summary>
    public static (decimal Far, decimal CoveragePercent, decimal FloorArea, decimal Footprint,
        decimal ScenarioFar, decimal ScenarioCoveragePercent, decimal ScenarioFloorArea, decimal ScenarioFootprint)
        DeviationScenario(HospetUse use, decimal area, decimal roadWidth)
    {
        const decimal farFactor = 1.05m;
        const decimal coverageFactor = 1.20m;
        var baseline = Development(use, area, roadWidth);
        return (baseline.Far, baseline.CoveragePercent, baseline.FloorArea, baseline.Footprint,
            baseline.Far * farFactor, baseline.CoveragePercent * coverageFactor,
            baseline.FloorArea * farFactor, baseline.Footprint * coverageFactor);
    }

    public static (decimal CarSpaces, decimal CarArea, decimal ScooterCycleArea) Parking(
        HospetParkingUse use, decimal basis, decimal largeDwellings = 0, decimal dwellings = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(basis);
        ArgumentOutOfRangeException.ThrowIfNegative(largeDwellings);
        ArgumentOutOfRangeException.ThrowIfNegative(dwellings);
        if ((use is HospetParkingUse.Multifamily or HospetParkingUse.Lodging or HospetParkingUse.Hospital
                or HospetParkingUse.NursingHome or HospetParkingUse.Assembly or HospetParkingUse.Hostel)
            && (basis != decimal.Truncate(basis) || largeDwellings != decimal.Truncate(largeDwellings))
            || use == HospetParkingUse.Mixed && (dwellings != decimal.Truncate(dwellings) || largeDwellings != decimal.Truncate(largeDwellings)))
            throw new ArgumentException("Enter whole counts for this occupancy.");

        var spaces = use switch
        {
            HospetParkingUse.Multifamily => decimal.Ceiling(basis / 2) + largeDwellings,
            HospetParkingUse.Lodging => decimal.Ceiling(basis / 8),
            HospetParkingUse.Hospital => decimal.Ceiling(basis / 15),
            HospetParkingUse.NursingHome => decimal.Ceiling(basis / 7),
            HospetParkingUse.Assembly => decimal.Ceiling(basis / 50),
            HospetParkingUse.Government => decimal.Ceiling(basis / 150),
            HospetParkingUse.Shop when basis <= 100 => 0,
            HospetParkingUse.Retail or HospetParkingUse.Shop or HospetParkingUse.Office => decimal.Ceiling(basis / 100),
            HospetParkingUse.Educational or HospetParkingUse.Industrial => decimal.Ceiling(basis / 200),
            HospetParkingUse.Storage => decimal.Ceiling(Math.Min(basis, 500) / 100) +
                decimal.Ceiling(Math.Max(0, basis - 500) / 200),
            HospetParkingUse.KalyanaMantapa => decimal.Ceiling(basis / 30),
            HospetParkingUse.Restaurant => decimal.Ceiling(basis / 75),
            HospetParkingUse.Hostel => decimal.Ceiling(basis / 15),
            // Shop carpet area (100 m² exception) plus the dwellings, as for multi-family.
            HospetParkingUse.Mixed => (basis <= 100 ? 0 : decimal.Ceiling(basis / 100)) +
                (dwellings + largeDwellings == 0 ? 0 : decimal.Ceiling(dwellings / 2) + largeDwellings),
            _ => throw new ArgumentOutOfRangeException(nameof(use))
        };
        var carArea = spaces * 12.5m;
        if (use is HospetParkingUse.Hospital or HospetParkingUse.NursingHome)
            carArea = Math.Max(carArea, 195);
        return (spaces, carArea, carArea * 0.25m);
    }

    private static int DimensionBand(decimal value) =>
        value switch { <= 6 => 0, <= 9 => 1, <= 12 => 2, <= 18 => 3, <= 24 => 4, _ => 5 };

    private static int UseIndex(HospetUse use) => use switch
    {
        HospetUse.Residential => 0, HospetUse.Commercial => 1, HospetUse.PublicAndUtility => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(use))
    };
}
