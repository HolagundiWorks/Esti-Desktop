using System.Text.Json;
using Dapper;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed partial class SqliteProjectWorkbook
{
    private const string TenderSchema = """
        CREATE TABLE IF NOT EXISTS tender (
            id TEXT PRIMARY KEY,
            version INTEGER NOT NULL CHECK(version > 0),
            payload TEXT NOT NULL CHECK(json_valid(payload))
        ) STRICT;
        """;

    public IReadOnlyList<TenderRecord> ReadTenders(string path, string projectId)
    {
        using var connection = Connect(path, SqliteOpenMode.ReadOnly);
        using var transaction = connection.BeginTransaction(deferred: true);
        if (ReadSchemaVersion(connection, transaction) < 10) return [];
        CheckAgreementProject(connection, transaction, projectId);
        return connection.Query<string>("SELECT payload FROM tender ORDER BY rowid DESC", transaction: transaction)
            .Select(payload => JsonSerializer.Deserialize<TenderRecord>(payload)
                ?? throw new InvalidDataException("Invalid tender record.")).ToArray();
    }

    /// <summary>Saves a tender with its bids and scoring. <see cref="TenderRecord.Version"/> is the version that was read; 0 is new.</summary>
    public TenderRecord SaveTender(string path, string projectId, TenderRecord tender)
    {
        tender.Scoring.Validated();
        foreach (var bid in tender.Bids) bid.Validated(tender.Package);
        if (tender.Bids.Select(bid => bid.Bidder.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != tender.Bids.Count)
            throw new ArgumentException("Each bidder has one bid.");
        using var connection = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        RequireCurrentSchema(connection, transaction);
        CheckAgreementProject(connection, transaction, projectId);
        var current = connection.ExecuteScalar<long?>("SELECT version FROM tender WHERE id=@TenderId",
            new { tender.Package.TenderId }, transaction) ?? 0;
        if (current != tender.Version) throw new InvalidOperationException("This tender changed. Reopen it before saving.");
        var saved = tender with { Version = tender.Version + 1 };
        connection.Execute("""
            INSERT INTO tender(id,version,payload) VALUES(@TenderId,@Version,@payload)
            ON CONFLICT(id) DO UPDATE SET version=excluded.version, payload=excluded.payload
            """, new { tender.Package.TenderId, saved.Version, payload = JsonSerializer.Serialize(saved) }, transaction);
        transaction.Commit();
        return saved;
    }
}
