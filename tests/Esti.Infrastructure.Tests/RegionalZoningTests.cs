using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class RegionalZoningTests
{
    [Fact]
    public void ApartmentParkingAndApplicablePremiumUseSeparateLimits()
    {
        var belagavi = RegionalZoning.Calculate(RegionalPlanningArea.Belagavi, RegionalBuildingUse.Apartments, true,
            600, 30, 20, 12, 10, 0, null, 3, 2);
        var hubballi = RegionalZoning.Calculate(RegionalPlanningArea.HubballiDharwad, RegionalBuildingUse.Apartments, true,
            600, 30, 20, 12, 14, 0, null, 3, 2, 1);
        Assert.Equal(4, belagavi.CarSpaces);
        Assert.Equal(5, hubballi.CarSpaces);
        Assert.Equal(.25m, hubballi.PremiumFar);
        Assert.Equal(3.60m, hubballi.Setbacks.Front);
    }
    [Theory]
    [InlineData(RegionalPlanningArea.Belagavi, 15.01, 5)]
    [InlineData(RegionalPlanningArea.HubballiDharwad, 14, 4)]
    [InlineData(RegionalPlanningArea.HubballiDharwad, 15, 6)]
    [InlineData(RegionalPlanningArea.HubballiDharwad, 18.01, 7)]
    public void UsesAuthorityHeightBands(RegionalPlanningArea city, decimal height, decimal expected)
    {
        var result = RegionalZoning.Calculate(city, RegionalBuildingUse.Retail, true,
            600, 30, 20, 18, height, 9, 350);
        Assert.Equal(new BengaluruSetbacks(9, expected, expected, expected), result.Setbacks);
    }
    [Fact]
    public void BelagaviUsesSeparateDepthAndWidthBandsAndDensityFar()
    {
        var result = RegionalZoning.Calculate(RegionalPlanningArea.Belagavi, RegionalBuildingUse.House,
            false, 300, 20, 15, 10, 9, 0, null);
        Assert.Equal(2m, result.Far);
        Assert.Equal(75m, result.Coverage);
        Assert.Equal(new BengaluruSetbacks(2.5m, 2, 1.25m, 2.5m), result.Setbacks);
    }

    [Fact]
    public void HubballiRoadWidthLimitsFarAndItsCommercialParkingUsesItsOwnRate()
    {
        var result = RegionalZoning.Calculate(RegionalPlanningArea.HubballiDharwad, RegionalBuildingUse.Retail,
            false, 600, 30, 20, 10, 10, 4, 151);
        Assert.Equal(2.50m, result.Far);
        Assert.Equal(65m, result.Coverage);
        Assert.Equal(new BengaluruSetbacks(4, 2.4m, 1.6m, 1.6m), result.Setbacks);
        Assert.Equal(3m, result.CarSpaces);
        Assert.Equal(41.25m, result.CarBayArea);
    }

    [Fact]
    public void BelagaviParkingUsesItsExemptionAndHalfBandRule()
    {
        var exempt = RegionalZoning.Calculate(RegionalPlanningArea.Belagavi, RegionalBuildingUse.Retail,
            true, 250, 25, 10, 10, 9, 0, 100);
        var threshold = RegionalZoning.Calculate(RegionalPlanningArea.Belagavi, RegionalBuildingUse.Restaurant,
            true, 250, 25, 10, 10, 9, 0, 125);
        Assert.Equal(0m, exempt.CarSpaces);
        Assert.Equal(2m, threshold.CarSpaces);
        Assert.Equal(36m, threshold.CarBayArea);
    }
}
