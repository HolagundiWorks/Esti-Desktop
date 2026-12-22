using Dapper;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

/// <summary>
/// The company's local database, company.db in its folder: who may sign in.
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
