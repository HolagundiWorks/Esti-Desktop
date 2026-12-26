using System.Text.Json;
using Dapper;
using Esti.Application;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed partial class SqliteProjectWorkbook
{
    /// <summary>
    /// Brings the project and the linked drawing database into step. The database is committed first: if the project
    /// cannot then be saved, the next sync finds the two agreeing on what was written and loses nothing.
    /// </summary>
    public ProjectSyncResult SyncProject(string path, Project project)
    {
        using var db = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = db.BeginTransaction();
        RequireCurrentSchema(db, transaction);
        var owner = ReadProject(db, transaction);
        if (owner.Id != project.Id || owner.Version != project.Version)
            throw new InvalidOperationException("The project changed on disk. Reopen it before syncing.");
        var link = owner.Details.Profile.Sync ?? throw new InvalidOperationException("Link a drawing database first.");

        using var shared = DrawingDatabase.Connect(link.File);
        // Taken for writing at once, so that nothing changes between reading and writing.
        using var exchange = shared.BeginTransaction(deferred: false);
        var merged = DrawingSync.Merge(owner.Details, DrawingDatabase.Read(shared, exchange));
        var changes = new List<string>();
        var profile = merged.Details.Profile;
        if ((merged.Details.Name, merged.Details.Number, merged.Details.Location, merged.Details.Client) !=
            (owner.Details.Name, owner.Details.Number, owner.Details.Location, owner.Details.Client)
            || profile.Company != owner.Details.Profile.Company || profile.ClientAddress != owner.Details.Profile.ClientAddress
            || profile.CompanyAddress != owner.Details.Profile.CompanyAddress)
            changes.Add("Project details updated");
        if (JsonSerializer.Serialize(profile.BuildingSetup) != JsonSerializer.Serialize(owner.Details.Profile.BuildingSetup))
            changes.Add("Levels and heights updated");
        if (JsonSerializer.Serialize(merged.Standards) != JsonSerializer.Serialize(link.Standards ?? DrawingStandards.Empty))
            changes.Add("Types and specifications updated");

        var synced = link.Drawings?.ToList() ?? [];
        foreach (var takeoff in merged.Takeoffs)
        {
            var id = takeoff.DrawingId.ToString("D");
            var kept = synced.FirstOrDefault(d => d.DrawingId == id);
            var linked = kept is null ? null : LinkedDraft(db, transaction, owner.Id, new CadDrawingLink(takeoff.Drawing, EstimateId: kept.EstimateId));
            if (linked is not null && kept!.AppliedHash == takeoff.Hash) continue;
            if (linked is null && takeoff.Rows.Count == 0) continue;
            var incoming = takeoff.Rows.Count == 0 ? []
                : CadTakeoffCsv.CreateItems(new CadTakeoffBatch(takeoff.DrawingId, takeoff.Hash, takeoff.Rows));
            var merge = CadPushChanges.Merge(linked?.Draft.Items ?? [], incoming);
            var estimate = StoreTakeoff(db, transaction, owner.Id, linked, merge.Items, "CAD takeoff · " + Path.GetFileNameWithoutExtension(takeoff.Drawing));
            if (kept is not null) synced.Remove(kept);
            synced.Add(new(id, takeoff.Drawing, estimate.Id, takeoff.Hash));
            changes.Add($"{takeoff.Drawing}: {merge.Added.Count} added, {merge.Changed.Count} changed, {merge.Removed.Count} removed in {estimate.Details.Name}");
        }
        profile = profile with { Sync = profile.Sync! with { Drawings = synced.Count > 0 ? synced : null } };

        foreach (var (id, payload) in merged.Writes) DrawingDatabase.Put(shared, exchange, id, payload);
        exchange.Commit();

        var result = owner;
        var details = merged.Details with { Profile = profile };
        if (changes.Count > 0 || JsonSerializer.Serialize(details) != JsonSerializer.Serialize(owner.Details))
        {
            db.Execute("""
                UPDATE project SET number = @Number, name = @Name, location = @Location, client = @Client, version = version + 1
                WHERE singleton = 1;
                """, Parameters(owner with { Details = details }), transaction);
            SaveProfile(db, transaction, profile);
            result = owner with { Details = details, Version = owner.Version + 1 };
        }
        transaction.Commit();
        return new(result, changes, merged.Writes.Count);
    }
}
