using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class CompanyWorkspaceTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("esti-company").FullName;

    private string File_(params string[] parts)
    {
        var path = Path.Combine([root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");
        return path;
    }

    [Fact]
    public void ACompanyListsItsFolderAndAddedProjectsAndForgetsRemovedOnes()
    {
        var folder = Path.Combine(root, "company");
        var company = new CompanyWorkspace(folder, Path.Combine(folder, "Projects"));
        Assert.False(CompanyWorkspace.IsCompany(folder));
        var outside = File_("elsewhere", "old.esti");
        company.Create([outside]);
        Assert.True(CompanyWorkspace.IsCompany(folder));

        var inside = company.NewProjectPath("PRJ-1", "A/B: works");
        Assert.Equal("PRJ-1 A-B- works.esti", Path.GetFileName(inside));
        File.WriteAllText(inside, "");
        File_("company", "Projects", "returned.estibid");
        Assert.NotEqual(inside, company.NewProjectPath("PRJ-1", "A/B: works"));
        Assert.Equal([outside, inside], company.Projects());

        company.Remove(inside);
        company.Remove(outside);
        Assert.Empty(company.Projects());
        Assert.True(File.Exists(inside));
        company.Add(inside);
        Assert.Equal([inside], company.Projects());

        // Projects inside the folder are still found after the folder is moved.
        var moved = Path.Combine(root, "moved");
        Directory.Move(folder, moved);
        Assert.Equal([Path.Combine(moved, "Projects", Path.GetFileName(inside))],
            new CompanyWorkspace(moved, Path.Combine(moved, "Projects")).Projects());
    }

    [Fact]
    public void ADamagedProjectListIsReportedAndKept()
    {
        var file = File_("company", CompanyWorkspace.ListFile);
        File.WriteAllText(file, "{broken");
        var company = new CompanyWorkspace(Path.GetDirectoryName(file)!, root);
        Assert.Throws<InvalidDataException>(() => company.Projects());
        Assert.Equal("{broken", File.ReadAllText(file));
    }

    [Fact]
    public void AProjectFromAnEarlierVersionIsSummarisedAndLeftAsItIs()
    {
        var path = Path.Combine(root, "old.esti");
        var workbook = new SqliteProjectWorkbook();
        workbook.Create(path, new("P-1", "Synthetic old project", "", ""));
        using (var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False"))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "PRAGMA user_version=9;";
            command.ExecuteNonQuery();
        }
        var before = File.ReadAllBytes(path);
        Assert.Equal("Synthetic old project", ProjectOverview.Read(workbook, path).Name);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
