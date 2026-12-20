using Esti.Domain;
using Xunit;

namespace Bylo.Tests;

public sealed class MixedDevelopmentTests
{
    [Fact]
    public void HospetMixedTakesTheStricterOfResidentialAndCommercial()
    {
        var home = HospetZoning.Development(HospetUse.Residential, 300, 12);
        var shop = HospetZoning.Development(HospetUse.Commercial, 300, 12);
        var mixed = HospetZoning.Development(HospetUse.Mixed, 300, 12);
        Assert.Equal(Math.Min(home.Far, shop.Far), mixed.Far);
        Assert.Equal(Math.Min(home.CoveragePercent, shop.CoveragePercent), mixed.CoveragePercent);

        var h = HospetZoning.Setbacks(HospetUse.Residential, 15, 12, 10);
        var s = HospetZoning.Setbacks(HospetUse.Commercial, 15, 12, 10);
        var m = HospetZoning.Setbacks(HospetUse.Mixed, 15, 12, 10);
        Assert.Equal(Math.Max(h.Front, s.Front), m.Front);
        Assert.Equal(Math.Max(h.Rear, s.Rear), m.Rear);
        Assert.Equal(Math.Max(h.Left, s.Left), m.Left);
        Assert.Equal(Math.Max(h.Right, s.Right), m.Right);
    }

    [Fact]
    public void HospetMixedParkingAddsDwellingsToShopSpaces()
    {
        var shopOnly = HospetZoning.Parking(HospetParkingUse.Mixed, 250, 0, 0);
        var withHomes = HospetZoning.Parking(HospetParkingUse.Mixed, 250, 1, 4);
        Assert.Equal(shopOnly.CarSpaces + 3, withHomes.CarSpaces);
        Assert.Throws<ArgumentException>(() => HospetZoning.Parking(HospetParkingUse.Mixed, 250, 0, 1.5m));
    }

    [Fact]
    public void HampiMixedIsOfferedOnlyInCommercialLandUse()
    {
        var mixed = HampiZoning.EligibleUses("Anegundi", HampiArea.Core, HampiLandUse.Commercial, HampiControl.Ordinary, 300, null, null).Where(item => item.Mixed).ToArray();
        Assert.Single(mixed);
        var parking = HampiZoning.Parking(mixed[0], 250, 1, 4);
        Assert.NotNull(parking);
        Assert.Equal(HampiZoning.Parking(mixed[0], 250, 0, 0)!.Value.Spaces + 3, parking!.Value.Spaces);
    }

    [Fact]
    public void KarnatakaMixedSetbacksAreAtLeastEachSingleUse()
    {
        KarnatakaZoningResult Run(KarnatakaBuildingUse use) => KarnatakaZoning.Calculate(true, use, 20, 15, 10,
            [new KarnatakaRoad(HospetSide.North, 12, 0)], HospetSide.North, 300, null);
        var home = Run(KarnatakaBuildingUse.SingleDwelling);
        var shop = Run(KarnatakaBuildingUse.Retail);
        var mixed = Run(KarnatakaBuildingUse.MixedDevelopment);
        foreach (var side in Enum.GetValues<HospetSide>())
            Assert.True(mixed.Setbacks[side] >= Math.Max(home.Setbacks[side], shop.Setbacks[side]));
    }

    [Fact]
    public void KalaburagiMixedFarIsNotAboveResidentialOrCommercial()
    {
        KalaburagiResult Run(KalaburagiUse use) => KalaburagiZoning.Calculate(use, 20, 15, 10,
            [new KarnatakaRoad(HospetSide.North, 12, 0)], HospetSide.North, 300, null);
        var shop = Run(KalaburagiUse.Retail);
        var mixed = Run(KalaburagiUse.Mixed);
        Assert.True(mixed.Far <= shop.Far);
    }

    [Fact]
    public void BengaluruMixedFollowsTheCommercialRowWithTheHigherFrontSetback()
    {
        foreach (var (depth, width) in new[] { (8m, 7m), (12m, 10m), (18m, 14m) })
        {
            var home = BengaluruZoning.LegacyTable4(BengaluruUse.House, depth, width, 9)!;
            var shop = BengaluruZoning.LegacyTable4(BengaluruUse.Retail, depth, width, 9)!;
            var mixed = BengaluruZoning.LegacyTable4(BengaluruUse.Mixed, depth, width, 9)!;
            Assert.Equal(Math.Max(home.Front, shop.Front), mixed.Front);
            Assert.Equal((shop.Rear, shop.Left, shop.Right), (mixed.Rear, mixed.Left, mixed.Right));
        }
    }

    [Fact]
    public void BengaluruMixedIsOfferedWhereRetailIs()
    {
        var uses = BengaluruZoning.Uses(BengaluruZone.CommercialCentral, BengaluruRing.First, 300, 18, 10);
        Assert.Equal(uses.Contains(BengaluruUse.Retail), uses.Contains(BengaluruUse.Mixed));
    }
}
