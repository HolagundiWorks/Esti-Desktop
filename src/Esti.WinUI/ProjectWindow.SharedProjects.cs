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
        section.Children.Add(Label(link.CanEdit
            ? "Check a project out to work on it on this PC, then check it in. Nobody else can change it meanwhile."
            : "You are a viewer. Open a copy to read it; it cannot be changed or sent back."));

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
            File.Delete(Revision(copy));
            company.Remove(copy);
        }

        static string Revision(string copy) => copy + ".revision";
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
            if (link.CanEdit) section.Children.Add(Actions(add));
            return section;
        }
        var list = new ListView { ItemsSource = projects, MaxHeight = 360 };
        AutomationProperties.SetName(list, "Shared projects");
        AsTable(list, Column<SharedProject>("Code", 2, item => item.Number), Column<SharedProject>("Project", 4, item => item.Name),
            Column<SharedProject>("Checked out by", 3, item => item.HeldBy is null ? "—" : $"{item.HeldBy} ({item.HeldOn})"));
        section.Children.Add(list);
        SharedProject Selected() => list.SelectedItem as SharedProject ?? throw new ArgumentException("Select a project.");

        if (!link.CanEdit)
        {
            section.Children.Add(Actions(Action("Open read-only", async () =>
            {
                var chosen = Selected();
                var view = Path.ChangeExtension(CheckedOutPath(chosen.Id), ".view.esti");
                if (!await CloseFile(view)) return;
                var (content, _) = await link.Read(chosen.Id);
                Directory.CreateDirectory(Path.GetDirectoryName(view)!);
                await File.WriteAllBytesAsync(view, content);
                Open(view, true);
            }, true)));
            return section;
        }
        section.Children.Add(Actions(
            Action("Check out", async () =>
            {
                var chosen = Selected();
                var copy = CheckedOutPath(chosen.Id);
                if (File.Exists(copy)) throw new InvalidOperationException("This PC already has a copy. Open it, or check it in first.");
                if (!await CanLeave()) return;
                var (content, revision) = await link.CheckOut(chosen.Id);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                await File.WriteAllBytesAsync(copy, content);
                await File.WriteAllTextAsync(Revision(copy), revision.ToString());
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
                if (!File.Exists(Revision(copy)) || !int.TryParse(await File.ReadAllTextAsync(Revision(copy)), out var revision))
                    throw new InvalidOperationException("This copy has no revision. Release the project and check it out again.");
                await link.CheckIn(chosen.Id, details.Number, details.Name, await File.ReadAllBytesAsync(copy), revision);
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

    private StackPanel StaffSection(OnlineLink link, IReadOnlyList<StaffMember> staff, Func<OnlineLink, string, Task> refresh)
    {
        var section = WorkspaceSection("Staff");
        section.Children.Add(Label("Viewer: reads shared projects. Estimator: also checks them out and in. Manager: also releases others' "
            + "check-outs and exchanges documents. Contractors are not listed. Each person also needs a user in the database."));
        var fields = FormFields(section);
        var email = AddText(fields, "Staff member's database email", "");
        var role = new ComboBox { Header = "Role", ItemsSource = RoleNames[..3], SelectedIndex = 1, MinWidth = 220 };
        fields.Children.Add(role);
        ListView? list = null;
        if (staff.Count > 0)
        {
            list = new ListView { ItemsSource = staff, MaxHeight = 240 };
            AutomationProperties.SetName(list, "Staff");
            AsTable(list, Column<StaffMember>("Email", 3, item => item.Email), Column<StaffMember>("Role", 1, item => item.Level?.ToString() ?? item.Role ?? ""));
            list.SelectionChanged += (_, _) =>
            {
                if (list.SelectedItem is StaffMember chosen) email.Text = chosen.Email;
            };
            section.Children.Add(list);
        }
        section.Children.Add(Actions(
            Action("Add or change", async () =>
            {
                await link.SetStaff(email.Text, (UserRole)role.SelectedIndex);
                await refresh(link, "Staff member saved.");
            }),
            Action("Remove staff", async () =>
            {
                var chosen = list?.SelectedItem as StaffMember ?? throw new ArgumentException("Select a staff member.");
                await link.RemoveStaff(chosen.Email);
                await refresh(link, $"{chosen.Email} removed.");
            })));
        return section;
    }
}
