using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class KalaburagiZoningTests
{
    [Fact]
    public void Table17UsesSurveyedOffsetFromItsSelectedRoadStretch()
    {
        var stretch = KalaburagiRoadLines.DraftTable17.Single(item => item.Stretch.StartsWith("Sedam Road"));
        Assert.Equal(8, KalaburagiRoadLines.FromBoundary(stretch, 10));
        Assert.Equal(0, KalaburagiRoadLines.FromBoundary(stretch, 20));
    }
    [Fact]
    public void TwoFrontagesUseTheirOwnDepthAndRoadLine()
    {
        var result = KalaburagiZoning.Calculate(KalaburagiUse.Apartments, 30, 20, 12,
            [new(HospetSide.North, 12, 5), new(HospetSide.East, 9, 0)], null, 3, 1);
        Assert.Equal(2.5m, result.Far);
        Assert.Equal(5, result.Setbacks[HospetSide.North]);
        Assert.Equal(2.4m, result.Setbacks[HospetSide.East]);
        Assert.Equal(2.4m, result.Setbacks[HospetSide.South]);
        Assert.Equal(1.60m, result.Setbacks[HospetSide.West]);
        Assert.Equal(361.60m, result.Envelope);
        Assert.Equal(3, result.CarSpaces);
        Assert.Equal(1, result.Corridor);
    }

    [Theory]
    [InlineData(9, 2)]
    [InlineData(12, 2.25)]
    [InlineData(15, 2.5)]
    [InlineData(16, 2.75)]
    public void CommercialFarObservesRoadWidthFallback(int road, decimal expected)
    {
        var result = KalaburagiZoning.Calculate(KalaburagiUse.Retail, 40, 30, 18,
            [new(HospetSide.West, road, 0)], null, 151, null);
        Assert.Equal(expected, result.Far);
        Assert.All(result.Setbacks.Values, setback => Assert.Equal(6, setback));
        Assert.Equal(3, result.CarSpaces);
    }

    [Fact]
    public void IndustryChecksAccessAndServiceParking()
    {
        var result = KalaburagiZoning.Calculate(KalaburagiUse.Industrial, 20, 30, 10,
            [new(HospetSide.East, 9, 0)], null, 1001, null);
        Assert.Null(result.Far);
        Assert.Equal(4.5m, result.Setbacks[HospetSide.East]);
        Assert.Equal(11, result.CarSpaces);
        Assert.Equal(2, result.ServiceSpaces);
    }

    [Fact]
    public void AmbiguousHeightOrEqualWidthRoadsRequireConfirmation()
    {
        Assert.Throws<ArgumentException>(() => KalaburagiZoning.Calculate(KalaburagiUse.House, 20, 20, 15,
            [new(HospetSide.North, 9, 0)], null, null, null));
        Assert.Throws<ArgumentException>(() => KalaburagiZoning.Calculate(KalaburagiUse.House, 20, 20, 12,
            [new(HospetSide.North, 9, 0), new(HospetSide.West, 9, 0)], null, null, null));
    }
}
