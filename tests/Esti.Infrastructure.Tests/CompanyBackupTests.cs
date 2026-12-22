using System.IO.Compression;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class CompanyBackupTests
{
    [Fact]
    public void TheBackupHoldsRecordsAndProjectsButNotPreferences()
    {
        var root = Directory.CreateTempSubdirectory("esti-company-").FullName;
        try
        {
            var folder = Path.Combine(root, "company");
            var company = new CompanyWorkspace(folder, Path.Combine(folder, "Projects"));
            Directory.CreateDirectory(company.ProjectsFolder);
            company.Create();
            new OfficeDirectory(Path.Combine(folder, "office.json")).Save(OfficeProfile.Empty);
            new SqliteProjectWorkbook().Create(Path.Combine(company.ProjectsFolder, "one.esti"), new("P", "Synthetic", "", ""));
            File.WriteAllText(Path.Combine(folder, "preferences.sqlite"), "x");
            var zip = Path.Combine(root, "backup.zip");

            Assert.Equal(1, CompanyBackup.Create(company, zip));

            using var archive = ZipFile.OpenRead(zip);
            var names = archive.Entries.Select(entry => entry.FullName.Replace('\\', '/')).ToArray();
            Assert.Contains("company/office.json", names);
            Assert.Contains("projects/one.esti", names);
            Assert.DoesNotContain("company/preferences.sqlite", names);
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
