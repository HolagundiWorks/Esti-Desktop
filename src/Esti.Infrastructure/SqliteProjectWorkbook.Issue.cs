using System.Security.Cryptography;
using System.Text.Json;
using Dapper;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed partial class SqliteProjectWorkbook
{
    private static void AddIssueSchema(SqliteConnection db, SqliteTransaction transaction) => db.Execute("""
        CREATE TABLE IF NOT EXISTS draft_policy (
            estimate_id TEXT PRIMARY KEY REFERENCES estimate(id), policy TEXT NOT NULL CHECK(json_valid(policy))
        ) STRICT;
        CREATE TABLE IF NOT EXISTS draft_revision (
            estimate_id TEXT PRIMARY KEY REFERENCES estimate(id), revision INTEGER NOT NULL CHECK(revision > 1)
        ) STRICT;
        CREATE TABLE IF NOT EXISTS approved_estimate (
            estimate_id TEXT NOT NULL REFERENCES estimate(id), revision INTEGER NOT NULL,
            payload TEXT NOT NULL CHECK(json_valid(payload)), PRIMARY KEY(estimate_id,revision)
        ) STRICT;
        CREATE TABLE IF NOT EXISTS drawing (
            id TEXT PRIMARY KEY, number TEXT NOT NULL COLLATE NOCASE, label TEXT NOT NULL,
            fileName TEXT NOT NULL, sourcePath TEXT NOT NULL, hash TEXT NOT NULL, revision INTEGER NOT NULL,
            importedUtc TEXT NOT NULL, bytes BLOB NOT NULL, UNIQUE(number,revision)
        ) STRICT;
        """, transaction: transaction);

    private static DraftEstimate ReadDraftState(SqliteConnection db, SqliteTransaction tx, string estimateId, DraftEstimate draft)
    {
        var revision = db.ExecuteScalar<int?>("SELECT revision FROM draft_revision WHERE estimate_id=@estimateId",
            new { estimateId }, tx) ?? 1;
        var approved = db.ExecuteScalar<long>("SELECT count(*) FROM approved_estimate WHERE estimate_id=@estimateId AND revision=@revision",
            new { estimateId, revision }, tx) != 0;
        var policy = db.ExecuteScalar<string?>("SELECT policy FROM draft_policy WHERE estimate_id=@estimateId", new { estimateId }, tx);
        return draft with { RevisionNumber = revision, Approved = approved,
            PricingPolicy = policy is null ? new() : Stored<PricingPolicy>(policy, "pricing policy") };
    }

    public ApprovedEstimate Approve(string path, string projectId, string estimateId, long version, string approver)
    {
        if (string.IsNullOrWhiteSpace(approver)) throw new ArgumentException("Enter a local approver name.");
        using var db = Connect(path, SqliteOpenMode.ReadWrite);
        using var tx = db.BeginTransaction();
        RequireCurrentSchema(db, tx);
        RequireEstimate(db, tx, projectId, estimateId);
        var row = db.QuerySingle<DraftRow>("SELECT version,payload FROM estimate_draft WHERE estimate_id=@estimateId",
            new { estimateId }, tx);
        var draft = ReadDraftState(db, tx, estimateId,
            new(row.Version, Stored<DraftItem[]>(row.Payload, "estimate draft")));
        if (draft.Approved || draft.Version != version)
            throw new InvalidOperationException("The revision changed. Reopen it before approving.");
        ValidateEvidence(db, tx, draft, requireCurrent: true);
        var resources = db.Query<WorkDefinition>("SELECT * FROM resource_snapshot", transaction: tx).AsList();
        var price = EstimatePricing.Calculate(draft, resources);
        if (!price.CanApprove) throw new InvalidOperationException("Resolve measurement and pricing diagnostics before approval.");
        var estimate = ReadEstimates(db, tx, projectId).Single(line => line.Id == estimateId);
        var approved = new ApprovedEstimate(estimateId, draft.RevisionNumber, approver.Trim(), DateTimeOffset.UtcNow,
            ReadProject(db, tx), estimate.Details, draft with { Approved = true }, resources, price);
        db.Execute("INSERT INTO approved_estimate VALUES (@estimateId,@Revision,@payload)",
            new { estimateId, approved.Revision, payload = JsonSerializer.Serialize(approved) }, tx);
        tx.Commit();
        return approved;
    }

    public IReadOnlyList<ApprovedEstimate> ReadApprovals(string path, string projectId, string estimateId)
    {
        using var db = Connect(path, SqliteOpenMode.ReadOnly);
        using var tx = db.BeginTransaction(deferred: true);
        var schema = ReadSchemaVersion(db, tx);
        RequireEstimate(db, tx, projectId, estimateId);
        if (schema < 6) return [];
        return db.Query<string>("SELECT payload FROM approved_estimate WHERE estimate_id=@estimateId ORDER BY revision DESC",
            new { estimateId }, tx).Select(payload => Stored<ApprovedEstimate>(payload, "approved estimate")).ToArray();
    }

    public void StartNextRevision(string path, string projectId, string estimateId, long version)
    {
        using var db = Connect(path, SqliteOpenMode.ReadWrite);
        using var tx = db.BeginTransaction();
        RequireCurrentSchema(db, tx);
        RequireEstimate(db, tx, projectId, estimateId);
        var state = ReadDraftState(db, tx, estimateId, new(version, []));
        if (!state.Approved || db.Execute("UPDATE estimate_draft SET version=version+1 WHERE estimate_id=@estimateId AND version=@version",
                new { estimateId, version }, tx) != 1)
            throw new InvalidOperationException("Open the current approved revision before branching.");
        db.Execute("""
            INSERT INTO draft_revision VALUES (@estimateId,@revision)
            ON CONFLICT(estimate_id) DO UPDATE SET revision=excluded.revision
            """, new { estimateId, revision = checked(state.RevisionNumber + 1) }, tx);
        tx.Commit();
    }

    public IReadOnlyList<DrawingEntry> ListDrawings(string path)
    {
        using var db = Connect(path, SqliteOpenMode.ReadOnly);
        using var tx = db.BeginTransaction(deferred: true);
        if (ReadSchemaVersion(db, tx) < 6) return [];
        return db.Query<DrawingEntry>("""
            SELECT id,number,label,fileName,sourcePath,hash,revision,importedUtc FROM drawing ORDER BY number,revision DESC
            """, transaction: tx).AsList();
    }

    public DrawingEntry AddDrawing(string path, string projectId, string number, string label, string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(number) || string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("Enter a drawing number and title.");
        number = number.Trim();
        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        using var source = File.OpenRead(sourcePath);
        if (source.Length is <= 0 or > 32 * 1024 * 1024 || extension is not (".dxf" or ".pdf"))
            throw new InvalidDataException("Choose a PDF or DXF up to 32 MiB.");
        var bytes = new byte[checked((int)source.Length)];
        source.ReadExactly(bytes);
        if (extension == ".pdf" && !bytes.AsSpan().StartsWith("%PDF-"u8))
            throw new InvalidDataException("The file does not have a PDF signature.");
        if (extension == ".dxf") DxfTakeoff.Read(bytes);
        using var db = Connect(path, SqliteOpenMode.ReadWrite);
        using var tx = db.BeginTransaction();
        RequireCurrentSchema(db, tx);
        if (db.ExecuteScalar<string>("SELECT id FROM project", transaction: tx) != projectId)
            throw new InvalidOperationException("The workbook changed. Reopen it before importing.");
        var revision = db.ExecuteScalar<int>("SELECT coalesce(max(revision),0)+1 FROM drawing WHERE number=@number", new { number }, tx);
        var entry = new DrawingEntry(Guid.NewGuid().ToString("N"), number, label.Trim(), Path.GetFileName(sourcePath),
            Path.GetFullPath(sourcePath), Hash(bytes), revision, DateTimeOffset.UtcNow.ToString("O"));
        db.Execute("""
            INSERT INTO drawing VALUES (@Id,@Number,@Label,@FileName,@SourcePath,@Hash,@Revision,@ImportedUtc,@bytes)
            """, new { entry.Id, entry.Number, entry.Label, entry.FileName, entry.SourcePath, entry.Hash,
                entry.Revision, entry.ImportedUtc, bytes }, tx);
        tx.Commit();
        return entry;
    }

    public byte[] ReadDrawing(string path, string drawingId)
    {
        using var db = Connect(path, SqliteOpenMode.ReadOnly);
        using var tx = db.BeginTransaction(deferred: true);
        RequireCurrentSchema(db, tx);
        var drawing = db.QuerySingleOrDefault<DrawingBytes>("SELECT hash,bytes FROM drawing WHERE id=@drawingId",
            new { drawingId }, tx);
        if (drawing is null || Hash(drawing.Bytes) != drawing.Hash)
            throw new InvalidDataException("The embedded drawing is missing or damaged.");
        return drawing.Bytes;
    }

    private sealed record DrawingBytes(string Hash, byte[] Bytes);
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static void ValidateEvidence(SqliteConnection db, SqliteTransaction tx, DraftEstimate draft, bool requireCurrent = false)
        => ValidateEvidence(db, tx, draft.Items.SelectMany(item => item.Rows).Select(row => row.Evidence)
            .Concat(draft.Items.Select(item => item.SourceDrawing)).OfType<DrawingEvidence>(), requireCurrent);

    private static void ValidateEvidence(SqliteConnection db, SqliteTransaction tx, IEnumerable<DrawingEvidence> evidence, bool requireCurrent = false)
    {
        // Shapes drawn over an external reference carry their own points; no drawing is stored to check them against.
        foreach (var group in evidence.Where(entry => entry.Xref is null).GroupBy(entry => entry.DrawingId))
        {
            var entry = db.QuerySingleOrDefault<DrawingEntry>("""
                SELECT id,number,label,fileName,sourcePath,hash,revision,importedUtc FROM drawing WHERE id=@id
                """, new { id = group.Key }, tx);
            if (entry is null || group.Any(link => link.Hash != entry.Hash))
                throw new InvalidDataException("A linked drawing version is missing or has a different hash.");
            if (Path.GetExtension(entry.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase) &&
                group.Any(link => link.Page < 1 || link.ViewWidth <= 0 || link.ViewHeight <= 0 ||
                    link.CalibrationPoints is not [var a, var b] || link.KnownMetres is not decimal metres ||
                    DrawingEvidence.Calibrate(a, b, metres) != link.Scale))
                throw new InvalidDataException("A linked PDF measurement needs its page calibration evidence.");
            if (requireCurrent)
            {
                var current = db.ExecuteScalar<int>("SELECT max(revision) FROM drawing WHERE number=@Number", entry, tx);
                if (current != entry.Revision)
                    throw new InvalidOperationException($"Drawing {entry.Number} has a newer revision. Review and replace stale takeoff rows.");
                var bytes = db.ExecuteScalar<byte[]>("SELECT bytes FROM drawing WHERE id=@Id", entry, tx);
                if (bytes is null || Hash(bytes) != entry.Hash)
                    throw new InvalidDataException("A linked drawing is damaged.");
            }
        }
    }
}
