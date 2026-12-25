using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

/// <summary>One thing done through the office server.</summary>
public sealed record OfficeEvent(DateTime When, string User, string Action, string Project, string From);

/// <summary>
/// The lasting record of who signed in, took out, read, sent back, released or added a project. It is kept in the company
/// folder and its backup. Entries are only added; it is a record for the office, not protection against someone who can
/// change the files.
/// </summary>
public sealed class OfficeLog(string companyFolder)
{
    public const string FileName = "office-log.sqlite";
    private const int Version = 1;
    private readonly string path = Path.Combine(companyFolder, FileName);

    public void Add(string user, string action, string project, string from)
    {
        using var db = Open(SqliteOpenMode.ReadWriteCreate);
        db.Execute("INSERT INTO event(at, user, action, project, source) VALUES(@At, @User, @Action, @Project, @From)",
            new { At = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture), User = user, Action = action, Project = project, From = from });
    }

    /// <summary>The latest entries, newest first, in local time.</summary>
    public IReadOnlyList<OfficeEvent> Latest(int count)
    {
        if (!File.Exists(path)) return [];
        using var db = Open(SqliteOpenMode.ReadWrite);
        return db.Query<(string At, string User, string Action, string Project, string From)>(
                "SELECT at, user, action, project, source FROM event ORDER BY id DESC LIMIT @count", new { count })
            .Select(row => new OfficeEvent(DateTime.Parse(row.At, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToLocalTime(),
                row.User, row.Action, row.Project, row.From)).ToArray();
    }

    private SqliteConnection Open(SqliteOpenMode mode)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = path, Mode = mode, Pooling = false, DefaultTimeout = 5 }.ToString());
        try
        {
            db.Open();
            var version = db.ExecuteScalar<int>("PRAGMA user_version");
            if (version > Version) throw new InvalidDataException($"{FileName} was made by a newer version of ARTO.");
            if (version < Version)
                db.Execute($"""
                    CREATE TABLE IF NOT EXISTS event (id INTEGER PRIMARY KEY, at TEXT NOT NULL, user TEXT NOT NULL,
                        action TEXT NOT NULL, project TEXT NOT NULL, source TEXT NOT NULL) STRICT;
                    PRAGMA user_version = {Version};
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
