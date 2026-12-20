namespace Esti.Domain;

public enum KarnatakaBuildingUse
{
    SingleDwelling, MultipleDwellings, GroupHousing, Retail, PrivateOffice, PublicOffice, Restaurant,
    Hotel, StarHotel, HigherStarHotel, School, College, PrivateHospital, PublicHospital, NursingHome,
    AssemblyHall, CommunityHall, MarriageHall, Stadium, Warehouse, Industrial, MixedDevelopment
}

public sealed record KarnatakaRoad(HospetSide Side, decimal Width, decimal BuildingLine);
public sealed record KarnatakaCourtyard(decimal Width, decimal Depth, decimal HighestWall);
public sealed record KarnatakaZoningResult(decimal PlotArea, decimal? Far, decimal? Coverage,
    decimal MinimumRoadWidth, decimal? HeightLimit, string? Floors, string? ParkingLocation,
    IReadOnlyDictionary<HospetSide, decimal> Setbacks, decimal Envelope, decimal? CarBays,
    string Source, IReadOnlyList<string> Findings);

public static class KarnatakaZoning
{
    public const string Gazette = "UDD 16 TTP 2023 (E) · Karnataka Gazette, 19 May 2025";
    public const string SourceUrl = "https://mangaluru.adtcp.gov.in/en/government-notifications";
    public const decimal BayArea = 2.5m * 5.5m;

    internal static readonly (decimal Height, decimal Setback, decimal Road)[] HighRise =
        [(18, 6, 12), (21, 7, 12), (24, 8, 15), (27, 9, 15), (30, 10, 18),
         (35, 11, 18), (40, 12, 24), (45, 13, 24), (50, 14, 30), (55, 16, 30)];

    internal static readonly (decimal Area, decimal Front, decimal Other, decimal Far, decimal Road)[] Industrial =
        [(255, 3, 1.5m, 1.50m, 9), (510, 3, 2.5m, 1.50m, 9), (1020, 4.5m, 3, 1.75m, 12),
         (2025, 8, 4.5m, 1.75m, 12), (4050, 9, 6, 2, 12), (8100, 10, 8, 2, 12),
         (12200, 10, 8, 2.25m, 18), (decimal.MaxValue, 10, 8, 2.50m, 18)];

    public static KarnatakaZoningResult Calculate(bool outsidePlanningArea, KarnatakaBuildingUse use,
        decimal northSouth, decimal eastWest, decimal height, IEnumerable<KarnatakaRoad> frontages,
        HospetSide? preferredFront, decimal? parkingInput, decimal? additionalParkingInput, bool swapSideSetbacks = false,
        KarnatakaCourtyard? courtyard = null, decimal? surveyedNetArea = null)
    {
        if (!outsidePlanningArea) throw new ArgumentException("Confirm that the site is outside a declared Local Planning Area.");
        if (!Enum.IsDefined(use) || northSouth <= 0 || eastWest <= 0 || height <= 0)
            throw new ArgumentException("Select a building use and enter positive dimensions and height.");
        var roads = frontages.OrderByDescending(road => road.Width)
            .ThenByDescending(road => road.Side == preferredFront).ToArray();
        if (roads.Length == 0 || roads.Any(road => !Enum.IsDefined(road.Side) || road.Width <= 0 || road.BuildingLine < 0)
            || roads.Select(road => road.Side).Distinct().Count() != roads.Length)
            throw new ArgumentException("Enter a positive road width for each applicable boundary and a non-negative building line.");
        if (preferredFront.HasValue && !roads.Any(road => road.Side == preferredFront && road.Width == roads[0].Width))
            throw new ArgumentException("The preferred front must face a widest road.");
        if (roads.Length > 1 && roads[0].Width == roads[1].Width && preferredFront is null)
            throw new ArgumentException("Select the primary front when the widest roads tie.");
        if (roads.Length > 2 && roads[1].Width == roads[2].Width)
            throw new ArgumentException("Confirm the two controlling frontages with the authority when secondary roads tie.");

        var area = surveyedNetArea ?? northSouth * eastWest;
        if (area <= 0) throw new ArgumentException("Enter a positive surveyed net plot area.");
        var primary = roads[0];
        var width = primary.Width;
        var residential = use is KarnatakaBuildingUse.SingleDwelling or KarnatakaBuildingUse.MultipleDwellings
            or KarnatakaBuildingUse.GroupHousing;
        decimal front, rear, left, right;
        decimal? far = null, coverage = null, heightLimit = null;
        string? floors = null, parkingLocation = null;
        decimal minRoad = 0;
        string source;
        var findings = new List<string>();
        if (courtyard is { } court)
        {
            if (use == KarnatakaBuildingUse.Industrial || area <= 300 || court.HighestWall <= 0)
                throw new ArgumentException("Table 7 requires a non-industrial site over 300 m² and a positive courtyard wall height.");
            var minimum = Math.Max(9, court.HighestWall * court.HighestWall / 25);
            if (court.Width < 2 || court.Depth < 2 || court.Width * court.Depth < minimum)
                throw new ArgumentException($"The open courtyard needs sides of at least 2 m and an area of at least {minimum:N2} m².");
            findings.Add($"Table 7 courtyard minimum: {minimum:N2} m². Keep it open for the full building height.");
        }
        if (use == KarnatakaBuildingUse.Industrial)
        {
            var band = Array.FindIndex(Industrial, row => area <= row.Area);
            var row = Industrial[band];
            front = row.Front;
            rear = left = right = row.Other;
            minRoad = row.Road;
            source = $"Table 6 row {band + 1}";
            if (height < 15)
            {
                far = row.Far;
                coverage = 65;
            }
            else findings.Add("Confirm FAR and coverage for high-rise industrial use. Table 6 expressly supplies the setback comparison.");
        }
        else if (height >= 15)
        {
            front = rear = left = right = 0;
            source = "";
        }
        else
        {
            var narrow = width < 9;
            if (area > 4000 && (width == 9 || !residential && narrow))
                throw new ArgumentException("Confirm the applicable setback row for a site over 4,000 m² at this road width.");
            if (residential)
            {
                var band = area <= 100 ? 1 : area <= 150 ? 2 : area <= 300 ? 3 : area <= 500 ? 4 : area <= 4000 ? 5 : 6;
                (front, rear, left, right) = band switch
                {
                    1 => (1.25m, 0m, 0m, .75m),
                    2 => (1.25m, 1m, 0m, .75m),
                    3 => (1.5m, 1m, narrow ? 1m : 1.2m, narrow ? 1m : 1.2m),
                    6 => (6m, 5m, 5m, 5m),
                    _ => UniformOther(StandardFront(area, width, residential), narrow ? 1m : band == 4 ? 1.5m : 2.5m)
                };
                source = $"Table 4 row {band}";
            }
            else
            {
                var band = area <= 150 ? 1 : area <= 300 ? 2 : area <= 500 ? 3 : area <= 4000 ? 4 : 5;
                (front, rear, left, right) = band switch
                {
                    1 => (1.5m, 0m, 0m, 0m),
                    2 => (2m, 0m, 1m, 1m),
                    5 => (6m, 5m, 5m, 5m),
                    _ => UniformOther(StandardFront(area, width, residential),
                        band == 3 ? 1.5m : narrow ? 2m : 2.5m)
                };
                source = $"Table 4A row {band}";
                if (use == KarnatakaBuildingUse.MixedDevelopment)
                {
                    // Commercial with dwellings: the larger of the Table 4 and Table 4A distance on every side.
                    var homeBand = area <= 100 ? 1 : area <= 150 ? 2 : area <= 300 ? 3 : area <= 500 ? 4 : area <= 4000 ? 5 : 6;
                    var home = homeBand switch
                    {
                        1 => (1.25m, 0m, 0m, .75m),
                        2 => (1.25m, 1m, 0m, .75m),
                        3 => (1.5m, 1m, narrow ? 1m : 1.2m, narrow ? 1m : 1.2m),
                        6 => (6m, 5m, 5m, 5m),
                        _ => UniformOther(StandardFront(area, width, true), narrow ? 1m : homeBand == 4 ? 1.5m : 2.5m)
                    };
                    front = Math.Max(front, home.Item1);
                    rear = Math.Max(rear, home.Item2);
                    left = Math.Max(left, home.Item3);
                    right = Math.Max(right, home.Item4);
                    source += $" and Table 4 row {homeBand}";
                    findings.Add("Mixed development: setbacks are the larger of the dwelling and commercial rows. Confirm FAR, coverage and dwelling parking with the authority.");
                }
                if (area > 500 && use is KarnatakaBuildingUse.School or KarnatakaBuildingUse.College
                    or KarnatakaBuildingUse.PrivateHospital or KarnatakaBuildingUse.PublicHospital
                    or KarnatakaBuildingUse.NursingHome or KarnatakaBuildingUse.Warehouse)
                {
                    front = Math.Max(front, 4.5m);
                    rear = left = right = Math.Max(rear, 4.5m);
                    source += " and note 1";
                }
            }
            if (courtyard is not null)
            {
                var courtyardSetback = area <= 500 ? 1m : area <= 4000 ? 1.5m : 2.5m;
                rear = left = right = source.Contains("note 1", StringComparison.Ordinal) ? Math.Max(courtyardSetback, 4.5m) : courtyardSetback;
                source += " and Table 7";
            }
            heightLimit = narrow || residential && area <= 150 ? 11.5m : 15m;
            var basement = !narrow && area > 300;
            floors = heightLimit == 11.5m ? "Stilt + 3" : basement ? "Stilt + 4 or basement + ground + 3" : "Stilt + 4";
            parkingLocation = basement ? "Basement or stilt" : "Stilt";
            if (height >= heightLimit) findings.Add($"Proposed height must be below {heightLimit:0.##} m under {source}.");
        }

        if (height >= 15)
        {
            var band = Array.FindIndex(HighRise, row => height <= row.Height);
            var setback = band >= 0 ? HighRise[band].Setback : 16 + 2 * Math.Ceiling((height - 55) / 5);
            if (band >= 0) minRoad = Math.Max(minRoad, HighRise[band].Road);
            else findings.Add("Confirm the minimum road width above 55 m. Table 5 row 11 specifies additional setbacks only.");
            front = Math.Max(front, setback);
            rear = Math.Max(rear, setback);
            left = Math.Max(left, setback);
            right = Math.Max(right, setback);
            source = $"Table 5 row {(band < 0 ? 11 : band + 1)}" + (source.Length == 0 ? "" : $" and {source}");
            findings.Add("Confirm high-rise fire access and mechanical vertical circulation.");
        }

        var (useRoad, useArea) = use switch
        {
            KarnatakaBuildingUse.GroupHousing => (0m, 500m),
            KarnatakaBuildingUse.Hotel => (12m, 500m),
            KarnatakaBuildingUse.StarHotel => (15m, 2000m),
            KarnatakaBuildingUse.HigherStarHotel => (15m, 4000m),
            KarnatakaBuildingUse.School => (12m, 0m),
            KarnatakaBuildingUse.College => (18m, 0m),
            KarnatakaBuildingUse.NursingHome => (12m, 1000m),
            KarnatakaBuildingUse.CommunityHall => (12m, 750m),
            KarnatakaBuildingUse.MarriageHall => (18m, 2000m),
            _ => (0m, 0m)
        };
        minRoad = Math.Max(minRoad, useRoad);
        if (useRoad > 0) source += " and Table 9";
        if (width < minRoad) findings.Add($"Road width is below the {minRoad:0.##} m minimum.");
        if (area < useArea) findings.Add($"Plot area is below the {useArea:0.##} m² minimum for this use.");
        if (use is KarnatakaBuildingUse.School or KarnatakaBuildingUse.College)
            findings.Add("Confirm the minimum plot area with the competent authority under Table 9.");
        if (use == KarnatakaBuildingUse.GroupHousing)
            findings.Add("Group housing requires additional checks, including at least one-third of the taller block’s height between blocks.");
        if (area > 100) findings.Add("Check rainwater harvesting requirements under Regulation 16 and Annexure I.");

        // Rotate from the primary road. Left and right are viewed from the primary road into the plot.
        var i = (int)primary.Side;
        if (swapSideSetbacks && residential && height < 15 && area <= 150)
        {
            (left, right) = (right, left);
            findings.Add("Left and right swapped at the applicant's request, subject to approval under Table 4 note (i).");
        }
        var boundaries = new Dictionary<HospetSide, decimal>
        {
            [primary.Side] = front, [(HospetSide)((i + 1) % 4)] = left,
            [(HospetSide)((i + 2) % 4)] = rear, [(HospetSide)((i + 3) % 4)] = right
        };
        boundaries[primary.Side] = Math.Max(front, primary.BuildingLine);
        if (roads.Length > 1)
        {
            var secondary = roads[1];
            var secondaryFront = front;
            if (use != KarnatakaBuildingUse.Industrial && height < 15)
            {
                // Table 4A note 2 applies the front column separately to both road-facing sides.
                secondaryFront = StandardFront(area, secondary.Width, residential);
                if (source.Contains("note 1", StringComparison.Ordinal)) secondaryFront = Math.Max(secondaryFront, 4.5m);
            }
            boundaries[secondary.Side] = Math.Max(secondaryFront, secondary.BuildingLine);
        }
        foreach (var road in roads.Skip(2))
            boundaries[road.Side] = Math.Max(boundaries[road.Side], road.BuildingLine);
        var usableNorthSouth = Math.Max(0, northSouth - boundaries[HospetSide.North] - boundaries[HospetSide.South]);
        var usableEastWest = Math.Max(0, eastWest - boundaries[HospetSide.East] - boundaries[HospetSide.West]);
        var envelope = usableNorthSouth * usableEastWest;
        if (courtyard is not null)
        {
            if (!(courtyard.Width < usableEastWest && courtyard.Depth < usableNorthSouth
                || courtyard.Depth < usableEastWest && courtyard.Width < usableNorthSouth))
                throw new ArgumentException("The proposed courtyard does not fit inside the setback envelope.");
            envelope = Math.Max(0, envelope - courtyard.Width * courtyard.Depth);
        }
        if (envelope == 0) findings.Add("The required setbacks leave no rectangular building envelope.");

        return new(area, far, coverage, minRoad, heightLimit, floors, parkingLocation, boundaries,
            envelope, Parking(use, parkingInput, additionalParkingInput), source + " · Regulations 16–17, 21–22", findings);
    }

    public static (string Primary, string? Secondary) ParkingFields(KarnatakaBuildingUse use) => use switch
    {
        KarnatakaBuildingUse.SingleDwelling => ("Dwelling built-up area (m²)", null),
        KarnatakaBuildingUse.MultipleDwellings or KarnatakaBuildingUse.GroupHousing => ("Dwellings 101–200 m²", "Dwellings above 200 m²"),
        KarnatakaBuildingUse.Hotel or KarnatakaBuildingUse.StarHotel or KarnatakaBuildingUse.HigherStarHotel => ("Guest rooms", null),
        KarnatakaBuildingUse.School or KarnatakaBuildingUse.College => ("Administrative and public service area (m²)", "Auditorium seats"),
        KarnatakaBuildingUse.PrivateHospital or KarnatakaBuildingUse.PublicHospital or KarnatakaBuildingUse.NursingHome => ("Beds", null),
        KarnatakaBuildingUse.AssemblyHall or KarnatakaBuildingUse.Restaurant or KarnatakaBuildingUse.Stadium => ("Seats", null),
        KarnatakaBuildingUse.Warehouse => ("", null),
        KarnatakaBuildingUse.MixedDevelopment => ("Commercial area assessed for parking (m²)", null),
        _ => ("Area assessed for parking (m²)", null)
    };

    private static decimal? Parking(KarnatakaBuildingUse use, decimal? input, decimal? additional)
    {
        if (input < 0 || additional < 0) throw new ArgumentException("Parking inputs cannot be negative.");
        if (input is not decimal value || use == KarnatakaBuildingUse.Warehouse) return null;
        // Whole bays, rounding upward for preliminary capacity planning.
        return use switch
        {
            KarnatakaBuildingUse.SingleDwelling => value > 100 ? 1 : 0,
            KarnatakaBuildingUse.MultipleDwellings or KarnatakaBuildingUse.GroupHousing => additional is decimal units
                ? Math.Ceiling(Count(value) / 2) + Count(units) : null,
            KarnatakaBuildingUse.School or KarnatakaBuildingUse.College => additional is decimal seats
                ? Math.Ceiling(value / 70) + Math.Ceiling(Count(seats) / 120) : null,
            KarnatakaBuildingUse.Hotel or KarnatakaBuildingUse.StarHotel or KarnatakaBuildingUse.HigherStarHotel => Math.Ceiling(Count(value) / 6),
            KarnatakaBuildingUse.PrivateHospital or KarnatakaBuildingUse.NursingHome => Math.Ceiling(Count(value) / 20),
            KarnatakaBuildingUse.PublicHospital => Math.Ceiling(Count(value) / 30),
            KarnatakaBuildingUse.AssemblyHall => Math.Ceiling(Count(value) / 120),
            KarnatakaBuildingUse.Restaurant => Math.Ceiling(Count(value) / 60),
            KarnatakaBuildingUse.Stadium => Math.Ceiling(Count(value) / 240),
            KarnatakaBuildingUse.MarriageHall or KarnatakaBuildingUse.CommunityHall => Math.Ceiling(value / 50),
            KarnatakaBuildingUse.PublicOffice => Math.Ceiling(value / 500),
            KarnatakaBuildingUse.Industrial => Math.Ceiling(value / 400),
            _ => Math.Ceiling(value / 300)
        };
    }

    private static decimal Count(decimal value) => value == decimal.Truncate(value)
        ? value : throw new ArgumentException("Enter whole numbers for counts.");

    private static (decimal, decimal, decimal, decimal) UniformOther(decimal front, decimal other) =>
        (front, other, other, other);

    private static decimal StandardFront(decimal area, decimal roadWidth, bool residential)
    {
        if (area > 4000)
        {
            if (roadWidth == 9 || !residential && roadWidth < 9)
                throw new ArgumentException("Confirm the applicable frontage setback for a site over 4,000 m² at this road width.");
            return 6;
        }
        if (residential)
            return area <= 150 ? 1.25m : area <= 300 ? 1.5m :
                roadWidth < 9 ? 2m : roadWidth <= 18 ? 2.5m : roadWidth <= 30 ? 3m : 6m;
        return area <= 150 ? 1.5m : area <= 300 ? 2m :
            roadWidth < 9 ? 2.5m : roadWidth <= 18 ? 3m : roadWidth <= 30 ? 4.5m : 6m;
    }
}
