using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class BengaluruZoningTests
{
    [Theory]
    [InlineData(15, 0, 5)]
    [InlineData(15.01, 0, 6)]
    [InlineData(16, 3, 7)]
    [InlineData(50.01, 0, 16)]
    public void Table9UsesTotalHeightForHigherBands(decimal height, decimal stilt, decimal expected)
    {
        Assert.Equal(new BengaluruSetbacks(expected, expected, expected, expected),
            BengaluruZoning.Setbacks(600, 30, 20, height, stilt, true, 0));
    }
    [Theory]
    [InlineData(60, "0.75", "0", "0.60")]
    [InlineData(61, "0.90", "0.70", "0.70")]
    [InlineData(150, "0.90", "0.70", "0.70")]
    [InlineData(151, "1", "0.80", "0.80")]
    [InlineData(250, "1", "0.80", "0.80")]
    [InlineData(251, "2.40", "1.60", "0.96")]
    public void JanuaryTable8UsesInclusiveAreaBands(int plot, string front, string rear, string left)
    {
        var result = BengaluruZoning.Setbacks(plot, 20, 12, 12, 0, true, 0);
        Assert.Equal(Parse(front), result.Front);
        Assert.Equal(Parse(rear), result.Rear);
        Assert.Equal(Parse(left), result.Left);
        Assert.Equal(plot <= 150 ? 0 : Parse(left), result.Right);
    }

    [Fact]
    public void StiltAndBuildingLineCheckTheirOwnLimits()
    {
        Assert.Equal(new BengaluruSetbacks(3, 2, 1, 1),
            BengaluruZoning.Setbacks(300, 25, 12, 11, 2, true, 0));
        Assert.Equal(new BengaluruSetbacks(2, .7m, 0, .7m),
            BengaluruZoning.Setbacks(150, 15, 10, 12, 3, false, 2));
        Assert.Equal(new BengaluruSetbacks(5, 5, 5, 5),
            BengaluruZoning.Setbacks(251, 20, 12, 12.01m, 0, true, 0));
        Assert.Throws<ArgumentException>(() => BengaluruZoning.Setbacks(250, 20, 12, 12.01m, 0, true, 0));
    }

    [Fact]
    public void RoadAndRingFilterApartmentsAndCommercialUses()
    {
        Assert.DoesNotContain(BengaluruUse.Apartment,
            BengaluruZoning.Uses(BengaluruZone.ResidentialMain, BengaluruRing.First, 250, 8.99m, 10));
        Assert.Equal(6m, BengaluruZoning.ApartmentLimit(BengaluruRing.First, 250, 9));
        Assert.Equal(0m, BengaluruZoning.ApartmentLimit(BengaluruRing.Third, 360, 9));
        Assert.Equal(8m, BengaluruZoning.ApartmentLimit(BengaluruRing.Third, 750, 9));
        Assert.DoesNotContain(BengaluruUse.Retail,
            BengaluruZoning.Uses(BengaluruZone.ResidentialMain, BengaluruRing.First, 300, 18, 10));
        Assert.Contains(BengaluruUse.Retail,
            BengaluruZoning.Uses(BengaluruZone.ResidentialMain, BengaluruRing.First, 300, 18.01m, 10));
    }

    [Fact]
    public void LegacyReferenceAndParkingStaySeparateFromCurrentSetbacks()
    {
        Assert.Equal(new BengaluruSetbacks(3, 1.5m, 1.5m, 1.5m),
            BengaluruZoning.LegacyTable4(BengaluruUse.House, 15, 10, 9.5m));
        Assert.Null(BengaluruZoning.LegacyTable4(BengaluruUse.House, 15, 10, 9.51m));
        Assert.Equal(1.75m, BengaluruZoning.BaseFar(BengaluruZone.ResidentialMain, 300, 18));
        Assert.Null(BengaluruZoning.BaseFar(BengaluruZone.CommercialBusiness, 300, 9));
        Assert.Equal(3m, BengaluruZoning.CommercialParking(BengaluruUse.Restaurant, 151));
        Assert.Equal((4m, 1m), BengaluruZoning.ApartmentParking(3, 2));
    }

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
