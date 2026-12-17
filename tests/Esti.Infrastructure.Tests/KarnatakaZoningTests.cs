using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class KarnatakaZoningTests
{
    [Fact]
    public void Table7ChangesSideAndRearSetbacksAndReservesCourtyard()
    {
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.SingleDwelling, 20, 20, 10,
            [new(HospetSide.North, 12, 0)], null, null, null, courtyard: new(3, 3, 10));
        Assert.Equal(2.5m, result.Setbacks[HospetSide.North]);
        Assert.Equal(1, result.Setbacks[HospetSide.South]);
        Assert.Equal(1, result.Setbacks[HospetSide.East]);
        Assert.Equal(288m, result.Envelope);
    }
    [Fact]
    public void Table4UsesRightLeftOrderAndDoesNotInventFar()
    {
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.SingleDwelling, 15, 10, 10,
            [new(HospetSide.North, 9, 2)], null, 101, null);

        Assert.Equal(150, result.PlotArea);
        Assert.Equal(2, result.Setbacks[HospetSide.North]);
        Assert.Equal(1, result.Setbacks[HospetSide.South]);
        Assert.Equal(0, result.Setbacks[HospetSide.East]);
        Assert.Equal(.75m, result.Setbacks[HospetSide.West]);
        Assert.Equal(111, result.Envelope);
        Assert.Equal(1, result.CarBays);
        Assert.Null(result.Far);
        Assert.Null(result.Coverage);
    }

    [Fact]
    public void Table4ACombinesTwoFrontagesAndRoadBuildingLines()
    {
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.Retail, 20, 20, 12,
            [new(HospetSide.East, 18, 5), new(HospetSide.North, 9, 4)], null, 301, null);

        Assert.Equal(5, result.Setbacks[HospetSide.East]);
        Assert.Equal(4, result.Setbacks[HospetSide.North]);
        Assert.Equal(1.5m, result.Setbacks[HospetSide.West]);
        Assert.Equal(1.5m, result.Setbacks[HospetSide.South]);
        Assert.Equal(195.75m, result.Envelope);
        Assert.Equal(2, result.CarBays);
    }

    [Fact]
    public void SecondaryFrontUsesItsOwnWidthBand()
    {
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.Retail, 20, 20, 10,
            [new(HospetSide.East, 24, 0), new(HospetSide.North, 8, 0)], null, null, null);

        Assert.Equal(4.5m, result.Setbacks[HospetSide.East]);
        Assert.Equal(2.5m, result.Setbacks[HospetSide.North]);
        Assert.Equal(1.5m, result.Setbacks[HospetSide.South]);
        Assert.Equal(224m, result.Envelope);
    }

    [Fact]
    public void SmallResidentialSideSwapKeepsFrontAndRear()
    {
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.SingleDwelling, 15, 10, 10,
            [new(HospetSide.North, 9, 0)], null, null, null, swapSideSetbacks: true);

        Assert.Equal(.75m, result.Setbacks[HospetSide.East]);
        Assert.Equal(0, result.Setbacks[HospetSide.West]);
        Assert.Equal(1.25m, result.Setbacks[HospetSide.North]);
        Assert.Equal(1, result.Setbacks[HospetSide.South]);
    }

    [Theory]
    [InlineData(15, 6, 12)]
    [InlineData(18, 6, 12)]
    [InlineData(18.01, 7, 12)]
    [InlineData(21.01, 8, 15)]
    [InlineData(55, 16, 30)]
    [InlineData(55.01, 18, 0)]
    public void Table5HeightTransitions(decimal height, decimal setback, decimal road)
    {
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.Retail, 50, 50, height,
            [new(HospetSide.North, 30, 0)], null, null, null);

        Assert.All(result.Setbacks.Values, value => Assert.Equal(setback, value));
        Assert.Equal(road, result.MinimumRoadWidth);
    }

    [Fact]
    public void Table6IndustrialHasFarCoverageAndMinimumRoad()
    {
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.Industrial, 30, 20, 12,
            [new(HospetSide.North, 9, 0)], null, 401, null);

        Assert.Equal(1.75m, result.Far);
        Assert.Equal(65, result.Coverage);
        Assert.Equal(12, result.MinimumRoadWidth);
        Assert.Equal(4.5m, result.Setbacks[HospetSide.North]);
        Assert.Equal(2, result.CarBays);
        Assert.Contains(result.Findings, finding => finding.Contains("Road width"));
    }

    [Fact]
    public void Table8EducationalParkingAndTable9Access()
    {
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.College, 30, 25, 12,
            [new(HospetSide.North, 18, 0)], null, 71, 121);

        Assert.Equal(4, result.CarBays);
        Assert.Equal(18, result.MinimumRoadWidth);
        Assert.All(result.Setbacks.Values, setback => Assert.Equal(4.5m, setback));
    }

    [Fact]
    public void RequiresConfirmedJurisdictionAndExplicitEqualWidthFront()
    {
        KarnatakaRoad[] roads = [new(HospetSide.North, 9, 0), new(HospetSide.South, 9, 0)];
        Assert.Throws<ArgumentException>(() => KarnatakaZoning.Calculate(false, KarnatakaBuildingUse.Retail, 20, 20, 10,
            roads, HospetSide.North, null, null));
        Assert.Throws<ArgumentException>(() => KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.Retail, 20, 20, 10,
            roads, null, null, null));
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.Retail, 20, 20, 10,
            roads, HospetSide.South, null, null);
        Assert.Equal(3, result.Setbacks[HospetSide.North]);
        Assert.Equal(3, result.Setbacks[HospetSide.South]);
    }
}
