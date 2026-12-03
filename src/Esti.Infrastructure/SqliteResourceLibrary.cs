using Dapper;
using Esti.Application;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed class SqliteResourceLibrary(string path, string? defaultFolder = null) : IResourceLibrary
{
    internal const string DefinitionColumns = """
        id TEXT NOT NULL, version INTEGER NOT NULL CHECK(version > 0),
        name TEXT NOT NULL, unit TEXT NOT NULL, catalogue TEXT NOT NULL, edition TEXT NOT NULL,
        source TEXT NOT NULL, rights TEXT NOT NULL, createdUtc TEXT NOT NULL, PRIMARY KEY(id,version)
        """;
    internal const string Values = "(@Id,@Version,@Name,@Unit,@Catalogue,@Edition,@Source,@Rights,@CreatedUtc,@Code,@Currency,@Rate,@OriginalRate,@OriginalUnit)";

    internal static void AddSorColumns(SqliteConnection db, SqliteTransaction tx, string table)
    {
        foreach (var column in new[] { "code", "currency", "rate", "originalRate", "originalUnit" })
            db.Execute($"ALTER TABLE {table} ADD COLUMN {column} TEXT NOT NULL DEFAULT ''", transaction: tx);
    }

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        try
        {
            db.Open();
            using var tx = db.BeginTransaction();
            var applicationId = db.ExecuteScalar<int>("PRAGMA application_id", transaction: tx);
            var version = db.ExecuteScalar<int>("PRAGMA user_version", transaction: tx);
            const int libraryId = 0x45535452;
            if (applicationId == 0 && version == 0 &&
                db.ExecuteScalar<int>("SELECT count(*) FROM sqlite_schema", transaction: tx) == 0)
            {
                db.Execute($"CREATE TABLE definition ({DefinitionColumns}) STRICT; PRAGMA application_id={libraryId}; PRAGMA user_version=1;", transaction: tx);
            }
            else if (applicationId != libraryId || version is < 1 or > 2)
                throw new InvalidDataException("The local resource library format is unsupported.");
            if (version < 2)
            {
                if (version == 1)
                {
                    var backupPath = $"{path}.v1.{Guid.NewGuid():N}.bak";
                    using var reader = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
                    using var backup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backupPath, Pooling = false }.ToString());
                    reader.Open();
                    backup.Open();
                    reader.BackupDatabase(backup);
                }
                AddSorColumns(db, tx, "definition");
                db.Execute("""
                    CREATE INDEX ix_definition_code ON definition(code COLLATE NOCASE);
                    CREATE UNIQUE INDEX ux_sor_code ON definition(catalogue COLLATE NOCASE,edition COLLATE NOCASE,code COLLATE NOCASE) WHERE code <> '';
                    PRAGMA user_version=2;
                    """, transaction: tx);
            }
            if (defaultFolder is not null && Directory.Exists(defaultFolder))
            {
                db.Execute("CREATE TABLE IF NOT EXISTS seed_edition (edition TEXT PRIMARY KEY) STRICT", transaction: tx);
                if (db.Execute("INSERT OR IGNORE INTO seed_edition VALUES (@edition)",
                        new { edition = DefaultResources.Edition }, tx) == 1)
                    db.Execute($"INSERT INTO definition VALUES {Values}", DefaultResources.Read(defaultFolder), tx);
            }
            tx.Commit();
            return db;
        }
        catch { db.Dispose(); throw; }
    }

    public IReadOnlyList<WorkDefinition> List(string codePrefix = "", string catalogue = "")
    {
        using var db = Open();
        var prefix = codePrefix.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_") + "%";
        return db.Query<WorkDefinition>("""
            SELECT * FROM definition WHERE code LIKE @prefix ESCAPE '!'
                AND (@catalogue = '' OR catalogue = @catalogue AND edition = '00-Default')
            ORDER BY name COLLATE NOCASE,id,version DESC
            """, new { prefix, catalogue }).AsList();
    }

    public IReadOnlyList<string> CatalogueCodes(string catalogue, string edition)
    {
        using var db = Open();
        return db.Query<string>("SELECT code FROM definition WHERE code<>'' AND catalogue=@catalogue COLLATE NOCASE AND edition=@edition COLLATE NOCASE",
            new { catalogue, edition }).AsList();
    }

    public void Import(SorPreview preview, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!preview.CanImport) throw new InvalidDataException("Resolve all preview errors before importing.");
        using var db = Open();
        using var tx = db.BeginTransaction();
        var c = preview.Catalogue;
        var created = DateTimeOffset.UtcNow.ToString("O");
        foreach (var row in preview.Rows)
        {
            token.ThrowIfCancellationRequested();
            var item = new WorkDefinition(Guid.NewGuid().ToString("D"), 1, row.Description, row.Unit, c.Name, c.Edition, c.Source, c.Rights, created)
            { Code = row.Code, Currency = c.Currency, Rate = row.Rate, OriginalUnit = row.OriginalUnit, OriginalRate = row.OriginalRate };
            try { db.Execute($"INSERT INTO definition VALUES {Values}", item, tx); }
            catch (SqliteException e) when (e.SqliteExtendedErrorCode == 2067)
            { throw new InvalidDataException($"Line {row.Line}: code {row.Code} already exists in this edition. Refresh the preview.", e); }
        }
        token.ThrowIfCancellationRequested();
        tx.Commit();
    }

    public WorkDefinition Publish(WorkDefinition draft)
    {
        if (new[] { draft.Name, draft.Unit, draft.Catalogue, draft.Source, draft.Rights }.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Enter the name, unit, catalogue, source and rights before publishing.");
        using var db = Open();
        using var tx = db.BeginTransaction();
        var creating = draft.Id.Length == 0;
        if (!creating && db.ExecuteScalar<long>("SELECT count(*) FROM definition WHERE id=@Id AND code<>''", draft, tx) != 0)
            throw new InvalidOperationException("Import a new catalogue edition to revise an SOR item.");
        var latest = db.ExecuteScalar<long>("SELECT coalesce(max(version),0) FROM definition WHERE id=@Id", draft, tx);
        if (latest != draft.Version || (!creating && latest == 0))
            throw new InvalidOperationException("Select the latest version before publishing a revision.");
        var next = draft with
        {
            Id = creating ? Guid.NewGuid().ToString("D") : draft.Id, Version = latest + 1,
            Name = draft.Name.Trim(), Unit = draft.Unit.Trim(), Catalogue = draft.Catalogue.Trim(),
            Edition = draft.Edition.Trim(), Source = draft.Source.Trim(), Rights = draft.Rights.Trim(),
            CreatedUtc = DateTimeOffset.UtcNow.ToString("O")
        };
        db.Execute($"INSERT INTO definition VALUES {Values}", next, tx);
        tx.Commit();
        return next;
    }
}
