using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class DraftMeasurementTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-draft-").FullName;

    private static MeasurementRow Wall(string id, string length, bool deduct = false) =>
        new(id, "", deduct, "1", length, "230 mm", "3", "", "Measured on site");

    private static DraftItem Item(params MeasurementRow[] rows) =>
        new("wall", "Shell", "Masonry", "Wall specification", "masonry", null, null, rows);

    [Fact]
    public void WallCalculationKeepsExactUnitsAndStableReferencesAfterSorting()
    {
        var gross = Wall("gross", "12 m");
        var openings = Wall("door", "0.9m", true) with { Count = "2", C = "2.1 m" };
        var linked = Wall("part", "") with { Formula = "ROUND($gross / 2, 4)" };
        var sheet = MeasurementCalculator.Calculate(Item(linked, openings, gross));
        Assert.Equal(8.28m, sheet.Rows["gross"].Quantity);
        Assert.Equal(-.8694m, sheet.Rows["door"].Quantity);
        Assert.Equal(4.14m, sheet.Rows["part"].Quantity);
        Assert.Equal(11.5506m, sheet.Net);
        var wall = MeasurementCalculator.Calculate(Item(gross, openings));
        Assert.Equal(7.4106m, wall.Net);
        var imperial = new DraftItem("length","","","Length","length",null,null,[Wall("feet","10 ft")]);
        Assert.Equal(3.048m, MeasurementCalculator.Calculate(imperial).Net);
    }

    [Theory]
    [InlineData("", "", "blank")]
    [InlineData("12 kg", "", "compatible")]
    [InlineData("12", "A+B", "yield")]
    [InlineData("12", "A+1", "dimensions")]
    [InlineData("12", "$missing", "Missing")]
    [InlineData("12", "$gross", "Circular")]
    [InlineData("12", "A*B*C/0", "Division")]
    [InlineData("12", "A*B*C*79228162514264337593543950335", "range")]
    public void InvalidRowsSuppressNet(string length, string formula, string diagnostic)
    {
        var result = MeasurementCalculator.Calculate(Item(Wall("gross", length) with { Formula = formula }));
        Assert.Null(result.Net);
        Assert.Contains(diagnostic, result.Rows["gross"].Diagnostic);
    }

    [Fact]
    public void MigratesExistingEstimateAndPersistsPinnedQuantitiesWithOptimisticWrites()
    {
        var path = Path.Combine(directory, "test.esti");
        var copy = Path.Combine(directory, "copy.esti");
        var store = new SqliteProjectWorkbook();
        var project = store.Create(path, new("", "Synthetic", "", ""));
        var estimate = store.CreateEstimate(path, project.Id, new("Civil", EstimateType.Civil, ""));
        var pinned = new WorkDefinition("test",1,"Brickwork specification","m³","Works","00-Default","Fixture","Synthetic","");
        store.PinResource(path, project.Id, pinned);
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            db.Open();
            using var sql = db.CreateCommand();
            sql.CommandText = "DROP TABLE estimate_draft; PRAGMA user_version=4;";
            sql.ExecuteNonQuery();
        }
        Assert.Empty(store.ReadDraft(path, project.Id, estimate.Id).Items);
        store.Open(path);
        Assert.Single(Directory.GetFiles(directory,"*.schema4.*.estibak"));
        var initial = store.ReadDraft(path, project.Id, estimate.Id);
        var wall = Item(Wall("gross","12"), Wall("door",".9",true) with { A = "0.9", Count = "2", C = "2.1" })
            with { Description = pinned.Name, ResourceId = pinned.Id, ResourceVersion = pinned.Version };
        var saved = store.SaveDraft(path, project.Id, estimate.Id, initial with { Items = [wall] });
        Assert.Throws<InvalidOperationException>(() => store.SaveDraft(path, project.Id, estimate.Id, initial));
        var reopened = store.ReadDraft(path, project.Id, estimate.Id);
        Assert.Equal(saved.Version, reopened.Version);
        Assert.Equal(7.4106m, MeasurementCalculator.Calculate(Assert.Single(reopened.Items)).Net);
        Assert.Throws<ArgumentException>(() => store.SaveDraft(path, project.Id, estimate.Id,
            reopened with { Items = [wall with { Template = "count" }] }));
        store.Duplicate(path, copy, project);
        Assert.Equal(7.4106m, MeasurementCalculator.Calculate(Assert.Single(
            store.ReadDraft(copy, store.Open(copy).Id, estimate.Id).Items)).Net);
    }

    public void Dispose() => Directory.Delete(directory, true);
}
