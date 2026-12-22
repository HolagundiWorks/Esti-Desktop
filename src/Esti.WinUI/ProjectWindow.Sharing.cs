using System.Text.Json;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>Working on a project the office's DB Manager &amp; Server holds.</summary>
public sealed partial class ProjectWindow
{
    // Kept only while ESTI runs; the password is never written to disk.
    private string officePassword = "";

    private sealed record OfficeConnection(string Host, int Port, string Code, string User);

    private string ConnectionFile => Path.Combine(company.Folder, "office-connection.json");
    private string CheckedOutPath(string projectId) => Path.Combine(company.Folder, "Checked out",
        string.Concat(projectId.Split(Path.GetInvalidFileNameChars())) + ".esti");

    private OfficeConnection SavedConnection()
    {
        var none = new OfficeConnection("", OfficeServer.DefaultPort, "", "");
        try { return File.Exists(ConnectionFile) ? JsonSerializer.Deserialize<OfficeConnection>(File.ReadAllText(ConnectionFile)) ?? none : none; }
        // A damaged file only means the details are typed again.
        catch (JsonException) { return none; }
    }

    private void ShowOfficeProjects(IReadOnlyList<OfficeProject>? projects = null)
    {
        var page = Show("office-projects", "Office projects");
        page.Children.Add(Label("Connect to the office's ESTI DB Manager. Check a project out to work on it on this PC, "
            + "then check it in to send your changes back."));
        var saved = SavedConnection();

        var connection = WorkspaceSection("Office server");
        var fields = FormFields(connection);
        var host = AddText(fields, "Server address", saved.Host);
        var port = AddText(fields, "Port", saved.Port.ToString());
        var code = AddText(fields, "Server code", saved.Code);
        // The whole code must be readable so it can be compared.
        code.MinWidth = 260;
        var user = AddText(fields, "User name", saved.User);
        var password = new PasswordBox { Header = "Password", Password = officePassword };
        fields.Children.Add(password);

        OfficeClient Client()
        {
            if (!int.TryParse(port.Text, out var number) || number is < 1 or > 65535) throw new ArgumentException("Enter the server's port.");
            if (host.Text.Trim().Length == 0 || code.Text.Trim().Length == 0) throw new ArgumentException("Enter the server address and code.");
            File.WriteAllText(ConnectionFile, JsonSerializer.Serialize(new OfficeConnection(host.Text.Trim(), number, code.Text.Trim(), user.Text.Trim())));
            officePassword = password.Password;
            return new(host.Text, number, code.Text, user.Text.Trim(), password.Password);
        }
        async Task Refresh(OfficeClient client, string status)
        {
            var found = await client.Projects();
            ShowOfficeProjects(found);
            ReportStatus(status);
        }
        connection.Children.Add(Actions(Action("Connect", () => Refresh(Client(), "Connected."), true)));
        page.Children.Add(connection);
        if (projects is null) return;

        var shared = WorkspaceSection("Projects on the server");
        if (projects.Count == 0)
        {
            shared.Children.Add(Label("The server has no projects."));
            page.Children.Add(shared);
            return;
        }
        var list = new ListView { ItemsSource = projects, MaxHeight = 360 };
        AutomationProperties.SetName(list, "Projects on the server");
        AsTable(list, Column<OfficeProject>("Code", 2, item => item.Number), Column<OfficeProject>("Project", 4, item => item.Name),
            Column<OfficeProject>("Checked out by", 3, item => item.HeldBy.Length == 0 ? "—" : $"{item.HeldBy} ({item.HeldOn})"));
        shared.Children.Add(list);
        OfficeProject Selected() => list.SelectedItem as OfficeProject ?? throw new ArgumentException("Select a project.");

        // Closes the local copy first, so it is not changed or locked while it is sent.
        async Task<bool> CloseCopy(string copy)
        {
            if (projectPath is null || !Path.GetFullPath(projectPath).Equals(Path.GetFullPath(copy), StringComparison.OrdinalIgnoreCase))
                return true;
            if (!await CanLeave()) return false;
            project = null;
            projectPath = null;
            readOnly = false;
            return true;
        }

        shared.Children.Add(Actions(
            Action("Check out", async () =>
            {
                var chosen = Selected();
                var client = Client();
                var copy = CheckedOutPath(chosen.Id);
                if (!await CanLeave()) return;
                await client.CheckOut(chosen.Id, copy);
                Open(copy, false);
                ReportStatus($"{chosen.Name} is checked out to you. Check it in under Company, Office projects.");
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
                var client = Client();
                var copy = CheckedOutPath(chosen.Id);
                if (!File.Exists(copy)) throw new InvalidOperationException("This PC has no copy of that project.");
                if (!await CloseCopy(copy)) return;
                await client.CheckIn(chosen.Id, copy);
                company.Remove(copy);
                await Refresh(client, $"{chosen.Name} is checked in.");
            }),
            Action("Release without changes", async () =>
            {
                var chosen = Selected();
                var client = Client();
                if (await ShowDialogAsync(new ContentDialog
                {
                    Title = $"Release {chosen.Name}?",
                    Content = "Changes that were not checked in do not reach the server. A copy on this PC is kept aside.",
                    PrimaryButtonText = "Release", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                }) != ContentDialogResult.Primary) return;
                var copy = CheckedOutPath(chosen.Id);
                if (!await CloseCopy(copy)) return;
                await client.Release(chosen.Id);
                if (File.Exists(copy))
                {
                    File.Move(copy, $"{copy}.released-{DateTime.Now:yyyyMMdd-HHmmss}");
                    company.Remove(copy);
                }
                await Refresh(client, $"{chosen.Name} is released.");
            })));
        page.Children.Add(shared);
    }
}
