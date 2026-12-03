using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class MeasuredElementTests
{
    private static BuildingSetup Buildings(decimal height = 3m) =>
        new(0, [new("house", "House", [new("base", "Base", -1m, null), new("upper", "Upper", height, "base")])]);

    private static MeasuredElement Wall =>
        new("wall", "Wall 1", MeasuredElementKind.MasonryWall, "house", "base", "upper", 5m, .23m, null, 1, 1.89m, "Fixture A");

    [Fact]
    public void WallUsesCurrentLevelHeightAndMatchesGoldenFixture()
    {
        var config = new ElementSetup("fixture", 1, [new("masonry", true, "manual-source")]);
        var first = MeasuredElementQuantities.Calculate(Wall, Buildings(), config);
        Assert.Equal(3.45m, first.Gross);
        Assert.Equal(.4347m, first.Deductions);
        Assert.Equal(3.0153m, first.Net);
        Assert.Equal("manual-source", first.Specification?.SourceId);
        Assert.Equal("Fixture A", first.MeasurementSource);
        Assert.Contains(first.Steps, step => step.Id == "height" && step.Value == 3m);
        var revised = MeasuredElementQuantities.Calculate(Wall, Buildings(4m), config);
        Assert.Equal(first.ActivityId, revised.ActivityId);
        Assert.Equal(4.1653m, revised.Net);
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(Wall with { OpeningArea = 15.01m }, Buildings(), config));
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(Wall, Buildings(0), config));
    }

    [Fact]
    public void SavedStructuralTypeAppliesToMatchingMembersWithIndependentLengths()
    {
        var root = Directory.CreateTempSubdirectory("esti-structural-type-");
        try
        {
            var path = Path.Combine(root.FullName, "fixture.esti");
            var workbook = new SqliteProjectWorkbook();
            var owner = workbook.Create(path, new ProjectDetails("P", "Synthetic project", "", ""));
            var type = new MeasuredElementType("T1", "Section A", MeasuredElementKind.RectangularBeam, .23m, .45m, null);
            var beam = new MeasuredElement("E1", "Beam A", type.Kind, "house", "base", null, 5m, type.Breadth, type.Depth, 1, 0,
                "Approved fixture") { TypeId = type.Id };
            var second = beam with { Id = "E2", Length = 3m, Count = 2 };
            var profile = owner.Details.Profile with
                { BuildingSetup = Buildings(), MeasuredElementTypes = [type], MeasuredElements = [beam, second] };
            var saved = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile } });
            var reopened = workbook.Open(path).Details.Profile;
            Assert.Equal(type, Assert.Single(reopened.MeasuredElementTypes!));
            var results = reopened.MeasuredElements!.Select(item => MeasuredElementQuantities.Calculate(item, reopened.BuildingSetup, null)).ToArray();
            Assert.Equal(.5175m, results[0].Net);
            Assert.Equal(.621m, results[1].Net);
            Assert.NotEqual(results[0].ActivityId, results[1].ActivityId);
            var column = beam with { Kind = MeasuredElementKind.RectangularColumn, Length = 3m, TypeId = null };
            Assert.Equal(.3105m, MeasuredElementQuantities.Calculate(column, reopened.BuildingSetup, null).Net);
            var mismatched = profile with { MeasuredElements = [beam with { BreadthOrThickness = .30m }] };
            Assert.Throws<ArgumentException>(() => workbook.Save(path, saved with { Details = saved.Details with { Profile = mismatched } }));
            Assert.Equal(saved.Version, workbook.Open(path).Version);
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void RectangularFootingRoundTripsAsMeasuredInput()
    {
        var root = Directory.CreateTempSubdirectory("esti-measured-element-");
        try
        {
            var path = Path.Combine(root.FullName, "fixture.esti");
            var workbook = new SqliteProjectWorkbook();
            var legacy = workbook.Create(path, new ProjectDetails("P", "Synthetic project", "", ""));
            Assert.Null(legacy.Details.Profile.MeasuredElements);
            var footing = new MeasuredElement("footing", "Pad", MeasuredElementKind.RectangularFooting,
                "house", "base", null, 2m, 1.5m, .4m, 3, 0, "Fixture B");
            workbook.Save(path, legacy with { Details = legacy.Details with
                { Profile = legacy.Details.Profile with { BuildingSetup = Buildings(), MeasuredElements = [footing] } } });
            var stored = workbook.Open(path).Details.Profile;
            Assert.Equal(footing, Assert.Single(stored.MeasuredElements!));
            var result = MeasuredElementQuantities.Calculate(footing, stored.BuildingSetup, stored.ElementSetup);
            Assert.Equal(3.6m, result.Net);
            Assert.Equal(0, result.Deductions);
            Assert.Equal("footing:footing-concrete", result.ActivityId);
            Assert.Empty(workbook.OpenReadOnly(path).Estimates);
        }
        finally { root.Delete(recursive: true); }
    }
}
