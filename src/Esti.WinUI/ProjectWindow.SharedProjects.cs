using Esti.Infrastructure;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>Projects kept in the connected database, checked out by one person at a time, and the staff who may use them.</summary>
public sealed partial class ProjectWindow
{
    private StackPanel SharedProjectsSection(OnlineLink link, IReadOnlyList<SharedProject> projects,
        Func<OnlineLink, string, Task> refresh)
    {
        var section = WorkspaceSection("Shared projects");
        section.Children.Add(Label("Check a project out to work on it on this PC, then check it in. Nobody else can change it meanwhile."));

        // Closes the file first, so every change is in it and it can be moved.
        async Task<bool> CloseFile(string file)
        {
            if (projectPath is null || !Path.GetFullPath(projectPath).Equals(Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase))
                return true;
            if (!await CanLeave()) return false;
            project = null;
            projectPath = null;
            readOnly = false;
            return true;
        }
        // Kept aside rather than deleted.
        void SetAside(string copy, string why)
        {
            if (!File.Exists(copy)) return;
            File.Move(copy, $"{copy}.{why}-{DateTime.Now:yyyyMMdd-HHmmss}");
            company.Remove(copy);
        }

        var add = Action("Share a project…", async () =>
        {
            if (await PickOpen(ProjectExtension) is not { } file || !await CloseFile(file)) return;
            var adding = workbook.OpenReadOnly(file).Project;
            await link.AddProject(adding.Id, adding.Details.Number, adding.Details.Name, await File.ReadAllBytesAsync(file));
            await refresh(link, $"{adding.Details.Name} is shared. Check it out to work on it; the file you chose is no longer the shared copy.");
        });
        if (projects.Count == 0)
        {
            section.Children.Add(Label("No projects are shared yet."));
            section.Children.Add(Actions(add));
            return section;
        }
        var list = new ListView { ItemsSource = projects, MaxHeight = 360 };
        AutomationProperties.SetName(list, "Shared projects");
        AsTable(list, Column<SharedProject>("Code", 2, item => item.Number), Column<SharedProject>("Project", 4, item => item.Name),
            Column<SharedProject>("Checked out by", 3, item => item.HeldBy is null ? "—" : $"{item.HeldBy} ({item.HeldOn})"));
        section.Children.Add(list);
        SharedProject Selected() => list.SelectedItem as SharedProject ?? throw new ArgumentException("Select a project.");

        section.Children.Add(Actions(
            Action("Check out", async () =>
            {
                var chosen = Selected();
                var copy = CheckedOutPath(chosen.Id);
                if (File.Exists(copy)) throw new InvalidOperationException("This PC already has a copy. Open it, or check it in first.");
                if (!await CanLeave()) return;
                var content = await link.CheckOut(chosen.Id);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                await File.WriteAllBytesAsync(copy, content);
                Open(copy, false);
                ReportStatus($"{chosen.Name} is checked out to you. Check it in under Company, Connector.");
            }, true),
            Action("Open my copy", () =>
            {
                var copy = CheckedOutPath(Selected().Id);
                if (!File.Exists(copy)) throw new InvalidOperationException("This PC has no copy of that project.");
                Open(copy, false);
                return Task.CompletedTask;
            }),
            Action("Check in", async () =>
            {
                var chosen = Selected();
                var copy = CheckedOutPath(chosen.Id);
                if (!File.Exists(copy)) throw new InvalidOperationException("This PC has no copy of that project.");
                if (!await CloseFile(copy)) return;
                var details = workbook.OpenReadOnly(copy).Project.Details;
                await link.CheckIn(chosen.Id, details.Number, details.Name, await File.ReadAllBytesAsync(copy));
                SetAside(copy, "checked-in");
                await refresh(link, $"{details.Name} is checked in.");
            }),
            Action("Release without changes", async () =>
            {
                var chosen = Selected();
                if (await ShowDialogAsync(new ContentDialog
                {
                    Title = $"Release {chosen.Name}?", Content = "Changes that were not checked in are not sent. A copy on this PC is kept aside.",
                    PrimaryButtonText = "Release", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                }) != ContentDialogResult.Primary) return;
                var copy = CheckedOutPath(chosen.Id);
                if (!await CloseFile(copy)) return;
                await link.Release(chosen.Id);
                SetAside(copy, "released");
                await refresh(link, $"{chosen.Name} is released.");
            }),
            add));
        return section;
    }

    private StackPanel StaffSection(OnlineLink link, IReadOnlyList<string> staff, Func<OnlineLink, string, Task> refresh)
    {
        var section = WorkspaceSection("Staff");
        section.Children.Add(Label("Staff see and change shared projects. Contractors are not listed here; they only see their own documents. "
            + "Each person also needs a user in the database."));
        var email = AddText(FormFields(section), "Staff member's database email", "");
        ListView? list = null;
        if (staff.Count > 0)
        {
            list = new ListView { ItemsSource = staff, MaxHeight = 240 };
            AutomationProperties.SetName(list, "Staff");
            AsTable(list, Column<string>("Email", 1, item => item));
            section.Children.Add(list);
        }
        section.Children.Add(Actions(
            Action("Add staff", async () =>
            {
                await link.AddStaff(email.Text);
                await refresh(link, "Staff member added.");
            }),
            Action("Remove staff", async () =>
            {
                var chosen = list?.SelectedItem as string ?? throw new ArgumentException("Select a staff member.");
                await link.RemoveStaff(chosen);
                await refresh(link, $"{chosen} removed.");
            })));
        return section;
    }
}
