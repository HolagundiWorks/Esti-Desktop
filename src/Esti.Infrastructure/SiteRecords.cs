using System.Text.Json;
using Dapper;
using Esti.Application;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

/// <summary>One record kept on site in ARTO: a snag, a daily log, a query, a measured bill. The office reads its content and may answer it.</summary>
/// <param name="Project">The ESTI project's identifier.</param>
/// <param name="Changed">When it was last changed, in milliseconds since 1970 (UTC), by the clock of the device that changed it.</param>
/// <param name="Revision">The store's number for this state. A device sends back the one it started from.</param>
public sealed record SiteRecord(string Id, string Project, string Kind, long Changed, string By, bool Deleted, long Revision, string Payload)
{
    /// <summary>Taken into the office's books. A device can no longer change it.</summary>
    public bool Locked { get; init; }

    public SiteContent Content() => SiteJson.Read<SiteContent>(Payload, "site record");
}

public sealed record SiteDetail(string Name, string Value);

/// <summary>What the office shows of a record. <paramref name="Source"/> is ARTO's own form of it and is kept as it came.</summary>
/// <param name="Steps">The statuses it can go to from here.</param>
/// <param name="Reply">What the office wrote back.</param>
public sealed record SiteContent(string Title, string Status, string Date, string[]? Steps, SiteDetail[]? Details, string? Reply,
    JsonElement Source)
{
    public string Text() => JsonSerializer.Serialize(this);
}

/// <summary>Work measured on site for a contractor's next running account bill.</summary>
public sealed record SiteBill(string Contractor, string AgreementVersion, string BillDate, BillItem[] Items);

/// <summary>What a device sends, with the revision it has seen up to, and what it gets back.</summary>
public sealed record SiteExchange(long Since, SiteRecord[] Records);

/// <summary>An agreement item as it is measured on site: its template's inputs, and what earlier bills certified.</summary>
/// <param name="Factor">Multiplies a quantity in the template's unit into the item's unit.</param>
public sealed record SiteWork(string SourceId, string Code, string Specification, string Unit, decimal? Rate, decimal? AgreedQuantity,
    decimal PreviousQuantity, decimal PreviousAmount, string Template, string[] Fields, string TemplateUnit, decimal Factor);

public sealed record SiteAgreement(string Contractor, string Version, int NextBill, SiteWork[] Works);

public sealed record SiteBillSummary(string Contractor, int Number, string Date, bool Final, decimal? Amount);

public sealed record SiteProject(string Id, string Number, string Name, string Location, string Client,
    SiteAgreement[] Agreements, SiteBillSummary[] Bills);

public static class SiteJson
{
    public static T Read<T>(string text, string what) where T : class
    {
        try { return JsonSerializer.Deserialize<T>(text) ?? throw new InvalidDataException($"The {what} is empty."); }
        catch (JsonException error) { throw new InvalidDataException($"The {what} is damaged.", error); }
    }
}

/// <summary>
/// The company's site records, site.sqlite in its folder. They are kept apart from the project files, so the site can send
/// while someone has a project out. Nothing is lost when two people change one record: the later change stands and the other
/// is kept in the superseded table.
/// </summary>
public sealed partial class SiteRecords(string companyFolder)
{
    public const string FileName = "site.sqlite";
    private const int Version = 2;
    private const int MostRecords = 5000;
    private const int LongestPayload = 1 << 20;
    private readonly string path = Path.Combine(companyFolder, FileName);

    private const string Columns = "id Id, project Project, kind Kind, changed Changed, author By, deleted Deleted, locked Locked, revision Revision, payload Payload";

    private sealed class Row
    {
        public string Id { get; set; } = "";
        public string Project { get; set; } = "";
        public string Kind { get; set; } = "";
        public long Changed { get; set; }
        public string By { get; set; } = "";
        public bool Deleted { get; set; }
        public bool Locked { get; set; }
        public long Revision { get; set; }
        public string Payload { get; set; } = "";
        public SiteRecord Record() => new(Id, Project, Kind, Changed, By, Deleted, Revision, Payload) { Locked = Locked };
    }

    /// <summary>A project's records, newest change first, without those deleted.</summary>
    public IReadOnlyList<SiteRecord> For(string project)
    {
        if (!File.Exists(path)) return [];
        using var db = Open();
        return db.Query<Row>($"SELECT {Columns} FROM record WHERE project=@project AND deleted=0 ORDER BY changed DESC", new { project })
            .Select(row => row.Record()).ToArray();
    }

    /// <summary>Stores what a device sends, then gives everything changed since it last asked, its own records included.</summary>
    /// <param name="projects">The projects the office has. A record for any other is refused.</param>
    public SiteExchange Exchange(SiteExchange sent, string user, IReadOnlySet<string> projects)
    {
        if (sent.Records is null || sent.Records.Length > MostRecords) throw new InvalidDataException("Too many site records at once.");
        foreach (var record in sent.Records) Check(record, projects);
        using var db = Open();
        using var transaction = db.BeginTransaction();
        foreach (var record in sent.Records) Store(db, transaction, record with { By = user }, office: false);
        var last = Last(db, transaction);
        // A store restored from a backup can be behind the device, which then needs everything.
        var since = sent.Since > last ? 0 : sent.Since;
        var changed = db.Query<Row>($"SELECT {Columns} FROM record WHERE revision>@since ORDER BY revision", new { since }, transaction)
            .Select(row => row.Record()).Where(record => projects.Contains(record.Project)).ToArray();
        transaction.Commit();
        return new(last, changed);
    }

    /// <summary>A change made in the office. It is refused if the record changed since it was read.</summary>
    /// <param name="projects">The projects this user may reach, or null when the company folder is open directly.</param>
    public SiteRecord Save(SiteRecord record, string user, IReadOnlySet<string>? projects = null)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        var held = Held(db, transaction, record.Id) ?? throw new InvalidOperationException("That site record is no longer there.");
        // The stored project decides, not the one sent.
        if (projects?.Contains(held.Project) == false) throw new InvalidOperationException("That site record is no longer there.");
        if (held.Revision != record.Revision) throw new InvalidOperationException("This record changed on site. Reopen it.");
        Store(db, transaction, record with { By = user, Changed = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }, office: true);
        var saved = Held(db, transaction, record.Id)!;
        transaction.Commit();
        return saved;
    }

    private static void Check(SiteRecord record, IReadOnlySet<string> projects)
    {
        if (string.IsNullOrWhiteSpace(record.Id) || record.Id.Length > 80 || string.IsNullOrWhiteSpace(record.Kind) || record.Kind.Length > 40
            || record.Payload is null || record.Payload.Length > LongestPayload)
            throw new InvalidDataException("A site record is not valid.");
        if (!projects.Contains(record.Project)) throw new InvalidDataException("A site record is for a project the office does not have.");
        if (string.IsNullOrWhiteSpace(record.Content().Title)) throw new InvalidDataException("A site record has no title.");
    }

    private static void Store(SqliteConnection db, SqliteTransaction tx, SiteRecord record, bool office)
    {
        // A device's clock can be ahead; it must not win every later change by that.
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (record.Changed > now) record = record with { Changed = now };
        var next = Last(db, tx) + 1;
        if (Held(db, tx, record.Id) is { } held)
        {
            if (held.Project != record.Project || held.Kind != record.Kind) throw new InvalidDataException("A site record cannot move to another project or kind.");
            if (held.Payload == record.Payload && held.Deleted == record.Deleted && held.Locked == record.Locked) return;
            if (!office)
            {
                record = record with { Locked = false };
                if (held.Locked || held.Revision > record.Revision && held.Changed > record.Changed)
                {
                    if (held.Payload != record.Payload || held.Deleted != record.Deleted)
                    {
                        Keep(db, tx, record);
                        // The device gets the standing record back.
                        db.Execute("UPDATE record SET revision=@next WHERE id=@Id", new { next, record.Id }, tx);
                        MoveSeen(db, tx, record.Id, held.Revision, next);
                        Queue(db, tx, record, office, null);
                    }
                    return;
                }
            }
            if (held.Revision != record.Revision || held.Payload != record.Payload) Keep(db, tx, held);
        }
        else if (!office) record = record with { Locked = false };
        Write(db, tx, record, next);
        Queue(db, tx, record, office, next);
    }

    private static void Write(SqliteConnection db, SqliteTransaction tx, SiteRecord record, long next) => db.Execute("""
            INSERT INTO record(id, project, kind, changed, author, deleted, locked, revision, payload)
            VALUES(@Id, @Project, @Kind, @Changed, @By, @Deleted, @Locked, @next, @Payload)
            ON CONFLICT(id) DO UPDATE SET changed=excluded.changed, author=excluded.author, deleted=excluded.deleted,
                locked=excluded.locked, revision=excluded.revision, payload=excluded.payload
            """, new { record.Id, record.Project, record.Kind, record.Changed, record.By, record.Deleted, record.Locked, record.Payload,
                next }, tx);

    private static void Keep(SqliteConnection db, SqliteTransaction tx, SiteRecord record) => db.Execute(
        "INSERT INTO superseded(id, changed, author, deleted, payload) VALUES(@Id, @Changed, @By, @Deleted, @Payload)", record, tx);

    private static long Last(SqliteConnection db, SqliteTransaction tx) =>
        db.ExecuteScalar<long>("SELECT coalesce(max(revision), 0) FROM record", transaction: tx);

    private static SiteRecord? Held(SqliteConnection db, SqliteTransaction tx, string id) =>
        db.QuerySingleOrDefault<Row>($"SELECT {Columns} FROM record WHERE id=@id", new { id }, tx)?.Record();

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = path, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false, DefaultTimeout = 5 }.ToString());
        try
        {
            db.Open();
            var version = db.ExecuteScalar<int>("PRAGMA user_version");
            if (version > Version) throw new InvalidDataException($"{FileName} was made by a newer version of ARTO.");
            if (version < Version)
                db.Execute($"""
                    BEGIN IMMEDIATE;
                    CREATE TABLE IF NOT EXISTS record (id TEXT PRIMARY KEY, project TEXT NOT NULL, kind TEXT NOT NULL, changed INTEGER NOT NULL,
                        author TEXT NOT NULL, deleted INTEGER NOT NULL CHECK(deleted IN (0,1)), locked INTEGER NOT NULL CHECK(locked IN (0,1)),
                        revision INTEGER NOT NULL UNIQUE, payload TEXT NOT NULL CHECK(json_valid(payload))) STRICT;
                    CREATE INDEX IF NOT EXISTS record_project ON record(project);
                    CREATE TABLE IF NOT EXISTS superseded (number INTEGER PRIMARY KEY, id TEXT NOT NULL, changed INTEGER NOT NULL,
                        author TEXT NOT NULL, deleted INTEGER NOT NULL, payload TEXT NOT NULL) STRICT;
                    {OnlineTables}
                    PRAGMA user_version = {Version};
                    COMMIT;
                    """);
            return db;
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }
}

/// <summary>What the site needs from a project to measure its bills, and the way a measured bill comes back into it.</summary>
public static class SiteProjects
{
    public const string BillKind = "BILL";

    public static SiteProject Read(IProjectWorkbook workbook, string path)
    {
        var project = workbook.OpenReadOnly(path).Project;
        var bills = workbook.ReadBills(path, project.Id);
        var agreements = new List<SiteAgreement>();
        foreach (var schedule in workbook.ReadAgreements(path, project.Id))
        {
            if (schedule.FrozenVersions().LastOrDefault() is not { FrozenVersion: { } frozen }) continue;
            var own = bills.Where(bill => bill.Contractor.Equals(schedule.Contractor, StringComparison.OrdinalIgnoreCase)).ToArray();
            var next = own.FirstOrDefault(bill => !bill.Final)?.Number ?? own.Select(bill => bill.Number).DefaultIfEmpty().Max() + 1;
            var empty = new RaBill("", schedule.Contractor, frozen, next, "", []);
            var agreement = workbook.BillAgreement(path, project.Id, empty);
            var billed = BillPricing.Calculate(empty, agreement, own).ToDictionary(line => line.SourceId);
            var works = new List<SiteWork>();
            foreach (var work in BillPricing.Works(empty, agreement, own))
            {
                var text = string.Join(" ", work.ParentSpecifications.Append(work.Specification));
                var template = MeasurementTemplate.Suggest(work.Unit, text);
                // An item in a unit no template measures is billed in the office.
                if (!MeasurementCalculator.Compatible(work.Unit, template)) continue;
                var line = billed[work.SourceId];
                works.Add(new(work.SourceId, work.Code, work.Specification, work.Unit, work.Rate, work.Quantity, line.PreviousQuantity,
                    line.PreviousAmount, template.Key, template.Fields.Select(field => field.Label).ToArray(), template.Unit,
                    MeasurementCalculator.ConvertQuantity(1, template.Unit, work.Unit)));
            }
            agreements.Add(new(schedule.Contractor, frozen, next, [.. works]));
        }
        return new(project.Id, project.Details.Number, project.Details.Name, project.Details.Location, project.Details.Client, [.. agreements],
            bills.Select(bill => new SiteBillSummary(bill.Contractor, bill.Number, bill.BillDate, bill.Final,
                bill.Final ? bill.Lines.Sum(line => line.ThisAmount ?? 0) : null)).ToArray());
    }

    /// <summary>
    /// Makes the site's measurements the contractor's draft RA bill, priced at the agreement now frozen. The office checks and
    /// certifies it as any other. A draft that already has measurements is left alone.
    /// </summary>
    public static RaBill Take(IProjectWorkbook workbook, string path, string projectId, SiteRecord record)
    {
        if (record.Kind != BillKind || record.Project != projectId) throw new ArgumentException("That is not a bill for this project.");
        if (record.Locked) throw new InvalidOperationException("This bill was already taken into the RA bills.");
        SiteBill site;
        try { site = record.Content().Source.Deserialize<SiteBill>() ?? throw new InvalidDataException("The site bill is empty."); }
        catch (Exception error) when (error is JsonException or InvalidOperationException) { throw new InvalidDataException("The site bill is damaged.", error); }
        if (string.IsNullOrWhiteSpace(site.Contractor) || site.Items is null || site.Items.All(item => item?.Rows is not { Count: > 0 })
            || site.Items.Any(item => item is null || item.SourceId is null || item.Template is null || item.Rows is null || item.Rows.Any(row => row is null
                || string.IsNullOrWhiteSpace(row.Id) || row.Description is null || row.Count is null || row.A is null || row.B is null || row.C is null
                || row.Formula is null || row.Notes is null)))
            throw new InvalidDataException("The site bill has no complete measurements.");
        // Only what is typed on site. A quantity cannot come in as if from a drawing or the mapper.
        var items = site.Items.Where(item => item.Rows.Count > 0).Select(item => new BillItem(item.SourceId, item.Template, item.Rows
            .Select(row => new MeasurementRow(row.Id, row.Description, row.Deduct, row.Count, row.A, row.B, row.C, row.Formula, row.Notes)).ToArray())).ToArray();
        var draft = workbook.ReadBills(path, projectId).FirstOrDefault(bill => !bill.Final
            && bill.Contractor.Equals(site.Contractor, StringComparison.OrdinalIgnoreCase));
        if (draft is not null && (draft.Items.Count > 0 || draft.Additions.Count > 0))
            throw new InvalidOperationException($"RA bill {draft.Number} for {draft.Contractor} is still a draft. Finalise or discard it first.");
        var bill = draft ?? workbook.CreateBill(path, projectId, site.Contractor, site.BillDate);
        try { return workbook.SaveBill(path, projectId, bill with { BillDate = site.BillDate, Items = items }); }
        catch
        {
            // Leave no empty bill behind when the measurements do not fit the agreement.
            if (draft is null) workbook.DiscardBill(path, projectId, bill);
            throw;
        }
    }
}
