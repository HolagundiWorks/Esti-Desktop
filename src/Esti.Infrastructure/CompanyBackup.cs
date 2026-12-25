using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

/// <summary>One zip of a company: its records, databases, logos, rate lists and projects.</summary>
public static class CompanyBackup
{
    public static int Create(CompanyWorkspace company, string zipPath)
    {
        var scratch = Directory.CreateTempSubdirectory("esti-backup-").FullName;
        try
        {
            var files = Path.Combine(scratch, "files");
            foreach (var file in Directory.EnumerateFiles(company.Folder))
                // Preferences belong to the PC, not the company.
                if (Path.GetExtension(file) is ".json" or ".sqlite" && Path.GetFileName(file) is not ("preferences.sqlite" or BackupSchedule.FileName))
                    Copy(file, Path.Combine(files, "company", Path.GetFileName(file)));
            foreach (var name in new[] { "logos", "RateCards" })
            {
                var folder = Path.Combine(company.Folder, name);
                if (!Directory.Exists(folder)) continue;
                foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                    Copy(file, Path.Combine(files, "company", Path.GetRelativePath(company.Folder, file)));
            }
            var projects = 0;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var project in company.Projects().Where(File.Exists))
            {
                var name = Path.GetFileName(project);
                if (!names.Add(name)) name = $"{++projects}-{name}";
                else projects++;
                Copy(project, Path.Combine(files, "projects", name));
            }
            var zip = Path.Combine(scratch, "company.zip");
            ZipFile.CreateFromDirectory(files, zip);
            File.Move(zip, zipPath, overwrite: true);
            return projects;
        }
        finally { Directory.Delete(scratch, recursive: true); }
    }

    /// <summary>
    /// Unpacks a backup as a company in a new or empty folder, so nothing already there is replaced. Its projects go into
    /// the folder's Projects folder. Returns the number of projects.
    /// </summary>
    public static int Restore(string zipPath, string folder)
    {
        folder = Path.GetFullPath(folder);
        if (File.Exists(folder) || Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
            throw new InvalidOperationException("Choose an empty folder to restore the company into.");
        var scratch = Directory.CreateTempSubdirectory("esti-restore-").FullName;
        try
        {
            try { ZipFile.ExtractToDirectory(zipPath, scratch); }
            catch (InvalidDataException error) { throw new InvalidDataException("That file is not a complete company backup.", error); }
            var records = Path.Combine(scratch, "company");
            var projects = Path.Combine(scratch, "projects");
            if (!CompanyWorkspace.IsCompany(records)) throw new InvalidDataException("That zip is not a company backup made in ARTO Admin.");
            var files = Directory.Exists(projects) ? Directory.GetFiles(projects) : [];
            // The list named files where the backup was made; the restored projects are found in the Projects folder.
            File.Delete(Path.Combine(records, CompanyWorkspace.ListFile));
            foreach (var file in Directory.EnumerateFiles(records, "*", SearchOption.AllDirectories))
                Place(file, Path.Combine(folder, Path.GetRelativePath(records, file)));
            foreach (var file in files) Place(file, Path.Combine(folder, "Projects", Path.GetFileName(file)));
            new CompanyWorkspace(folder, Path.Combine(folder, "Projects")).Create();
            return files.Length;
        }
        finally { Directory.Delete(scratch, recursive: true); }

        static void Place(string source, string target)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target);
        }
    }

    /// <summary>The bytes of a project or database that may be open, copied whole.</summary>
    public static byte[] ReadWhole(string path)
    {
        var scratch = Directory.CreateTempSubdirectory("esti-copy-").FullName;
        try
        {
            var copy = Path.Combine(scratch, "copy" + Path.GetExtension(path));
            Copy(path, copy);
            return File.ReadAllBytes(copy);
        }
        finally { Directory.Delete(scratch, recursive: true); }
    }

    internal static void Copy(string source, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (Path.GetExtension(source) is not (".sqlite" or ".esti"))
        {
            File.Copy(source, target);
            return;
        }
        // A database may be open in ESTI, so it is copied through SQLite to get a consistent file.
        using var from = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = source, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        using var to = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Pooling = false }.ToString());
        from.Open();
        to.Open();
        from.BackupDatabase(to);
    }
}
