using System.Text.Json;
using Dapper;
using Esti.Application;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed partial class SqliteProjectWorkbook
{
    private const string MapperSchema = """
        CREATE TABLE IF NOT EXISTS estimate_mapper (
            estimate_id TEXT PRIMARY KEY REFERENCES estimate(id),
            version INTEGER NOT NULL CHECK(version > 0),
            payload TEXT NOT NULL CHECK(json_valid(payload))
        ) STRICT;
        """;

    private sealed record MapperRow(long Version, string Payload);

    // Links first, so that a measured node sees linked quantities; then the mapper; then links that follow mapped areas.
    private static IReadOnlyList<DraftItem> Calculated(MapperGraph graph, IReadOnlyList<DraftItem> items) =>
        LinkedQuantities.Apply(QuantityMapper.ApplyUses(graph.Uses, QuantityMapper.Apply(graph, LinkedQuantities.Apply(items))));

    public MapperState ReadMapper(string path, string projectId, string estimateId)
    {
        using var db = Connect(path, SqliteOpenMode.ReadOnly);
        using var transaction = db.BeginTransaction(deferred: true);
        var schema = ReadSchemaVersion(db, transaction);
        RequireEstimate(db, transaction, projectId, estimateId);
        return schema < 11 ? new(0, MapperGraph.Empty) : ReadMapper(db, transaction, estimateId);
    }

    private static MapperState ReadMapper(SqliteConnection db, SqliteTransaction transaction, string estimateId)
    {
        var row = db.QuerySingleOrDefault<MapperRow>("SELECT version, payload FROM estimate_mapper WHERE estimate_id=@estimateId",
            new { estimateId }, transaction);
        if (row is null) return new(0, MapperGraph.Empty);
        try
        {
            return new(row.Version, JsonSerializer.Deserialize<MapperGraph>(row.Payload) is { Nodes: not null, Wires: not null } graph
                ? graph : throw new InvalidDataException("The quantity mapper cannot be read."));
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("The quantity mapper cannot be read.", error);
        }
    }

    public DraftEstimate SaveMapper(string path, string projectId, string estimateId, MapperGraph graph, long mapperVersion, long draftVersion,
        MapperItemChange? change = null)
    {
        // The version tells an earlier build what it cannot calculate.
        graph = graph with
        {
            Version = graph.Uses.Count > 0 ? 3 : graph.Nodes.Any(node => node.Kind > MapperKind.Output)
                || graph.Wires.Any(wire => wire.FromPort > 0) ? 2 : 1
        };
        var draft = ReadDraft(path, projectId, estimateId);
        using var db = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = db.BeginTransaction();
        RequireCurrentSchema(db, transaction);
        RequireEstimate(db, transaction, projectId, estimateId);
        if (ReadMapper(db, transaction, estimateId).Version != mapperVersion || draft.Version != draftVersion)
            throw new InvalidOperationException("The estimate changed on disk. Reopen the mapper before saving it.");
        if (ReadDraftState(db, transaction, estimateId, draft).Approved)
            throw new InvalidOperationException("This revision is approved. Start the next revision to change the mapper.");
        // A drawing node's figure is only good against the drawing it was measured on.
        ValidateEvidence(db, transaction, graph.Nodes.Where(node => node.DrawingId is not null)
            .Select(node => new DrawingEvidence(node.DrawingId!, node.DrawingHash, 1, node.Measure, node.Unit, 1, [])));
        var next = draft.Items;
        if (change is not null)
        {
            InsertResourcePins(db, transaction, change.Pins);
            next = next.Concat(change.Add).ToArray();
        }
        var items = Calculated(graph, next);
        // An item a removed mapped item had added goes with it, unless it holds rows of its own.
        if (change is { RemoveEmpty.Count: > 0 })
            items = items.Select(item => change.RemoveEmpty.Contains(item.Id)
                    ? item with { Rows = item.Rows.Where(row => row.MappedFrom != item.Id).ToArray() } : item)
                .Where(item => !change.RemoveEmpty.Contains(item.Id) || item.Rows.Count > 0).ToArray();
        db.Execute("""
            INSERT INTO estimate_mapper VALUES (@estimateId, 1, @payload)
            ON CONFLICT(estimate_id) DO UPDATE SET version=version+1, payload=excluded.payload
            """, new { estimateId, payload = JsonSerializer.Serialize(graph) }, transaction);
        if (db.Execute("UPDATE estimate_draft SET version=version+1, payload=@payload WHERE estimate_id=@estimateId AND version=@draftVersion",
                new { estimateId, draftVersion, payload = JsonSerializer.Serialize(items) }, transaction) != 1)
            throw new InvalidOperationException("The estimate draft changed on disk. Reopen the mapper.");
        transaction.Commit();
        return draft with { Version = draft.Version + 1, Items = items };
    }

    public bool HasMappedQuantities(string path)
    {
        using var db = Connect(path, SqliteOpenMode.ReadOnly);
        using var transaction = db.BeginTransaction(deferred: true);
        if (ReadSchemaVersion(db, transaction) < 11) return false;
        return db.Query<string>("SELECT payload FROM estimate_mapper", transaction: transaction)
            .Select(payload => JsonSerializer.Deserialize<MapperGraph>(payload))
            .Any(graph => graph is { Nodes: not null, Wires: not null }
                && (graph.Uses.Count > 0 || graph.Nodes.Any(node => node.Kind == MapperKind.Output && graph.Wires.Any(wire => wire.To == node.Id))));
    }
}
