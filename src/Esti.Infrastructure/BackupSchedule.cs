using System.Globalization;
using System.Text.Json;

namespace Esti.Infrastructure;

/// <summary>
/// A company's daily backup, kept while the company is open: one zip a day in a folder chosen outside the company folder.
/// The setting names a folder on this PC, so backups leave it out.
/// </summary>
public sealed class BackupSchedule(CompanyWorkspace company)
{
    public const string FileName = "backup-schedule.json";
    /// <summary>Daily backups kept; older ones made by the schedule are removed.</summary>
    public const int Kept = 14;
    // The name from before the rename to ARTO, so older daily backups are still found and thinned out.
    private const string Prefix = "ESTI company daily ";

    public sealed record Setting(string Folder, DateTime? Last = null);

    private string SettingPath => Path.Combine(company.Folder, FileName);

    public Setting? Read() => File.Exists(SettingPath) ? JsonData.Read<Setting>(SettingPath, "backup schedule") : null;

    /// <summary>Turns the daily backup on, or off when <paramref name="folder"/> is null.</summary>
    public void Set(string? folder)
    {
        if (folder is null) { File.Delete(SettingPath); return; }
        var relative = Path.GetRelativePath(company.Folder, Path.GetFullPath(folder));
        if (relative == "." || !Path.IsPathRooted(relative) && !relative.StartsWith("..", StringComparison.Ordinal))
            throw new InvalidOperationException("Choose a folder outside the company folder, ideally on another drive.");
        Write(new(Path.GetFullPath(folder), Read()?.Last));
    }

    /// <summary>Makes today's backup if it is on and not made yet, and returns its path.</summary>
    public string? RunIfDue(DateTime now)
    {
        if (Read() is not { } setting || setting.Last?.Date >= now.Date) return null;
        if (!Directory.Exists(setting.Folder))
            throw new DirectoryNotFoundException($"The daily backup folder is not available: {setting.Folder}");
        var file = Path.Combine(setting.Folder, $"{Prefix}{now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.zip");
        CompanyBackup.Create(company, file);
        Write(setting with { Last = now });
        foreach (var old in Directory.EnumerateFiles(setting.Folder, $"{Prefix}*.zip").Where(IsDaily)
            .OrderByDescending(Path.GetFileName, StringComparer.Ordinal).Skip(Kept).ToArray()) File.Delete(old);
        return file;
    }

    private static bool IsDaily(string path) => DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path)[Prefix.Length..],
        "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private void Write(Setting setting) => File.WriteAllText(SettingPath, JsonSerializer.Serialize(setting));
}
