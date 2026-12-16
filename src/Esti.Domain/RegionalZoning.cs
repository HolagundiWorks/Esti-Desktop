namespace Esti.Domain;

public enum RegionalPlanningArea { Belagavi, HubballiDharwad }
public enum RegionalBuildingUse { House, Retail, Office, Restaurant }

public sealed record RegionalZoningResult(decimal Far, decimal Coverage, BengaluruSetbacks Setbacks,
    decimal? CarSpaces, decimal CarBayArea, string Reference);

public static class RegionalZoning
{
    // Belgaum Revision II, Table 4. Residential and commercial share these columns.
    private static readonly decimal[,] BelgaumFar =
    {
        { 1, 1.25m, 1.50m, 1.50m, 1.50m },
        { 1.25m, 1.50m, 1.75m, 1.75m, 1.75m },
        { 1.50m, 1.75m, 2m, 2.25m, 2.50m },
        { 1.50m, 2m, 2.25m, 2.50m, 2.75m },
        { 1.50m, 2m, 2.50m, 2.75m, 3m }
    };

    private static readonly (decimal Front, decimal Rear, decimal Left, decimal Right)[] BelgaumResidential =
        [(1, 0, 0, 1), (1, 1, 1, 1), (1.5m, 1, 1, 1.5m), (2, 1.5m, 1.25m, 2.5m),
         (2.5m, 2, 2, 3), (3.5m, 2.5m, 2.5m, 3.5m)];

    private static readonly (decimal Front, decimal Rear, decimal Left, decimal Right)[] BelgaumCommercial =
        [(1, 0, 0, 0), (1, 0, 0, 1), (1.5m, 1, 1, 1.5m), (2, 1.5m, 1.25m, 2.25m),
         (2.25m, 2, 1.75m, 2.75m), (3.25m, 2.5m, 2.25m, 3.25m)];

    public static IReadOnlyList<RegionalBuildingUse> Uses(RegionalPlanningArea city, bool commercialZone, decimal area, decimal road)
    {
        if (area <= 0 || road <= 0) return [];
        if (!commercialZone) return [RegionalBuildingUse.House];
        // Restrict the standard commercial workflow to public roads at least 9 m wide.
        if (road < 9) return [];
        return city == RegionalPlanningArea.Belagavi || road >= 12 && area >= 300
            ? [RegionalBuildingUse.Retail, RegionalBuildingUse.Office, RegionalBuildingUse.Restaurant]
            : [RegionalBuildingUse.Retail, RegionalBuildingUse.Restaurant];
    }

    public static RegionalZoningResult Calculate(RegionalPlanningArea city, RegionalBuildingUse use, bool primaryArea,
        decimal area, decimal depth, decimal width, decimal road, decimal height, decimal line, decimal? parkingFloorArea)
    {
        if (Math.Min(Math.Min(area, road), Math.Min(depth, width)) <= 0 || height <= 0 || line < 0)
            throw new ArgumentException("Enter positive dimensions, area, height and public road width.");
        var residential = use == RegionalBuildingUse.House;
        if (!Uses(city, !residential, area, road).Contains(use))
            throw new ArgumentException("The proposal requires separate plot and road-width review.");
        if (!residential && parkingFloorArea is not > 0)
            throw new ArgumentException("Enter the floor area assessed for parking.");
        if (city == RegionalPlanningArea.Belagavi)
        {
            if (height > 15) throw new ArgumentException("Use the authority’s Table 3 review for proposals above 15 m.");
            var roadBand = road switch { <= 6 => 0, <= 9 => 1, <= 12 => 2, <= 15 => 3, _ => 4 };
            var areaBand = roadBand < 2 ? area switch { <= 150 => 0, <= 300 => 1, _ => 2 } :
                area switch { <= 150 => 0, <= 300 => 1, <= 450 => 2, <= 750 => 3, _ => 4 };
            var table = residential ? BelgaumResidential : BelgaumCommercial;
            var d = table[BelgaumBand(depth)];
            var w = table[BelgaumBand(width)];
            var setbacks = new BengaluruSetbacks(Math.Max(d.Front, line), d.Rear, w.Left, w.Right);
            var rate = use == RegionalBuildingUse.Restaurant ? 50 : 75;
            decimal? parking = parkingFloorArea is not decimal amount || residential ? null :
                amount <= 100 ? 0 : decimal.Ceiling(amount / rate - .5m);
            return new(BelgaumFar[roadBand, areaBand] + (primaryArea ? 0 : .25m), 75, setbacks, parking,
                (parking ?? 0) * 18, "Belgaum Master Plan 2021 Revision II · Tables 2, 4 and 11");
        }

        if (area > 4000 || height > 12 || residential && road < 9)
            throw new ArgumentException("This workflow covers Table 10-1 proposals up to 12 m and 4,000 m². Residential access below 9 m requires separate height and storey review.");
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
        decimal? spaces = parkingFloorArea is not decimal floor || residential ? null :
            decimal.Ceiling(floor / (use == RegionalBuildingUse.Retail ? 75 : 50));
        return new(far, coverage, new(Math.Max(front, line), rear, left, right), spaces,
            (spaces ?? 0) * 13.75m, "Hubballi–Dharwad Master Plan 2031 Revision II · Tables 10-1, 11-1, 11-3 and 11-10");
    }

    private static int BelgaumBand(decimal dimension) => dimension switch
    {
        <= 7 => 0, <= 10 => 1, <= 13 => 2, <= 19 => 3, <= 25 => 4, _ => 5
    };
}
