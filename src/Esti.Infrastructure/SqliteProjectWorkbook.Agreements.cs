using System.Text.Json;
using Dapper;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed partial class SqliteProjectWorkbook
{
    public IReadOnlyList<AgreementSchedule> ReadAgreements(string path, string projectId)
    {
        using var connection = Connect(path, SqliteOpenMode.ReadOnly);
        using var transaction = connection.BeginTransaction(deferred: true);
        var schema = ReadSchemaVersion(connection, transaction);
        CheckAgreementProject(connection, transaction, projectId);
        if (schema < 8) return [];
        return connection.Query<string>("SELECT payload FROM agreement_schedule ORDER BY contractor", transaction: transaction)
            .Select(payload => JsonSerializer.Deserialize<AgreementSchedule>(payload)
                ?? throw new InvalidDataException("Invalid agreement schedule.")).ToArray();
    }

    public AgreementSchedule SaveAgreement(string path, string projectId, AgreementSchedule agreement, bool freeze)
    {
        var contractor = agreement.Contractor.Trim();
        if (contractor.Length == 0 || !RateCard.IsMainVersion(agreement.BaseVersion) || agreement.Revision < 0)
            throw new ArgumentException("Select a contractor and a quarterly base rate version.");
        if (agreement.Works.Any(work => string.IsNullOrWhiteSpace(work.SourceId) || string.IsNullOrWhiteSpace(work.Code)
            || string.IsNullOrWhiteSpace(work.Unit) || work.BaseRate < 0 || work.OverrideRate < 0)
            || agreement.Works.Select(work => work.SourceId).Distinct().Count() != agreement.Works.Count)
            throw new ArgumentException("Use distinct work items with units and nonnegative rates.");
        if (freeze && (agreement.Works.Count == 0 || agreement.Works.Any(work => work.Rate is null)))
            throw new ArgumentException("Enter a rate for every work item before freezing.");

        using var connection = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        RequireCurrentSchema(connection, transaction);
        CheckAgreementProject(connection, transaction, projectId);
        var current = connection.QuerySingleOrDefault<AgreementState>(
            "SELECT revision, frozen_version AS FrozenVersion FROM agreement_schedule WHERE contractor=@contractor",
            new { contractor }, transaction);
        if (current?.FrozenVersion is not null)
            throw new InvalidOperationException("This agreement has already been frozen.");
        if ((current?.Revision ?? 0) != agreement.Revision)
            throw new InvalidOperationException("This agreement changed. Reopen it before saving.");
        var saved = agreement with { Contractor = contractor, Revision = agreement.Revision + 1,
            FrozenVersion = freeze ? NextAgreementVersion(connection, transaction, agreement.BaseVersion) : null };
        connection.Execute("""
            INSERT INTO agreement_schedule(contractor,revision,frozen_version,payload) VALUES(@contractor,@Revision,@FrozenVersion,@payload)
            ON CONFLICT(contractor) DO UPDATE SET revision=excluded.revision, frozen_version=excluded.frozen_version, payload=excluded.payload
            """, new { contractor, saved.Revision, saved.FrozenVersion, payload = JsonSerializer.Serialize(saved) }, transaction);
        transaction.Commit();
        return saved;
    }

    private static void CheckAgreementProject(SqliteConnection connection, SqliteTransaction transaction, string id)
    {
        if (connection.ExecuteScalar<string>("SELECT id FROM project WHERE singleton=1", transaction: transaction) != id)
            throw new InvalidDataException("The workbook belongs to a different project.");
    }

    private static string NextAgreementVersion(SqliteConnection connection, SqliteTransaction transaction, string basis)
    {
        var used = connection.Query<string>("SELECT frozen_version FROM agreement_schedule WHERE frozen_version IS NOT NULL",
            transaction: transaction).ToHashSet(StringComparer.Ordinal);
        for (var index = 1; ; index++)
        {
            var suffix = "";
            for (var value = index; value > 0; value = (value - 1) / 26)
                suffix = (char)('A' + (value - 1) % 26) + suffix;
            var version = $"{basis}-{suffix}";
            if (!used.Contains(version)) return version;
        }
    }

    private sealed record AgreementState(long Revision, string? FrozenVersion);
}
