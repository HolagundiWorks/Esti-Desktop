namespace Esti.Domain;

public enum KalaburagiUse
{
    House, Apartments, Retail, Office, Restaurant, Lodging, PublicBuilding, Education, GovernmentHospital,
    Hospital, NursingHome, Assembly, Industrial, Storage, Mixed
}

public sealed record KalaburagiResult(decimal Area, decimal? Far, decimal Envelope, HospetSide Front,
    IReadOnlyDictionary<HospetSide, decimal> Setbacks, decimal Corridor, decimal? CarSpaces,
    decimal? ServiceSpaces, string FarSource, string SetbackSource, IReadOnlyList<string> Findings);

public static class KalaburagiZoning
{
    public const string Plan = "Kalaburagi Master Plan Revision III–2041 · Draft";
    public const string Source = "https://kalaburagi.uda.gov.in/sites/kalaburagi.uda.gov.in/files/DRAFT%20ZR%20BOOK%20%28revision-3%202041%29.pdf";
    public const decimal CarBayArea = 13.75m;
    public const decimal ServiceBayArea = 26.25m;

    private static readonly decimal[] Heights = [18, 21, 24, 27, 30, 35, 40, 45, 50];
    private static readonly decimal[] HighRiseSetbacks = [6, 7, 8, 9, 10, 11, 12, 13, 15, 16];
    private static readonly decimal[] StandardAreas = [250, 500, 750, 1000, 4000, 6000];
    private static readonly decimal[] CommercialFar = [2, 2.25m, 2.50m, 2.60m, 2.75m, 3];
    private static readonly decimal[] PublicFar = [1.5m, 1.75m, 2, 2.25m, 2.50m, 3];

    public static KalaburagiResult Calculate(KalaburagiUse use, decimal northSouth, decimal eastWest, decimal height,
        IEnumerable<KarnatakaRoad> roads, HospetSide? preferredFront, decimal? parking, decimal? largeDwellings, decimal? surveyedNetArea = null)
    {
        if (!Enum.IsDefined(use) || northSouth <= 0 || eastWest <= 0 || height <= 0)
            throw new ArgumentException("Select a building use and enter positive dimensions and height.");
        var frontages = roads.OrderByDescending(road => road.Width).ThenByDescending(road => road.Side == preferredFront).ToArray();
        if (frontages.Length == 0 || frontages.Any(road => road.Width <= 0 || road.BuildingLine < 0 || !Enum.IsDefined(road.Side))
            || frontages.Select(road => road.Side).Distinct().Count() != frontages.Length)
            throw new ArgumentException("Enter a positive existing width for each road frontage.");
        var main = frontages[0];
        if (preferredFront.HasValue && main.Side != preferredFront || frontages.Length > 1 && frontages[1].Width == main.Width && !preferredFront.HasValue)
            throw new ArgumentException("Select the primary frontage from the widest roads.");
        if (frontages.Length > 2 && frontages[1].Width == frontages[2].Width)
            throw new ArgumentException("Ask the authority which second frontage controls where secondary road widths tie.");

        var area = surveyedNetArea ?? northSouth * eastWest;
        if (area <= 0) throw new ArgumentException("Enter a positive surveyed net plot area.");
        var residential = use is KalaburagiUse.House or KalaburagiUse.Apartments;
        var publicUse = use is KalaburagiUse.PublicBuilding or KalaburagiUse.Education or KalaburagiUse.GovernmentHospital
            or KalaburagiUse.Hospital or KalaburagiUse.NursingHome or KalaburagiUse.Assembly;
        var industrial = use is KalaburagiUse.Industrial or KalaburagiUse.Storage;
        var findings = new List<string>();
        decimal? far;
        string farSource;
        string setbackSource;
        decimal front, rear, left, right;
        var (width, depth) = HospetZoning.SiteDimensions(northSouth, eastWest, main.Side);
        if (industrial)
        {
            if (area > 6000 || area is > 230 and <= 231 or > 500 and <= 501 or > 1000 and <= 1001 or > 2000 and <= 2001)
                throw new ArgumentException("The draft does not give an unambiguous Table 6 row for this industrial plot area.");
            (decimal ratio, decimal face, decimal other, decimal road) = area switch
            {
                <= 230 => (1.50m, 1m, 1m, 9m),
                <= 500 => (1.50m, 4.5m, 4.5m, 9m),
                <= 1000 => (1.25m, 4.5m, 4.5m, 12m),
                <= 2000 => (1.25m, 6m, 6m, 12m),
                <= 3000 => (1m, 6m, 6m, 12m),
                _ => (1m, 10m, 8m, 12m)
            };
            far = main.Width >= road ? ratio : null;
            if (far is null) findings.Add($"Table 6 requires an existing road at least {road:0.##} m wide for this industrial band.");
            if (use == KalaburagiUse.Storage) findings.Add("Confirm the industrial classification of the storage proposal.");
            front = face;
            rear = left = right = other;
            farSource = setbackSource = "Draft Table 6";
        }
        else
        {
            var siteBand = residential ? area <= 250 ? 0 : area <= 1000 ? 1 : area <= 5000 ? 2 : -1
                : Array.FindIndex(StandardAreas, limit => area <= limit);
            var roadBand = residential ? main.Width <= 9 ? 0 : main.Width <= 12 ? 1 : 2
                : main.Width <= 9 ? 0 : main.Width <= 12 ? 1 : main.Width <= 15 ? 2 : main.Width <= 18 ? 4 : 5;
            var band = Math.Min(siteBand, roadBand);
            far = band < 0 || publicUse && main.Width < 9 ? null :
                residential ? 2 + band * .5m : (publicUse ? PublicFar : CommercialFar)[band];
            farSource = residential ? "Draft Table 4(a)" : publicUse ? "Draft Table 4(c)" : "Draft Table 4(b)";
            if (far is null) findings.Add(siteBand < 0
                ? "Development-plan FAR requires separate review at this plot area."
                : "Confirm FAR for public or institutional use on a road narrower than 9 m.");
            else if (band < siteBand) findings.Add("FAR reduced to the existing road-width band under the Table 4 notes.");
            if (use == KalaburagiUse.Mixed && far is decimal shopFar)
            {
                // Commercial with dwellings takes the lower of the commercial and residential FAR.
                var homeRoad = main.Width <= 9 ? 0 : main.Width <= 12 ? 1 : 2;
                var homeSite = area <= 250 ? 0 : area <= 1000 ? 1 : area <= 5000 ? 2 : -1;
                if (homeSite >= 0) far = Math.Min(shopFar, 2 + Math.Min(homeSite, homeRoad) * .5m);
                farSource = "Draft Tables 4(a) and 4(b)";
                findings.Add("Mixed development: add the dwelling parking from the Apartments rule to the commercial spaces shown. Confirm the combined use with the authority.");
            }
            if (height == 15) throw new ArgumentException("Draft Tables 2 and 3 omit exactly 15.00 m. Confirm the setback band with the authority.");
            if (height > 15)
            {
                var heightBand = Array.FindIndex(Heights, limit => height <= limit);
                front = rear = left = right = HighRiseSetbacks[heightBand < 0 ? Heights.Length : heightBand];
                setbackSource = "Draft Table 3";
                findings.Add("Confirm high-rise clearances and applicable fire, airport and utility approvals.");
            }
            else
            {
                front = FrontSetback(depth, publicUse);
                rear = publicUse ? depth <= 9 ? 1m : depth * .12m : depth <= 9 ? .75m : Math.Min(4m, depth * .08m);
                left = publicUse ? width <= 9 ? 0m : width * .12m : Math.Max(1m, width * .08m);
                right = publicUse ? width <= 9 ? 1m : width * .12m : left;
                setbackSource = publicUse ? "Draft Table 2(b)" : "Draft Table 2(a)";
            }
        }

        var side = (int)main.Side;
        var setbacks = new Dictionary<HospetSide, decimal>
        {
            [main.Side] = front, [(HospetSide)((side + 1) % 4)] = left,
            [(HospetSide)((side + 2) % 4)] = rear, [(HospetSide)((side + 3) % 4)] = right
        };
        foreach (var road in frontages.Take(2))
        {
            var frontDepth = HospetZoning.SiteDimensions(northSouth, eastWest, road.Side).Depth;
            var baseFront = industrial || height > 15 ? front : FrontSetback(frontDepth, publicUse);
            setbacks[road.Side] = Math.Max(baseFront, road.BuildingLine);
        }
        foreach (var road in frontages.Skip(2))
            setbacks[road.Side] = Math.Max(setbacks[road.Side], road.BuildingLine);

        var envelope = Math.Max(0, northSouth - setbacks[HospetSide.North] - setbacks[HospetSide.South])
            * Math.Max(0, eastWest - setbacks[HospetSide.East] - setbacks[HospetSide.West]);
        if (envelope == 0) findings.Add("Required setbacks leave no rectangular building envelope.");
        if ((use is KalaburagiUse.Lodging or KalaburagiUse.NursingHome) && (area < 500 || main.Width < 12))
            findings.Add("Draft Table 1 requires at least 500 m² of plot area and a 12 m road for ordinary lodging or nursing homes.");
        if (use is KalaburagiUse.Education or KalaburagiUse.Assembly)
            findings.Add("Confirm the occupancy subtype, minimum plot area and minimum road width under Draft Table 1.");
        var corridor = residential ? 1m : use == KalaburagiUse.GovernmentHospital ? 2.4m :
            industrial || use == KalaburagiUse.PublicBuilding ? 1.5m : 2m;
        var (cars, service) = Parking(use, parking, largeDwellings);
        return new(area, far, envelope, main.Side, setbacks, corridor, cars, service, farSource, setbackSource, findings);
    }

    public static string? ParkingInput(KalaburagiUse use) => use switch
    {
        KalaburagiUse.House => null,
        KalaburagiUse.Apartments => "Dwellings below 75 m²",
        _ => "Floor area assessed for parking (m²)"
    };

    private static decimal FrontSetback(decimal depth, bool publicUse) => publicUse
        ? depth <= 9 ? 1.25m : depth * .15m
        : depth <= 9 ? 1m : Math.Min(6m, depth * .12m);

    private static (decimal? Cars, decimal? Service) Parking(KalaburagiUse use, decimal? input, decimal? large)
    {
        if (input < 0 || large < 0) throw new ArgumentException("Parking inputs must be non-negative.");
        if (input is not decimal amount || use == KalaburagiUse.House) return (null, null);
        if (use == KalaburagiUse.Apartments)
        {
            if (large is not decimal count) return (null, null);
            if (amount != decimal.Truncate(amount) || count != decimal.Truncate(count))
                throw new ArgumentException("Enter whole dwelling counts.");
            return (decimal.Ceiling(amount / 2) + count, null);
        }
        var divisor = use switch
        {
            KalaburagiUse.Education => 175,
            KalaburagiUse.Hospital or KalaburagiUse.GovernmentHospital => 125,
            KalaburagiUse.Assembly => 50,
            KalaburagiUse.Retail or KalaburagiUse.Office or KalaburagiUse.NursingHome or KalaburagiUse.Mixed => 75,
            _ => 100
        };
        return (use == KalaburagiUse.Retail && amount <= 10 ? 0 : decimal.Ceiling(amount / divisor),
            use is KalaburagiUse.Industrial or KalaburagiUse.Storage ? decimal.Ceiling(amount / 1000) : null);
    }
}
