using Esti.Domain;
using Xunit;

namespace Esti.Domain.Tests;

public sealed class SiteSidesTests
{
    private static IReadOnlyDictionary<string, string> Labels(params (string, decimal)[] roads) => SiteSides.Labels(roads);

    [Fact]
    public void TheWidestRoadIsFront1AndTheNextIsFront2()
    {
        var labels = Labels(("North", 9), ("East", 12), ("South", 0), ("West", 0));
        Assert.Equal("Front 1", labels["East"]);
        Assert.Equal("Front 2", labels["North"]);
    }

    [Fact]
    public void EqualRoadsAreNumberedClockwiseFromNorth()
    {
        var labels = Labels(("North", 12), ("East", 12), ("South", 12), ("West", 12));
        Assert.Equal(["Front 1", "Front 2", "Front 3", "Front 4"], new[] { labels["North"], labels["East"], labels["South"], labels["West"] });
    }

    [Fact]
    public void ATieThatStartsPastNorthStillGoesClockwise()
    {
        var labels = Labels(("East", 9), ("West", 9), ("South", 6));
        Assert.Equal("Front 1", labels["East"]);
        Assert.Equal("Front 2", labels["West"]);
        Assert.Equal("Front 3", labels["South"]);
    }

    [Theory]
    [InlineData("North", "South", "East", "West")]   // facing south into the plot, east is on the left
    [InlineData("East", "West", "South", "North")]
    [InlineData("South", "North", "West", "East")]
    [InlineData("West", "East", "North", "South")]
    public void RearLeftAndRightAreNamedFromFront1LookingIntoThePlot(string front, string rear, string left, string right)
    {
        var labels = Labels((front, 9));
        Assert.Equal("Front 1", labels[front]);
        Assert.Equal("Rear", labels[rear]);
        Assert.Equal("Left", labels[left]);
        Assert.Equal("Right", labels[right]);
    }

    [Fact]
    public void ASecondRoadKeepsItsFrontNumberInsteadOfRearLeftOrRight()
    {
        var labels = Labels(("North", 12), ("South", 9));
        Assert.Equal("Front 1", labels["North"]);
        Assert.Equal("Front 2", labels["South"]);
        Assert.Equal("Left", labels["East"]);
        Assert.Equal("Right", labels["West"]);
    }

    [Fact]
    public void NoRoadMeansNoLabels()
    {
        Assert.All(Labels(("North", 0), ("East", 0)).Values, label => Assert.Equal("", label));
        Assert.Equal("", SiteSides.PrimaryFront([("North", 0m)]));
    }

    [Fact]
    public void PrimaryFrontIsTheSideOfFront1() =>
        Assert.Equal("West", SiteSides.PrimaryFront([("North", 9m), ("West", 15m)]));
}
