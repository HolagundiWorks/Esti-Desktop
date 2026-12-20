namespace Esti.Domain;

public enum RegionalPlanningArea { Belagavi, HubballiDharwad }
public enum RegionalBuildingUse { House, Retail, Office, Restaurant, Apartments, Mixed }

public sealed record RegionalZoningResult(decimal Far, decimal Coverage, BengaluruSetbacks Setbacks,
    decimal? CarSpaces, decimal CarBayArea, string Reference, decimal PremiumFar = 0);

public static class RegionalZoning
{
    // Belgaum Revision II, Table 4. Residential and commercial share these columns.
    internal static readonly decimal[,] BelgaumFar =
    {
        { 1, 1.25m, 1.50m, 1.50m, 1.50m },
        { 1.25m, 1.50m, 1.75m, 1.75m, 1.75m },
        { 1.50m, 1.75m, 2m, 2.25m, 2.50m },
        { 1.50m, 2m, 2.25m, 2.50m, 2.75m },
        { 1.50m, 2m, 2.50m, 2.75m, 3m }
    };

    internal static readonly (decimal Front, decimal Rear, decimal Left, decimal Right)[] BelgaumResidential =
        [(1, 0, 0, 1), (1, 1, 1, 1), (1.5m, 1, 1, 1.5m), (2, 1.5m, 1.25m, 2.5m),
         (2.5m, 2, 2, 3), (3.5m, 2.5m, 2.5m, 3.5m)];

    internal static readonly (decimal Front, decimal Rear, decimal Left, decimal Right)[] BelgaumCommercial =
        [(1, 0, 0, 0), (1, 0, 0, 1), (1.5m, 1, 1, 1.5m), (2, 1.5m, 1.25m, 2.25m),
         (2.25m, 2, 1.75m, 2.75m), (3.25m, 2.5m, 2.25m, 3.25m)];

    internal static readonly (decimal Height, decimal Setback)[] BelagaviHeightBands =
        [(18, 5), (21, 6), (24, 7), (27, 8), (30, 9), (33, 10), (36, 11), (40, 12), (45, 13), (50, 14)];

    internal static readonly (decimal Height, decimal Setback)[] HubballiHeightBands =
        [(18, 6), (21, 7), (24, 8), (27, 9), (30, 10), (35, 11), (40, 12), (45, 13), (50, 14)];

    public static IReadOnlyList<RegionalBuildingUse> Uses(RegionalPlanningArea city, bool commercialZone, decimal area, decimal road,
        bool primaryArea = true)
    {
        if (area <= 0 || road <= 0) return [];
        // Belagavi's residential zone permits only neighbourhood shops up to 20 m², so it offers no mixed development.
        // Hubballi–Dharwad allows commercial ancillary use in Residential (Mixed), which is Zone A, on a 15 m road for a plot
        // up to 240 m² and an 18 m road for a plot above 240 m² up to 1000 m² (Master Plan Revision II, clause 11.2, Table 11-2).
        if (!commercialZone)
        {
            var ancillary = city == RegionalPlanningArea.HubballiDharwad && primaryArea &&
                (area <= 240 ? road >= 15 : area <= 1000 && road >= 18);
            return city == RegionalPlanningArea.Belagavi || road >= 9
                ? [RegionalBuildingUse.House, RegionalBuildingUse.Apartments, .. ancillary ? [RegionalBuildingUse.Mixed] : Array.Empty<RegionalBuildingUse>()]
                : [RegionalBuildingUse.House];
        }
        // Restrict the standard commercial workflow to public roads at least 9 m wide.
        if (road < 9) return [];
        return city == RegionalPlanningArea.Belagavi || road >= 12 && area >= 300
            ? [RegionalBuildingUse.Retail, RegionalBuildingUse.Office, RegionalBuildingUse.Restaurant, RegionalBuildingUse.Mixed]
            : [RegionalBuildingUse.Retail, RegionalBuildingUse.Restaurant, RegionalBuildingUse.Mixed];
    }

    public static RegionalZoningResult Calculate(RegionalPlanningArea city, RegionalBuildingUse use, bool primaryArea,
        decimal area, decimal depth, decimal width, decimal road, decimal height, decimal line, decimal? parkingFloorArea,
        decimal apartmentSmall = 0, decimal apartmentRegular = 0, decimal apartmentAdditional = 0)
    {
        if (Math.Min(Math.Min(area, road), Math.Min(depth, width)) <= 0 || height <= 0 || line < 0)
            throw new ArgumentException("Enter positive dimensions, area, height and public road width.");
        var residential = use is RegionalBuildingUse.House or RegionalBuildingUse.Apartments;
        // Calculate does not know the mapped zone: the screen offers Mixed in a residential zone only where Uses() allows it.
        if (!Uses(city, !residential, area, road, primaryArea).Contains(use))
            throw new ArgumentException("The proposal requires separate plot and road-width review.");
        if (!residential && parkingFloorArea is not > 0)
            throw new ArgumentException("Enter the floor area assessed for parking.");
        if (city == RegionalPlanningArea.Belagavi)
        {
            // Table 4 bands are half-open: "within 6 m", "6 m & above within 9 m", "9 m & above within 12 m", and so on.
            var roadBand = road switch { < 6 => 0, < 9 => 1, < 12 => 2, < 15 => 3, _ => 4 };
            var areaBand = roadBand < 2 ? area switch { <= 150 => 0, <= 300 => 1, _ => 2 } :
                area switch { <= 150 => 0, <= 300 => 1, <= 450 => 2, <= 750 => 3, _ => 4 };
            // Mixed development has shops on the ground floor, so the commercial rows apply to the whole building
            // (Belgaum Master Plan Part VII, clause 1(b)).
            var mixed = use == RegionalBuildingUse.Mixed;
            var table = residential ? BelgaumResidential : BelgaumCommercial;
            var d = table[BelgaumBand(depth)];
            var w = table[BelgaumBand(width)];
            var setbacks = new BengaluruSetbacks(Math.Max(d.Front, line), d.Rear, w.Left, w.Right);
            if (height > 15) setbacks = HeightSetbacks(height, line, BelagaviHeightBands);
            var rate = use == RegionalBuildingUse.Restaurant ? 50 : 75;
            decimal? parking = use == RegionalBuildingUse.Apartments ? ApartmentSpaces(apartmentSmall, apartmentRegular, 0) :
                parkingFloorArea is not decimal amount || residential ? null :
                (amount <= 100 ? 0 : decimal.Ceiling(amount / rate - .5m)) + (mixed ? DwellingSpaces(apartmentSmall, apartmentRegular, 0) : 0);
            return new(BelgaumFar[roadBand, areaBand] + (primaryArea ? 0 : .25m), 75, setbacks, parking,
                (parking ?? 0) * 18, $"Belgaum Master Plan 2021 Revision II · Tables {(height > 15 ? 3 : 2)}, 4 and 11");
        }

        if (area > 4000 || residential && road < 9)
            throw new ArgumentException("This workflow covers plots up to 4,000 m². Residential access below 9 m requires separate height and storey review.");
        var plotBand = area switch { <= 250 => 0, <= 500 => 1, _ => 2 };
        var accessBand = road switch { < 9 => 0, < 12 => 1, _ => 2 };
        var coverage = (residential ? new[] { 75m, 65m, 55m } : [80m, 75m, 65m])[plotBand];
        var far = ((residential, primaryArea) switch
        {
            (true, true) => new[] { 1.75m, 2m, 2.5m },
            (true, false) => [2m, 2.5m, 2.75m],
            (false, true) => [1.75m, 2.25m, 2.50m],
            _ => [2m, 2.50m, 2.75m]
        })[Math.Min(plotBand, accessBand)];
        var front = depth <= 10 ? 1 : depth * .12m;
        var rear = depth switch { <= 7 => 0, <= 10 => .5m, _ => Math.Max(1, depth * .08m) };
        var left = width switch { <= 7 => 0, <= 10 => .75m, _ => Math.Max(1, width * .08m) };
        var right = width <= 10 ? .75m : Math.Max(1, width * .08m);
        if (use == RegionalBuildingUse.Apartments &&
            (area <= 400 && height > 12 || height > 15 && (area <= 1000 || road < 12)))
            throw new ArgumentException("The apartment proposal exceeds the height permitted for its plot and road band in Table 11-1(A).");
        decimal? spaces = use == RegionalBuildingUse.Apartments ? ApartmentSpaces(apartmentSmall, apartmentRegular, apartmentAdditional) :
            parkingFloorArea is not decimal floor || residential ? null :
            decimal.Ceiling(floor / (use == RegionalBuildingUse.Retail ? 75 : 50)) +
                (use == RegionalBuildingUse.Mixed ? DwellingSpaces(apartmentSmall, apartmentRegular, apartmentAdditional) : 0);
        var apartments = use == RegionalBuildingUse.Apartments;
        var specialApartmentBand = apartments && height <= 15;
        var hubballiSetbacks = height >= 15 && !specialApartmentBand ? HeightSetbacks(height, line, HubballiHeightBands) :
            (height > 12 && !specialApartmentBand || apartments && area > 1000)
                ? new BengaluruSetbacks(Math.Max(Math.Max(front, line), 4), Math.Max(rear, 4), Math.Max(left, 4), Math.Max(right, 4)) :
            new BengaluruSetbacks(Math.Max(front, line), rear, left, right);
        return new(far, coverage, hubballiSetbacks, spaces,
            (spaces ?? 0) * 13.75m, $"Hubballi–Dharwad Master Plan 2031 Revision II · Tables {(specialApartmentBand ? "11-1(A)" : height > 12 ? "10-3 (as amended)" : "10-1")}, 11-1, 11-3 and 11-10",
            plotBand == 2 && accessBand == 2 ? .25m : 0m);
    }

    /// <summary>Spaces for the dwellings in a mixed development; none when no dwellings are entered.</summary>
    private static decimal DwellingSpaces(decimal small, decimal regular, decimal additional) =>
        small + regular + additional == 0 ? 0 : ApartmentSpaces(small, regular, additional);

    private static decimal ApartmentSpaces(decimal small, decimal regular, decimal additional)
    {
        if (small < 0 || regular < 0 || additional < 0 || small + regular + additional == 0 ||
            small != decimal.Truncate(small) || regular != decimal.Truncate(regular) || additional != decimal.Truncate(additional))
            throw new ArgumentException("Enter whole dwelling counts and any confirmed parking spaces for the larger units.");
        return decimal.Ceiling(small / 2) + regular + additional;
    }

    private static int BelgaumBand(decimal dimension) => dimension switch
    {
        <= 7 => 0, <= 10 => 1, <= 13 => 2, <= 19 => 3, <= 25 => 4, _ => 5
    };

    private static BengaluruSetbacks HeightSetbacks(decimal height, decimal line, (decimal Height, decimal Setback)[] bands)
    {
        var band = Array.FindIndex(bands, row => height <= row.Height);
        var setback = band < 0 ? 16 : bands[band].Setback;
        return new(Math.Max(setback, line), setback, setback, setback);
    }
}
