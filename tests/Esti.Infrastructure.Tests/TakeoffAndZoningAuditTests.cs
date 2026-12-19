using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>Drawing takeoff, openings, reinforcement and zoning band boundaries, with hand-worked values.</summary>
public sealed class TakeoffAndZoningAuditTests
{
    private static DrawingPoint P(double x, double y) => new(x, y);

    private static DrawingEvidence Evidence(string mode, string unit, decimal scale, params DrawingPoint[] points) =>
        new("d", "hash", 1, mode, unit, scale, points);

    // -------------------------------------------------------- Drawing takeoff

    [Fact]
    public void PolylineLengthSumsSegmentsAtScale() =>
        Assert.Equal(1.2m, Evidence("Length", "m", .1m, P(0, 0), P(3, 4), P(3, 11)).Quantity()); // (5 + 7) x 0.1

    [Fact]
    public void SquareAreaUsesScaleSquared() =>
        Assert.Equal(1m, Evidence("Area", "m²", .1m, P(0, 0), P(10, 0), P(10, 10), P(0, 10)).Quantity());

    [Fact]
    public void ClosedOutlineGivesTheSameAreaAsOpen() =>
        Assert.Equal(
            Evidence("Area", "m²", 1, P(0, 0), P(4, 0), P(0, 3)).Quantity(),
            Evidence("Area", "m²", 1, P(0, 0), P(4, 0), P(0, 3), P(0, 0)).Quantity());

    [Fact]
    public void TriangleAreaIsHalfBaseTimesHeight() =>
        Assert.Equal(6m, Evidence("Area", "m²", 1, P(0, 0), P(4, 0), P(0, 3)).Quantity());

    [Fact]
    public void ConcaveOutlineAreaIsExact() =>
        // L-shape: 4 x 4 square less a 2 x 2 corner = 12.
        Assert.Equal(12m, Evidence("Area", "m²", 1, P(0, 0), P(4, 0), P(4, 2), P(2, 2), P(2, 4), P(0, 4)).Quantity());

    [Fact]
    public void ClockwiseAndAnticlockwiseOutlinesAgree() =>
        Assert.Equal(
            Evidence("Area", "m²", 1, P(0, 0), P(4, 0), P(4, 3), P(0, 3)).Quantity(),
            Evidence("Area", "m²", 1, P(0, 0), P(0, 3), P(4, 3), P(4, 0)).Quantity());

    [Fact]
    public void BowtieOutlineIsRejected() =>
        Assert.Throws<ArgumentException>(() => Evidence("Area", "m²", 1, P(0, 0), P(4, 4), P(4, 0), P(0, 4)).Quantity());

    [Fact]
    public void CollinearOutlineIsRejected() =>
        Assert.Throws<ArgumentException>(() => Evidence("Area", "m²", 1, P(0, 0), P(1, 1), P(2, 2)).Quantity());

    [Fact]
    public void CountReturnsPointCount() => Assert.Equal(3m, Evidence("Count", "each", 1, P(0, 0), P(1, 1), P(2, 2)).Quantity());

    [Theory]
    [InlineData("Length", "m", 1)]
    [InlineData("Area", "m²", 2)]
    [InlineData("Volume", "m³", 4)]
    public void TooFewPointsOrUnsupportedModesAreRejected(string mode, string unit, int points) =>
        Assert.Throws<ArgumentException>(() => Evidence(mode, unit, 1, Enumerable.Range(0, points).Select(i => P(i, i * i)).ToArray()).Quantity());

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ScaleMustBePositive(double scale) =>
        Assert.Throws<ArgumentException>(() => Evidence("Length", "m", (decimal)scale, P(0, 0), P(1, 0)).Quantity());

    [Fact]
    public void NonFiniteCoordinatesAreRejected() =>
        Assert.Throws<ArgumentException>(() => Evidence("Length", "m", 1, P(0, 0), P(double.NaN, 1)).Quantity());

    [Fact]
    public void CalibrationGivesMetresPerDrawingUnit()
    {
        Assert.Equal(.05m, DrawingEvidence.Calibrate(P(0, 0), P(60, 80), 5m));
        Assert.Throws<ArgumentException>(() => DrawingEvidence.Calibrate(P(1, 1), P(1, 1), 5m));
        Assert.Throws<ArgumentException>(() => DrawingEvidence.Calibrate(P(0, 0), P(1, 1), 0m));
    }

    // ----------------------------------------------------------------- Openings

    private static WallOpening Opening(string mark, decimal offset, decimal sill, decimal width, decimal height) =>
        new(mark, mark, offset, sill, width, height, "Schedule");

    [Fact]
    public void OpeningDeductionSumsWidthTimesHeight() =>
        Assert.Equal(.9m * 2.1m + 1.2m * 1.2m,
            WallOpening.DeductionArea([Opening("D1", 0, 0, .9m, 2.1m), Opening("W1", 2, .9m, 1.2m, 1.2m)], 5, 3));

    [Fact]
    public void OpeningMayTouchTheWallEdgeAndAnotherOpening() =>
        Assert.Equal(2 * 1m, WallOpening.DeductionArea([Opening("A", 0, 0, 1, 1), Opening("B", 1, 0, 1, 1)], 2, 1));

    [Theory]
    [InlineData(4.5, 0, 1, 1)]   // runs past the right end
    [InlineData(0, 2.5, 1, 1)]   // head above the wall
    public void OpeningBeyondTheWallIsRejected(decimal offset, decimal sill, decimal width, decimal height) =>
        Assert.Throws<ArgumentException>(() => WallOpening.DeductionArea([Opening("A", offset, sill, width, height)], 5, 3));

    [Fact]
    public void OverlappingOpeningsAreRejected() =>
        Assert.Throws<ArgumentException>(() => WallOpening.DeductionArea([Opening("A", 0, 0, 1, 1), Opening("B", .5m, .5m, 1, 1)], 5, 3));

    [Fact]
    public void DuplicateMarksAreRejected() =>
        Assert.Throws<ArgumentException>(() => WallOpening.ValidateSchedule(
            [Opening("A", 0, 0, 1, 1) with { Id = "1" }, Opening("a", 2, 0, 1, 1) with { Id = "2" }]));

    // ------------------------------------------------------------ Reinforcement

    [Fact]
    public void BarMassIsCountTimesCuttingLengthTimesUnitMass()
    {
        var bar = new ReinforcementBar("b", "B1", "Fe500", 12, "straight", 3.5m, 4, .888m);
        var element = new MeasuredElement("e", "C1", MeasuredElementKind.RectangularColumn, "b", "l", null, .3m, .3m, null, 5, 0, "Drawing")
            { Reinforcement = new ReinforcementSet("Drawing R1", [bar]) };
        var quantity = Assert.Single(ReinforcementTakeoff.Calculate(element));
        Assert.Equal(20, quantity.TotalCount);
        Assert.Equal(70m, quantity.TotalLengthMetres);
        Assert.Equal(62.16m, quantity.TotalMassKg);
    }

    [Fact]
    public void SegmentsMustReconcileToTheCuttingLength()
    {
        Assert.Equal(3.2m, ReinforcementBar.SegmentCuttingLength([1, 2, .5m], -.3m));
        Assert.Throws<ArgumentException>(() => ReinforcementBar.SegmentCuttingLength([1], -1));
        Assert.Throws<ArgumentException>(() => ReinforcementBar.SegmentCuttingLength([], 0));
    }

    // ------------------------------------------------------------------ Hospet

    [Theory]
    [InlineData(240, 12, 1, 1)]
    [InlineData(240.01, 12, 2, 2)]
    [InlineData(500, 6, 1, 2)]
    [InlineData(500.01, 12, 3, 3)]
    [InlineData(1000, 18, 4, 4)]
    [InlineData(1000.01, 18, 5, 5)]
    [InlineData(1500, 5.99, 1, 5)]
    public void FarRowIsTheLesserOfPlotAndRoadRows(decimal area, decimal road, int farRow, int coverageRow)
    {
        var result = HospetZoning.Development(HospetUse.Residential, area, road);
        Assert.Equal(farRow, result.FarRow);
        Assert.Equal(coverageRow, result.CoverageRow);
    }

    [Theory]
    [InlineData(15, 1, 1.5)]
    [InlineData(15.01, 2, 4.5)]
    [InlineData(18, 2, 4.5)]
    [InlineData(18.01, 2, 5)]
    [InlineData(21, 2, 5)]
    [InlineData(50, 2, 12)]
    [InlineData(50.01, 2, 13)]
    public void TallBuildingsSwitchToTable2AtFifteenMetres(decimal height, int table, decimal front)
    {
        var result = HospetZoning.Setbacks(HospetUse.Residential, 20, 15, height);
        Assert.Equal(table, result.Table);
        if (table == 2) Assert.Equal(front, result.Front);
    }

    [Fact]
    public void ScenarioFactorsAreFivePercentAndTwentyPercent()
    {
        var scenario = HospetZoning.DeviationScenario(HospetUse.Residential, 300, 12);
        Assert.Equal(scenario.Far * 1.05m, scenario.ScenarioFar);
        Assert.Equal(scenario.CoveragePercent * 1.2m, scenario.ScenarioCoveragePercent);
        Assert.Equal(300 * scenario.Far * 1.05m, scenario.ScenarioFloorArea);
    }

    [Theory]
    [InlineData(HospetParkingUse.Multifamily, 10, 2, 7)]
    [InlineData(HospetParkingUse.Multifamily, 9, 0, 5)]
    [InlineData(HospetParkingUse.Shop, 100, 0, 0)]
    public void ParkingSpacesRoundUp(HospetParkingUse use, decimal basis, decimal large, decimal spaces) =>
        Assert.Equal(spaces, HospetZoning.Parking(use, basis, large).CarSpaces);

    [Fact]
    public void FractionalDwellingCountsAreRejected() =>
        Assert.Throws<ArgumentException>(() => HospetZoning.Parking(HospetParkingUse.Multifamily, 2.5m));

    // ---------------------------------------------------------------- Bengaluru

    [Theory]
    [InlineData(360, 12, "1.75")]
    [InlineData(360.01, 18, "2.25")]
    [InlineData(1000, 30, "2.25")]    // plot band 1 limits the 30 m road
    [InlineData(1000.01, 30, "2.5")]
    [InlineData(2000, 31, "2.5")]
    [InlineData(2000.01, 31, "3")]
    [InlineData(4000, 31, "3")]
    public void ResidentialMainFarUsesTheLowerBand(decimal area, decimal road, string far) =>
        Assert.Equal(decimal.Parse(far, System.Globalization.CultureInfo.InvariantCulture),
            BengaluruZoning.BaseFar(BengaluruZone.ResidentialMain, area, road));

    [Fact]
    public void BusinessZoneNineMetreRoadNeedsSeparateReview()
    {
        Assert.Equal(1.5m, BengaluruZoning.BaseFar(BengaluruZone.CommercialBusiness, 500, 8.99m));
        Assert.Null(BengaluruZoning.BaseFar(BengaluruZone.CommercialBusiness, 500, 9));
        Assert.Equal(1.75m, BengaluruZoning.BaseFar(BengaluruZone.CommercialBusiness, 500, 9.01m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4000.01)]
    public void FarRejectsAreasOutsideTheTable(decimal area) =>
        Assert.Throws<ArgumentException>(() => BengaluruZoning.BaseFar(BengaluruZone.ResidentialMain, area, 12));

    [Theory]
    [InlineData(60, ".75", "0")]
    [InlineData(60.01, ".9", ".7")]
    [InlineData(150, ".9", ".7")]
    [InlineData(150.01, "1", ".8")]
    [InlineData(250, "1", ".8")]
    public void SmallPlotSetbacksSwitchAtTheBandLimits(decimal area, string front, string rear)
    {
        var result = BengaluruZoning.Setbacks(area, 10, 10, 9, 0, true, 0);
        Assert.Equal(decimal.Parse(front, System.Globalization.CultureInfo.InvariantCulture), result.Front);
        Assert.Equal(decimal.Parse(rear, System.Globalization.CultureInfo.InvariantCulture), result.Rear);
    }

    [Fact]
    public void LargePlotSetbacksArePercentagesOfTheDimensions()
    {
        var result = BengaluruZoning.Setbacks(300, 25, 12, 9, 0, true, 0);
        Assert.Equal(3m, result.Front);
        Assert.Equal(2m, result.Rear);
        Assert.Equal(.96m, result.Left);
        Assert.Equal(.96m, result.Right);
    }

    [Theory]
    [InlineData(15, 5)]
    [InlineData(15.01, 6)]
    [InlineData(18, 6)]
    [InlineData(18.01, 7)]
    [InlineData(50, 14)]
    [InlineData(50.01, 16)]
    public void TallBuildingSetbacksFollowTheHeightBands(decimal height, decimal setback) =>
        Assert.Equal(setback, BengaluruZoning.Setbacks(500, 25, 20, height, 0, true, 0).Left);

    [Fact]
    public void ParkingStiltCountsTowardsTotalHeight() =>
        Assert.Equal(6m, BengaluruZoning.Setbacks(500, 25, 20, 15, 3, true, 0).Left); // 18 m total

    [Fact]
    public void BuildingLineRaisesTheFrontSetback() =>
        Assert.Equal(9m, BengaluruZoning.Setbacks(300, 25, 12, 9, 0, true, 9).Front);

    [Fact]
    public void SmallPlotAboveTwelveMetresIsRejected() =>
        Assert.Throws<ArgumentException>(() => BengaluruZoning.Setbacks(250, 20, 12, 12.01m, 0, true, 0));

    [Fact]
    public void ApartmentParkingAddsTenPercentVisitorSpaces()
    {
        var (resident, visitor) = BengaluruZoning.ApartmentParking(5, 8);
        Assert.Equal(11m, resident);
        Assert.Equal(2m, visitor);
        Assert.Throws<ArgumentException>(() => BengaluruZoning.ApartmentParking(0, 0));
        Assert.Throws<ArgumentException>(() => BengaluruZoning.ApartmentParking(1.5m, 2));
    }

    [Theory]
    [InlineData(BengaluruUse.Retail, 50, 1)]
    [InlineData(BengaluruUse.Retail, 50.01, 2)]
    [InlineData(BengaluruUse.Restaurant, 75, 1)]
    [InlineData(BengaluruUse.Hotel, 160.5, 3)]
    public void CommercialParkingRoundsUp(BengaluruUse use, decimal area, decimal spaces) =>
        Assert.Equal(spaces, BengaluruZoning.CommercialParking(use, area));

    // -------------------------------------------------------------------- Hampi

    [Theory]
    [InlineData(HampiRoadClass.RuralHighway, 40)]
    [InlineData(HampiRoadClass.UrbanHighway, 21)]
    [InlineData(HampiRoadClass.Village, 12.5)]
    public void HampiBuildingLinesMatchTheTable(HampiRoadClass road, decimal line) =>
        Assert.Equal(line, HampiZoning.BuildingLine(road));

    [Fact]
    public void HampiOtherRoadHasNoBuildingLine() => Assert.Null(HampiZoning.BuildingLine(HampiRoadClass.Other));

    [Fact]
    public void HampiGarageGivesAtLeastAThreeMetreRightSetback() =>
        Assert.True(HampiZoning.Setbacks(HampiBuildingGroup.Residential, 10, 8, true).Right >= 3m);

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(10, 0)]
    public void HampiRejectsNonPositiveDimensions(decimal depth, decimal width) =>
        Assert.Throws<ArgumentException>(() => HampiZoning.Setbacks(HampiBuildingGroup.Residential, depth, width, false));
}
