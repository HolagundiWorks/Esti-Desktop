using System.Text.Json;
using Dapper;
using Esti.Application;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed partial class SqliteProjectWorkbook
{
    /// <summary>What applying a pushed drawing would change, without writing anything.</summary>
    public CadPushChanges PreviewCadPush(string path, Project project, CadTakeoffBatch batch)
    {
        var link = project.Details.Profile.CadDrawing ?? throw new InvalidOperationException("Link a CAD drawing first.");
        var incoming = CadTakeoffCsv.CreateItems(batch);
        using var db = Connect(path, SqliteOpenMode.ReadOnly);
        using var transaction = db.BeginTransaction(deferred: true);
        return CadPushChanges.Merge(LinkedDraft(db, transaction, project.Id, link)?.Draft.Items ?? [], incoming);
    }

    /// <summary>
    /// Updates the estimate kept for the linked drawing, or creates it when there is none or its revision is approved.
    /// The drawing link and the draft are saved in one transaction.
    /// </summary>
    public Estimate ApplyCadPush(string path, Project project, CadTakeoffBatch batch)
    {
        var incoming = CadTakeoffCsv.CreateItems(batch);
        using var db = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = db.BeginTransaction();
        RequireCurrentSchema(db, transaction);
        var owner = ReadProject(db, transaction);
        if (owner.Id != project.Id || owner.Version != project.Version)
            throw new InvalidOperationException("The project changed on disk. Reopen it before applying the drawing.");
        var profile = owner.Details.Profile;
        var link = profile.CadDrawing ?? throw new InvalidOperationException("Link a CAD drawing first.");
        var linked = LinkedDraft(db, transaction, owner.Id, link);
        var changes = CadPushChanges.Merge(linked?.Draft.Items ?? [], incoming);
        var estimate = StoreTakeoff(db, transaction, owner.Id, linked, changes.Items,
            "CAD takeoff · " + Path.GetFileNameWithoutExtension(link.DrawingPath));
        var imports = profile.CadTakeoffImports ?? [];
        var drawings = profile.CadTakeoffDrawings ?? [];
        var drawing = batch.DrawingId.ToString("D");
        SaveProfile(db, transaction, profile with
        {
            CadDrawing = link with { EstimateId = estimate.Id, AppliedHash = batch.ContentHash },
            CadTakeoffImports = imports.Contains(batch.ContentHash, StringComparer.OrdinalIgnoreCase) || imports.Count >= 10_000
                ? imports : imports.Append(batch.ContentHash).ToArray(),
            CadTakeoffDrawings = drawings.Contains(drawing, StringComparer.OrdinalIgnoreCase) ? drawings : drawings.Append(drawing).ToArray()
        });
        db.Execute("UPDATE project SET version = version + 1 WHERE singleton = 1", transaction: transaction);
        transaction.Commit();
        return estimate;
    }

    /// <summary>Writes a drawing's items into its estimate, or into a new one when there is none or it is approved.</summary>
    private static Estimate StoreTakeoff(SqliteConnection db, SqliteTransaction transaction, string projectId,
        (Estimate Estimate, DraftEstimate Draft)? linked, IReadOnlyList<DraftItem> items, string name)
    {
        if (linked is { Draft.Approved: false } open)
        {
            if (db.Execute("UPDATE estimate_draft SET version=version+1, payload=@payload WHERE estimate_id=@Id AND version=@Version",
                    new { open.Estimate.Id, open.Draft.Version, payload = JsonSerializer.Serialize(Calculated(ReadMapper(db, transaction, open.Estimate.Id).Graph, items)) }, transaction) != 1)
                throw new InvalidOperationException("The estimate draft changed on disk. Apply the drawing again.");
            return open.Estimate;
        }
        var estimate = new Estimate(Guid.NewGuid().ToString("D"), projectId,
            new EstimateDetails(name, EstimateType.Detailed, "Linked CAD drawing").Validated(), 1);
        db.Execute("""
            INSERT INTO estimate (id, project_id, name, type, purpose, version)
            VALUES (@Id, @ProjectId, @Name, @Type, @Purpose, @Version);
            """, EstimateParameters(estimate), transaction);
        db.Execute("INSERT INTO estimate_draft VALUES (@Id,0,@payload)",
            new { estimate.Id, payload = JsonSerializer.Serialize(Calculated(ReadMapper(db, transaction, estimate.Id).Graph, items)) }, transaction);
        return estimate;
    }

    private static (Estimate Estimate, DraftEstimate Draft)? LinkedDraft(SqliteConnection db, SqliteTransaction transaction,
        string projectId, CadDrawingLink link)
    {
        var estimate = ReadEstimates(db, transaction, projectId).FirstOrDefault(line => line.Id == link.EstimateId);
        if (estimate is null) return null;
        var row = db.QuerySingle<DraftRow>("SELECT version,payload FROM estimate_draft WHERE estimate_id=@Id",
            new { estimate.Id }, transaction);
        return (estimate, ReadDraftState(db, transaction, estimate.Id,
            new(row.Version, Stored<DraftItem[]>(row.Payload, "estimate draft"))));
    }
}
