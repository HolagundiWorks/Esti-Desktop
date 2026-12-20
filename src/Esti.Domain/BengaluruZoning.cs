namespace Esti.Domain;

public enum BengaluruZone { ResidentialMain, ResidentialMixed, CommercialCentral, CommercialBusiness }
public enum BengaluruUse { House, Apartment, Retail, Office, Restaurant, Hotel, Mixed }
public enum BengaluruRing { First, Second, Third }

public sealed record BengaluruSetbacks(decimal Front, decimal Rear, decimal Left, decimal Right)
{
    public decimal Envelope(decimal depth, decimal width) =>
        Math.Max(0, depth - Front - Rear) * Math.Max(0, width - Left - Right);
}

public static class BengaluruZoning
{
    private static readonly decimal[] ResidentialFar = [1.75m, 2.25m, 2.50m, 3m, 3.25m];

    public static decimal? ApartmentLimit(BengaluruRing ring, decimal area, decimal road)
    {
        if (road < 9 || area <= 200 || ring == BengaluruRing.Third && area == 360) return 0;
        if (area < 360) return 6;
        if (ring == BengaluruRing.Third && area <= 750) return 8;
        return null;
    }

    public static IReadOnlyList<BengaluruUse> Uses(BengaluruZone zone, BengaluruRing ring,
        decimal area, decimal road, decimal frontage)
    {
        if (area <= 0 || road <= 0 || frontage <= 0) return [];
        List<BengaluruUse> uses = [BengaluruUse.House];
        // The 2026 apartment provision explicitly modifies Residential (Main).
        if (zone == BengaluruZone.ResidentialMain && ApartmentLimit(ring, area, road) != 0)
            uses.Add(BengaluruUse.Apartment);
        var commercial = zone is BengaluruZone.CommercialCentral or BengaluruZone.CommercialBusiness;
        var mainAncillary = zone == BengaluruZone.ResidentialMain && area > 240 && frontage >= 10 && road > 18;
        var mixedAncillary = zone == BengaluruZone.ResidentialMixed &&
            (area <= 240 && road >= 15 || area > 240 && area <= 1000 && road >= 18);
        if (commercial || mainAncillary || mixedAncillary)
        {
            uses.Add(BengaluruUse.Retail);
            // Commercial with dwellings is offered wherever the commercial part is.
            uses.Add(BengaluruUse.Mixed);
        }
        var c3 = commercial || mixedAncillary && area > 240;
        if (c3 && area >= 300 && road >= 12) uses.Add(BengaluruUse.Office);
        if (commercial && (zone == BengaluruZone.CommercialCentral || area >= 240 || road >= 12))
            uses.Add(BengaluruUse.Restaurant);
        if (commercial && area >= 500 && road >= 12) uses.Add(BengaluruUse.Hotel);
        return uses;
    }

    public static decimal? BaseFar(BengaluruZone zone, decimal area, decimal road)
    {
        if (area <= 0 || area > 4000 || road <= 0) throw new ArgumentException("Enter a site area up to 4,000 m² and a positive public road width.");
        var roadBand = road switch { <= 12 => 0, <= 18 => 1, <= 24 => 2, <= 30 => 3, _ => 4 };
        return zone switch
        {
            // Table 10 keys FAR to both plot size and road width. Use the controlling lower band.
            BengaluruZone.ResidentialMain => ResidentialFar[Math.Min(roadBand,
                area switch { <= 360 => 0, <= 1000 => 1, <= 2000 => 2, _ => 3 })],
            BengaluruZone.ResidentialMixed => ResidentialFar[roadBand],
            BengaluruZone.CommercialCentral => 2.50m,
            BengaluruZone.CommercialBusiness => road switch
            {
                < 9 => 1.50m, 9 => null, _ => ResidentialFar[roadBand]
            },
            _ => throw new ArgumentOutOfRangeException(nameof(zone))
        };
    }

    public static BengaluruSetbacks Setbacks(decimal area, decimal depth, decimal width,
        decimal height, decimal stilt, bool leftSide, decimal buildingLine)
    {
        if (area <= 0 || area > 4000 || depth <= 0 || width <= 0 || height <= 0 ||
            stilt is < 0 or > 3 || buildingLine < 0)
            throw new ArgumentException("Check the site dimensions, building height and parking stilt height.");
        var totalHeight = height + stilt;
        if (height > 12 && area <= 250)
            throw new ArgumentException("This proposal exceeds the supported height for the plot size or parking stilt configuration.");

        var sides = area switch
        {
            <= 60 => new BengaluruSetbacks(.75m, 0, leftSide ? .60m : 0, leftSide ? 0 : .60m),
            <= 150 => new BengaluruSetbacks(.90m, .70m, leftSide ? .70m : 0, leftSide ? 0 : .70m),
            <= 250 => new BengaluruSetbacks(1m, .8m, .8m, .8m),
            _ => new BengaluruSetbacks(depth * .12m, depth * .08m, width * .08m, width * .08m)
        };

        var highRise = totalHeight switch
        {
            <= 15 => 0,
            <= 18 => 6,
            <= 21 => 7,
            <= 24 => 8,
            <= 27 => 9,
            <= 30 => 10,
            <= 35 => 11,
            <= 40 => 12,
            <= 45 => 13,
            <= 50 => 14,
            _ => 16
        };
        if (highRise > 0) sides = new(highRise, highRise, highRise, highRise);
        else if (totalHeight > 12 && area > 250)
            sides = stilt > 0
                ? new(Math.Max(1.5m, sides.Front), Math.Max(1, sides.Rear), Math.Max(1, sides.Left), Math.Max(1, sides.Right))
                : new(5, 5, 5, 5);
        return sides with { Front = Math.Max(sides.Front, buildingLine) };
    }

    public static BengaluruSetbacks? LegacyTable4(BengaluruUse use, decimal depth, decimal width, decimal totalHeight)
    {
        if (totalHeight > 9.5m) return null;
        if (use == BengaluruUse.Mixed)
        {
            // Shops on the ground floor: the commercial row applies to the whole building (Building Bye-Laws 2003, 9.6.4),
            // except that the front setback is the higher of the zone's and the use's (9.6.2).
            var home = LegacyTable4(BengaluruUse.House, depth, width, totalHeight)!;
            var shop = LegacyTable4(BengaluruUse.Retail, depth, width, totalHeight)!;
            return shop with { Front = Math.Max(home.Front, shop.Front) };
        }
        var residential = use is BengaluruUse.House or BengaluruUse.Apartment;
        var d = Band(depth);
        var w = Band(width);
        (decimal Front, decimal Rear)[] depths = residential
            ? [(1, 0), (1, 1), (1.5m, 1.5m), (3, 1.5m), (4, 3), (5, 3.5m)]
            : [(1, 0), (1.5m, 0), (1.5m, 1.5m), (3, 1.5m), (3.5m, 3), (4.5m, 3)];
        (decimal Left, decimal Right)[] widths = residential
            ? [(0, 1), (1, 1), (1.5m, 1.5m), (1.5m, 3), (2.5m, 3.5m), (3, 4)]
            : [(0, 0), (0, 1.5m), (1.5m, 1.5m), (1.5m, 3), (2.5m, 4), (3, 4.5m)];
        return new(depths[d].Front, depths[d].Rear, widths[w].Left, widths[w].Right);
    }

    private static int Band(decimal dimension) => dimension switch
    {
        <= 6 => 0, <= 9 => 1, <= 12 => 2, <= 18 => 3, <= 24 => 4, _ => 5
    };

    public static decimal CommercialParking(BengaluruUse use, decimal floorArea)
    {
        if (floorArea <= 0) throw new ArgumentException("Enter a positive parking assessment floor area.");
        var rate = use switch
        {
            BengaluruUse.Retail or BengaluruUse.Office or BengaluruUse.Mixed => 50,
            BengaluruUse.Restaurant => 75, BengaluruUse.Hotel => 80,
            _ => throw new ArgumentOutOfRangeException(nameof(use))
        };
        return decimal.Ceiling(floorArea / rate);
    }

    public static (decimal Resident, decimal Visitor) ApartmentParking(decimal small, decimal regular)
    {
        if (small < 0 || regular < 0 || small + regular == 0 ||
            small != decimal.Truncate(small) || regular != decimal.Truncate(regular))
            throw new ArgumentException("Enter whole dwelling counts for the two apartment size bands.");
        var resident = decimal.Ceiling(small / 2) + regular;
        return (resident, decimal.Ceiling(resident * .10m));
    }
}
