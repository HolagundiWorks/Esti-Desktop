using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class HampiZoningTests
{
    [Fact]
    public void CoreVillageLandUseAndMinimumAreaFilterTheBuildingList()
    {
        var residential = HampiZoning.EligibleUses("Hampi", HampiArea.Core, HampiLandUse.Residential,
            HampiControl.Ordinary, 499, null, null);
        Assert.Contains(residential, use => use.Name == "Dwelling");
        Assert.DoesNotContain(residential, use => use.Name is "Nursery school" or "Shop" or "Government hospital");
        Assert.Contains(HampiZoning.EligibleUses("Hampi", HampiArea.Core, HampiLandUse.Residential,
            HampiControl.Ordinary, 500, null, null), use => use.Name == "Nursery school");
        Assert.Empty(HampiZoning.EligibleUses("Hampi", HampiArea.Core, HampiLandUse.Commercial,
            HampiControl.Ordinary, 1000, null, null));
        Assert.Contains(HampiZoning.EligibleUses("Kamalapura", HampiArea.Core, HampiLandUse.Commercial,
            HampiControl.Ordinary, 1000, null, null), use => use.Name == "Hotel");
    }

    [Theory]
    [InlineData(HampiControl.ProhibitedMonument)]
    [InlineData(HampiControl.HeritageOrEcological)]
    [InlineData(HampiControl.Unconfirmed)]
    public void RestrictedSiteHasNoBuildingChoices(HampiControl control) =>
        Assert.Empty(HampiZoning.EligibleUses("Anegundi", HampiArea.Core, HampiLandUse.Residential, control, 1000, null, null));

    [Fact]
    public void SettlementDistanceAndMonumentHeightAreMandatoryWhereApplicable()
    {
        Assert.Empty(HampiZoning.EligibleUses("Sanapura", HampiArea.Settlement, HampiLandUse.Residential,
            HampiControl.Ordinary, 500, 100.01m, null));
        var dwelling = Assert.Single(HampiZoning.EligibleUses("Sanapura", HampiArea.Settlement, HampiLandUse.Residential,
            HampiControl.Ordinary, 500, 100, null));
        Assert.Empty(HampiZoning.EligibleUses("Hampi", HampiArea.Core, HampiLandUse.Residential,
            HampiControl.RegulatedMonument, 500, null, null));
        Assert.Equal((1.50m, 70m, 5.5m, 2, 9m), HampiZoning.Limits(dwelling, HampiArea.Settlement, 500, 12, 5.5m));
        Assert.Equal((2m, 70m, 15m, 4, 9m), HampiZoning.Limits(dwelling, HampiArea.KondanayakanahalliCluster, 500, 12, null));
    }

    [Fact]
    public void LocalTablesApplyRatherThanHospetValues()
    {
        var setbacks = HampiZoning.Setbacks(HampiBuildingGroup.Commercial, 22, 10, false);
        Assert.Equal((3m, 2.5m, 1m, 1.5m), setbacks);
        Assert.Equal(12.5m, HampiZoning.BuildingLine(HampiRoadClass.Village));
        var shop = new HampiBuilding("Shop", HampiBuildingGroup.Commercial, ParkingInput: "Area", ParkingDivisor: 100);
        Assert.Equal((1.25m, 80m, 8m, null, 9m), HampiZoning.Limits(shop, HampiArea.Core, 240, 9.1m, null));
        Assert.Null(HampiZoning.Limits(shop, HampiArea.Core, 240, 9, null).Far);
        Assert.Equal((2m, 27.50m, 6.875m), HampiZoning.Parking(shop, 101, 0));
        Assert.Equal(0, HampiZoning.Parking(shop, 100, 0)!.Value.Spaces);
    }
}
