using System.Text.Json;
using Dapper;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed partial class SqliteProjectWorkbook
{
    // Schema 9. One draft per contractor; final bills are immutable and keep their priced lines.
    private const string BillSchema = """
        CREATE TABLE IF NOT EXISTS ra_bill (
            id TEXT PRIMARY KEY,
            contractor TEXT NOT NULL COLLATE NOCASE CHECK(length(trim(contractor)) > 0),
            number INTEGER NOT NULL CHECK(number > 0),
            final INTEGER NOT NULL CHECK(final IN (0, 1)),
            version INTEGER NOT NULL CHECK(version > 0),
            payload TEXT NOT NULL CHECK(json_valid(payload)),
            UNIQUE(contractor, number)
        ) STRICT;
        CREATE UNIQUE INDEX IF NOT EXISTS ra_bill_one_draft ON ra_bill(contractor) WHERE final = 0;
        """;

    public IReadOnlyList<RaBill> ReadBills(string path, string projectId)
    {
        using var connection = Connect(path, SqliteOpenMode.ReadOnly);
        using var transaction = connection.BeginTransaction(deferred: true);
        var schema = ReadSchemaVersion(connection, transaction);
        CheckAgreementProject(connection, transaction, projectId);
        return schema < 9 ? [] : ReadBills(connection, transaction);
    }

    private static RaBill[] ReadBills(SqliteConnection connection, SqliteTransaction transaction) =>
        connection.Query<string>("SELECT payload FROM ra_bill ORDER BY contractor, number", transaction: transaction)
            .Select(payload => JsonSerializer.Deserialize<RaBill>(payload) ?? throw new InvalidDataException("Invalid running account bill."))
            .ToArray();

    /// <summary>Starts the next draft bill for a contractor at the agreement version currently frozen for them.</summary>
    public RaBill CreateBill(string path, string projectId, string contractor, string billDate)
    {
        if (!RaBill.ValidDate(billDate)) throw new ArgumentException("Enter the bill date as yyyy-mm-dd.");
        using var connection = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        RequireCurrentSchema(connection, transaction);
        CheckAgreementProject(connection, transaction, projectId);
        var agreement = ReadSchedules(connection, transaction)
            .SingleOrDefault(item => item.Contractor.Equals(contractor.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("This contractor has no agreement.");
        var frozen = agreement.FrozenVersions().LastOrDefault()
            ?? throw new InvalidOperationException("Freeze the contractor's agreement before billing.");
        var bills = ReadBills(connection, transaction).Where(item => item.Contractor.Equals(agreement.Contractor, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (bills.Any(item => !item.Final)) throw new InvalidOperationException("Finalise or discard the current draft bill first.");
        var bill = new RaBill(Guid.NewGuid().ToString("D"), agreement.Contractor, frozen.FrozenVersion!,
            bills.Select(item => item.Number).DefaultIfEmpty().Max() + 1, billDate, []) { Version = 1 };
        // The mapped items measured last time are ready again, without their dimensions.
        if (bills.OrderByDescending(item => item.Number).FirstOrDefault() is { } previous)
            bill = bill with { Uses = previous.Uses.Select(use => use with { Rows = [] }).ToArray() };
        Insert(connection, transaction, bill);
        transaction.Commit();
        return bill;
    }

    public RaBill SaveBill(string path, string projectId, RaBill bill)
    {
        if (!RaBill.ValidDate(bill.BillDate)) throw new ArgumentException("Enter the bill date as yyyy-mm-dd.");
        using var connection = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        RequireCurrentSchema(connection, transaction);
        CheckAgreementProject(connection, transaction, projectId);
        var current = RequireDraft(connection, transaction, bill);
        var agreement = AgreementFor(connection, transaction, current);
        var proposed = current with { BillDate = bill.BillDate, Items = bill.Items, Additions = bill.Additions, Uses = bill.Uses };
        proposed = proposed with
        {
            Items = BillPricing.ApplyUses(proposed.Uses, BillPricing.Works(proposed, agreement,
                ReadBills(connection, transaction).Where(item => item.Contractor.Equals(proposed.Contractor, StringComparison.OrdinalIgnoreCase))),
                proposed.Items)
        };
        ValidateItems(proposed, agreement, ReadBills(connection, transaction));
        var saved = proposed with { Version = current.Version + 1 };
        Update(connection, transaction, saved, current.Version);
        transaction.Commit();
        return saved;
    }

    /// <summary>Prices the bill against its agreement and earlier final bills and stores it as final.</summary>
    public RaBill FinaliseBill(string path, string projectId, RaBill bill, string certifiedBy)
    {
        if (string.IsNullOrWhiteSpace(certifiedBy)) throw new ArgumentException("Enter who certifies the bill.");
        using var connection = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        RequireCurrentSchema(connection, transaction);
        CheckAgreementProject(connection, transaction, projectId);
        var current = RequireDraft(connection, transaction, bill);
        var agreement = AgreementFor(connection, transaction, current);
        var all = ReadBills(connection, transaction);
        ValidateItems(current, agreement, all);
        var earlier = all.Where(item => item.Contractor.Equals(current.Contractor, StringComparison.OrdinalIgnoreCase));
        var lines = BillPricing.Calculate(current, agreement, earlier);
        if (!BillPricing.Ready(lines)) throw new InvalidOperationException("Resolve measurement and rate issues before finalising the bill.");
        var saved = current with { Final = true, Lines = lines, CertifiedBy = certifiedBy.Trim(), FinalisedAt = DateTimeOffset.UtcNow,
            Version = current.Version + 1 };
        Update(connection, transaction, saved, current.Version);
        transaction.Commit();
        return saved;
    }

    public void DiscardBill(string path, string projectId, RaBill bill)
    {
        using var connection = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        RequireCurrentSchema(connection, transaction);
        CheckAgreementProject(connection, transaction, projectId);
        RequireDraft(connection, transaction, bill);
        if (connection.Execute("DELETE FROM ra_bill WHERE id=@Id AND version=@Version AND final=0", bill, transaction) != 1)
            throw new InvalidOperationException("This bill changed. Reopen it.");
        transaction.Commit();
    }

    /// <summary>The frozen agreement version a bill is priced at, from the contractor's agreement history.</summary>
    public AgreementSchedule BillAgreement(string path, string projectId, RaBill bill)
    {
        using var connection = Connect(path, SqliteOpenMode.ReadOnly);
        using var transaction = connection.BeginTransaction(deferred: true);
        ReadSchemaVersion(connection, transaction);
        CheckAgreementProject(connection, transaction, projectId);
        return AgreementFor(connection, transaction, bill);
    }

    private static AgreementSchedule[] ReadSchedules(SqliteConnection connection, SqliteTransaction transaction) =>
        connection.Query<string>("SELECT payload FROM agreement_schedule", transaction: transaction)
            .Select(payload => JsonSerializer.Deserialize<AgreementSchedule>(payload) ?? throw new InvalidDataException("Invalid agreement schedule."))
            .ToArray();

    // The bill's frozen agreement, with the contractor's approved additional work.
    private static AgreementSchedule AgreementFor(SqliteConnection connection, SqliteTransaction transaction, RaBill bill) =>
        AdditionalWork.Apply(ReadSchedules(connection, transaction).SelectMany(item => item.FrozenVersions())
                .SingleOrDefault(item => item.FrozenVersion == bill.AgreementVersion)
            ?? throw new InvalidDataException($"Agreement version {bill.AgreementVersion} is missing from this project."),
            ReadProject(connection, transaction).Details.Profile.AdditionalWorks);

    private static RaBill RequireDraft(SqliteConnection connection, SqliteTransaction transaction, RaBill bill)
    {
        var payload = connection.QuerySingleOrDefault<string>("SELECT payload FROM ra_bill WHERE id=@Id", bill, transaction)
            ?? throw new InvalidOperationException("This bill no longer exists.");
        var current = Stored<RaBill>(payload, "running account bill");
        if (current.Version != bill.Version) throw new InvalidOperationException("This bill changed. Reopen it before saving.");
        if (current.Final) throw new InvalidOperationException("This bill is final and cannot be changed.");
        return current;
    }

    private static void ValidateItems(RaBill bill, AgreementSchedule agreement, IEnumerable<RaBill> all)
    {
        if (bill.Additions.Any(item => string.IsNullOrWhiteSpace(item.SourceId) || string.IsNullOrWhiteSpace(item.Code)
            || string.IsNullOrWhiteSpace(item.Specification) || string.IsNullOrWhiteSpace(item.Unit) || item.Rate < 0))
            throw new ArgumentException("An additional item needs a code, description, unit and rate.");
        var works = BillPricing.Works(bill, agreement,
            all.Where(item => item.Contractor.Equals(bill.Contractor, StringComparison.OrdinalIgnoreCase)));
        if (works.Select(work => work.Code.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() < works.Count
            && bill.Additions.Any(added => works.Any(work => work.SourceId != added.SourceId
                && work.Code.Trim().Equals(added.Code.Trim(), StringComparison.OrdinalIgnoreCase))))
            throw new ArgumentException("Give each additional item a code that no other item uses.");
        var items = bill.Items;
        if (items.Select(item => item.SourceId).Distinct().Count() != items.Count)
            throw new ArgumentException("Each agreement item can appear once in a bill.");
        foreach (var item in items)
        {
            var work = works.FirstOrDefault(entry => entry.SourceId == item.SourceId)
                ?? throw new ArgumentException("A bill item is not in this agreement version.");
            if (!MeasurementCalculator.Compatible(work.Unit, MeasurementTemplate.Find(item.Template)))
                throw new ArgumentException($"The measurement template for {work.Code} does not match its unit {work.Unit}.");
            if (item.Rows.Select(row => row.Id).Distinct().Count() != item.Rows.Count)
                throw new ArgumentException("Measurement rows need unique identifiers.");
        }
    }

    private static void Insert(SqliteConnection connection, SqliteTransaction transaction, RaBill bill) => connection.Execute("""
        INSERT INTO ra_bill(id, contractor, number, final, version, payload) VALUES(@Id, @Contractor, @Number, @final, @Version, @payload)
        """, new { bill.Id, bill.Contractor, bill.Number, final = bill.Final ? 1 : 0, bill.Version, payload = JsonSerializer.Serialize(bill) }, transaction);

    private static void Update(SqliteConnection connection, SqliteTransaction transaction, RaBill bill, long expected)
    {
        if (connection.Execute("""
                UPDATE ra_bill SET final=@final, version=@Version, payload=@payload WHERE id=@Id AND version=@expected AND final=0
                """, new { bill.Id, final = bill.Final ? 1 : 0, bill.Version, expected, payload = JsonSerializer.Serialize(bill) }, transaction) != 1)
            throw new InvalidOperationException("This bill changed. Reopen it before saving.");
    }
}
