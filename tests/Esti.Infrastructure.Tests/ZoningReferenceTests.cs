using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class ZoningReferenceTests
{
    [Fact]
    public void EveryAuthorityHasDefinitionsAndRectangularTables()
    {
        Assert.NotEmpty(ZoningReference.All);
        foreach (var set in ZoningReference.All)
        {
            Assert.NotEmpty(set.Definitions);
            Assert.NotEmpty(set.Tables);
            foreach (var table in set.Tables)
            {
                Assert.Contains(table.Category, ZoningReference.Categories);
                Assert.NotEmpty(table.Rows);
                Assert.All(table.Rows, row => Assert.Equal(table.Columns.Count, row.Count));
            }
        }
    }

    [Fact]
    public void HospetReferenceCoversTheRequestedTableKinds()
    {
        var hospet = ZoningReference.All.Single(set => set.Id == "hospet");
        foreach (var category in ZoningReference.Categories.Where(category => category != ZoningReference.Other))
            Assert.Contains(hospet.Tables, table => table.Category == category);
    }

    [Fact]
    public void HospetTallBuildingRowsMatchTheCalculator()
    {
        var table = ZoningReference.All.Single(set => set.Id == "hospet").Tables
            .Single(table => table.Category == ZoningReference.TallBuildings);
        Assert.Equal(["Over 15 up to 18 m", "4.5 m"], table.Rows[0]);
        Assert.Equal(["Over 50 m", "13 m"], table.Rows[^1]);
    }

    [Fact]
    public void HospetParkingRatesMatchTheCalculator()
    {
        foreach (var (use, _, _, divisor) in ZoningReference.HospetParkingBases)
        {
            Assert.Equal(1, HospetZoning.Parking(use, divisor).CarSpaces);
            Assert.Equal(2, HospetZoning.Parking(use, divisor + 1).CarSpaces);
        }
    }

    [Fact]
    public void BengaluruFarReferenceMatchesBaseFar()
    {
        var table = ZoningReference.All.Single(set => set.Id == "bbmp").Tables.First(table => table.Title == "FAR in Residential (Main)");
        Assert.Equal("1.75", table.Rows[0][1]);
        Assert.Equal("3", table.Rows[3][5]);
        Assert.Equal(BengaluruZoning.BaseFar(BengaluruZone.ResidentialMain, 1000, 18)!.Value.ToString("0.##"), table.Rows[1][2]);
    }

    [Fact]
    public void KalaburagiAndKarnatakaGeneralReferencesMatchTheCalculators()
    {
        var kalaburagi = ZoningReference.All.Single(set => set.Id == "kalaburagi");
        var tall = kalaburagi.Tables.Single(table => table.Category == ZoningReference.TallBuildings);
        Assert.Equal(["Over 15 up to 18 m", "6 m"], tall.Rows[0]);
        Assert.Equal(["Over 50 m", "16 m"], tall.Rows[^1]);
        var far = kalaburagi.Tables.First(table => table.Title.StartsWith("Floor area ratio for houses", StringComparison.Ordinal));
        Assert.Equal("2", far.Rows[0][1]);
        Assert.Equal("3", far.Rows[2][3]);
        Assert.Equal(KalaburagiRoadLines.DraftTable17.Count,
            kalaburagi.Tables.Single(table => table.Category == ZoningReference.BuildingLine).Rows.Count);

        var general = ZoningReference.All.Single(set => set.Id == "karnataka-general");
        var high = general.Tables.Single(table => table.Category == ZoningReference.TallBuildings);
        Assert.Equal(["Over 15 up to 18 m", "6 m", "12 m"], high.Rows[0]);
        Assert.Equal(11, high.Rows.Count);
        foreach (var set in new[] { kalaburagi, general })
            foreach (var table in set.Tables)
                Assert.All(table.Rows, row => Assert.Equal(table.Columns.Count, row.Count));
    }
}
