using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class CadRowEvidenceTests
{
    private static readonly BuildingSetup Setup = new(0, [new("house", "House", [new("base", "Base", -1m, null), new("upper", "Upper", 3m, "base")])]);
    private static readonly string Drawing = Guid.NewGuid().ToString("D");

    private static CadRowEvidence Row(string mark, string unit, decimal quantity, char geometry = 'a') =>
        new(Drawing, mark, unit, quantity, new string(geometry, 64), new string('f', 64), "A4");

    private static MeasuredElement Column(string id, int count, CadRowEvidence? cad) =>
        new(id, id, MeasuredElementKind.RectangularColumn, "house", "base", null, 3m, .3m, .45m, count, 0, "Fixture") { CadCount = cad };

    private static ProjectProfile Profile(params MeasuredElement[] elements) => new()
    {
        BuildingSetup = Setup,
        ElementSetup = new ElementSetup("esti-elements", 1, [new("rcc-vertical", true, null)]),
        MeasuredElements = elements
    };

    [Fact]
    public void ACadCountMultipliesTheQuantityAndMustMatchTheElement()
    {
        var single = MeasuredElementQuantities.Calculate(Column("c", 1, null), Setup, null);
        var linked = MeasuredElementQuantities.Calculate(Column("c", 4, Row("B1-CL-C1-001", "nr", 4)), Setup, null);
        Assert.Equal(single.Net * 4, linked.Net);

        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(Column("c", 5, Row("M", "nr", 4)), Setup, null));
    }

    [Theory]
    [InlineData("m", 4, "nr")]
    [InlineData("nr", 0, "nr")]
    [InlineData("nr", 2.5, "nr")]
    public void ACadRowInTheWrongUnitOrWithABadQuantityIsRejected(string unit, double quantity, string expected)
    {
        Assert.Throws<ArgumentException>(() => Row("M", unit, (decimal)quantity).Validated(expected));
    }

    [Fact]
    public void ARowWithoutHashesOrAMarkIsRejected()
    {
        Assert.Throws<ArgumentException>(() => (Row("M", "nr", 1) with { GeometryHash = "abc" }).Validated("nr"));
        Assert.Throws<ArgumentException>(() => (Row(" ", "nr", 1)).Validated("nr"));
        Assert.Throws<ArgumentException>(() => (Row("M", "nr", 1) with { DrawingId = "not-a-guid" }).Validated("nr"));
    }

    [Fact]
    public void OneCadRowCannotBeLinkedToTwoElements()
    {
        var row = Row("B1-CL-C1-001", "nr", 2);
        var profile = Profile(Column("a", 2, row), Column("b", 2, row with { Mark = "b1-cl-c1-001" }));

        var error = Assert.Throws<ArgumentException>(() => profile.Trimmed());
        Assert.Contains("already linked", error.Message);
        Assert.NotNull(Profile(Column("a", 2, row), Column("b", 2, Row("B1-CL-C2-001", "nr", 2))).Trimmed());
    }

    [Fact]
    public void TheCadRowTravelsWithTheDraftAndSurvivesSavingTheProject()
    {
        var row = Row("B1-CL-C1-001", "nr", 6);
        var profile = Profile(Column("c", 6, row));
        var (_, items) = ElementEstimateDraft.Build(new Project("p", new ProjectDetails("N", "Synthetic", "", "") { Profile = profile }, 1));
        var notes = string.Join(" ", items.SelectMany(item => item.Rows).Select(r => r.Notes));
        Assert.Contains("B1-CL-C1-001", notes);
        Assert.Contains(new string('a', 64), notes);

        var root = Directory.CreateTempSubdirectory("esti-cad-link-");
        try
        {
            var store = new SqliteProjectWorkbook();
            var path = Path.Combine(root.FullName, "p.esti");
            var created = store.Create(path, new("P", "Fixture", "", ""));
            store.Save(path, created with { Details = created.Details with { Profile = profile } });
            var saved = Assert.Single(store.Open(path).Details.Profile.MeasuredElements!);
            Assert.Equal(row, saved.CadCount);
        }
        finally { root.Delete(recursive: true); }
    }

    private static MeasuredElement Panel(CadRowEvidence? area, int count = 2, MeasuredElementKind kind = MeasuredElementKind.AreaWall) =>
        new("w", "w", kind, "house", "base", null, 3m, 2m, null, count, 0, "Fixture") { AreaPlane = AreaPlane.LengthHeight, CadArea = area };

    [Fact]
    public void ACadAreaReplacesLengthTimesBreadthAndIsMultipliedByCount()
    {
        var plain = MeasuredElementQuantities.Calculate(Panel(null), Setup, null);
        Assert.Equal(12m, plain.Net);
        var linked = MeasuredElementQuantities.Calculate(Panel(Row("B1-WL-001", "m2", 7.25m)), Setup, null);
        Assert.Equal(14.5m, linked.Net);
        Assert.Equal("m²", linked.Unit);
        Assert.Equal("Esti CAD Kit area × count", linked.Formula);
    }

    [Fact]
    public void ACadAreaNeedsAnAreaElementAndAnAreaRowAndNoLengthLink()
    {
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(Panel(Row("M", "m", 7m)), Setup, null));
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(Panel(Row("M", "m2", 0m)), Setup, null));
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(
            Panel(Row("M", "m2", 7m)) with { CadLength = Row("L", "m", 3m) }, Setup, null));
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(
            Column("c", 1, null) with { CadArea = Row("M", "m2", 7m) }, Setup, null));
    }

    [Fact]
    public void OneCadAreaRowCannotFeedTwoElements()
    {
        var row = Row("B1-WL-001", "m2", 7m);
        var profile = Profile(Panel(row) with { Id = "a" }, Panel(row) with { Id = "b" });
        Assert.Throws<ArgumentException>(() => profile.Trimmed());
    }}
