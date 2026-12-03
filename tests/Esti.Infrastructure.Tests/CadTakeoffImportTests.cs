using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class CadTakeoffImportTests
{
    [Fact]
    public void ImportPreservesEvidenceRejectsDuplicateFileAndIsAtomic()
    {
        var root = Directory.CreateTempSubdirectory("esti-cad-import-");
        try
        {
            var drawing = Guid.NewGuid();
            var csv = Path.Combine(root.FullName, "fixture.csv");
            const string header = "drawing_id,mark,floor,work,type,unit,quantity,source,geometry_sha256,parent,inputs,basis";
            var row = $"{drawing:D},B1,Ground,Concrete,Beam,m3,0.5175,A4,{new string('a', 64)},,synthetic,Approved clear geometry";
            File.WriteAllLines(csv, [header, row]);
            var batch = CadTakeoffCsv.Read(csv);
            var store = new SqliteProjectWorkbook();
            var path = Path.Combine(root.FullName, "fixture.esti");
            var project = store.Create(path, new("P", "Fixture", "", ""));
            var details = new EstimateDetails("CAD takeoff", EstimateType.Detailed, "");

            var estimate = store.CreateEstimateFromCadTakeoff(path, project, details, batch);
            var saved = store.Open(path);
            var draft = store.ReadDraft(path, saved.Id, estimate.Id);
            var item = Assert.Single(draft.Items);
            Assert.Equal(.5175m, MeasurementCalculator.Calculate(item).Net);
            Assert.Null(item.ResourceId);
            Assert.Contains(batch.ContentHash, Assert.Single(item.Rows).Notes);
            Assert.Throws<InvalidOperationException>(() => store.CreateEstimateFromCadTakeoff(path, saved, details, batch));
            Assert.Throws<InvalidOperationException>(() => store.Approve(path, saved.Id, estimate.Id, draft.Version, "Fixture"));
            Assert.Single(store.OpenReadOnly(path).Estimates);

            File.WriteAllLines(csv, [header, row, row]);
            Assert.Throws<InvalidDataException>(() => CadTakeoffCsv.Read(csv));
        }
        finally { root.Delete(recursive: true); }
    }
}
