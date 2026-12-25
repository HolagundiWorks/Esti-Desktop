using System.Text.Json;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

/// <summary>A change made here, or received over the office Wi-Fi, that the online database has not settled yet.</summary>
/// <param name="Base">The online revision its sender had seen, or 0.</param>
/// <param name="Office">Made in the office: only its status, reply, lock and deletion count.</param>
/// <param name="Refused">Why the online database did not take it. It is then no longer sent.</param>
public sealed record WaitingChange(long Number, SiteRecord Record, long Base, bool Office, string? Refused);

/// <summary>
/// The office's side of the online sync. site.sqlite stays a full copy of the records. For each online project it queues what
/// changes here, and remembers which online revision each local one stands for.
/// </summary>
public sealed partial class SiteRecords
{
    private const string OnlineTables = """
        CREATE TABLE IF NOT EXISTS online_state (one INTEGER PRIMARY KEY CHECK(one=1), store TEXT NOT NULL, since INTEGER NOT NULL) STRICT;
        CREATE TABLE IF NOT EXISTS online_project (id TEXT PRIMARY KEY, people TEXT NOT NULL CHECK(json_valid(people))) STRICT;
        CREATE TABLE IF NOT EXISTS online_seen (id TEXT NOT NULL, local INTEGER NOT NULL, revision INTEGER NOT NULL, PRIMARY KEY(id, local)) STRICT;
        CREATE TABLE IF NOT EXISTS online_waiting (number INTEGER PRIMARY KEY AUTOINCREMENT, id TEXT NOT NULL, project TEXT NOT NULL,
            kind TEXT NOT NULL, changed INTEGER NOT NULL, author TEXT NOT NULL, deleted INTEGER NOT NULL, locked INTEGER NOT NULL,
            seen INTEGER NOT NULL, made INTEGER, office INTEGER NOT NULL, payload TEXT NOT NULL, refused TEXT) STRICT;
        CREATE INDEX IF NOT EXISTS online_waiting_record ON online_waiting(id);
        """;

    private sealed class WaitingRow
    {
        public long Number { get; set; }
        public string Id { get; set; } = "";
        public string Project { get; set; } = "";
        public string Kind { get; set; } = "";
        public long Changed { get; set; }
        public string By { get; set; } = "";
        public bool Deleted { get; set; }
        public bool Locked { get; set; }
        public long Base { get; set; }
        public long? Made { get; set; }
        public bool Office { get; set; }
        public string Payload { get; set; } = "";
        public string? Refused { get; set; }
        public WaitingChange Change() => new(Number, new(Id, Project, Kind, Changed, By, Deleted, Base, Payload) { Locked = Locked }, Base, Office, Refused);
    }

    // What the sender had seen: the online revision of the latest state here that was not newer than the one it started from.
    private const string WaitingQuery = """
        SELECT number Number, w.id Id, project Project, kind Kind, changed Changed, author By, deleted Deleted, locked Locked, made Made,
            office Office, payload Payload, refused Refused,
            coalesce((SELECT s.revision FROM online_seen s WHERE s.id=w.id AND s.local<=w.seen ORDER BY s.local DESC LIMIT 1), 0) Base
        FROM online_waiting w
        """;

    /// <summary>The projects that are online, each with the company users chosen for it.</summary>
    public IReadOnlyDictionary<string, string[]> OnlineProjects()
    {
        if (!File.Exists(path)) return new Dictionary<string, string[]>();
        using var db = Open();
        return db.Query<(string Id, string People)>("SELECT id, people FROM online_project ORDER BY id")
            .ToDictionary(row => row.Id, row => SiteJson.Read<string[]>(row.People, "list of people"));
    }

    /// <summary>Marks a project as online. The first time, everything it has here is queued.</summary>
    public void SetOnline(string project, IReadOnlyList<string> people)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        var known = db.ExecuteScalar<bool>("SELECT count(*) FROM online_project WHERE id=@project", new { project }, transaction);
        db.Execute("INSERT INTO online_project VALUES(@project, @people) ON CONFLICT(id) DO UPDATE SET people=excluded.people",
            new { project, people = JsonSerializer.Serialize(people) }, transaction);
        if (!known) QueueAll(db, transaction, project);
        transaction.Commit();
    }

    /// <summary>The project's changes stay in the office from now on.</summary>
    public void SetOffline(string project)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        db.Execute("DELETE FROM online_project WHERE id=@project; DELETE FROM online_waiting WHERE project=@project", new { project }, transaction);
        transaction.Commit();
    }

    /// <summary>Forgets the online database. The records here stay as they are.</summary>
    public void ForgetOnline()
    {
        if (!File.Exists(path)) return;
        using var db = Open();
        using var transaction = db.BeginTransaction();
        db.Execute("DELETE FROM online_project; DELETE FROM online_waiting; DELETE FROM online_seen; DELETE FROM online_state", transaction: transaction);
        transaction.Commit();
    }

    /// <summary>What to send next, oldest first, or what was refused.</summary>
    /// <param name="upTo">Leaves out what was queued after this number.</param>
    public IReadOnlyList<WaitingChange> Waiting(bool refused = false, int most = int.MaxValue, long upTo = long.MaxValue)
    {
        if (!File.Exists(path)) return [];
        using var db = Open();
        return db.Query<WaitingRow>($"{WaitingQuery} WHERE (refused IS NOT NULL)=@refused AND number<=@upTo ORDER BY number LIMIT @most", new { refused, most, upTo })
            .Select(row => row.Change()).ToArray();
    }

    public int WaitingCount()
    {
        if (!File.Exists(path)) return 0;
        using var db = Open();
        return db.ExecuteScalar<int>("SELECT count(*) FROM online_waiting WHERE refused IS NULL");
    }

    /// <summary>The number of the last change queued, or 0 when nothing waits.</summary>
    public long LastWaiting()
    {
        if (!File.Exists(path)) return 0;
        using var db = Open();
        return db.ExecuteScalar<long?>("SELECT max(number) FROM online_waiting WHERE refused IS NULL") ?? 0;
    }

    /// <summary>Sets a change aside. The next answer brings every record, so the state that stands online arrives here too.</summary>
    public void Refuse(long number, string why)
    {
        using var db = Open();
        db.Execute("UPDATE online_waiting SET refused=@why WHERE number=@number; UPDATE online_state SET since=0", new { number, why });
    }

    public void DismissRefused()
    {
        using var db = Open();
        db.Execute("DELETE FROM online_waiting WHERE refused IS NOT NULL");
    }

    /// <summary>Up to which online change this copy is complete.</summary>
    public long OnlineSince()
    {
        using var db = Open();
        return db.ExecuteScalar<long?>("SELECT since FROM online_state") ?? 0;
    }

    /// <summary>
    /// Takes in what the online database sent, and drops the changes it settled. A record with a later change still waiting is
    /// left as it is here, because the answer to that change brings its state. False means the database is another one, or an
    /// earlier copy of it: nothing was taken in, and everything here is queued again.
    /// </summary>
    public bool Receive(OnlineAnswer answer, IReadOnlyCollection<WaitingChange> settled)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        var (store, since) = db.QuerySingleOrDefault<(string? Store, long Since)>("SELECT store, since FROM online_state", transaction: transaction);
        if (store is not null && (store != answer.Store || answer.Since < since))
        {
            db.Execute("DELETE FROM online_waiting; DELETE FROM online_seen; UPDATE online_state SET store=@Store, since=0", new { answer.Store }, transaction);
            foreach (var project in db.Query<string>("SELECT id FROM online_project", transaction: transaction).ToArray()) QueueAll(db, transaction, project);
            transaction.Commit();
            return false;
        }
        TakeIn(db, transaction, answer.Records, settled);
        db.Execute("INSERT INTO online_state VALUES(1, @Store, @Since) ON CONFLICT(one) DO UPDATE SET store=excluded.store, since=excluded.since",
            new { answer.Store, answer.Since }, transaction);
        transaction.Commit();
        return true;
    }

    /// <summary>Takes in the answer to changes made in the office, which holds only those records.</summary>
    public void Receive(SiteRecord[] records, IReadOnlyCollection<WaitingChange> settled)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        TakeIn(db, transaction, records, settled);
        transaction.Commit();
    }

    private static void TakeIn(SqliteConnection db, SqliteTransaction tx, SiteRecord[] records, IReadOnlyCollection<WaitingChange> settled)
    {
        var made = new Dictionary<string, WaitingRow>();
        foreach (var change in settled)
        {
            if (db.QuerySingleOrDefault<WaitingRow>($"{WaitingQuery} WHERE number=@Number", new { change.Number }, tx) is { } row) made[row.Id] = row;
            db.Execute("DELETE FROM online_waiting WHERE number=@Number", new { change.Number }, tx);
        }
        foreach (var record in records)
        {
            // It stood as it was sent, so whoever went on from that state here had seen this online revision.
            if (made.TryGetValue(record.Id, out var sent) && sent.Made is { } local && Same(sent.Change().Record, record)) See(db, tx, record, local);
            if (db.ExecuteScalar<bool>("SELECT count(*) FROM online_waiting WHERE id=@Id AND refused IS NULL", new { record.Id }, tx)) continue;
            var held = Held(db, tx, record.Id);
            if (held is not null && Same(held, record))
            {
                See(db, tx, record, held.Revision);
                continue;
            }
            if (held is not null && held.Payload != record.Payload) Keep(db, tx, held);
            var next = Last(db, tx) + 1;
            Write(db, tx, record, next);
            See(db, tx, record, next);
        }
    }

    private static bool Same(SiteRecord one, SiteRecord other) =>
        one.Payload == other.Payload && one.Deleted == other.Deleted && one.Locked == other.Locked;

    private static void See(SqliteConnection db, SqliteTransaction tx, SiteRecord online, long local) => db.Execute(
        "INSERT INTO online_seen VALUES(@Id, @local, @Revision) ON CONFLICT(id, local) DO UPDATE SET revision=max(revision, excluded.revision)",
        new { online.Id, local, online.Revision }, tx);

    // The same state under a new number stands for the same online revision.
    private static void MoveSeen(SqliteConnection db, SqliteTransaction tx, string id, long from, long to) => db.Execute(
        "INSERT INTO online_seen SELECT id, @to, revision FROM online_seen WHERE id=@id AND local=@from; UPDATE online_waiting SET made=@to WHERE id=@id AND made=@from",
        new { id, from, to }, tx);

    // Queued as it was sent, not as it was settled here: the online database decides.
    private static void Queue(SqliteConnection db, SqliteTransaction tx, SiteRecord record, bool office, long? made) => db.Execute("""
        INSERT INTO online_waiting(id, project, kind, changed, author, deleted, locked, seen, made, office, payload)
        SELECT @Id, @Project, @Kind, @Changed, @By, @Deleted, @Locked, @Revision, @made, @office, @Payload
        WHERE EXISTS (SELECT 1 FROM online_project WHERE id=@Project)
        """, new { record.Id, record.Project, record.Kind, record.Changed, record.By, record.Deleted, record.Locked, record.Revision, record.Payload,
            made, office }, tx);

    private static void QueueAll(SqliteConnection db, SqliteTransaction tx, string project)
    {
        foreach (var row in db.Query<Row>($"SELECT {Columns} FROM record WHERE project=@project ORDER BY revision", new { project }, tx).ToArray())
        {
            var record = row.Record();
            Queue(db, tx, record with { Locked = false }, office: false, record.Revision);
            // The site cannot lock a bill, so the office's lock follows by itself.
            if (record.Locked) Queue(db, tx, record, office: true, record.Revision);
        }
    }
}
