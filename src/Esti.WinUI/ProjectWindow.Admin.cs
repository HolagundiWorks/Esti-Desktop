using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace Esti.WinUI;

/// <summary>
/// The Administration menu: the company's database and backups, its users and network sharing. Once sign-in is on, only an
/// administrator sees it.
/// </summary>
public sealed partial class ProjectWindow
{
    // Before someone signs in to a protected company nobody is its administrator.
    private bool CanAdminister => LocalRole == UserRole.Administrator && (signedInUser is not null || !SignInRequired());

    private bool SignInRequired()
    {
        try { return new CompanyAccounts(company.Folder).Required; }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or System.Data.Common.DbException)
        {
            App.Log.Error("company", error);
            return true;
        }
    }

    private void RequireAdministrator() => RequireRole(UserRole.Administrator, "use Administration");

    private sealed record CompanyFile(string Name, string Path, long Size, DateTime Changed);

    private DispatcherTimer? backupWatch;
    private bool backingUp;

    private void ShowDatabase()
    {
        var page = Show("database", "Database");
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
        if (projects.Length == 0) data.Children.Add(Label("No projects yet."));
        else data.Children.Add(AsTable(new ListView { ItemsSource = projects, MaxHeight = 280 },
            Column<CompanyFile>("Project file", 3, item => item.Name), Column<CompanyFile>("Size", 1, item => $"{item.Size / 1024:N0} KB", true),
            Column<CompanyFile>("Changed", 1, item => item.Changed.ToString("dd-MM-yyyy HH:mm"))));
        page.Children.Add(data);

        page.Children.Add(Actions(Action("Back up company…", BackUpCompany, true), Action("Restore company…", RestoreCompany)));
        page.Children.Add(DailyBackupSection());
    }

    private StackPanel DailyBackupSection()
    {
        var section = WorkspaceSection("Daily backup");
        var schedule = new BackupSchedule(company);
        var setting = schedule.Read();
        section.Children.Add(Label(setting is null
            ? $"Off. Choose a folder, ideally on another drive, and {ProductName} saves one backup a day while it is open. The last {BackupSchedule.Kept} are kept."
            : $"On while {ProductName} is open. The last {BackupSchedule.Kept} daily backups are kept."));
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
                ShowDatabase();
            })
        };
        if (setting is not null)
            buttons.Add(Action("Stop daily backup", () =>
            {
                schedule.Set(null);
                ShowDatabase();
                ReportStatus("Daily backup is off. Backups already made are kept.");
                return Task.CompletedTask;
            }));
        section.Children.Add(Actions([.. buttons]));
        return section;
    }

    /// <summary>Checks at the start, on opening a company and every ten minutes whether today's backup is due.</summary>
    private void WatchDailyBackup()
    {
        backupWatch = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
        backupWatch.Tick += async (_, _) => await RunDailyBackup();
        backupWatch.Start();
        Closed += (_, _) => backupWatch.Stop();
        _ = RunDailyBackup();
    }

    private async Task RunDailyBackup()
    {
        if (backingUp) return;
        backingUp = true;
        try
        {
            var schedule = new BackupSchedule(company);
            if (await Task.Run(() => schedule.RunIfDue(DateTime.Now)) is not { } file) return;
            if (activeSection == "database" && CanAdminister) ShowDatabase();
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
        RequireAdministrator();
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
        RequireAdministrator();
        var picked = await new FolderPicker(AppWindow.Id).PickSingleFolderAsync();
        if (picked is null) return;
        if (Path.GetFullPath(picked.Path).StartsWith(company.Folder, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a folder outside the company folder, ideally on another drive.");
        var file = Path.Combine(picked.Path, $"{ProductName} company {DateTime.Now:yyyy-MM-dd HHmm}.zip");
        var (folder, count) = (company, 0);
        await Task.Run(() => count = CompanyBackup.Create(folder, file));
        ReportStatus($"Backed up the company and {count} project{(count == 1 ? "" : "s")} to {file}.");
    }

    private void AddAdministrationItems(IList<object> items)
    {
        items.Add(Page("Database", "database"));
        items.Add(Page("Users and sign-in", "users"));
        items.Add(Page("Network sharing", "sharing"));
        Separate(items);
        items.Add(Command("New company…", null, async () => await Run(() => SwitchCompany(create: true))));
        items.Add(Command("Back up company…", null, async () => await Run(BackUpCompany)));
        items.Add(Command("Restore company…", null, async () => await Run(RestoreCompany)));
    }

    /// <summary>Other PCs lose the office server when this window closes or changes company, so that is confirmed first.</summary>
    private async Task<bool> CanStopSharing(string action)
    {
        // Behind the sign-in no question can be shown, and the window must still close.
        if (officeServer is null || dialogOpen) return true;
        return await ShowDialogAsync(new ContentDialog
        {
            Title = "Other PCs use this company", Content = $"Network sharing is on. It stops when you {action}, "
                + "and starts again when this company is open.",
            PrimaryButtonText = "Continue", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
        }) == ContentDialogResult.Primary;
    }
}
