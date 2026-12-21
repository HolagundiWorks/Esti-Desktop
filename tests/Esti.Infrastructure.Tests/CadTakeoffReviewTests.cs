using Esti.Application;
using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class CadTakeoffReviewTests
{
    private static string Hash(char c) => new(c, 64);

    private static CadTakeoffBatch Batch(Guid drawing, char hash, params string[] floors) =>
        new(drawing, Hash(hash), floors.Select((floor, index) => new CadTakeoffRow($"M{index}", floor, "Concrete", "Beam", "m3", 1m,
            "A1", Hash('b'), "", "", "basis")).ToArray());

    private static ProjectProfile Profile(params string[] levels) => new()
    {
        BuildingSetup = new BuildingSetup(0m, [new BuildingLevels("b", "House",
            levels.Select((name, index) => new BuildingLevel($"l{index}", name, index, null)).ToArray())])
    };

    [Fact]
    public void FloorsAreComparedWithTheProjectLevelsIgnoringCaseAndSpaces()
    {
        var review = CadTakeoffReview.Build(Batch(Guid.NewGuid(), 'a', "ground ", "B1", "Terrace"), Profile("Ground", "B1"));

        Assert.Equal(["B1", "ground"], review.MatchedFloors);
        Assert.Equal(["Terrace"], review.UnmatchedFloors);
        Assert.False(review.AlreadyImported);
        Assert.Contains("Terrace", review.Describe());
    }

    [Fact]
    public void AnImportedFileIsRefusedAndAChangedDrawingIsCalledARevision()
    {
        var drawing = Guid.NewGuid();
        var profile = Profile("Ground") with
        {
            CadTakeoffImports = [Hash('a')], CadTakeoffDrawings = [drawing.ToString("D")]
        };

        var same = CadTakeoffReview.Build(Batch(drawing, 'a', "Ground"), profile);
        Assert.True(same.AlreadyImported);
        Assert.False(same.RevisesImportedDrawing);
        Assert.Contains("cannot be imported again", same.Describe());

        var changed = CadTakeoffReview.Build(Batch(drawing, 'c', "Ground"), profile);
        Assert.False(changed.AlreadyImported);
        Assert.True(changed.RevisesImportedDrawing);
        Assert.Contains("new revision", changed.Describe());

        Assert.False(CadTakeoffReview.Build(Batch(Guid.NewGuid(), 'c', "Ground"), profile).RevisesImportedDrawing);
    }

    [Fact]
    public void ImportingRecordsTheDrawingIdentityForLaterRevisionChecks()
    {
        var root = Directory.CreateTempSubdirectory("esti-cad-review-");
        try
        {
            var drawing = Guid.NewGuid();
            var csv = Path.Combine(root.FullName, "a.csv");
            const string header = "drawing_id,mark,floor,work,type,unit,quantity,source,geometry_sha256,parent,inputs,basis";
            File.WriteAllLines(csv, [header, $"{drawing:D},B1,Ground,Concrete,Beam,m3,0.5,A4,{Hash('a')},,x,Approved geometry"]);
            var store = new SqliteProjectWorkbook();
            var path = Path.Combine(root.FullName, "p.esti");
            var project = store.Create(path, new("P", "Fixture", "", ""));
            store.CreateEstimateFromCadTakeoff(path, project, new("CAD", EstimateType.Detailed, ""), CadTakeoffCsv.Read(csv));

            File.WriteAllLines(csv, [header, $"{drawing:D},B1,Ground,Concrete,Beam,m3,0.6,A4,{Hash('a')},,x,Approved geometry"]);
            var saved = store.Open(path);
            Assert.Equal([drawing.ToString("D")], saved.Details.Profile.CadTakeoffDrawings);
            Assert.True(CadTakeoffReview.Build(CadTakeoffCsv.Read(csv), saved.Details.Profile).RevisesImportedDrawing);
        }
        finally { root.Delete(recursive: true); }
    }
}
