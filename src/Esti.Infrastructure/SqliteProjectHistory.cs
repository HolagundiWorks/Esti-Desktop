using Dapper;
using Esti.Application;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed class SqliteProjectHistory(string databasePath) : IProjectHistory
{
    public enum Appearance { System, Light, Dark, White, Gray90 }
    public enum Density { Compact, Standard, Comfortable }

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath, Pooling = false
        }.ToString());
        try
        {
            connection.Open();
            connection.Execute("""
                CREATE TABLE IF NOT EXISTS preferences (id INTEGER PRIMARY KEY CHECK(id=1), remember INTEGER NOT NULL);
                INSERT OR IGNORE INTO preferences VALUES (1,1);
                CREATE TABLE IF NOT EXISTS appearance (
                    id INTEGER PRIMARY KEY CHECK(id=1),
                    theme TEXT NOT NULL CHECK(theme IN ('System','Light','Dark')));
                CREATE TABLE IF NOT EXISTS desktop_preferences (
                    key TEXT PRIMARY KEY, value TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS recent (
                    sequence INTEGER PRIMARY KEY AUTOINCREMENT,
                    path TEXT NOT NULL COLLATE NOCASE UNIQUE, projectId TEXT NOT NULL, name TEXT NOT NULL);
                """);
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public Appearance ReadAppearance()
    {
        using var connection = Open();
        return connection.ExecuteScalar<string>("SELECT value FROM desktop_preferences WHERE key='theme'") switch
        {
            "White" => Appearance.White,
            "Gray90" => Appearance.Gray90,
            _ => connection.ExecuteScalar<string>("SELECT theme FROM appearance WHERE id=1") switch
            {
                "Light" => Appearance.Light,
                "Dark" => Appearance.Dark,
                _ => Appearance.System
            }
        };
    }

    public void SetAppearance(Appearance theme)
    {
        if (!Enum.IsDefined(theme)) throw new ArgumentOutOfRangeException(nameof(theme));
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var fallback = theme switch { Appearance.White => Appearance.Light, Appearance.Gray90 => Appearance.Dark, _ => theme };
        connection.Execute("""
            INSERT INTO appearance(id,theme) VALUES (1,@theme)
            ON CONFLICT(id) DO UPDATE SET theme=excluded.theme
            """, new { theme = fallback.ToString() }, transaction);
        connection.Execute("""
            INSERT INTO desktop_preferences(key,value) VALUES ('theme',@value)
            ON CONFLICT(key) DO UPDATE SET value=excluded.value
            """, new { value = theme.ToString() }, transaction);
        transaction.Commit();
    }

    public Density ReadDensity()
    {
        using var connection = Open();
        return connection.ExecuteScalar<string>("SELECT value FROM desktop_preferences WHERE key='density'") switch
        {
            "Compact" => Density.Compact,
            "Comfortable" => Density.Comfortable,
            "Standard" => Density.Standard,
            _ => Density.Compact
        };
    }

    public void SetDensity(Density density)
    {
        if (!Enum.IsDefined(density)) throw new ArgumentOutOfRangeException(nameof(density));
        using var connection = Open();
        connection.Execute("""
            INSERT INTO desktop_preferences(key,value) VALUES ('density',@value)
            ON CONFLICT(key) DO UPDATE SET value=excluded.value
            """, new { value = density.ToString() });
    }

    public bool RememberProjects
    {
        get
        {
            using var connection = Open();
            return connection.ExecuteScalar<bool>("SELECT remember FROM preferences WHERE id=1");
        }
    }

    public IReadOnlyList<RecentProject> ReadRecent()
    {
        using var connection = Open();
        return connection.Query<RecentProject>("SELECT path, projectId, name FROM recent ORDER BY sequence DESC").AsList();
    }

    public void Record(RecentProject project, string? previousPath = null)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (connection.ExecuteScalar<bool>("SELECT remember FROM preferences WHERE id=1", transaction: transaction))
        {
            connection.Execute("DELETE FROM recent WHERE path=@previousPath AND projectId=@ProjectId",
                new { previousPath, project.ProjectId }, transaction);
            connection.Execute("INSERT OR REPLACE INTO recent(path,projectId,name) VALUES (@Path,@ProjectId,@Name)",
                project with { Path = Path.GetFullPath(project.Path) }, transaction);
        }
        transaction.Commit();
    }

    public void SetRememberProjects(bool enabled)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute("UPDATE preferences SET remember=@enabled WHERE id=1", new { enabled }, transaction);
        if (!enabled)
            connection.Execute("DELETE FROM recent", transaction: transaction);
        transaction.Commit();
    }

    public void Archive(string path)
    {
        using var connection = Open();
        connection.Execute("DELETE FROM recent WHERE path=@path", new { path });
    }
}
