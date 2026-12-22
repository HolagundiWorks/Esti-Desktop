using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>
/// ESTI DB Manager &amp; Server: the application that keeps the company, its users and its check-outs, and serves the ESTI
/// apps on the office network. It is the same program started as a server, as ESTI-Builder is started as a builder.
/// </summary>
public sealed partial class ProjectWindow
{
    internal static bool IsServer { get; } = Environment.GetCommandLineArgs().Skip(1).Contains("--server")
        || File.Exists(Path.Combine(AppContext.BaseDirectory, "server.mode"));

    private OfficeServer? officeServer;

    private void StopSharing()
    {
        officeServer?.Dispose();
        officeServer = null;
    }

    private void BuildServerMenu(IList<object> items)
    {
        items.Add(Page("Server", "office-server"));
        items.Add(Page("Online link", "online"));
        items.Add(Page("Users and sign-in", "users"));
        items.Add(Command("Lock", null, async () => await Run(Lock)));
        items.Add(new NavigationViewItemSeparator());
        items.Add(Command("Open company…", null, async () => await Run(() => SwitchCompany(create: false))));
        items.Add(Command("New company…", null, async () => await Run(() => SwitchCompany(create: true))));
        items.Add(Page("Settings", "settings", shortcut: "Ctrl+,"));
        items.Add(Command("Exit", "Alt+F4", Close));
    }

    private void ShowOfficeServer()
    {
        var page = Show("office-server", "Server", showProjectTabs: false);
        page.Children.Add(Label(company.Folder));
        var accounts = new CompanyAccounts(company.Folder);
        if (!accounts.Required)
        {
            var start = WorkspaceSection("Set up users first");
            start.Children.Add(Label("Each person signs in from their ESTI app with a user made here."));
            start.Children.Add(Actions(Action("Set up users", () => { ShowUsers(); return Task.CompletedTask; }, true)));
            page.Children.Add(start);
            return;
        }
        if (signedInUser is not { Administrator: true })
        {
            page.Children.Add(Label("Only an administrator can manage the server."));
            return;
        }

        var sharing = WorkspaceSection(officeServer is null ? "Server is off" : "Server is on");
        if (officeServer is { } server)
        {
            sharing.Children.Add(SummaryRow("Server address", string.Join(" or ", NetworkAddresses())));
            sharing.Children.Add(SummaryRow("Port", server.Port.ToString()));
            sharing.Children.Add(SummaryRow("Server code", server.Code));
            sharing.Children.Add(Label("Give these three to each user. Keep this application running. If Windows asks, allow it on private networks only."));
            sharing.Children.Add(Actions(Action("Stop server", () =>
            {
                StopSharing();
                ShowOfficeServer();
                ReportStatus("Server stopped. Projects stay checked out until they are checked in or released.");
                return Task.CompletedTask;
            })));
        }
        else
        {
            var port = AddText(FormFields(sharing), "Port", OfficeServer.DefaultPort.ToString());
            sharing.Children.Add(Actions(Action("Start server", () =>
            {
                if (!int.TryParse(port.Text, out var number) || number is < 1024 or > 65535)
                    throw new ArgumentException("Enter a port from 1024 to 65535.");
                var started = new OfficeServer(company);
                try { started.Start(IPAddress.Any, number); }
                catch (SocketException error)
                {
                    started.Dispose();
                    throw new InvalidOperationException("That port is in use on this PC. Choose another.", error);
                }
                officeServer = started;
                ShowOfficeServer();
                return Task.CompletedTask;
            }, true)));
        }
        page.Children.Add(sharing);
        page.Children.Add(ServerProjects());

        var activity = WorkspaceSection("Recent activity");
        var entries = new CompanyDatabase(company.Folder).Activity(50);
        if (entries.Count == 0) activity.Children.Add(Label("Nothing has been checked out yet."));
        else
        {
            var list = new ListView { ItemsSource = entries, MaxHeight = 320, SelectionMode = ListViewSelectionMode.None };
            AutomationProperties.SetName(list, "Recent activity");
            AsTable(list, Column<CompanyActivity>("Time (UTC)", 2, entry => entry.At), Column<CompanyActivity>("User", 2, entry => entry.User),
                Column<CompanyActivity>("Action", 2, entry => entry.Action), Column<CompanyActivity>("Project", 4, entry => entry.Detail));
            activity.Children.Add(list);
        }
        page.Children.Add(activity);
    }

    private sealed record ServedProject(string Id, string Code, string Name, string HeldBy);

    private StackPanel ServerProjects()
    {
        var section = WorkspaceSection("Projects");
        var database = new CompanyDatabase(company.Folder);
        var held = database.Checkouts().ToDictionary(item => item.ProjectId);
        var projects = new List<ServedProject>();
        foreach (var file in company.Projects())
        {
            try
            {
                var found = workbook.OpenReadOnly(file).Project;
                projects.Add(new(found.Id, found.Details.Number, found.Details.Name,
                    held.TryGetValue(found.Id, out var holder) ? $"{holder.User} ({holder.Computer})" : ""));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
                or System.Data.Common.DbException) { App.Log.Error("server project", error); }
        }
        var add = Action("Add project…", async () =>
        {
            if (await PickOpen(ProjectExtension) is not { } file) return;
            var adding = workbook.OpenReadOnly(file).Project;
            if (projects.Any(item => item.Id == adding.Id)) throw new InvalidOperationException("The server already has that project.");
            File.Copy(file, company.NewProjectPath(adding.Details.Number, adding.Details.Name));
            ShowOfficeServer();
            ReportStatus($"{adding.Details.Name} added. The server works on its own copy from now on.");
        });
        if (projects.Count == 0)
        {
            section.Children.Add(Label("No projects yet. Add a project file for the office to work on."));
            section.Children.Add(Actions(add));
            return section;
        }
        var list = new ListView { ItemsSource = projects, MaxHeight = 320 };
        AutomationProperties.SetName(list, "Projects");
        AsTable(list, Column<ServedProject>("Code", 2, item => item.Code), Column<ServedProject>("Project", 4, item => item.Name),
            Column<ServedProject>("Checked out by", 3, item => item.HeldBy.Length == 0 ? "—" : item.HeldBy));
        section.Children.Add(list);
        section.Children.Add(Actions(add, Action("Release", async () =>
        {
            var chosen = list.SelectedItem as ServedProject ?? throw new ArgumentException("Select a project.");
            if (chosen.HeldBy.Length == 0) throw new InvalidOperationException("Nobody has that project checked out.");
            if (await ShowDialogAsync(new ContentDialog
            {
                Title = $"Release {chosen.Name}?", Content = $"{chosen.HeldBy} will not be able to check in their changes.",
                PrimaryButtonText = "Release", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            }) != ContentDialogResult.Primary) return;
            database.Release(chosen.Id);
            database.Log(signedInUser!.Name, "Released without changes", chosen.Name);
            ShowOfficeServer();
            ReportStatus($"{chosen.Name} is released.");
        })));
        return section;
    }

    private static IReadOnlyList<string> NetworkAddresses()
    {
        var found = NetworkInterface.GetAllNetworkInterfaces()
            .Where(card => card.OperationalStatus == OperationalStatus.Up && card.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(card => card.GetIPProperties().UnicastAddresses)
            .Where(address => address.Address.AddressFamily == AddressFamily.InterNetwork)
            .Select(address => address.Address.ToString()).ToArray();
        return found.Length > 0 ? found : [Environment.MachineName];
    }
}
