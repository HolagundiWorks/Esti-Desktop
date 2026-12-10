using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public enum NumberedEntity { Project, Client, Contractor, Consultant, Supplier, Vendor, Employee, Organisation, Contact }

public sealed class EntityNumbering(string path)
{
    private sealed class Series
    {
        public string Prefix { get; init; } = "";
        public string Separator { get; init; } = "";
        public int Digits { get; init; }
        public bool Annual { get; init; }
    }
    private static readonly string[] Prefixes = ["PRJ", "CLT", "CTR", "CNS", "SUP", "VND", "EMP", "ORG", "CON"];

    public string Reserve(NumberedEntity entity, DateOnly localDate, string scope = "office")
    {
        if (!Enum.IsDefined(entity) || string.IsNullOrWhiteSpace(scope)) throw new ArgumentException("Invalid numbering series or scope.");
        using var database = Open();
        using var transaction = database.BeginTransaction(deferred: false);
        var kind = entity.ToString();
        database.Execute("""
            INSERT OR IGNORE INTO numbering_series(kind,prefix,separator,digits,annual) VALUES (@kind,@prefix,'-',@digits,@annual)
            """, new { kind, prefix = Prefixes[(int)entity], digits = entity == NumberedEntity.Project ? 4 : 5,
                annual = entity == NumberedEntity.Project }, transaction);
        var series = database.QuerySingle<Series>("SELECT prefix, separator, digits, annual FROM numbering_series WHERE kind=@kind",
            new { kind }, transaction);
        if (series.Digits is < 1 or > 9 || string.IsNullOrWhiteSpace(series.Prefix) || string.IsNullOrEmpty(series.Separator))
            throw new InvalidDataException("Invalid local numbering configuration.");
        var year = series.Annual ? localDate.Year : 0;
        var limit = long.Parse(new string('9', series.Digits), CultureInfo.InvariantCulture);
        while (true)
        {
            var next = database.ExecuteScalar<long>("""
                INSERT INTO numbering_counter(scope,kind,year,last) VALUES (@scope,@kind,@year,1)
                ON CONFLICT(scope,kind,year) DO UPDATE SET last=last+1 RETURNING last
                """, new { scope, kind, year }, transaction);
            if (next > limit) throw new InvalidOperationException("The numbering series is exhausted.");
            var suffix = next.ToString($"D{series.Digits}", CultureInfo.InvariantCulture);
            var number = year == 0 ? $"{series.Prefix}{series.Separator}{suffix}" :
                $"{series.Prefix}{series.Separator}{year.ToString("D4", CultureInfo.InvariantCulture)}{series.Separator}{suffix}";
            if (database.Execute("""
                INSERT OR IGNORE INTO numbering_allocation(scope,number,kind,allocated_at) VALUES (@scope,@number,@kind,@time)
                """, new { scope, number, kind, time = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture) }, transaction) == 0)
                continue;
            transaction.Commit();
            return number;
        }
    }

    public void RecordCommitted(NumberedEntity entity, string number, string entityId, string scope = "office")
    {
        using var database = Open();
        database.Execute("""
            INSERT INTO numbering_allocation(scope,number,kind,allocated_at,entity_id)
            VALUES (@scope,@number,@kind,@time,@entityId)
            ON CONFLICT(scope,number) DO UPDATE SET entity_id=excluded.entity_id
            WHERE numbering_allocation.kind=excluded.kind AND numbering_allocation.entity_id IS NULL
            """, new { scope, number, kind = entity.ToString(), entityId, time = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture) });
    }

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        try
        {
            connection.Open();
            connection.Execute("""
                CREATE TABLE IF NOT EXISTS numbering_series (
                    kind TEXT PRIMARY KEY, prefix TEXT NOT NULL, separator TEXT NOT NULL, digits INTEGER NOT NULL, annual INTEGER NOT NULL);
                CREATE TABLE IF NOT EXISTS numbering_counter (
                    scope TEXT NOT NULL, kind TEXT NOT NULL, year INTEGER NOT NULL, last INTEGER NOT NULL, PRIMARY KEY(scope,kind,year));
                CREATE TABLE IF NOT EXISTS numbering_allocation (
                    scope TEXT NOT NULL, number TEXT NOT NULL COLLATE NOCASE, kind TEXT NOT NULL,
                    allocated_at TEXT NOT NULL, entity_id TEXT, PRIMARY KEY(scope,number));
                """);
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }
}
