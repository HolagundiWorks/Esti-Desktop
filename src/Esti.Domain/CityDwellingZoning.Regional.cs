namespace Esti.Domain;

public static partial class CityDwellingZoning
{
    private static readonly decimal[] BidarDimensionLimits = [6, 9, 12, 18, 24];
    private static readonly (decimal Front, decimal Rear)[] BidarDepth =
        [(1, 0), (1, 1), (1, 1), (1.5m, 1), (2, 1.5m), (2.5m, 2)];
    private static readonly (decimal Left, decimal Right)[] BidarWidth =
        [(0, 1), (1, 1), (1, 1), (1.5m, 2), (2, 3), (2.5m, 3)];
    private static readonly (decimal Front, decimal Rear)[] GadagDepth =
        [(1, 1), (1.5m, 1), (1.75m, 1.25m), (2, 1.5m), (2.5m, 1.75m), (3.5m, 2),
         (4, 2.25m), (5, 2.75m), (5.75m, 3.5m), (7.5m, 4), (9, 4.5m)];
    private static readonly (decimal Left, decimal Right)[] GadagWidth =
        [(0, 1), (1, 1), (1, 1.5m), (1.25m, 2.5m), (1.5m, 3), (2, 3), (2.5m, 3.5m), (3, 4), (3.75m, 5), (4.5m, 6)];

    private static CityDwellingResult Bidar(decimal depth, decimal width, decimal area, decimal height, decimal road, decimal line)
    {

        var (front, rear) = BidarDepth[Band(depth, BidarDimensionLimits)];
        var (left, right) = BidarWidth[Band(width, BidarDimensionLimits)];
        var band = Band(area, [240, 500, 750, 1000]);
        decimal[] far = [1.25m, 1.50m, 1.75m, 1.75m, 2.00m];
        decimal[] coverage = [70, 60, 50, 50, 45];
        return new CityDwellingResult(far[Math.Min(band, Band(road, [9, 12, 18, 24]))], coverage[band],
            Math.Max(line, front), rear, left, right, null, null, 0)
            .WithMinimumHeightSetback(height <= 10 ? 0 : height <= 12 ? 4.5m : height <= 15 ? 5 : TallBand(height), line);
    }

    private static CityDwellingResult Karwar(decimal depth, decimal width, decimal area, decimal height, decimal road, decimal line)
    {
        if (area > 4000)
            throw new ArgumentException("Karwar standard plot screening is limited to 4,000 m².");
        var band = Band(area, [240, 500, 750, 1000]);
        decimal[] far = [1.55m, 2.00m, 2.25m, 2.50m, 3.00m];
        decimal[] coverage = [70, 65, 55, 50, 50];
        var roadBand = road <= 6 ? 0 : road < 9 ? 2 : road < 12 ? 3 : 4;
        var front = depth <= 9 ? 1 : depth * .12m;
        var rear = depth <= 6 ? .50m : depth <= 9 ? 1 : depth * .08m;
        var side = width <= 6 ? .50m : width <= 9 ? 1 : width * .08m;
        return new CityDwellingResult(far[Math.Min(band, roadBand)], coverage[band], Math.Max(front, line), rear, side, side, null, null, 0)
            .WithMinimumHeightSetback(height > 15 ? TallBand(height, 14, 15) : 0, line);
    }

    private static CityDwellingResult Gadag(decimal depth, decimal width, decimal area, decimal height, decimal road, decimal line)
    {
        if (height > 15)
            throw new ArgumentException("The Gadag–Betageri Table 6 residential height limit is at most 15 m.");
        var band = Band(area, [120, 240, 500, 750, 1000]);
        decimal[] thresholds = [6, 9, 12, 12, 15, 15];
        if (road <= thresholds[band])
            throw new ArgumentException("Confirm access with the authority. The standard frontage check excludes the legacy narrow-road exception.");
        if (band is 2 or 3 && height > 11)
            throw new ArgumentException("The Gadag–Betageri plot band limits building height to 11 m.");
        if (band <= 1 && height > 7)
            throw new ArgumentException("Confirm the optional G+2 case separately. The standard Table 6 row is limited to 7 m.");
        var (front, rear) = GadagDepth[Band(depth, [10, 13, 16, 19, 22, 25, 28, 31, 37, 45])];
        var (left, right) = GadagWidth[Band(width, [7, 10, 13, 16, 19, 22, 25, 28, 31])];
        decimal[] far = [1.25m, 1.25m, 1.25m, 1.50m, 1.50m, 1.75m];
        decimal[] coverage = [80, 75, 70, 65, 65, 60];
        return new CityDwellingResult(far[band], coverage[band], Math.Max(front, line), rear, left, right, null, null, 0)
            { MaxFloors = band <= 1 ? "G+1" : band <= 3 ? "G+2" : "G+3" }
            .WithMinimumHeightSetback(height <= 10 ? 0 : height <= 12 ? 4.5m : 5, line);
    }

    private static CityDwellingResult Ballari(decimal depth, decimal width, decimal area, decimal height, decimal road, decimal line)
    {
        if (area > 10000)
            throw new ArgumentException("Ballari standard plot screening is limited to 10,000 m².");
        var band = Band(area, [240, 500, 750, 1000, 4000]);
        var roadBand = road <= 6 ? 0 : road <= 9 ? 1 : road <= 12 ? 2 : road <= 18 ? 4 : 5;
        decimal[] far = [1.50m, 1.60m, 1.70m, 1.80m, 1.90m, 2.00m];
        decimal[] coverage = [70, 65, 60, 55, 55, 50];
        var front = depth <= 9 ? 1 : depth * .12m;
        var rear = depth <= 6 ? 0 : depth <= 9 ? .75m : depth * .08m;
        var right = width <= 9 ? .50m : width * .08m;
        return new CityDwellingResult(far[Math.Min(band, roadBand)], coverage[band], Math.Max(front, line),
            rear, width <= 6 ? 0 : right, right, null, null, 0)
            .WithMinimumHeightSetback(height <= 11.5m ? 0 : height <= 15 ? 5 : TallBand(height, 13, 15), line);
    }

    private static CityDwellingResult Vijayapura(decimal depth, decimal width, decimal area, decimal height,
        decimal road, decimal line, bool moderate)
    {
        if (area > 4000)
            throw new ArgumentException("Vijayapura standard plot screening is limited to 4,000 m².");
        var band = Band(area, [250, 500, 750]);
        var roadBand = road < 9 ? 0 : road < 12 ? 1 : road <= 15 ? 2 : 3;
        decimal[] intenseFar = [1.75m, 2.50m, 2.75m, 3.00m];
        decimal[] moderateFar = [2.00m, 2.75m, 3.00m, 3.25m];
        var far = (moderate ? moderateFar : intenseFar)[Math.Min(band, roadBand)];
        var front = depth <= 9 ? 1 : Math.Max(1, depth * .12m);
        var rear = depth <= 6 ? 0 : depth <= 9 ? 1 : Math.Max(1, depth * .08m);
        var side = width <= 9 ? 1 : Math.Max(1, width * .08m);
        var result = new CityDwellingResult(far, null, Math.Max(front, line), rear, width <= 6 ? 0 : side, side, null, null, 0);
        if (height < 12) return result;
        if (height < 15)
            return result with
            {
                Front = Math.Max(4, result.Front), Rear = Math.Max(4, result.Rear),
                Left = Math.Max(4, result.Left), Right = Math.Max(4, result.Right)
            };
        return result.WithMinimumHeightSetback(TallBand(height, upperInclusive: false), line);
    }

    private static decimal TallBand(decimal height, decimal at45 = 13, decimal at50 = 14, bool upperInclusive = true)
    {
        decimal[] thresholds = [18, 21, 24, 27, 30, 35, 40, 45, 50];
        decimal[] setbacks = [6, 7, 8, 9, 10, 11, 12, at45, at50, 16];
        var index = Array.FindIndex(thresholds, value => upperInclusive ? height <= value : height < value);
        return index < 0 ? setbacks[^1] : setbacks[index];
    }

    private static int Band(decimal value, decimal[] upperBounds)
    {
        var index = Array.FindIndex(upperBounds, bound => value <= bound);
        return index < 0 ? upperBounds.Length : index;
    }
}
