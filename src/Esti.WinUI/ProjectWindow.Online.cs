using System.Text.Json;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace Esti.WinUI;

/// <summary>
/// The connector: ESTI and ESTI-Builder linked to a Supabase database, hosted or run in the office, to pass documents and
/// share projects.
/// </summary>
public sealed partial class ProjectWindow
{
    private static readonly HttpClient OnlineHttp = new() { Timeout = TimeSpan.FromMinutes(3) };
    // Passwords are kept only while the application runs.
    private readonly Dictionary<string, string> onlinePasswords = new(StringComparer.OrdinalIgnoreCase);
    private string onlineSelected = "";

    private sealed record OnlineConnection(string Name, string Url, string Key, string Email);
    private sealed record OnlineRow(OnlineDocument Document, string Who, string Sent);

    private const string NewConnection = "\n";
    private string OnlineFile => Path.Combine(company.Folder, "online-link.json");
    private string CheckedOutPath(string projectId) => Path.Combine(company.Folder, "Checked out",
        string.Concat(projectId.Split(Path.GetInvalidFileNameChars())) + ".esti");

    private List<OnlineConnection> SavedConnections()
    {
        try
        {
            return File.Exists(OnlineFile)
                ? JsonSerializer.Deserialize<List<OnlineConnection>>(File.ReadAllText(OnlineFile))?.Where(item => item?.Name is { Length: > 0 }).ToList() ?? []
                : [];
        }
        // A damaged file only means the details are typed again.
        catch (JsonException) { return []; }
    }

    private void ShowOnline(OnlineLink? link = null, IReadOnlyList<OnlineDocument>? documents = null,
        IReadOnlyList<SharedProject>? projects = null, IReadOnlyList<StaffMember>? staff = null)
    {
        var page = Show("online", "Connector", showProjectTabs: false);
        page.Children.Add(Label("Connect to a Supabase database, online or on a PC in your office, to share projects with your staff and "
            + "pass documents between the office and contractors. ESTI keeps working without it."));
        var connections = SavedConnections();
        var saved = connections.FirstOrDefault(item => item.Name == onlineSelected) ?? (onlineSelected == NewConnection ? null : connections.FirstOrDefault())
            ?? new OnlineConnection("", "", "", "");
        var connection = WorkspaceSection("Database");
        if (connections.Count > 0)
        {
            var choice = new ComboBox { Header = "Saved connection", MinWidth = 260,
                ItemsSource = connections.Select(item => item.Name).ToArray(), SelectedItem = saved.Name.Length > 0 ? saved.Name : null };
            choice.SelectionChanged += (_, _) =>
            {
                if (choice.SelectedItem is not string name || name == saved.Name) return;
                onlineSelected = name;
                ShowOnline();
            };
            connection.Children.Add(choice);
        }
        var fields = FormFields(connection);
        var title = AddText(fields, "Connection name", saved.Name);
        var url = AddText(fields, "Database web address", saved.Url);
        var key = AddText(fields, "Publishable key", saved.Key);
        var email = AddText(fields, "Your database email", saved.Email);
        var password = new PasswordBox { Header = "Database password", Password = onlinePasswords.GetValueOrDefault(saved.Name, "") };
        fields.Children.Add(password);

        var sync = new CompanySync(company.Folder, office);
        async Task<string> SyncRecords(OnlineLink signed)
        {
            var result = await sync.Run(signed, signed.Address);
            foreach (var contact in result.Records.Clients)
                if (contact.Number.Length > 0) RecordCommittedNumber(NumberedEntity.Client, contact.Number, contact.Id);
            foreach (var contact in result.Records.Contractors)
                if (contact.Number.Length > 0) RecordCommittedNumber(NumberedEntity.Contractor, contact.Number, contact.Id);
            var parts = new List<string>
            {
                result is { Received: true, Sent: true } ? "Company records received and sent." : result.Received ? "Company records received."
                    : result.Sent ? "Company records sent." : "Company records are up to date."
            };
            if (result.Unsent) parts.Add("This PC has changes that only a manager can share.");
            if (result.Conflicts.Length > 0)
                parts.Add($"Changed on two PCs, shared version kept: {string.Join(", ", result.Conflicts.Take(5))}.");
            if (result.Records.Clients.Concat(result.Records.Contractors).Where(item => item.Number.Length > 0)
                    .GroupBy(item => item.Number).FirstOrDefault(group => group.Count() > 1) is { } twice)
                parts.Add($"Two records share the number {twice.Key}.");
            return string.Join(" ", parts);
        }
        async Task Refresh(OnlineLink signed, string status)
        {
            var found = signed.Role is null || signed.CanManage ? await signed.Documents() : [];
            ShowOnline(signed, found, signed.IsStaff ? await signed.SharedProjects() : null, signed.IsOffice ? await signed.Staff() : null);
            ReportStatus(status);
        }
        void Save(IEnumerable<OnlineConnection> all) => File.WriteAllText(OnlineFile, JsonSerializer.Serialize(all));
        var connect = Action("Connect", async () =>
        {
            var name = title.Text.Trim();
            if (name.Length == 0) throw new ArgumentException("Name the connection, such as your office or the engineer you work for.");
            var next = new OnlineLink(OnlineHttp, url.Text, key.Text, email.Text, password.Password);
            await next.SignIn();
            // Saved only once it works, so a key refused as secret never reaches the disk.
            Save(SavedConnections().Where(item => !item.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                .Append(new(name, url.Text.Trim(), key.Text.Trim(), email.Text.Trim())));
            onlineSelected = name;
            onlinePasswords[name] = password.Password;
            var message = next.Role is { } role ? $"Connected to {name} as {role}." : $"Connected to {name} to exchange documents.";
            // After the first sync from this PC, connecting keeps the records in step.
            if (next.IsStaff && sync.HasSynced(next.Address))
            {
                try { message = $"{message} {await SyncRecords(next)}"; }
                catch (Exception error) when (error is InvalidOperationException or InvalidDataException or IOException)
                {
                    message = $"{message} Company records were not synced: {error.Message}";
                }
            }
            await Refresh(next, message);
        }, true);
        connection.Children.Add(connections.Count == 0 ? Actions(connect) : Actions(connect,
            Action("New connection", () =>
            {
                onlineSelected = NewConnection;
                ShowOnline();
                return Task.CompletedTask;
            }),
            Action("Remove connection", () =>
            {
                Save(connections.Where(item => item.Name != saved.Name));
                onlinePasswords.Remove(saved.Name);
                onlineSelected = "";
                ShowOnline();
                ReportStatus($"{saved.Name} removed. Nothing in the database changed.");
                return Task.CompletedTask;
            })));
        page.Children.Add(connection);

        // Whoever sets up the database is its office; others are given the details.
        if (link is null || link.IsOffice)
        {
            var setup = WorkspaceSection("First-time setup");
            setup.Children.Add(Label("Only the person who sets up the database needs this. Create a Supabase project, or run Supabase on an "
                + "office PC with new keys and passwords. Turn off new sign-ups and add a user for yourself and each person. Enter your "
                + "email above, save the script and run it in the SQL editor. Give others the web address, the publishable key and their "
                + "own password. Never the secret key."));
            setup.Children.Add(Actions(Action("Save setup script…", async () =>
            {
                var script = OnlineLink.SetupScript(email.Text);
                if (await PickSave(".sql", "SQL script", "ESTI online link setup") is not { } file) return;
                await File.WriteAllTextAsync(file, script);
                ReportStatus($"Saved {file}");
            })));
            page.Children.Add(setup);
        }
        if (link is null || documents is null) return;
        if (link.IsStaff)
        {
            var records = WorkspaceSection("Company records");
            records.Children.Add(Label(link.CanManage
                ? "Share the company profile, engineers, clients and contractors with your other PCs. After the first sync, connecting syncs them."
                : "Get the company profile, engineers, clients and contractors. Only a manager can send changes. After the first sync, connecting syncs them."));
            records.Children.Add(Actions(Action("Sync company records", async () =>
            {
                var message = await SyncRecords(link);
                await Refresh(link, message);
            })));
            page.Children.Add(records);
        }
        if (projects is not null) page.Children.Add(SharedProjectsSection(link, projects, Refresh));
        if (staff is not null) page.Children.Add(StaffSection(link, staff, Refresh));

        // Estimators and viewers do not exchange documents.
        if (link.Role is not null && !link.CanManage) return;
        var online = WorkspaceSection("Documents online");
        var rows = documents.Select(item => new OnlineRow(item,
            item.FromOffice == link.CanManage ? link.CanManage ? $"Sent to {item.Party}" : "Sent by you"
                : link.CanManage ? $"From {item.Party}" : "From the office",
            item.SentAt.ToLocalTime().ToString("dd-MM-yyyy HH:mm"))).ToArray();
        ListView? list = null;
        if (rows.Length == 0) online.Children.Add(Label("Nothing has been sent yet."));
        else
        {
            list = new ListView { ItemsSource = rows, MaxHeight = 320 };
            AutomationProperties.SetName(list, "Documents online");
            AsTable(list, Column<OnlineRow>("Document", 4, row => row.Document.Name), Column<OnlineRow>("Direction", 3, row => row.Who),
                Column<OnlineRow>("Sent", 2, row => row.Sent));
            online.Children.Add(list);
            OnlineRow Selected() => list.SelectedItem as OnlineRow ?? throw new ArgumentException("Select a document.");
            var buttons = new List<Button>
            {
                Action("Save…", async () =>
                {
                    var chosen = Selected().Document;
                    var extension = Path.GetExtension(chosen.Name) is { Length: > 1 } found ? found : ".dat";
                    if (await PickSave(extension, "Document", Path.GetFileNameWithoutExtension(chosen.Name)) is not { } file) return;
                    await File.WriteAllBytesAsync(file, await link.Download(chosen.Id));
                    ReportStatus($"Saved {file}");
                })
            };
            if (link.CanManage) buttons.Add(Action("Remove", async () =>
            {
                var chosen = Selected().Document;
                if (await ShowDialogAsync(new ContentDialog
                {
                    Title = $"Remove {chosen.Name}?", Content = "It is deleted from the online database. Saved copies are not affected.",
                    PrimaryButtonText = "Remove", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                }) != ContentDialogResult.Primary) return;
                await link.Remove(chosen.Id);
                await Refresh(link, $"{chosen.Name} removed.");
            }));
            online.Children.Add(Actions([.. buttons]));
        }
        page.Children.Add(online);

        var send = WorkspaceSection("Send a document");
        var contractor = link.CanManage ? AddText(FormFields(send), "Contractor's online email", "") : null;
        send.Children.Add(Actions(Action("Choose and send…", async () =>
        {
            var picker = new FileOpenPicker(AppWindow.Id);
            foreach (var extension in new[] { TenderFiles.TenderExtension, TenderFiles.BidExtension, AdditionalWorkFiles.Extension, ".pdf", ".xlsx" })
                picker.FileTypeFilter.Add(extension);
            if (await picker.PickSingleFileAsync() is not { } picked) return;
            if (new FileInfo(picked.Path).Length > OnlineLink.MaximumFile) throw new ArgumentException("Send a file of up to 20 MB.");
            var name = Path.GetFileName(picked.Path);
            var to = contractor?.Text;
            if (await ShowDialogAsync(new ContentDialog
            {
                Title = $"Send {name}?", Content = link.CanManage ? $"{to} will be able to download it." : "The office will be able to download it.",
                PrimaryButtonText = "Send", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            }) != ContentDialogResult.Primary) return;
            await link.Upload(to, name, await File.ReadAllBytesAsync(picked.Path));
            await Refresh(link, $"{name} sent.");
        }, true)));
        page.Children.Add(send);
    }
}
