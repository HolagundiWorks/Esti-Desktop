using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class HospetZoningTests
{
    [Theory]
    [InlineData("15", "1", 1)]
    [InlineData("15.01", "4.5", 2)]
    [InlineData("18", "4.5", 2)]
    [InlineData("18.01", "5", 2)]
    [InlineData("21", "5", 2)]
    [InlineData("21.01", "6", 2)]
    [InlineData("50", "12", 2)]
    [InlineData("50.01", "13", 2)]
    public void HeightBandsIncludeTheUpperEndpoint(string height, string front, int table)
    {
        var result = HospetZoning.Setbacks(HospetUse.Residential, 9, 12, Parse(height));
        Assert.Equal(Parse(front), result.Front);
        Assert.Equal(table, result.Table);
    }

    [Fact]
    public void Table1UsesDepthAndWidthSeparately()
    {
        Assert.Equal((2.5m, 2m, 0m, 1m, 1), HospetZoning.Setbacks(HospetUse.Commercial, 22, 9, 12));
        Assert.Equal(3m, HospetZoning.Setbacks(HospetUse.Commercial, 22, 9, 12, rightGarage: true).Right);
    }

    [Fact]
    public void NarrowerRoadReducesFarOnly()
    {
        var result = HospetZoning.Development(HospetUse.Residential, 800, 8);
        Assert.Equal((1.75m, 60m, 1400m, 480m, 2, 4), result);
        Assert.Equal(2.25m, HospetZoning.Development(HospetUse.Residential, 800, 12).Far);
        Assert.Equal(1.25m, HospetZoning.Development(HospetUse.Commercial, 240, 18).Far);
    }

    [Fact]
    public void DeviationScenarioAppliesRelativeIncreasesToRoadAdjustedValues()
    {
        var result = HospetZoning.DeviationScenario(HospetUse.Residential, 800, 8);
        Assert.Equal((1.75m, 60m, 1400m, 480m, 1.8375m, 72m, 1470m, 576m), result);
    }

    [Fact]
    public void WidestRoadSetsFrontAndSecondaryFrontUsesItsOwnDepth()
    {
        var roads = new[] { new HospetRoad(HospetSide.North, 18), new HospetRoad(HospetSide.East, 24) };
        var result = HospetZoning.SiteSetbacks(HospetUse.Residential, 25, 10, 12, roads);
        Assert.Equal(new HospetBoundary(HospetSide.East, "Front", 1m, 15m, 3m, true), result[1]);
        Assert.Equal(new HospetBoundary(HospetSide.North, "Front 2", 2.5m, 11m, 2.5m, true), result[0]);
        Assert.Equal("Rear", result[3].Role);
    }

    [Fact]
    public void EqualRoadsUseTheSelectedFrontToOrientThePlot()
    {
        var roads = new[] { new HospetRoad(HospetSide.North, 9), new HospetRoad(HospetSide.East, 9) };
        var north = HospetZoning.SiteSetbacks(HospetUse.Residential, 25, 10, 12, roads, HospetSide.North);
        var east = HospetZoning.SiteSetbacks(HospetUse.Residential, 25, 10, 12, roads, HospetSide.East);

        Assert.Equal((10m, 25m), HospetZoning.SiteDimensions(25, 10, HospetSide.North));
        Assert.Equal((25m, 10m), HospetZoning.SiteDimensions(25, 10, HospetSide.East));
        Assert.Equal(("Rear", 2m), (north[2].Role, north[2].Setback));
        Assert.Equal(("Rear", 1m), (east[3].Role, east[3].Setback));
    }

    [Fact]
    public void EqualRoadsRequireASelectionAndSurveyOffsetControlsTheBuildingLine()
    {
        var roads = new[]
        {
            new HospetRoad(HospetSide.North, 24, HospetRoadLine.National40, 11),
            new HospetRoad(HospetSide.East, 24)
        };
        Assert.Throws<ArgumentException>(() => HospetZoning.OrderRoads(roads));
        var result = HospetZoning.SiteSetbacks(HospetUse.Commercial, 20, 15, 19, roads, HospetSide.North);
        Assert.Equal(new HospetBoundary(HospetSide.North, "Front", 5m, 40m, 29m, false), result[0]);
        Assert.Equal(5m, result[1].EffectiveSetback);
    }

    [Theory]
    [InlineData(18, 11)]
    [InlineData(20, 13)]
    [InlineData(24, 15)]
    [InlineData(30, 21)]
    public void Table18UsesTheExactListedRoadWidth(int width, int line) =>
        Assert.Equal((decimal)line, HospetZoning.BuildingLine(new HospetRoad(HospetSide.North, width)));

    [Fact]
    public void Table12SeparatesGovernmentHospitalsFromOtherOccupancies()
    {
        Assert.Equal(2.4m, HospetZoning.Corridor(HospetCorridorUse.GovernmentHospital));
        Assert.Equal(1m, HospetZoning.Corridor(HospetCorridorUse.Residential));
        Assert.Equal(1.5m, HospetZoning.Corridor(HospetCorridorUse.Other));
        Assert.Null(HospetZoning.BuildingLine(new HospetRoad(HospetSide.North, 21)));
    }

    [Fact]
    public void AppliesParkingExceptionsAndSeparateAreaMinimum()
    {
        Assert.Equal(0m, HospetZoning.Parking(HospetParkingUse.Shop, 100).CarSpaces);
        Assert.Equal(2m, HospetZoning.Parking(HospetParkingUse.Shop, 100.01m).CarSpaces);
        Assert.Equal(6m, HospetZoning.Parking(HospetParkingUse.Storage, 501).CarSpaces);
        Assert.Equal(4m, HospetZoning.Parking(HospetParkingUse.Multifamily, 3, 2).CarSpaces);
        Assert.Equal((2m, 195m, 48.75m), HospetZoning.Parking(HospetParkingUse.Hospital, 16));
        Assert.Throws<ArgumentException>(() => HospetZoning.Parking(HospetParkingUse.Hostel, 1.5m));
    }

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
