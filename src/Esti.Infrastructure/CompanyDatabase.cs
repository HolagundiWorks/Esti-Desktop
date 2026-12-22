using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

/// <summary>A project held by one user on one PC, who alone may change it until it is checked in.</summary>
public sealed record ProjectCheckout(string ProjectId, string User, string Computer, string TakenUtc)
{
    public ProjectCheckout() : this("", "", "", "") { }
}

public sealed record CompanyActivity(string At, string User, string Action, string Detail)
{
    public CompanyActivity() : this("", "", "", "") { }
}

/// <summary>
/// The company's local database, company.db in its folder: who may sign in, which projects are checked out and what was done.
/// Only the PC that holds the folder writes to it; other PCs go through the office server.
/// </summary>
public sealed class CompanyDatabase(string companyFolder)
{
    public const string FileName = "company.db";
    private const int SchemaVersion = 1;
    private readonly string path = Path.Combine(companyFolder, FileName);

    public bool Exists => File.Exists(path);

    public T Read<T>(Func<SqliteConnection, T> query, T absent)
    {
        if (!Exists) return absent;
        try
        {
            using var db = Open(SqliteOpenMode.ReadWrite);
            return query(db);
        }
        // A damaged database must never be taken for an empty one.
        catch (SqliteException error) { throw new InvalidDataException($"{FileName} cannot be read. Restore it from a backup.", error); }
    }

    public void Write(Action<SqliteConnection, SqliteTransaction> change)
    {
        try
        {
            using var db = Open(SqliteOpenMode.ReadWriteCreate);
            using var transaction = db.BeginTransaction();
            change(db, transaction);
            transaction.Commit();
        }
        catch (SqliteException error) { throw new InvalidDataException($"{FileName} cannot be written.", error); }
    }

    public ProjectCheckout? Checkout(string projectId) => Read(db => db.QuerySingleOrDefault<ProjectCheckout>(
        "SELECT project AS ProjectId, user AS User, computer AS Computer, taken AS TakenUtc FROM checkout WHERE project=@projectId",
        new { projectId }), null);

    public IReadOnlyList<ProjectCheckout> Checkouts() => Read<IReadOnlyList<ProjectCheckout>>(db => db.Query<ProjectCheckout>(
        "SELECT project AS ProjectId, user AS User, computer AS Computer, taken AS TakenUtc FROM checkout").ToArray(), []);

    /// <summary>Gives the project to this user, unless someone else holds it.</summary>
    public void Take(string projectId, string user, string computer) => Write((db, transaction) =>
    {
        var holder = db.QuerySingleOrDefault<string>("SELECT user FROM checkout WHERE project=@projectId", new { projectId }, transaction);
        if (holder is not null && !holder.Equals(user, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"{holder} has this project checked out.");
        db.Execute("INSERT OR REPLACE INTO checkout VALUES(@projectId, @user, @computer, @taken)",
            new { projectId, user, computer, taken = Now() }, transaction);
    });

    public void Release(string projectId) => Write((db, transaction) =>
        db.Execute("DELETE FROM checkout WHERE project=@projectId", new { projectId }, transaction));

    public void Log(string user, string action, string detail) => Write((db, transaction) =>
        db.Execute("INSERT INTO activity(at, user, action, detail) VALUES(@at, @user, @action, @detail)",
            new { at = Now(), user, action, detail }, transaction));

    public IReadOnlyList<CompanyActivity> Activity(int latest = 100) => Read<IReadOnlyList<CompanyActivity>>(db => db.Query<CompanyActivity>(
        "SELECT at AS At, user AS User, action AS Action, detail AS Detail FROM activity ORDER BY id DESC LIMIT @latest",
        new { latest }).ToArray(), []);

    private static string Now() => DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private SqliteConnection Open(SqliteOpenMode mode)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = path, Mode = mode, Pooling = false, DefaultTimeout = 5 }.ToString());
        try
        {
            db.Open();
            var version = db.ExecuteScalar<int>("PRAGMA user_version");
            if (version > SchemaVersion) throw new InvalidDataException($"{FileName} was made by a newer version of ESTI.");
            if (version < SchemaVersion)
                db.Execute($"""
                    CREATE TABLE IF NOT EXISTS user (name TEXT PRIMARY KEY COLLATE NOCASE, administrator INTEGER NOT NULL,
                        salt TEXT NOT NULL, hash TEXT NOT NULL, iterations INTEGER NOT NULL) STRICT;
                    CREATE TABLE IF NOT EXISTS checkout (project TEXT PRIMARY KEY, user TEXT NOT NULL, computer TEXT NOT NULL,
                        taken TEXT NOT NULL) STRICT;
                    CREATE TABLE IF NOT EXISTS activity (id INTEGER PRIMARY KEY, at TEXT NOT NULL, user TEXT NOT NULL,
                        action TEXT NOT NULL, detail TEXT NOT NULL) STRICT;
                    PRAGMA user_version = {SchemaVersion};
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
