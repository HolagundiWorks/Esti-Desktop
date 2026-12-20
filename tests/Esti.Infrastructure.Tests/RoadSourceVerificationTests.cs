using Esti.Domain;
using Xunit;

namespace Esti.Domain.Tests;

/// <summary>
/// Pins road-width values to the published tables they were checked against on 17 December 2026.
/// Hospet: Master Plan (Revision 1), Annexure II, Table 18 (Hospet Urban Development Authority), read from the scanned
/// document. Kalaburagi: Master Plan Revision III 2041 draft Zonal Regulations, Table 17, read from the published PDF.
/// </summary>
public sealed class RoadSourceVerificationTests
{
    [Theory]
    [InlineData(HospetRoadLine.National21, 21)]
    [InlineData(HospetRoadLine.State21, 21)]
    [InlineData(HospetRoadLine.District13, 13)]
    [InlineData(HospetRoadLine.National40, 40)]
    [InlineData(HospetRoadLine.State40, 40)]
    [InlineData(HospetRoadLine.District25, 25)]
    public void HospetTable18ClassifiedRoadsMatchThePublishedDistances(HospetRoadLine line, double expected) =>
        Assert.Equal((decimal)expected, HospetZoning.BuildingLine(new(HospetSide.North, 12, line)));

    [Theory]
    [InlineData(30, 21)]
    [InlineData(24, 15)]
    [InlineData(20, 13)]
    [InlineData(18, 11)]
    public void HospetTable18WidthRowsMatchThePublishedDistances(double width, double expected) =>
        Assert.Equal((decimal)expected, HospetZoning.BuildingLine(new(HospetSide.North, (decimal)width)));

    [Theory]
    [InlineData(3)] [InlineData(4.5)] [InlineData(6)] [InlineData(7.5)] [InlineData(9)] [InlineData(10)]
    [InlineData(12)] [InlineData(15)] [InlineData(40)] [InlineData(45)] [InlineData(60)]
    public void HospetWidthsWithoutATable18RowHaveNoBuildingLine(double width) =>
        Assert.Null(HospetZoning.BuildingLine(new(HospetSide.North, (decimal)width)));

    [Fact]
    public void KalaburagiTable17ListsTheSame43StretchesInPublishedOrder()
    {
        decimal[] published =
        [
            18, 25.5m, 18, 25.5m, 18, 18, 18, 15,   // 1 Bangalore–Humnabad a–h
            18, 15,                                  // 2 Sedam, 3 S.B. Temple
            18, 18, 11.5m, 15,                       // 4 M.S.K. Mill a–d
            18, 18,                                  // 5 Old Jewargi, 6 Aland
            15, 15, 15, 15,                          // 7 Sulthanpur a–d
            11.5m, 11.5m, 11.5m,                     // 8 Darga, 9 Basaveshwar Nagar, 10 Azadapur
            7.5m, 9, 9, 11.5m,                       // 11–14 Bazar, Bazar, Shahabazar, Junge Brothers
            18, 11.5m, 15, 11.5m, 11.5m,             // 15 Shahabad, 16 Kusnoor ×2, 17 S.B. College, 18 Tank Bund
            9, 9, 11.5m,                             // 19 PDA ×2, 20 Station
            11.5m, 18, 9, 11.5m, 18,                 // 21 Hagaraga ×2, 22 KBN College, 23 Udanoor, 24 Kesartagi
            11.5m, 11.5m, 11.5m                      // Jeelanabad, 26 Rajapur, 27 Saw Mill
        ];
        Assert.Equal(published, KalaburagiRoadLines.DraftTable17.Select(line => line.FromCentre));
    }
}

/// <summary>
/// Belgaum Master Plan 2021 (Revision II) Zonal Regulations, Table 4: road bands are "within 6 m", "6 m and above
/// within 9 m", "9 m and above within 12 m", "12 m and above within 15 m" and "15 m and above".
/// Intensively populated residential FAR for a 300 m2 plot is read from the published table.
/// </summary>
public sealed class BelagaviRoadBandTests
{
    [Theory]
    [InlineData(5.99, 1.25)]
    [InlineData(6, 1.50)]
    [InlineData(8.99, 1.50)]
    [InlineData(9, 1.75)]
    [InlineData(11.99, 1.75)]
    [InlineData(12, 2.00)]
    [InlineData(14.99, 2.00)]
    [InlineData(15, 2.00)]
    [InlineData(30, 2.00)]
    public void FarFollowsTheHalfOpenRoadBandsForA300SquareMetrePlot(double road, double expected)
    {
        var result = RegionalZoning.Calculate(RegionalPlanningArea.Belagavi, RegionalBuildingUse.House, true,
            300, 20, 15, (decimal)road, 9, 0, null);
        Assert.Equal((decimal)expected, result.Far);
    }

    [Theory]
    [InlineData(9, 450, 2.00)]
    [InlineData(9, 750, 2.25)]
    [InlineData(9, 751, 2.50)]
    [InlineData(12, 750, 2.50)]
    [InlineData(12, 751, 2.75)]
    [InlineData(15, 450, 2.50)]
    [InlineData(15, 751, 3.00)]
    public void FarFollowsThePlotBandsOnWiderRoads(double road, double area, double expected)
    {
        var result = RegionalZoning.Calculate(RegionalPlanningArea.Belagavi, RegionalBuildingUse.House, true,
            (decimal)area, 25, (decimal)area / 25, (decimal)road, 9, 0, null);
        Assert.Equal((decimal)expected, result.Far);
    }
}
