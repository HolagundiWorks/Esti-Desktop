using Dapper;
using Esti.Application;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed class SqliteProjectHistory(string databasePath) : IProjectHistory
{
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
                CREATE TABLE IF NOT EXISTS recent (
                    sequence INTEGER PRIMARY KEY AUTOINCREMENT,
                    path TEXT NOT NULL COLLATE NOCASE UNIQUE, projectId TEXT NOT NULL, name TEXT NOT NULL);
                """);
            return connection;
        }
        catch { connection.Dispose(); throw; }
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
