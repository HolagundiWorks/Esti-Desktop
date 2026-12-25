using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace Esti.WinUI;

/// <summary>
/// Esti Admin is the edition of the same application that manages a company: its profile, users and data. It works on the
/// same company folders as ESTI, which no longer changes those.
/// </summary>
public sealed partial class ProjectWindow
{
    internal static bool IsAdmin { get; } = Environment.GetCommandLineArgs().Skip(1).Contains("--admin")
        || File.Exists(Path.Combine(AppContext.BaseDirectory, "admin.mode"));

    private sealed record CompanyFile(string Name, string Path, long Size, DateTime Changed);

    private DispatcherTimer? backupWatch;
    private bool backingUp;

    private void ShowAdminHome()
    {
        var page = Show("home", "Database");
        var records = WorkspaceSection("Company");
        records.Children.Add(SummaryRow("Name", OwnCompanyName() is { Length: > 0 } name ? name : "Not entered yet"));
        records.Children.Add(SummaryRow("Company folder", company.Folder));
        records.Children.Add(SummaryRow("Projects folder", company.ProjectsFolder));
        var users = new CompanyAccounts(company.Folder).Users();
        records.Children.Add(SummaryRow("Sign-in", users.Count == 0 ? "Off" : $"On · {users.Count} user{(users.Count == 1 ? "" : "s")}"));
        page.Children.Add(records);

        var projects = company.Projects().Select(file => new FileInfo(file)).Where(file => file.Exists)
            .Select(file => new CompanyFile(Path.GetFileNameWithoutExtension(file.Name), file.FullName, file.Length, file.LastWriteTime))
            .OrderBy(file => file.Name).ToArray();
        var data = WorkspaceSection("Projects in the database");
        if (projects.Length == 0) data.Children.Add(Label("No projects yet. They are created in ARTO."));
        else data.Children.Add(AsTable(new ListView { ItemsSource = projects, MaxHeight = 280 },
            Column<CompanyFile>("Project file", 3, item => item.Name), Column<CompanyFile>("Size", 1, item => $"{item.Size / 1024:N0} KB", true),
            Column<CompanyFile>("Changed", 1, item => item.Changed.ToString("dd-MM-yyyy HH:mm"))));
        page.Children.Add(data);

        var actions = new List<Button> { Action("Back up company…", BackUpCompany, true) };
        // A contractor's company on this PC is kept apart from ESTI's.
        var builder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ESTI-Builder");
        if (CompanyWorkspace.IsCompany(builder) && !Path.GetFullPath(builder).Equals(company.Folder, StringComparison.OrdinalIgnoreCase))
            actions.Add(Action("Manage the COBIT company", () => UseCompany(builder)));
        actions.Add(Action("Restore company…", RestoreCompany));
        page.Children.Add(Actions([.. actions]));
        page.Children.Add(DailyBackupSection());
    }

    private StackPanel DailyBackupSection()
    {
        var section = WorkspaceSection("Daily backup");
        var schedule = new BackupSchedule(company);
        var setting = schedule.Read();
        section.Children.Add(Label(setting is null
            ? $"Off. Choose a folder, ideally on another drive, and ARTO Admin saves one backup a day while it is open. The last {BackupSchedule.Kept} are kept."
            : $"On while ARTO Admin is open. The last {BackupSchedule.Kept} daily backups are kept."));
        if (setting is not null)
        {
            section.Children.Add(SummaryRow("Folder", setting.Folder));
            section.Children.Add(SummaryRow("Last backup", setting.Last is { } last ? last.ToString("dd-MM-yyyy HH:mm") : "Not made yet"));
        }
        var buttons = new List<Button>
        {
            Action("Choose backup folder…", async () =>
            {
                if (await new FolderPicker(AppWindow.Id).PickSingleFolderAsync() is not { } picked) return;
                schedule.Set(picked.Path);
                await RunDailyBackup();
                ShowAdminHome();
            })
        };
        if (setting is not null)
            buttons.Add(Action("Stop daily backup", () =>
            {
                schedule.Set(null);
                ShowAdminHome();
                ReportStatus("Daily backup is off. Backups already made are kept.");
                return Task.CompletedTask;
            }));
        section.Children.Add(Actions([.. buttons]));
        return section;
    }

    /// <summary>Checks at the start, on opening a company and every ten minutes whether today's backup is due.</summary>
    private void WatchDailyBackup()
    {
        if (!IsAdmin) return;
        backupWatch = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
        backupWatch.Tick += async (_, _) => await RunDailyBackup();
        backupWatch.Start();
        Closed += (_, _) => backupWatch.Stop();
        _ = RunDailyBackup();
    }

    private async Task RunDailyBackup()
    {
        if (!IsAdmin || backingUp) return;
        backingUp = true;
        try
        {
            var schedule = new BackupSchedule(company);
            if (await Task.Run(() => schedule.RunIfDue(DateTime.Now)) is not { } file) return;
            if (activeSection == "home" && (signedInUser is not null || !new CompanyAccounts(company.Folder).Required)) ShowAdminHome();
            ReportStatus($"Daily backup saved to {file}.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
            or System.Data.Common.DbException)
        {
            App.Log.Error("daily backup", error);
            ReportStatus($"The daily backup was not made. {error.Message}");
        }
        finally { backingUp = false; }
    }

    private async Task RestoreCompany()
    {
        if (!await CanLeave()) return;
        if (await PickOpen(".zip") is not { } file) return;
        if (await new FolderPicker(AppWindow.Id).PickSingleFolderAsync() is not { } picked) return;
        var count = 0;
        await Task.Run(() => count = CompanyBackup.Restore(file, picked.Path));
        await UseCompany(picked.Path);
        ReportStatus($"Restored the company and {count} project{(count == 1 ? "" : "s")} to {picked.Path}.");
    }

    private async Task BackUpCompany()
    {
        var picked = await new FolderPicker(AppWindow.Id).PickSingleFolderAsync();
        if (picked is null) return;
        if (Path.GetFullPath(picked.Path).StartsWith(company.Folder, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a folder outside the company folder, ideally on another drive.");
        var file = Path.Combine(picked.Path, $"ARTO company {DateTime.Now:yyyy-MM-dd HHmm}.zip");
        var (folder, count) = (company, 0);
        await Task.Run(() => count = CompanyBackup.Create(folder, file));
        ReportStatus($"Backed up the company and {count} project{(count == 1 ? "" : "s")} to {file}.");
    }

    private void BuildAdminMenu(string menu, IList<object> items)
    {
        switch (menu)
        {
            case "File":
                items.Add(Command("New company…", null, async () => await Run(() => SwitchCompany(create: true))));
                items.Add(Command("Back up company…", null, async () => await Run(BackUpCompany)));
                items.Add(Command("Restore company…", null, async () => await Run(RestoreCompany)));
                Separate(items);
                items.Add(Page("Settings", "settings", shortcut: "Ctrl+,"));
                items.Add(Command("Exit", "Alt+F4", Close));
                break;
            case "Company":
                items.Add(Page("Company profile", CompanySection));
                Separate(items);
                items.Add(Page("Clients", "Clients"));
                items.Add(Page("Contractors", "Contractors"));
                break;
            default:
                items.Add(Page("Database", "home"));
                items.Add(Page("Users and sign-in", "users"));
                items.Add(Page("Network sharing", "sharing"));
                items.Add(Page("Online sync", "online"));
                break;
        }
    }
}
