using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class CadPushTests
{
    [Fact]
    public void PushUpdatesTheSameEstimateAndKeepsWork()
    {
        var root = Directory.CreateTempSubdirectory("esti-cad-push-");
        try
        {
            var drawing = Guid.NewGuid();
            var dwg = Path.Combine(root.FullName, "plan.dwg");
            var link = new CadDrawingLink(dwg);
            Assert.Equal(Path.Combine(root.FullName, "plan.esti-push.csv"), link.PushFile);
            Assert.Throws<ArgumentException>(() => new CadDrawingLink("plan.dwg").Validated());
            var pushed = new CadDrawingLink(link.PushFile);
            Assert.Equal(link.PushFile, pushed.Validated().PushFile);

            Application.CadTakeoffBatch Push(params (string Mark, string Quantity, char Hash)[] rows)
            {
                File.WriteAllLines(link.PushFile, new[] { "drawing_id,mark,floor,work,type,unit,quantity,source,geometry_sha256,parent,inputs,basis" }
                    .Concat(rows.Select(row => $"{drawing:D},{row.Mark},B1,Concrete,M25,m3,{row.Quantity},A4,{new string(row.Hash, 64)},,x,Net")));
                return CadTakeoffCsv.Read(link.PushFile);
            }

            var store = new SqliteProjectWorkbook();
            var path = Path.Combine(root.FullName, "p.esti");
            var project = store.Create(path, new("P", "Fixture", "", ""));
            project = store.Save(path, project with { Details = project.Details with
                { Profile = project.Details.Profile with { CadDrawing = link } } });

            var first = Push(("S1", "10", 'a'), ("S2", "4", 'b'));
            Assert.Equal(2, store.PreviewCadPush(path, project, first).Added.Count);
            var estimate = store.ApplyCadPush(path, project, first);
            Assert.Throws<InvalidOperationException>(() => store.ApplyCadPush(path, project, first)); // stale project
            project = store.Open(path);
            Assert.Equal(first.ContentHash, project.Details.Profile.CadDrawing!.AppliedHash);

            // A row typed in ESTI and the item's own wording of the work must survive the next push.
            var draft = store.ReadDraft(path, project.Id, estimate.Id);
            var typed = new MeasurementRow("typed", "Extra", false, "1", "2", "", "", "", "");
            store.SaveDraft(path, project.Id, estimate.Id, draft with
                { Items = [draft.Items[0] with { Package = "Structure", Rows = [.. draft.Items[0].Rows, typed] }, draft.Items[1]] });

            var second = Push(("S1", "12.5", 'c'), ("S3", "1", 'd'));
            var changes = store.PreviewCadPush(path, project, second);
            Assert.Equal(["S3"], changes.Added);
            Assert.Equal(["S1"], changes.Changed);
            Assert.Equal(["S2"], changes.Removed);
            Assert.Equal(estimate.Id, store.ApplyCadPush(path, project, second).Id);
            project = store.Open(path);
            var updated = store.ReadDraft(path, project.Id, estimate.Id);
            Assert.Equal(2, updated.Items.Count);
            Assert.Equal("Structure", updated.Items[0].Package);
            Assert.Equal(14.5m, MeasurementCalculator.Calculate(updated.Items[0]).Net);
            Assert.Equal(draft.Items[0].Rows[0].Id, updated.Items[0].Rows[0].Id);

            // The same drawing pushed again after a revert is still applied.
            store.ApplyCadPush(path, project, Push(("S1", "10", 'a'), ("S2", "4", 'b')));
            Assert.Single(store.ListEstimates(path, project.Id));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            root.Delete(true);
        }
    }
}
