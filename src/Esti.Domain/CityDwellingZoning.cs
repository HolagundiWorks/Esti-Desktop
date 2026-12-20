namespace Esti.Domain;

public enum CityDwellingProfile { Mysuru, Mangaluru, Tumakuru, Bidar, Karwar, GadagBetageri, Ballari, Vijayapura }

public sealed record CityDwellingResult(decimal Far, decimal? Coverage, decimal Front, decimal Rear,
    decimal Left, decimal Right, decimal? RoadCentreline, int? ParkingSpaces, decimal BayArea)
{
    public decimal Envelope(decimal depth, decimal width) =>
        Math.Max(0, depth - Front - Rear) * Math.Max(0, width - Left - Right);

    public string? MaxFloors { get; init; }
    internal CityDwellingResult WithMinimumHeightSetback(decimal minimum, decimal frontLine) =>
        minimum > 0 ? this with
        {
            Front = Math.Max(frontLine, minimum), Rear = minimum, Left = minimum, Right = minimum
        } : this;

    public decimal? Footprint(decimal depth, decimal width, decimal? surveyedNetArea = null) =>
        Coverage is decimal coverage ? Math.Min((surveyedNetArea ?? depth * width) * coverage / 100, Envelope(depth, width)) : null;
}

public static partial class CityDwellingZoning
{
    private static readonly (decimal Width, decimal Front, decimal Centreline)[] MangaluruRoads =
    [
        (6, 1.5m, 4.5m), (7.5m, 2, 5.75m), (9, 2, 6.5m), (12, 3.5m, 9.5m),
        (18, 3.5m, 12.5m), (24, 3.5m, 15.5m), (30, 4, 19), (45, 6, 28.5m), (60, 6, 36)
    ];

    public static decimal[] MangaluruProposedWidths() => MangaluruRoads.Select(road => road.Width).ToArray();

    public static CityDwellingResult Calculate(CityDwellingProfile profile, decimal depth, decimal frontage,
        decimal height, decimal existingRoad, decimal proposedRoad, decimal floorArea, decimal buildingLine, bool moderatelyDeveloped = false, decimal? originalFarArea = null, decimal? surveyedNetArea = null)
    {
        if (depth <= 0 || frontage <= 0 || height <= 0 || existingRoad <= 0 || ((profile is CityDwellingProfile.Mysuru or CityDwellingProfile.Mangaluru) && floorArea <= 0) || buildingLine < 0)
            throw new ArgumentException("Enter positive site dimensions, building height, road width and dwelling floor area.");
        var area = surveyedNetArea ?? depth * frontage;
        if (area <= 0) throw new ArgumentException("Enter a positive surveyed net plot area.");
        return profile switch
        {
            CityDwellingProfile.Mysuru => Mysuru(depth, frontage, area, height, existingRoad, floorArea, buildingLine, originalFarArea ?? area),
            CityDwellingProfile.Mangaluru => Mangaluru(frontage, area, height, existingRoad, proposedRoad, floorArea, buildingLine),
            CityDwellingProfile.Tumakuru => Tumakuru(depth, frontage, area, height, existingRoad, buildingLine),
            CityDwellingProfile.Bidar => Bidar(depth, frontage, area, height, existingRoad, buildingLine),
            CityDwellingProfile.Karwar => Karwar(depth, frontage, area, height, existingRoad, buildingLine),
            CityDwellingProfile.GadagBetageri => Gadag(depth, frontage, area, height, existingRoad, buildingLine),
            CityDwellingProfile.Ballari => Ballari(depth, frontage, area, height, existingRoad, buildingLine),
            CityDwellingProfile.Vijayapura => Vijayapura(depth, frontage, area, height, existingRoad, buildingLine, moderatelyDeveloped),
            _ => throw new ArgumentOutOfRangeException(nameof(profile))
        };
    }

    private static CityDwellingResult Mysuru(decimal depth, decimal width, decimal area, decimal height,
        decimal road, decimal floorArea, decimal line, decimal farArea)
    {
        if (area > 4000 || farArea > 4000 || farArea < area || height > 11.5m && road < 9)
            throw new ArgumentException("Mysuru requires a separate review above 4,000 m² or above 11.5 m with a road narrower than 9 m.");
        var areaBand = Band(area, [360, 1000, 2000]);
        var farBand = Band(farArea, [360, 1000, 2000]);
        var roadBand = road <= 12 ? 0 : road <= 18 ? 1 : road <= 24 ? 2 : 3;
        decimal[] far = [1.50m, 1.75m, 2.25m, 2.50m];
        decimal[] coverage = [75, 65, 60, 55];
        var front = depth <= 9 ? 1 : Math.Max(1, depth * .12m);
        var rear = depth <= 6 ? 0 : depth <= 9 ? 1 : Math.Max(1, depth * .08m);
        var right = width <= 9 ? 1 : Math.Max(1, width * .08m);
        var left = width <= 6 ? 0 : right;
        // Table 7-1 12(a) and its note: an additional bay for the remainder above half the increment.
        var extra = Math.Max(0, floorArea - 150);
        var parking = floorArea < 100 ? 0 : 1 + (int)(extra / 100) + (extra % 100 > 50 ? 1 : 0);
        return new CityDwellingResult(far[Math.Min(farBand, roadBand)], coverage[areaBand], Math.Max(front, line),
            rear, left, right, null, parking, 13.75m)
            .WithMinimumHeightSetback(height <= 11.5m ? 0 : height <= 15 ? 5 : TallBand(height), line);
    }

    private static CityDwellingResult Tumakuru(decimal depth, decimal width, decimal area, decimal height,
        decimal road, decimal line)
    {
        if (area > 5000)
            throw new ArgumentException("Tumakuru standard plot screening is limited to 5,000 m².");
        var areaBand = area <= 250 ? 0 : area <= 1000 ? 1 : 2;
        var roadBand = road <= 9 ? 0 : road <= 12 ? 1 : 2;
        decimal[] far = [1.50m, 2.00m, 2.50m];
        decimal[] coverage = [70, 65, 55];
        var front = depth <= 9 ? 1 : depth * .12m;
        var rear = depth <= 6 ? 0 : depth <= 9 ? .50m : depth * .08m;
        var right = width <= 9 ? .50m : width * .08m;
        var left = width <= 6 ? 0 : right;
        return new CityDwellingResult(far[Math.Min(areaBand, roadBand)], coverage[areaBand], Math.Max(front, line),
            rear, left, right, null, null, 13.75m)
            .WithMinimumHeightSetback(height <= 11.5m ? 0 : height <= 15 ? 5 : TallBand(height, 13, 15), line);
    }

    private static CityDwellingResult Mangaluru(decimal width, decimal area, decimal height,
        decimal existingRoad, decimal proposedRoad, decimal floorArea, decimal line)
    {
        if (proposedRoad < existingRoad || proposedRoad >= 2 * existingRoad)
            throw new ArgumentException("This Mangaluru screen covers standard frontages without the double-width widening provision.");
        if (existingRoad < 6 || height >= 18 && (existingRoad < 9 || proposedRoad < 12) || height >= 15 && existingRoad <= 6 ||
            height >= 12 && proposedRoad < 9 || height < 12 && proposedRoad < 6)
            throw new ArgumentException("The road dimensions do not meet the screened access conditions. Check sections 8.7 and 12.");
        var road = MangaluruRoads.SingleOrDefault(item => item.Width == proposedRoad);
        if (road.Width == 0)
            throw new ArgumentException("Choose a proposed road width listed in Table 3.");
        // Use only the standard Table 1 existing-width bands. Under-width and special access cases go to review.
        var far = existingRoad >= 12 && proposedRoad >= 12 ? 2.10m :
            existingRoad >= 9 && proposedRoad >= 12 ? 1.90m :
            existingRoad >= 9 && proposedRoad >= 9 ? 1.60m :
            proposedRoad >= 9 ? 1.50m : 1.40m;
        if (area == 250 && height < 7)
            throw new ArgumentException("Table 4 omits exactly 250 m² at heights below 7 m. Confirm the applicable setback.");
        var (front, side, coverage) = height switch
        {
            < 7 => (area < 250 ? 1.5m : 2m, 1m, 75m),
            < 10 => (2m, 1.5m, 75m),
            < 12 => (3m, 2.5m, 70m),
            < 15 => (4m, 3m, 70m),
            < 18 => (5m, 5m, 65m),
            < 21 => (5m, 6m, 65m),
            < 24 => (6m, 7m, 60m),
            < 27 => (6m, 8m, 60m),
            < 30 => (7m, 9m, 55m),
            < 35 => (7m, 10m, 55m),
            < 40 => (8m, 11m, 50m),
            < 45 => (8m, 12m, 50m),
            < 50 => (9m, 13m, 45m),
            < 55 => (9m, 14m, 40m),
            _ => (10m, 16m, 35m)
        };
        // Require a matched area/road case in the equivalence table before publishing a base FAR.
        var requiredProposed = area <= 2000 ? 6 : area <= 4000 ? 9 : 12;
        var requiredExisting = area <= 3000 ? 6 : 9;
        if (proposedRoad < requiredProposed || existingRoad < requiredExisting)
            throw new ArgumentException("The Table 1 frontage is below the standard width for this plot. Confirm reduced FAR with the authority.");
        var sideSetback = height < 18 && area < 125 && width < 7 ? width * .10m : side;
        int? parking = floorArea == 100 ? null : floorArea < 100 ? 0 : floorArea <= 200 ? 1 : 2;
        return new CityDwellingResult(far, coverage, Math.Max(Math.Max(front, road.Front), line), side, sideSetback, sideSetback,
            road.Centreline, parking, 12.50m);
    }
}
