using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class CityDwellingZoningTests
{
    [Fact]
    public void MysuruLimitsFarByRoadAndUsesCoverageFromThePlotBand()
    {
        var result = CityDwellingZoning.Calculate(CityDwellingProfile.Mysuru, 25, 20, 11.5m, 12, 0, 140, 4);
        Assert.Equal(1.50m, result.Far);
        Assert.Equal(65, result.Coverage);
        Assert.Equal(4, result.Front);
        Assert.Equal(1.6m, result.Left);
        Assert.Equal(319.2m, result.Footprint(25, 20));
    }

    [Fact]
    public void MangaluruUsesHigherFrontSetbackAndShowsTheRoadCentreline()
    {
        var result = CityDwellingZoning.Calculate(CityDwellingProfile.Mangaluru, 40, 50, 10, 9, 12, 180, 0);
        Assert.Equal(1.90m, result.Far);
        Assert.Equal(3.5m, result.Front);
        Assert.Equal(9.5m, result.RoadCentreline);
        Assert.Equal(1400, result.Footprint(40, 50));
        Assert.Equal(1, result.ParkingSpaces);
    }

    [Fact]
    public void TumakuruUsesItsOwnNarrowSiteSetbacksAndDoesNotInferDwellingParking()
    {
        var result = CityDwellingZoning.Calculate(CityDwellingProfile.Tumakuru, 8, 6, 6, 9, 0, 0, 0);
        Assert.Equal(1.50m, result.Far);
        Assert.Equal(.5m, result.Right);
        Assert.Equal(0, result.Left);
        Assert.Equal(.5m, result.Rear);
        Assert.Null(result.ParkingSpaces);
    }

    [Theory]
    [InlineData(CityDwellingProfile.Bidar, 16, 6)]
    [InlineData(CityDwellingProfile.Karwar, 43, 14)]
    [InlineData(CityDwellingProfile.Ballari, 43, 13)]
    [InlineData(CityDwellingProfile.Vijayapura, 18, 7)]
    [InlineData(CityDwellingProfile.Tumakuru, 16, 6)]
    [InlineData(CityDwellingProfile.Mysuru, 16, 6)]
    [InlineData(CityDwellingProfile.Mangaluru, 21, 7)]
    public void TallerDwellingsUseAuthoritySpecificBands(CityDwellingProfile profile, int height, int side)
    {
        var result = CityDwellingZoning.Calculate(profile, 30, 30, height, 12, 12, 150, 0);
        Assert.Equal(side, result.Left);
        Assert.Equal(side, result.Rear);
    }

    [Fact]
    public void RoadCutUsesVerifiedStripsAndDoesNotDoubleCountCorners()
    {
        Assert.Equal(1.5m, RoadWidening.SetbackStrip(9, 12, null));
        Assert.Equal(1.5m, RoadWidening.SetbackStrip(9, 12, 1.5m));
        Assert.Equal((18.5m, 11m, 203.5m), RoadWidening.Net(20, 12, 1.5m, 1, 0, 0));
        Assert.Throws<ArgumentException>(() => RoadWidening.Net(20, 12, 20, 0, 0, 0));
    }
    [Theory]
    [InlineData(CityDwellingProfile.Bidar, 9, 1.25, 70, 2)]
    [InlineData(CityDwellingProfile.Karwar, 9, 1.55, 70, 2.4)]
    [InlineData(CityDwellingProfile.GadagBetageri, 12, 1.25, 75, 2.5)]
    [InlineData(CityDwellingProfile.Ballari, 9, 1.50, 70, 2.4)]
    public void RegionalDwellingProfilesUseTheirOwnTables(CityDwellingProfile profile, int road,
        double far, int coverage, double front)
    {
        var result = CityDwellingZoning.Calculate(profile, 20, 12, 7, road, 0, 0, 0);
        Assert.Equal((decimal)far, result.Far);
        Assert.Equal(coverage, result.Coverage);
        Assert.Equal((decimal)front, result.Front);
        Assert.True(result.Footprint(20, 12) <= 240m * coverage / 100);
    }

    [Fact]
    public void VijayapuraUsesConfirmedDensityAndRequiresLocalCoverage()
    {
        var result = CityDwellingZoning.Calculate(CityDwellingProfile.Vijayapura, 20, 12, 7, 9, 0, 0, 0,
            moderatelyDeveloped: true);
        Assert.Equal(2.00m, result.Far);
        Assert.Null(result.Footprint(20, 12));
        Assert.Equal(160m, result.Envelope(20, 12));
    }

    [Fact]
    public void GadagLegacyNarrowRoadIsReferredForReview() =>
        Assert.Throws<ArgumentException>(() =>
            CityDwellingZoning.Calculate(CityDwellingProfile.GadagBetageri, 15, 8, 7, 6, 0, 0, 0));
    [Fact]
    public void MysuruUsesOriginalFarBandAndNetCoverageBandAfterWidening()
    {
        var result = CityDwellingZoning.Calculate(CityDwellingProfile.Mysuru,
            18, 20, 8, 18, 18, 140, 0, originalFarArea: 400);
        Assert.Equal(1.75m, result.Far);
        Assert.Equal(75m, result.Coverage);
        Assert.Equal(241.92m, result.Footprint(18, 20));
    }
}
