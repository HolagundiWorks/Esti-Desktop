using Esti.Domain;
using Esti.Infrastructure.Reports;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class DrawingRegisterTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("artoregister");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        folder.Delete(true);
    }

    // The database as ARTO Draft makes it, with rows as ARTO Sheets writes them.
    private string Database(params (string Section, string Key, string Payload)[] rows)
    {
        var path = Path.Combine(folder.FullName, "house.artodb");
        using var db = new SqliteConnection($"Data Source={path};Pooling=False");
        db.Open();
        using var make = db.CreateCommand();
        make.CommandText = $"""
            PRAGMA application_id = {DrawingDatabase.ApplicationId}; PRAGMA user_version = {DrawingDatabase.Version};
            CREATE TABLE item (section TEXT NOT NULL, key TEXT NOT NULL, payload TEXT NOT NULL, PRIMARY KEY (section, key));
            CREATE TABLE revision (value INTEGER NOT NULL); INSERT INTO revision VALUES (0);
            """;
        make.ExecuteNonQuery();
        foreach (var (section, key, payload) in rows)
        {
            using var add = db.CreateCommand();
            add.CommandText = "INSERT INTO item VALUES ($s,$k,$p)";
            add.Parameters.AddWithValue("$s", section);
            add.Parameters.AddWithValue("$k", key);
            add.Parameters.AddWithValue("$p", payload);
            add.ExecuteNonQuery();
        }
        return path;
    }

    private static Transmittal Note(params TransmittalDocument[] documents) =>
        new("t1", 1, "2026-12-27", "Sent", "Client", "", "Email", "For construction", "Drawings", "", documents);

    [Fact]
    public void A_transmittal_takes_the_issued_drawings_with_it_and_the_tree_shows_what_was_sent()
    {
        var issue = Path.Combine(folder.FullName, "Issues", "R01");
        Directory.CreateDirectory(issue);
        File.WriteAllText(Path.Combine(issue, "A-101 Plan R01.pdf"), "pdf");
        var database = Database(
            ("sheet", "A-101", """{"number":"A-101","title":"Plan","group":"Architectural","revisions":[{"code":"R00","date":"01 Dec 2026"},{"code":"R01","date":"27 Dec 2026"}]}"""),
            ("sheet", "A-102", """{"number":"A-102","title":"Roof","group":"Architectural","revisions":[{"code":"R01","date":"27 Dec 2026"}]}"""),
            ("issue", "1", """{"revision":"R01","date":"27 Dec 2026","sheets":["A-101"],"folder":"Issues/R01","files":["A-101 Plan R01.pdf"]}"""));
        var note = Note(new("A-101", "Plan", "R01", 1), new("A-102", "Roof", "R01", 1), new("", "Cover letter", "", 1));
        var register = DrawingRegister.Read(database, [note]);
        Assert.Equal(["R01", "R01"], register.Sheets.Select(s => s.Revision));
        Assert.Equal("TR-0001", register.Sheets[0].SentIn);
        Assert.Null(register.Pdf("A-101", "R00"));

        var cover = ProjectReports.Transmittal(new ProjectDetails("Demo", "Client", "", ""), note);
        var first = register.Send(note, cover);
        var second = register.Send(note, cover);
        Assert.Equal(1, first.Drawings);
        Assert.Equal(["A-102 R01"], first.Missing);
        Assert.True(File.Exists(first.Cover));
        Assert.True(File.Exists(Path.Combine(first.Folder, "A-101 Plan R01.pdf")));
        Assert.NotEqual(first.Folder, second.Folder);
        Assert.Equal(2, Directory.GetDirectories(Path.Combine(folder.FullName, "Transmittals")).Length);
    }

    [Fact]
    public void Syncing_again_leaves_the_drawing_tree_alone()
    {
        var details = new ProjectDetails("Demo", "Client", "", "");
        details = details with { Profile = details.Profile with { Sync = new ProjectSync(Path.Combine(folder.FullName, "house.artodb")) } };
        var rows = new Dictionary<string, string> { ["sheet/A-101"] = """{"number":"A-101"}""", ["issue/1"] = """{"revision":"R00"}""" };

        var first = DrawingSync.Merge(details, rows);
        var again = DrawingSync.Merge(first.Details with
        { Profile = first.Details.Profile with { Sync = first.Details.Profile.Sync! with { Base = first.Base } } }, rows);
        // A base that already took them in, as an earlier build would have left it.
        var earlier = DrawingSync.Merge(details with
        { Profile = details.Profile with { Sync = new ProjectSync(Path.Combine(folder.FullName, "house.artodb")) { Base = rows } } }, rows);

        foreach (var writes in new[] { first.Writes, again.Writes, earlier.Writes })
            Assert.DoesNotContain(writes.Keys, key => key.StartsWith("sheet/", StringComparison.Ordinal) || key.StartsWith("issue/", StringComparison.Ordinal));
    }

    [Fact]
    public void A_row_cannot_point_outside_the_project_folder()
    {
        var database = Database(("issue", "1", """{"revision":"R01","date":"","sheets":["A-1","A-2"],"folder":"..","files":["x.pdf","..\\y.pdf"]}"""));
        File.WriteAllText(Path.Combine(folder.Parent!.FullName, "x.pdf"), "pdf");
        try
        {
            var register = DrawingRegister.Read(database);
            Assert.Null(register.Pdf("A-1", "R01"));
            Assert.Null(register.Pdf("A-2", "R01"));
        }
        finally { File.Delete(Path.Combine(folder.Parent!.FullName, "x.pdf")); }
    }
}
