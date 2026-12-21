using Esti.Application;
using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class ElementWorksheetTests
{
    private static ProjectProfile Profile(IReadOnlyList<MeasuredElement>? existing = null) => new()
    {
        BuildingSetup = new BuildingSetup(0, [new("house", "House", [new("base", "Base", -1m, null), new("upper", "Upper", 3m, "base")])]),
        MeasuredElements = existing
    };

    private static WorksheetImport Read(string csv, ProjectProfile? profile = null)
    {
        var next = 0;
        return ElementWorksheet.Read(ElementWorksheet.SampleHeader + "\r\n" + csv, profile ?? Profile(), "Worksheet", () => $"id{++next}");
    }

    [Fact]
    public void ValidRowsBecomeElementsThatTheEditorWouldAccept()
    {
        var result = Read("Wall 1,Masonry wall,House,Base,Upper,5,0.23,,1,1.89,,\r\nSlab,Rectangular slab,,Base,,5,4,0.15,2,,Plan A,");

        Assert.True(result.CanImport);
        var wall = result.Elements[0];
        Assert.Equal(MeasuredElementKind.MasonryWall, wall.Kind);
        Assert.Equal("upper", wall.TopLevelId);
        Assert.Equal(1.89m, wall.OpeningArea);
        Assert.Equal("Worksheet line 2", wall.MeasurementSource);
        var slab = result.Elements[1];
        Assert.Equal("house", slab.BuildingId);
        Assert.Equal(.15m, slab.FootingThickness);
        Assert.Equal(2, slab.Count);
        Assert.Equal("Plan A", slab.MeasurementSource);
    }

    [Fact]
    public void OneBadRowBlocksTheWholeFileAndEveryProblemIsReportedWithItsLine()
    {
        var result = Read("Wall 1,Masonry wall,House,Base,Upper,5,0.23,,1,,,\r\nWall 2,Brick tower,House,Base,,5,0.23,,1,,,\r\n" +
            "Wall 3,Masonry wall,House,Roof,,5,0.23,,1,,,\r\nWall 4,Masonry wall,House,Base,Upper,abc,0.23,,1,,,\r\nWall 5,Masonry wall,House,Base,Upper,5,0.23,,0,,,");

        Assert.False(result.CanImport);
        Assert.Equal([3, 4, 5, 6], result.Rows.Where(row => !row.Valid).Select(row => row.Line).ToArray());
        Assert.Contains("Brick tower", result.Rows[1].Errors.Single());
        Assert.Contains("Roof", result.Rows[2].Errors.Single());
        Assert.Contains("abc", result.Rows[3].Errors.Single());
        Assert.Contains("Count", result.Rows[4].Errors.Single());
    }

    [Fact]
    public void DuplicatesInTheFileOrTheProjectAreRejected()
    {
        var existing = new MeasuredElement("old", "Wall 1", MeasuredElementKind.MasonryWall, "house", "base", "upper", 5m, .23m, null, 1, 0, "Earlier");

        var result = Read("Wall 1,Masonry wall,House,Base,Upper,5,0.23,,1,,,\r\nWall 9,Masonry wall,House,Base,Upper,5,0.23,,1,,,\r\nWALL 9,masonry wall,House,Base,Upper,6,0.23,,1,,,",
            Profile([existing]));

        Assert.False(result.CanImport);
        Assert.Contains("already exists", string.Join("|", result.FileErrors.Concat(result.Rows[0].Errors)));
        Assert.True(result.Rows[1].Valid);
        Assert.Contains("already exists", result.Rows[2].Errors.Single());
    }

    [Fact]
    public void FileLevelProblemsAreReportedBeforeAnyRow()
    {
        var profile = Profile();
        Assert.Contains("kind", ElementWorksheet.Read("Name,Level,Length,Breadth\r\nA,Base,1,1", profile, "W", () => "x").FileErrors.Single());
        Assert.False(ElementWorksheet.Read("", profile, "W", () => "x").CanImport);
        Assert.False(ElementWorksheet.Read(ElementWorksheet.SampleHeader, profile, "W", () => "x").CanImport);
        Assert.False(ElementWorksheet.Read("Name,Kind,Level,Length,Breadth\r\nA,Masonry wall,Base,1,1", new ProjectProfile(), "W", () => "x").CanImport);
        Assert.False(ElementWorksheet.Read("Name,Kind,Level,Length,Breadth\r\n\"A,Masonry wall,Base,1,1", profile, "W", () => "x").CanImport);
    }

    [Fact]
    public void QuotedNamesAndColumnOrderAreHonouredAndABuildingMustBeNamedWhenThereAreSeveral()
    {
        var result = ElementWorksheet.Read("Breadth,Length,Level,Top level,Kind,Name\r\n0.23,5,Base,Upper,MasonryWall,\"Wall, north\"", Profile(), "W", () => "x");
        Assert.True(result.CanImport);
        Assert.Equal("Wall, north", result.Elements.Single().Name);

        var two = new ProjectProfile { BuildingSetup = new BuildingSetup(0,
            [new("a", "A", [new("base", "Base", 0m, null)]), new("b", "B", [new("base", "Base", 0m, null)])]) };
        Assert.Contains("building", ElementWorksheet.Read("Name,Kind,Level,Length,Breadth\r\nW,Masonry wall,Base,5,0.23", two, "W", () => "x")
            .Rows.Single().Errors.Single(), StringComparison.OrdinalIgnoreCase);
    }
}
