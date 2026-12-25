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

            var restored = Path.Combine(root, "restored");
            Assert.Equal(1, CompanyBackup.Restore(zip, restored));
            var project = Assert.Single(new CompanyWorkspace(restored, Path.Combine(restored, "Projects")).Projects());
            Assert.StartsWith(restored, project, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("Synthetic", new SqliteProjectWorkbook().Open(project).Details.Name);
            Assert.Throws<InvalidOperationException>(() => CompanyBackup.Restore(zip, restored));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void AZipThatIsNotABackupLeavesTheFolderEmpty()
    {
        var root = Directory.CreateTempSubdirectory("esti-company-").FullName;
        try
        {
            var zip = Path.Combine(root, "other.zip");
            using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create)) archive.CreateEntry("notes.txt");
            var target = Path.Combine(root, "target");

            Assert.Throws<InvalidDataException>(() => CompanyBackup.Restore(zip, target));
            Assert.False(Directory.Exists(target));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void TheDailyBackupRunsOnceADayAndKeepsOnlyItsOwnLatest()
    {
        var root = Directory.CreateTempSubdirectory("esti-company-").FullName;
        try
        {
            var folder = Path.Combine(root, "company");
            var company = new CompanyWorkspace(folder, Path.Combine(folder, "Projects"));
            company.Create();
            var target = Directory.CreateDirectory(Path.Combine(root, "drive")).FullName;
            var other = Path.Combine(target, "ESTI company daily notes.zip");
            File.WriteAllText(other, "mine");
            var schedule = new BackupSchedule(company);
            var day = new DateTime(2026, 1, 1, 9, 0, 0);

            Assert.Null(schedule.RunIfDue(day));
            Assert.Throws<InvalidOperationException>(() => schedule.Set(Path.Combine(folder, "backups")));
            schedule.Set(target);
            Assert.NotNull(schedule.RunIfDue(day));
            Assert.Null(schedule.RunIfDue(day.AddHours(5)));
            for (var next = 1; next <= BackupSchedule.Kept; next++) Assert.NotNull(schedule.RunIfDue(day.AddDays(next)));

            Assert.Equal(BackupSchedule.Kept + 1, Directory.GetFiles(target).Length);
            Assert.True(File.Exists(other));
            Assert.False(File.Exists(Path.Combine(target, "ESTI company daily 2026-01-01.zip")));
            schedule.Set(null);
            Assert.Null(schedule.RunIfDue(day.AddDays(40)));
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
