using System.Net;
using System.Text.Json;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>
/// Office network: one PC serves the company's projects while it has the company open. The others connect to it, take a
/// project out to edit and send it back.
/// </summary>
public sealed partial class ProjectWindow
{
    private sealed record Sharing(bool On, int Port);
    private sealed record KnownServer(string Host, int Port, string User, string Fingerprint);

    private OfficeServer? officeServer;
    private OfficeClient? officeClient;

    private string SharingFile => Path.Combine(company.Folder, "sharing.json");
    private static string KnownServerFile => Path.Combine(DataFolder(), "office-server.json");

    private Sharing ReadSharing() => File.Exists(SharingFile)
        ? JsonSerializer.Deserialize<Sharing>(File.ReadAllText(SharingFile))! : new(false, OfficeServer.DefaultPort);

    private void WriteSharing(Sharing sharing) => File.WriteAllText(SharingFile, JsonSerializer.Serialize(sharing));

    private void StartSharing(int port)
    {
        if (OfficeRecords.Link(company.Folder) is { } link)
            throw new InvalidOperationException($"This company takes its records from {link.Server}, so it cannot be shared from here too.");
        officeServer = new OfficeServer(company, workbook, IPAddress.Any, port, (area, error) => App.Log.Error(area, error));
    }

    private void StopSharing()
    {
        officeServer?.Dispose();
        officeServer = null;
    }

    /// <summary>Sharing that was on for this company is turned on again when the company is opened.</summary>
    private void ResumeSharing()
    {
        StopSharing();
        try
        {
            if (ReadSharing() is { On: true } sharing) StartSharing(sharing.Port);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
            or InvalidOperationException or JsonException or System.Security.Cryptography.CryptographicException)
        {
            App.Log.Error("office server", error);
        }
    }

    private void ShowSharing()
    {
        var page = Show("sharing", "Network sharing");
        var sharing = ReadSharing();
        var status = WorkspaceSection(officeServer is null ? "Sharing is off" : "Sharing is on");
        if (officeServer is { } server)
        {
            var addresses = OfficeCertificate.LocalAddresses();
            status.Children.Add(Label($"Other PCs on this network open {ProductName}, choose File, Office server, and enter these. "
                + $"Sharing works while {ProductName} is open on this PC."));
            status.Children.Add(SummaryRow("Address", addresses.Count == 0 ? "No network connection" : string.Join(" or ", addresses)));
            status.Children.Add(SummaryRow("Port", server.Port.ToString()));
            status.Children.Add(SummaryRow("Computer name", Environment.MachineName));
            status.Children.Add(SummaryRow("Fingerprint", server.Fingerprint));
            status.Children.Add(Label($"If Windows Firewall asks, allow {ProductName} on private networks."));
            status.Children.Add(Actions(Action("Stop sharing", () =>
            {
                StopSharing();
                WriteSharing(sharing with { On = false });
                ShowSharing();
                return Task.CompletedTask;
            }), Action("Refresh", () => { ShowSharing(); return Task.CompletedTask; })));
        }
        else
        {
            var needsUsers = !new CompanyAccounts(company.Folder).Required;
            // It was left on, so it could not start: usually another window already shares the company.
            if (sharing.On) status.Children.Add(Label($"Sharing was on but did not start here. Another {ProductName} window may be sharing on this port."));
            status.Children.Add(Label(needsUsers
                ? "Turn sign-in on first, under Users and sign-in. Other PCs sign in with a company user."
                : "Projects stay on this PC. Users take them out to edit and send them back, over an encrypted connection."));
            var fields = FormFields(status);
            var port = AddText(fields, "Port", sharing.Port.ToString());
            if (!needsUsers)
                status.Children.Add(Actions(Action("Start sharing", () =>
                {
                    if (!int.TryParse(port.Text, out var number) || number is < 1024 or > 65535)
                        throw new ArgumentException("Enter a port from 1024 to 65535.");
                    StartSharing(number);
                    WriteSharing(new(true, number));
                    ShowSharing();
                    return Task.CompletedTask;
                }, true)));
        }
        page.Children.Add(status);
        if (!new CompanyAccounts(company.Folder).Required) return;
        ShowProjectAccess(page);
        ShowServerActivity(page);
    }

    private sealed record AccessRow(string Name, string Id, string[]? Users);

    /// <summary>Which users see each project through the office server.</summary>
    private void ShowProjectAccess(StackPanel page)
    {
        var section = WorkspaceSection("Project access");
        section.Children.Add(Label("Everyone who signs in from another PC sees every project until you limit it. Administrators always "
            + "see all of them. This does not protect the files on this PC."));
        page.Children.Add(section);
        var access = new ProjectAccess(company.Folder);
        var limits = access.Read();
        var rows = new List<AccessRow>();
        foreach (var path in company.Projects().Where(File.Exists))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            try
            {
                var id = workbook.OpenReadOnly(path).Project.Id;
                rows.Add(new(name, id, limits.GetValueOrDefault(id)));
            }
            catch (Exception error) when (error is System.Data.Common.DbException or IOException or InvalidDataException or JsonException
                or InvalidOperationException or UnauthorizedAccessException)
            {
                App.Log.Error("project access", error);
                section.Children.Add(Label($"{name} cannot be read, so its access cannot be set."));
            }
        }
        if (rows.Count == 0)
        {
            section.Children.Add(Label("The company has no projects yet."));
            return;
        }
        var list = new ListView { ItemsSource = rows.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ToArray(), MaxHeight = 320 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(list, "Project access");
        section.Children.Add(AsTable(list, Column<AccessRow>("Project", 2, row => row.Name),
            Column<AccessRow>("Who can see it", 3, row => row.Users switch
            {
                null => "Everyone", [] => "Administrators only", var users => string.Join(", ", users)
            })));
        section.Children.Add(Actions(Action("Change access…", async () =>
        {
            var row = list.SelectedItem as AccessRow ?? throw new ArgumentException("Select a project.");
            var everyone = new CheckBox { Content = "Everyone who signs in", IsChecked = row.Users is null };
            var people = new CompanyAccounts(company.Folder).Users().Where(user => !user.Administrator).Select(user => new CheckBox
            {
                Content = new TextBlock { Text = $"{user.Name} · {user.Role}" }, Tag = user.Name,
                IsChecked = row.Users?.Contains(user.Name, StringComparer.OrdinalIgnoreCase) == true, IsEnabled = row.Users is not null
            }).ToArray();
            foreach (var person in people)
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(person, (string)person.Tag);
            everyone.Click += (_, _) => { foreach (var person in people) person.IsEnabled = everyone.IsChecked != true; };
            var choices = new StackPanel { Spacing = WorkspaceSpacing.Micro, Children = { everyone } };
            foreach (var person in people) choices.Children.Add(person);
            choices.Children.Add(Label(people.Length == 0 ? "Without this, only administrators see it."
                : "With no one ticked, only administrators see it. If someone you leave out has the project out, ask them to send it back first."));
            if (await ShowDialogAsync(new ContentDialog
                {
                    Title = $"Who can see {row.Name}?", Content = new ScrollViewer { Content = choices, MaxHeight = 360 },
                    PrimaryButtonText = "Save", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary
                }) != ContentDialogResult.Primary) return;
            access.Set(row.Id, everyone.IsChecked == true ? null
                : [.. people.Where(person => person.IsChecked == true).Select(person => (string)person.Tag)]);
            new OfficeLog(company.Folder).Add(signedInUser?.Name ?? "", "Changed access", row.Name, "This PC");
            ShowSharing();
            ReportStatus($"Access to {row.Name} saved.");
        })));
    }

    private void ShowServerActivity(StackPanel page)
    {
        const int shown = 200;
        var section = WorkspaceSection("Activity");
        page.Children.Add(section);
        var events = new OfficeLog(company.Folder).Latest(shown);
        if (events.Count == 0)
        {
            section.Children.Add(Label("Sign-ins and projects taken out, read, sent back, released or added are listed here."));
            return;
        }
        if (events.Count == shown) section.Children.Add(Label($"The latest {shown} entries. Earlier ones stay in the company folder."));
        var list = new ListView { ItemsSource = events.ToArray(), MaxHeight = 320 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(list, "Office server activity");
        section.Children.Add(AsTable(list, Column<OfficeEvent>("When", 2, item => item.When.ToString("dd-MM-yyyy HH:mm")),
            Column<OfficeEvent>("User", 2, item => item.User), Column<OfficeEvent>("Action", 2, item => item.Action),
            Column<OfficeEvent>("Project", 3, item => item.Project), Column<OfficeEvent>("From", 2, item => item.From)));
    }

    private async void ShowOfficeServer()
    {
        var page = Show("office-server", "Office server");
        if (officeClient is null)
        {
            ShowConnect(page);
            return;
        }
        // Not through Run: navigation is already inside it, and it takes one action at a time.
        page.Children.Add(Label("Reading the server…"));
        try { await ShowServerProjects(); }
        catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException)
        {
            App.Log.Error("office server", error);
            ReportStatus(error.Message);
        }
    }

    private void ShowConnect(StackPanel page)
    {
        var known = File.Exists(KnownServerFile)
            ? JsonSerializer.Deserialize<KnownServer>(File.ReadAllText(KnownServerFile))! : new("", OfficeServer.DefaultPort, "", "");
        var section = WorkspaceSection("Connect to the office server");
        section.Children.Add(Label("The address and port are shown on the main PC under Administration, Network sharing. "
            + "Sign in with your company user."));
        var fields = FormFields(section);
        var host = AddText(fields, "Address or computer name", known.Host);
        var port = AddText(fields, "Port", known.Port.ToString());
        var user = AddText(fields, "User name", known.User);
        var password = new PasswordBox { Header = "Password" };
        fields.Children.Add(password);
        section.Children.Add(Actions(Action("Connect", async () =>
        {
            if (!int.TryParse(port.Text, out var number)) throw new ArgumentException("Enter the port as a number.");
            var address = host.Text.Trim();
            var fingerprint = await OfficeClient.ReadFingerprint(address, number);
            var same = address.Equals(known.Host, StringComparison.OrdinalIgnoreCase) && number == known.Port;
            if (!(same && fingerprint == known.Fingerprint) && await ShowDialogAsync(new ContentDialog
                {
                    Title = same && known.Fingerprint.Length > 0 ? "The server's fingerprint has changed" : "Is this your server?",
                    Content = Label("Compare this with the fingerprint on the main PC, under Administration, Network sharing. "
                        + "Continue only if they are the same.\n\n" + fingerprint),
                    PrimaryButtonText = "They match", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                }) != ContentDialogResult.Primary) return;
            officeClient = await OfficeClient.SignIn(address, number, fingerprint, user.Text, password.Password);
            Directory.CreateDirectory(DataFolder());
            File.WriteAllText(KnownServerFile, JsonSerializer.Serialize(new KnownServer(address, number, officeClient.User, fingerprint)));
            await ShowServerProjects();
        }, true)));
        page.Children.Add(section);
    }

    // Copies of one server's projects are kept apart from another's.
    private string OfficeFolder(OfficeClient client) =>
        Path.Combine(DataFolder(), "Office", client.Fingerprint.Replace(" ", "")[..12]);

    private string OfficeCopy(OfficeClient client, string name, string? within = null)
    {
        // The name comes from the server, and must stay inside the folder.
        if (Path.GetFileName(name) != name || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidDataException("The server sent a project name that cannot be used.");
        var folder = within is null ? OfficeFolder(client) : Path.Combine(OfficeFolder(client), within);
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, name + ".esti");
    }

    private void SetAside(OfficeClient client, string name, string within)
    {
        var copy = OfficeCopy(client, name);
        if (!File.Exists(copy)) return;
        var kept = OfficeCopy(client, name, within);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        company.Remove(copy);
        File.Move(copy, Path.Combine(Path.GetDirectoryName(kept)!, $"{name} {DateTime.Now:yyyy-MM-dd HHmmss}.esti"));
    }

    private async Task ShowServerProjects()
    {
        if (officeClient is not { } client) return;
        IReadOnlyList<OfficeProject> projects;
        try { projects = await client.Projects(); }
        catch (InvalidOperationException)
        {
            // The sign-in ended or the server is gone, so ask again.
            officeClient = null;
            ShowOfficeServer();
            throw;
        }
        await RefreshRecords();
        if (activeSection != "office-server" || officeClient != client) return;
        var page = Show("office-server", "Office server");
        var section = WorkspaceSection($"{client.Address} · signed in as {client.User}, {client.Role}");
        var list = new ListView { ItemsSource = projects, MaxHeight = 320 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(list, "Projects on the server");
        if (projects.Count == 0) section.Children.Add(Label("The server has no projects yet."));
        else
            section.Children.Add(AsTable(list, Column<OfficeProject>("Project", 3, item => item.Name),
                Column<OfficeProject>("Size", 1, item => $"{item.Size / 1024:N0} KB", true),
                Column<OfficeProject>("Changed", 1, item => item.Changed.ToString("dd-MM-yyyy HH:mm")),
                Column<OfficeProject>("Taken out by", 1, item => item.TakenBy)));
        OfficeProject Selected() => list.SelectedItem as OfficeProject ?? throw new ArgumentException("Select a project.");
        var edits = client.Role >= UserRole.Estimator;

        var buttons = new List<Button>();
        if (edits)
            buttons.Add(Action("Take out and open", async () =>
            {
                var item = Selected();
                if (!await CanLeave()) return;
                var copy = OfficeCopy(client, item.Name);
                // Work already taken out is opened as it is, not replaced by the server's copy.
                if (!(item.TakenBy == client.User && File.Exists(copy)))
                {
                    var bytes = await client.TakeOut(item.Name);
                    SetAside(client, item.Name, "replaced");
                    await File.WriteAllBytesAsync(copy, bytes);
                }
                Open(copy, false);
            }, true));
        buttons.Add(Action("Read only", async () =>
        {
            var item = Selected();
            if (!await CanLeave()) return;
            var copy = OfficeCopy(client, item.Name, "read");
            await File.WriteAllBytesAsync(copy, await client.Read(item.Name));
            Open(copy, true);
        }));
        if (edits)
            buttons.Add(Action("Send back", async () =>
            {
                var item = Selected();
                var copy = OfficeCopy(client, item.Name);
                if (item.TakenBy != client.User || !File.Exists(copy))
                    throw new InvalidOperationException("Take the project out on this PC before sending it back.");
                if (!await CloseIfOpen(copy)) return;
                await client.Return(item.Name, CompanyBackup.ReadWhole(copy));
                SetAside(client, item.Name, "sent");
                await ShowServerProjects();
                ReportStatus($"{item.Name} is back on the server.");
            }));
        if (edits)
            buttons.Add(Action("Release", async () =>
            {
                var item = Selected();
                if (await ShowDialogAsync(new ContentDialog
                    {
                        Title = $"Release {item.Name}?", Content = "Changes that were not sent back stay off the server.",
                        PrimaryButtonText = "Release", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                    }) != ContentDialogResult.Primary) return;
                var copy = OfficeCopy(client, item.Name);
                if (item.TakenBy == client.User && !await CloseIfOpen(copy)) return;
                await client.Release(item.Name);
                if (item.TakenBy == client.User) SetAside(client, item.Name, "released");
                await ShowServerProjects();
            }));
        section.Children.Add(Actions([.. buttons]));
        page.Children.Add(section);

        var other = new List<Button>();
        if (edits && project is not null && projectPath is { } open && !readOnly
            && !Path.GetFullPath(open).StartsWith(OfficeFolder(client), StringComparison.OrdinalIgnoreCase))
            other.Add(Action("Add the open project to the server", async () =>
            {
                if (!await CanLeave()) return;
                var name = Path.GetFileNameWithoutExtension(open);
                await client.Add(name, CompanyBackup.ReadWhole(open));
                await ShowServerProjects();
                ReportStatus($"{name} was added to the server.");
            }));
        other.Add(Action("Refresh", ShowServerProjects));
        other.Add(Action("Disconnect", () =>
        {
            officeClient = null;
            ShowOfficeServer();
            return Task.CompletedTask;
        }));
        page.Children.Add(Actions([.. other]));
        page.Children.Add(RecordsSection(client));
    }

    private async Task<bool> CloseIfOpen(string file)
    {
        if (projectPath is null || !Path.GetFullPath(projectPath).Equals(Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase))
            return true;
        if (!await CanLeave()) return false;
        takeoff?.Close();
        hasPendingEdit = null;
        project = null;
        projectPath = null;
        readOnly = false;
        return true;
    }
}
