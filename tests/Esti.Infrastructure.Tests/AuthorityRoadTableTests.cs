using Esti.Domain;
using Xunit;

namespace Esti.Domain.Tests;

/// <summary>
/// Road-width bands and values checked against the published tables on 17 December 2026. Each test names its source.
/// Boundary widths are exercised because the sources word the bands differently ("up to", "and above", "over").
/// </summary>
public sealed class AuthorityRoadTableTests
{
    private static CityDwellingResult City(CityDwellingProfile profile, decimal depth, decimal frontage, decimal road,
        bool moderate = false) =>
        CityDwellingZoning.Calculate(profile, depth, frontage, 9.5m, road, road, 200, 0, moderate);

    // Tumakuru Master Plan Revision II, Table 4: road up to 9 → 1.50, above 9 up to 12 → 2.00, above 12 up to 18 → 2.50.
    [Theory]
    [InlineData(9, 1.50)] [InlineData(9.01, 2.00)] [InlineData(12, 2.00)] [InlineData(12.01, 2.50)] [InlineData(18, 2.50)]
    public void TumakuruTable4(double road, double far) =>
        Assert.Equal((decimal)far, City(CityDwellingProfile.Tumakuru, 60, 50, (decimal)road).Far);

    // Mysuru Master Plan II 2031, Table 6-1 (plot 2,000–4,000 m² shown at 3,000 m²).
    [Theory]
    [InlineData(12, 1.50)] [InlineData(12.01, 1.75)] [InlineData(18, 1.75)] [InlineData(18.01, 2.25)]
    [InlineData(24, 2.25)] [InlineData(24.01, 2.50)] [InlineData(30, 2.50)]
    public void MysuruTable61(double road, double far) =>
        Assert.Equal((decimal)far, City(CityDwellingProfile.Mysuru, 60, 50, (decimal)road).Far);

    // Bidar Master Plan, Table 3 (residential), plot over 1,000 m² shown at 1,500 m².
    [Theory]
    [InlineData(9, 1.25)] [InlineData(12, 1.50)] [InlineData(18, 1.75)] [InlineData(24, 1.75)] [InlineData(24.01, 2.00)]
    public void BidarTable3(double road, double far) =>
        Assert.Equal((decimal)far, City(CityDwellingProfile.Bidar, 50, 30, (decimal)road).Far);

    // Ballari (Bellary) Master Plan Revision I 2021, Table 4(a), plot 4,000–10,000 m² shown at 5,000 m².
    [Theory]
    [InlineData(6, 1.50)] [InlineData(9, 1.60)] [InlineData(12, 1.70)] [InlineData(12.01, 1.90)]
    [InlineData(18, 1.90)] [InlineData(18.01, 2.00)]
    public void BallariTable4a(double road, double far) =>
        Assert.Equal((decimal)far, City(CityDwellingProfile.Ballari, 100, 50, (decimal)road).Far);

    // Karwar Master Plan 2021 Revision I, Table IV(a), plot 1,000–4,000 m² shown at 3,000 m².
    [Theory]
    [InlineData(6, 1.55)] [InlineData(6.01, 2.25)] [InlineData(8.99, 2.25)] [InlineData(9, 2.50)]
    [InlineData(11.99, 2.50)] [InlineData(12, 3.00)]
    public void KarwarTableIV(double road, double far) =>
        Assert.Equal((decimal)far, City(CityDwellingProfile.Karwar, 60, 50, (decimal)road).Far);

    // Vijayapura Master Plan Revision II, Table 4.1, plot over 750 m² shown at 3,000 m².
    [Theory]
    [InlineData(8.99, false, 1.75)] [InlineData(9, false, 2.50)] [InlineData(11.99, false, 2.50)]
    [InlineData(12, false, 2.75)] [InlineData(15, false, 2.75)] [InlineData(15.01, false, 3.00)]
    [InlineData(8.99, true, 2.00)] [InlineData(9, true, 2.75)] [InlineData(12, true, 3.00)] [InlineData(15.01, true, 3.25)]
    public void VijayapuraTable41(double road, bool moderate, double far) =>
        Assert.Equal((decimal)far, City(CityDwellingProfile.Vijayapura, 60, 50, (decimal)road, moderate).Far);

    // Gadag–Betageri Zonal Regulations, Table 6: minimum road width per plot band (over 9, 12, 12, 15, 15 m).
    // Plots up to 120 m² list "Up to 6"; the app asks for confirmation instead (see the verification report).
    [Theory]
    [InlineData(200, 9, 18)] [InlineData(400, 12, 40)] [InlineData(600, 12, 60)]
    [InlineData(900, 15, 90)] [InlineData(1500, 15, 150)]
    public void GadagTable6RejectsTheMinimumWidthAndAcceptsOneAbove(double area, double minimum, double frontage)
    {
        Assert.Throws<ArgumentException>(() => CityDwellingZoning.Calculate(CityDwellingProfile.GadagBetageri,
            (decimal)(area / frontage), (decimal)frontage, 7m, (decimal)minimum, (decimal)minimum, 100, 0));
        _ = CityDwellingZoning.Calculate(CityDwellingProfile.GadagBetageri,
            (decimal)(area / frontage), (decimal)frontage, 7m, (decimal)minimum + .01m, (decimal)minimum + .01m, 100, 0);
    }

    // Mangaluru ZR, Table 3: building line from the road centre for each proposed road width.
    [Theory]
    [InlineData(6, 4.5)] [InlineData(7.5, 5.75)] [InlineData(9, 6.5)] [InlineData(12, 9.5)] [InlineData(18, 12.5)]
    [InlineData(24, 15.5)] [InlineData(30, 19)] [InlineData(45, 28.5)] [InlineData(60, 36)]
    public void MangaluruTable3Centreline(double road, double centreline) =>
        Assert.Equal((decimal)centreline, City(CityDwellingProfile.Mangaluru, 20, 15, (decimal)road).RoadCentreline);

    [Theory]
    [InlineData(12, 3.5)] [InlineData(18, 3.5)] [InlineData(24, 3.5)] [InlineData(30, 4)] [InlineData(45, 6)] [InlineData(60, 6)]
    public void MangaluruTable3FrontSetback(double road, double front) =>
        Assert.Equal((decimal)front, City(CityDwellingProfile.Mangaluru, 20, 15, (decimal)road).Front);

    // Hubballi–Dharwad Master Plan Revision II, Table 11-1 (residential): plot above 500 m² up to 4,000 m² shown at 1,000 m².
    [Theory]
    [InlineData(9, true, 2.00)] [InlineData(11.99, true, 2.00)] [InlineData(12, true, 2.50)]
    [InlineData(9, false, 2.50)] [InlineData(12, false, 2.75)]
    public void HubballiTable111(double road, bool zoneA, double far) =>
        Assert.Equal((decimal)far, RegionalZoning.Calculate(RegionalPlanningArea.HubballiDharwad, RegionalBuildingUse.House,
            zoneA, 1000, 40, 25, (decimal)road, 9, 0, null).Far);

    // Hampi Master Plan, Table 15: building line from the road centre.
    [Theory]
    [InlineData(HampiRoadClass.RuralHighway, 40)] [InlineData(HampiRoadClass.RuralMajorDistrict, 25)]
    [InlineData(HampiRoadClass.RuralOtherDistrict, 15)] [InlineData(HampiRoadClass.Village, 12.5)]
    [InlineData(HampiRoadClass.UrbanHighway, 21)] [InlineData(HampiRoadClass.UrbanMajorDistrict, 13)]
    public void HampiTable15(HampiRoadClass road, double line) => Assert.Equal((decimal)line, HampiZoning.BuildingLine(road));

    [Fact]
    public void HampiOtherRoadsHaveNoPrescribedBuildingLine() => Assert.Null(HampiZoning.BuildingLine(HampiRoadClass.Other));

    // Hampi Master Plan, Table 5 (core area, wide road): coverage and FAR by plot band for residential and commercial.
    [Theory]
    [InlineData(HampiLandUse.Residential, 200, 80, 1.50)] [InlineData(HampiLandUse.Residential, 400, 70, 1.40)]
    [InlineData(HampiLandUse.Residential, 600, 65, 1.30)] [InlineData(HampiLandUse.Residential, 900, 60, 1.20)]
    [InlineData(HampiLandUse.Residential, 1500, 60, 1.10)]
    [InlineData(HampiLandUse.Commercial, 200, 80, 1.25)] [InlineData(HampiLandUse.Commercial, 400, 70, 1.30)]
    [InlineData(HampiLandUse.Commercial, 600, 60, 1.40)] [InlineData(HampiLandUse.Commercial, 900, 55, 1.45)]
    [InlineData(HampiLandUse.Commercial, 1500, 50, 1.50)]
    public void HampiTable5(HampiLandUse land, double plot, double coverage, double far)
    {
        var use = HampiZoning.EligibleUses("Anegundi", HampiArea.Core, land, HampiControl.Ordinary, (decimal)plot, null, null)
            .First(item => item.Group == (land == HampiLandUse.Residential ? HampiBuildingGroup.Residential : HampiBuildingGroup.Commercial));
        var limits = HampiZoning.Limits(use, HampiArea.Core, (decimal)plot, 30, null);
        Assert.Equal((decimal)coverage, limits.Coverage);
        Assert.Equal((decimal)far, limits.Far);
    }

    // Karnataka Town and Country Planning Regulations 2025 (Gazette 19 May 2025), Table 5: setback and minimum road width.
    [Theory]
    [InlineData(17, 6, 12)] [InlineData(20, 7, 12)] [InlineData(23, 8, 15)] [InlineData(26, 9, 15)] [InlineData(29, 10, 18)]
    [InlineData(33, 11, 18)] [InlineData(38, 12, 24)] [InlineData(43, 13, 24)] [InlineData(48, 14, 30)] [InlineData(53, 16, 30)]
    public void KarnatakaTable5(double height, double setback, double road)
    {
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.MultipleDwellings, 80, 80, (decimal)height,
            [new(HospetSide.North, 12, 0)], null, 100, 0);
        Assert.Equal((decimal)road, result.MinimumRoadWidth);
        Assert.Equal((decimal)setback, result.Setbacks[HospetSide.South]);
    }

    // Same regulations, Table 6 (industrial): extent of site → front setback, FAR and minimum road width.
    [Theory]
    [InlineData(255, 3, 1.50, 9)] [InlineData(510, 3, 1.50, 9)] [InlineData(1020, 4.5, 1.75, 12)]
    [InlineData(2025, 8, 1.75, 12)] [InlineData(4050, 9, 2.00, 12)] [InlineData(8100, 10, 2.00, 12)]
    [InlineData(12200, 10, 2.25, 18)] [InlineData(12201, 10, 2.50, 18)]
    public void KarnatakaTable6(double area, double front, double far, double road)
    {
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.Industrial, 200, 200, 9,
            [new(HospetSide.North, 12, 0)], null, 100, null, surveyedNetArea: (decimal)area);
        Assert.Equal((decimal)road, result.MinimumRoadWidth);
        Assert.Equal((decimal)far, result.Far);
        Assert.Equal((decimal)front, result.Setbacks[HospetSide.North]);
    }

    // Same regulations, Table 9: minimum road width by building use.
    [Theory]
    [InlineData(KarnatakaBuildingUse.Hotel, 12)] [InlineData(KarnatakaBuildingUse.StarHotel, 15)]
    [InlineData(KarnatakaBuildingUse.HigherStarHotel, 15)] [InlineData(KarnatakaBuildingUse.School, 12)]
    [InlineData(KarnatakaBuildingUse.College, 18)] [InlineData(KarnatakaBuildingUse.NursingHome, 12)]
    [InlineData(KarnatakaBuildingUse.CommunityHall, 12)] [InlineData(KarnatakaBuildingUse.MarriageHall, 18)]
    public void KarnatakaTable9(KarnatakaBuildingUse use, double road)
    {
        var result = KarnatakaZoning.Calculate(true, use, 60, 60, 9, [new(HospetSide.North, 12, 0)], null, 100, 0);
        Assert.Equal((decimal)road, result.MinimumRoadWidth);
    }

    // Same regulations, Table 4 (residential) front setback by road band for a plot of 300–4,000 m².
    [Theory]
    [InlineData(8.99, 2.0)] [InlineData(9, 2.5)] [InlineData(18, 2.5)] [InlineData(18.01, 3.0)] [InlineData(30, 3.0)] [InlineData(30.01, 6.0)]
    public void KarnatakaTable4FrontSetbackFollowsTheRoadBand(double road, double front)
    {
        var result = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.SingleDwelling, 30, 20, 9,
            [new(HospetSide.North, (decimal)road, 0)], null, null, null);
        Assert.Equal((decimal)front, result.Setbacks[HospetSide.North]);
    }
}

public sealed class RoadWidthCatalogueTests
{
    public static TheoryData<string> Authorities =>
        ["hospet", "hampi", "belagavi", "hubballi-dharwad", "kalaburagi", "mysuru", "mangaluru", "tumakuru", "bidar",
         "karwar", "gadag-betageri", "ballari", "vijayapura", "karnataka", "bbmp"];

    [Theory, MemberData(nameof(Authorities))]
    public void WidthsAreAscendingPositiveAndWithinTheInputLimit(string authority)
    {
        var widths = RoadWidthCatalogue.For(authority);
        Assert.NotEmpty(widths);
        Assert.Equal(widths.OrderBy(w => w).Distinct(), widths);
        Assert.All(widths, w => Assert.InRange(w, 0.01m, 150m));
    }

    [Theory]
    [InlineData("belagavi", new[] { 6, 9, 12, 15 })] [InlineData("tumakuru", new[] { 9, 12, 18 })]
    [InlineData("mysuru", new[] { 12, 18, 24, 30 })] [InlineData("vijayapura", new[] { 9, 12, 15 })]
    [InlineData("bidar", new[] { 9, 12, 18, 24 })] [InlineData("karnataka", new[] { 9, 12, 15, 18, 24, 30 })]
    public void EveryRegulationThresholdCanBeSelected(string authority, int[] thresholds) =>
        Assert.All(thresholds, t => Assert.Contains((decimal)t, RoadWidthCatalogue.For(authority)));
}
