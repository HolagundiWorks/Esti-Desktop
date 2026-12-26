using Dapper;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class ProjectSyncTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-sync-").FullName;
    private readonly SqliteProjectWorkbook workbook = new();

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, true);
    }

    // The database as ARTO CAD makes it (ADR 0053).
    private string Database(params (string Section, string Key, string Payload)[] rows)
    {
        var file = Path.Combine(directory, "House.artodb");
        using var db = new SqliteConnection($"Data Source={file};Pooling=False");
        db.Open();
        db.Execute($"""
            PRAGMA journal_mode = WAL;
            PRAGMA application_id = {DrawingDatabase.ApplicationId};
            PRAGMA user_version = 1;
            CREATE TABLE item (section TEXT NOT NULL, key TEXT NOT NULL, payload TEXT NOT NULL CHECK(json_valid(payload)),
                PRIMARY KEY (section, key)) STRICT;
            CREATE TABLE revision (value INTEGER NOT NULL) STRICT;
            INSERT INTO revision VALUES (0);
            CREATE TRIGGER item_added AFTER INSERT ON item BEGIN UPDATE revision SET value = value + 1; END;
            CREATE TRIGGER item_changed AFTER UPDATE ON item BEGIN UPDATE revision SET value = value + 1; END;
            CREATE TRIGGER item_removed AFTER DELETE ON item BEGIN UPDATE revision SET value = value + 1; END;
            """);
        foreach (var row in rows) db.Execute("INSERT INTO item VALUES (@Section,@Key,@Payload)", new { row.Section, row.Key, row.Payload });
        return file;
    }

    private static void Put(string file, string id, string? payload)
    {
        using var db = DrawingDatabase.Connect(file);
        using var transaction = db.BeginTransaction();
        DrawingDatabase.Put(db, transaction, id, payload);
        transaction.Commit();
    }

    private static Dictionary<string, string> Rows(string file)
    {
        using var db = DrawingDatabase.Connect(file);
        using var transaction = db.BeginTransaction();
        return DrawingDatabase.Read(db, transaction);
    }

    private static string Sheet(string quantity) => $$"""
        { "drawingId": "8e8b7d1e-3c1a-4a0f-9a4e-2f3f0d1c2b3a", "drawing": "House.dxf", "rows": [
          { "mark": "Flooring", "unit": "m2", "quantity": {{quantity}}, "source": "House.dxf · 2 objects",
            "geometry": "{{new string('a', 64)}}", "inputs": "Area", "basis": "Drawing units mm" } ] }
        """;

    private (string Path, Project Project) Linked(string file)
    {
        var path = System.IO.Path.Combine(directory, "House.esti");
        var project = workbook.Create(path, new("P-1", "House", "Hospet", ""));
        project = workbook.Save(path, project with { Details = project.Details with { Profile = project.Details.Profile with { Sync = new(file) } } });
        return (path, project);
    }

    [Fact]
    public void Each_side_takes_what_the_other_changed_and_quantities_reach_one_estimate()
    {
        var file = Database(
            ("project", "project.name", "\"Other name\""), ("project", "client.name", "\"A client\""),
            ("level", "Ground", """{ "name": "Ground", "elevation": 0 }"""), ("level", "First", """{ "name": "First", "elevation": 3.15 }"""),
            ("height", "lintel", "2100"),
            ("type", "door/D1", """{ "code": "D1", "kind": "Swing", "width": 900, "height": 2100, "sill": 0 }"""),
            ("takeoff", "8e8b7d1e-3c1a-4a0f-9a4e-2f3f0d1c2b3a", Sheet("12.5")));
        var (path, project) = Linked(file);

        var first = workbook.SyncProject(path, project);
        Assert.Equal("House", first.Project.Details.Name);
        Assert.Equal("A client", first.Project.Details.Client);
        var profile = workbook.Open(path).Details.Profile;
        Assert.Equal(["Ground", "First"], profile.BuildingSetup!.Buildings[0].Levels.Select(level => level.Name));
        Assert.Equal(2.1m, profile.BuildingSetup.DefaultLintelHeight);
        Assert.Equal(900m, profile.Sync!.Standards!.Types["door"][0].Width);
        var estimate = Assert.Single(workbook.OpenReadOnly(path).Estimates);
        Assert.Equal("\"House\"", Rows(file)["project/project.name"]);

        var again = workbook.SyncProject(path, first.Project);
        Assert.Empty(again.Changes);
        Assert.Equal(0, again.RowsWritten);
        Assert.Equal(first.Project.Version, again.Project.Version);

        // ARTO CAD changes a type, adds a specification and draws more.
        var before = DrawingDatabase.Revision(file);
        Put(file, "type/door/D1", """{ "code": "D1", "kind": "Swing", "width": 1000, "height": 2100, "sill": 0 }""");
        Put(file, "spec/FL1", """{ "code": "FL1", "description": "Vitrified tile" }""");
        Put(file, "takeoff/8e8b7d1e-3c1a-4a0f-9a4e-2f3f0d1c2b3a", Sheet("14"));
        Assert.True(DrawingDatabase.Revision(file) > before);
        var changed = workbook.SyncProject(path, again.Project);
        Assert.Equal(1000m, changed.Project.Details.Profile.Sync!.Standards!.Types["door"][0].Width);
        Assert.Equal("FL1", changed.Project.Details.Profile.Sync!.Standards!.Specifications.Single().Code);
        Assert.Contains(changed.Changes, line => line.Contains("1 changed", StringComparison.Ordinal));
        Assert.Equal(estimate.Id, Assert.Single(workbook.OpenReadOnly(path).Estimates).Id);

        // ARTO renames the client; a specification is deleted in ARTO CAD.
        var renamed = workbook.Save(path, changed.Project with { Details = changed.Project.Details with { Client = "New client" } });
        Put(file, "spec/FL1", null);
        var last = workbook.SyncProject(path, renamed);
        Assert.Equal("\"New client\"", Rows(file)["project/client.name"]);
        Assert.Empty(last.Project.Details.Profile.Sync!.Standards!.Specifications);
    }

    [Fact]
    public void A_database_that_cannot_be_read_changes_nothing()
    {
        var file = Database(("wall", "W", """{ "code": "W", "core": -1 }"""));
        var (path, project) = Linked(file);
        Assert.Throws<InvalidDataException>(() => workbook.SyncProject(path, project));
        Assert.Equal(project.Version, workbook.Open(path).Version);
        Assert.Single(Rows(file));
    }

    [Fact]
    public void Metric_and_imperial_do_not_mix()
    {
        var file = Database(("project", "project.system", "\"imperial\""));
        var (path, project) = Linked(file);
        var taken = workbook.SyncProject(path, project).Project;
        Assert.Equal(ProjectProfile.Imperial, taken.Details.Profile.UnitSystem);
        Assert.Throws<InvalidOperationException>(() => workbook.Save(path, taken with
        { Details = taken.Details with { Profile = taken.Details.Profile with { UnitSystem = ProjectProfile.Metric } } }));
        Put(file, "project/project.system", "\"metric\"");
        Assert.Throws<InvalidDataException>(() => workbook.SyncProject(path, taken));
    }

    [Fact]
    public void Only_ARTO_CAD_makes_the_database()
    {
        var (path, project) = Linked(Path.Combine(directory, "none.artodb"));
        Assert.Throws<InvalidDataException>(() => workbook.SyncProject(path, project));
        Assert.False(File.Exists(Path.Combine(directory, "none.artodb")));
    }
}
