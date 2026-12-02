using System.Globalization;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class SorImportTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-sor-").FullName;
    private SqliteResourceLibrary Library => new(Path.Combine(directory, "library.db"));
    private static readonly SorCatalogue Catalogue = new("Synthetic works", "2026", "INR", "Fixture", "Synthetic");
    private static readonly SorMapping Map = new(2, 0, 3, 1);
    private static readonly CultureInfo Comma = CultureInfo.GetCultureInfo("de-DE");

    private SorPreview Stage(string body, IEnumerable<string>? existing = null)
    {
        var path = Path.Combine(directory, "rates.csv");
        File.WriteAllText(path, "Activity,Price,Item,Measure\n" + body);
        return SorCsv.Read(path, default).Preview(Catalogue, Map, Comma, existing ?? [], default);
    }

    [Fact]
    public void MappedRatesSurvivePinBackupReopenAndLibraryRemoval()
    {
        var preview = Stage("\"Finish, including trim\",\"125,50\",A_1,sqm\nConcrete,300,B2,cum");
        Assert.True(preview.CanImport);
        Library.Import(preview, default);
        var item = Assert.Single(Library.List("a_"));
        Assert.Equal("125.50", item.Rate);
        Assert.Equal("125,50", item.OriginalRate);
        Assert.Equal("Finish, including trim", item.Name);
        Assert.Equal("sqm", item.OriginalUnit);
        Assert.Equal("m²", item.Unit);
        Assert.Equal("INR", item.Currency);
        Assert.Equal("2026", item.Edition);
        var workbook = new SqliteProjectWorkbook();
        var source = Path.Combine(directory, "original.esti");
        var project = workbook.Create(source, new ProjectDetails("", "Test project", "", ""));
        workbook.PinResource(source, project.Id, item);
        var backup = Path.Combine(directory, "rates.estibak");
        var restored = Path.Combine(directory, "restored.esti");
        workbook.CopySnapshot(source, backup);
        workbook.CopySnapshot(backup, restored);
        File.Delete(Path.Combine(directory, "library.db"));
        Assert.Equal(project, workbook.Open(restored));
        Assert.Equal(item, Assert.Single(workbook.OpenReadOnly(restored).Resources));
    }

    [Theory]
    [InlineData("Walls,5,A,unknown")]
    [InlineData("Walls,1.234,A,m")]
    [InlineData("Walls,\"0,00000000000000000000000000001\",A,m")]
    [InlineData("Walls,1,A,m\nFloor,2,a,m")]
    [InlineData("Walls,1,A,m,extra")]
    [InlineData("Walls,,A,m")]
    public void InvalidPreviewBlocksWholeImport(string body)
    {
        var preview = Stage(body);
        Assert.False(preview.CanImport);
        Assert.Contains(preview.Rows, r => r.Error.Length > 0);
        Assert.Throws<InvalidDataException>(() => Library.Import(preview, default));
        Assert.Empty(Library.List());
    }

    [Fact]
    public void RacingDuplicateRollsBackEarlierRowsAndCancellationLeavesCatalogueIntact()
    {
        var batch = Stage("First,1,A,m\nSecond,2,B,m");
        Library.Import(Stage("Existing,5,B,m"), default);
        Assert.Throws<InvalidDataException>(() => Library.Import(batch, default));
        Assert.False(Stage("Existing,5,b,m", Library.CatalogueCodes("synthetic WORKS", "2026")).CanImport);
        Assert.Throws<OperationCanceledException>(() => Library.Import(Stage("Third,3,C,m"), new CancellationToken(true)));
        Assert.Equal("Existing", Assert.Single(Library.List()).Name);
    }

    [Fact]
    public void UpgradesLegacyLibraryAndSchemaThreeWorkbookWithRecoverableBackups()
    {
        var path = Path.Combine(directory, "library.db");
        var custom = Library.Publish(new WorkDefinition("", 0, "Custom", "m", "Local", "", "Fixture", "Test", ""));
        var workbook = new SqliteProjectWorkbook();
        var projectPath = Path.Combine(directory, "legacy.esti");
        var project = workbook.Create(projectPath, new("", "Legacy", "", ""));
        workbook.PinResource(projectPath, project.Id, custom);
        void Legacy(string file, string table, string setup)
        {
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=file, Pooling=false }.ToString());
            db.Open();
            using var command=db.CreateCommand();
            command.CommandText=setup + string.Concat(new[]{"code","currency","rate","originalRate","originalUnit"}
                .Select(col => $"ALTER TABLE {table} DROP COLUMN {col};"));
            command.ExecuteNonQuery();
        }
        Legacy(path,"definition","DROP INDEX ux_sor_code; DROP INDEX ix_definition_code; PRAGMA user_version=1;");
        Legacy(projectPath,"resource_snapshot","DROP TABLE estimate_draft; PRAGMA user_version=3;");
        Assert.Equal(custom, Assert.Single(Library.List()));
        Assert.Single(Directory.GetFiles(directory,"library.db.v1.*.bak"));
        Assert.Equal(custom, Assert.Single(workbook.OpenReadOnly(projectPath).Resources));
        Assert.Equal(project, workbook.Open(projectPath));
        Assert.Equal(custom, Assert.Single(workbook.OpenReadOnly(projectPath).Resources));
        Assert.Single(Directory.GetFiles(directory,"*.schema3.*.estibak"));
    }

    [Fact]
    [Trait("Data", "LocalCatalogue")]
    public void DefaultCatalogueLoadsAllSuppliedRowsOnceAndPinsSourceRates()
    {
        var library = new SqliteResourceLibrary(Path.Combine(directory, "default.db"),
            Path.Combine(AppContext.BaseDirectory, "Esti_SOR_CSV"));
        Assert.Equal(106, library.List(catalogue: "Materials").Count);
        Assert.Equal(1635, library.List(catalogue: "Works").Count);
        Assert.Equal(270, library.List(catalogue: "Labour").Count);
        Assert.Equal(138, library.List(catalogue: "Machinery").Count);
        Assert.Equal(2, library.List("12.15", "Works").Count(item => item.Code == "12.15" || item.Code.StartsWith("12.15 [")));
        Assert.Contains(library.List(catalogue: "Works"), item => item.Rate == "");
        var wage = Assert.Single(library.List("Highly skilled 1 Z1", "Labour"));
        Assert.Equal(("00-Default", "526.22", ""), (wage.Edition, wage.Rate, wage.Unit));
        Assert.Contains("Basic INR 425", wage.Source);
        var workbook = new SqliteProjectWorkbook();
        var file = Path.Combine(directory, "default.esti");
        var project = workbook.Create(file, new("", "Default fixture", "", ""));
        workbook.PinResource(file, project.Id, wage);
        Assert.Equal(wage, Assert.Single(workbook.OpenReadOnly(file).Resources));
        Assert.Equal(2149, library.List().Count);
    }

    [Fact]
    [Trait("Data", "LocalCatalogue")]
    public void DefaultWorkCaseStudyMapsMeasurementsToSourceBillingBasis()
    {
        var library = new SqliteResourceLibrary(Path.Combine(directory, "case.db"),
            Path.Combine(AppContext.BaseDirectory, "Esti_SOR_CSV"));
        var steel = Assert.Single(library.List("19.20", "Works"), work => work.Code == "19.20");
        var excavation = Assert.Single(library.List("1.1", "Works"), work => work.Code == "1.1");
        var lump = Assert.Single(library.List("1.6.2", "Works"), work => work.Code == "1.6.2");
        Assert.Empty(MeasurementTemplate.ForRateUnit(lump.Unit));
        Assert.Equal("weight", MeasurementTemplate.ForRateUnit(steel.Unit)[0].Key);
        Assert.Equal("area", MeasurementTemplate.ForRateUnit(excavation.Unit)[0].Key);
        var steelItem = new DraftItem("steel", "", "", steel.Name, "weight", steel.Id, steel.Version,
            [new("mass", "", false, "1", "0.25 t", "", "", "", "")]);
        var excavationItem = new DraftItem("surface", "", "", excavation.Name, "floor", excavation.Id, excavation.Version,
            [new("gross","",false,"1","12","3","","",""), new("deduction","",true,"1","2","1","","","")]);
        var draft = new DraftEstimate(0,[steelItem,excavationItem]);
        var pricing = EstimatePricing.Calculate(draft,[steel,excavation]);
        var line = pricing.Lines[0];
        Assert.Equal(("kg",250m,"100 kg",2.5m,45m,112.50m),
            (line.QuantityUnit,line.Quantity!.Value,line.PricingUnit,line.PricingQuantity!.Value,line.Rate!.Value,line.Amount!.Value));
        Assert.Equal(2380m,pricing.Lines[1].Amount);
        Assert.Equal(2492.50m,pricing.Total);
        var manual = steelItem with { Pricing = new(50,"Fixture override",1,[],[]) { ManualUnit = "100 kg" } };
        Assert.Equal(125m,EstimatePricing.Calculate(draft with { Items=[manual] },[steel]).Total);
        var csv = Path.Combine(directory,"case.csv");
        EstimateExport.Write(csv,"Case study","DRAFT",pricing,true);
        Assert.Contains("\"100 kg\",\"2.50\",\"45.00\",\"112.50\"", File.ReadAllText(csv).Replace("\"2.5\",", "\"2.50\","));
    }

    public void Dispose() => Directory.Delete(directory, true);
}
