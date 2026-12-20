using Esti.Domain;
using Xunit;

namespace Esti.Domain.Tests;

public sealed class RoadWideningTests
{
    [Fact]
    public void NoWideningNeedsNoCut() => Assert.Equal(0, RoadWidening.SetbackStrip(9, null, null));

    [Fact]
    public void WideningWithoutASurveyedCutTakesHalfTheAddedWidth() =>
        Assert.Equal(1.5m, RoadWidening.SetbackStrip(9, 12, null));

    [Theory]
    [InlineData(9, 12, 1.5)] [InlineData(6, 18, 6)] [InlineData(12, 12, 0)] [InlineData(7.5, 9, 0.75)]
    public void StripIsHalfTheAddedRoadWidth(decimal existing, decimal proposed, decimal strip) =>
        Assert.Equal(strip, RoadWidening.SetbackStrip(existing, proposed, null));

    [Fact]
    public void ZeroCutIsAcceptedWhenWideningMissesThePlot() => Assert.Equal(0, RoadWidening.SetbackStrip(9, 12, 0));

    [Theory]
    [InlineData(9, 7)]
    [InlineData(0, 12)]
    public void ProposedWidthCannotShrinkOrLackAnExistingRoad(decimal existing, decimal proposed) =>
        Assert.Throws<ArgumentException>(() => RoadWidening.SetbackStrip(existing, proposed, 1));

    [Fact]
    public void PositiveCutNeedsProposedWidth() =>
        Assert.Throws<ArgumentException>(() => RoadWidening.SetbackStrip(9, null, 1));

    [Fact]
    public void NegativeCutIsRejected() =>
        Assert.Throws<ArgumentException>(() => RoadWidening.SetbackStrip(9, 12, -1));

    [Fact]
    public void NetAreaSubtractsOnlyTheCutStrips()
    {
        var (ns, ew, area) = RoadWidening.Net(20, 12, 1, 0, 0, 0.5m);
        Assert.Equal(19, ns);
        Assert.Equal(11.5m, ew);
        Assert.Equal(218.5m, area);
    }

    [Fact]
    public void RecordedAreaIsReducedByTheSameStrips()
    {
        var (_, _, area) = RoadWidening.Net(20, 12, 1, 0, 0, 0, recordedArea: 220);
        Assert.Equal(220 - (240 - 19 * 12), area);
    }

    [Theory]
    [InlineData(20, 12, 10, 0, 10, 0)]
    [InlineData(20, 12, 0, 6, 0, 6)]
    [InlineData(0, 12, 0, 0, 0, 0)]
    [InlineData(20, 12, -1, 0, 0, 0)]
    public void CutsThatConsumeTheSiteOrAreInvalidAreRejected(decimal ns, decimal ew, decimal n, decimal e, decimal s, decimal w) =>
        Assert.Throws<ArgumentException>(() => RoadWidening.Net(ns, ew, n, e, s, w));
}

public sealed class HospetRoadTypeTests
{
    [Theory]
    [InlineData(21, HospetRoadLine.National21)] [InlineData(21, HospetRoadLine.State21)]
    [InlineData(40, HospetRoadLine.National40)] [InlineData(40, HospetRoadLine.State40)]
    [InlineData(13, HospetRoadLine.District13)] [InlineData(25, HospetRoadLine.District25)]
    public void ClassificationsAreOfferedOnlyForTheirOwnWidth(decimal width, HospetRoadLine line)
    {
        Assert.Contains(line, HospetZoning.LinesFor(width));
        Assert.DoesNotContain(line, HospetZoning.LinesFor(width == 21 ? 40 : 21));
    }

    [Fact]
    public void OtherWidthsAreClassifiedByWidthOnly() =>
        Assert.Equal([HospetRoadLine.ByWidth], HospetZoning.LinesFor(12));

    [Fact]
    public void AMismatchedClassificationIsRejected() =>
        Assert.Throws<ArgumentException>(() => HospetZoning.OrderRoads([new(HospetSide.North, 12, HospetRoadLine.National21)]));

    [Fact]
    public void AMatchingClassificationIsAccepted() =>
        Assert.Single(HospetZoning.OrderRoads([new(HospetSide.North, 21, HospetRoadLine.State21)]));
}
