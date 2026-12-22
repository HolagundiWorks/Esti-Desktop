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
    // Kept only while the application runs.
    private string onlinePassword = "";

    private sealed record OnlineConnection(string Url, string Key, string Email);
    private sealed record OnlineRow(OnlineDocument Document, string Who, string Sent);

    private string OnlineFile => Path.Combine(company.Folder, "online-link.json");
    private string CheckedOutPath(string projectId) => Path.Combine(company.Folder, "Checked out",
        string.Concat(projectId.Split(Path.GetInvalidFileNameChars())) + ".esti");

    private OnlineConnection SavedOnline()
    {
        var none = new OnlineConnection("", "", "");
        try { return File.Exists(OnlineFile) ? JsonSerializer.Deserialize<OnlineConnection>(File.ReadAllText(OnlineFile)) ?? none : none; }
        catch (JsonException) { return none; }
    }

    private void ShowOnline(OnlineLink? link = null, IReadOnlyList<OnlineDocument>? documents = null,
        IReadOnlyList<SharedProject>? projects = null, IReadOnlyList<string>? staff = null)
    {
        var page = Show("online", "Connector", showProjectTabs: false);
        page.Children.Add(Label("Connect to a Supabase database, online or on a PC in your office, to share projects with your staff and "
            + "pass documents between the office and contractors. ESTI keeps working without it."));
        var saved = SavedOnline();
        var connection = WorkspaceSection("Database");
        var fields = FormFields(connection);
        var url = AddText(fields, "Database web address", saved.Url);
        var key = AddText(fields, "Publishable key", saved.Key);
        var email = AddText(fields, "Your database email", saved.Email);
        var password = new PasswordBox { Header = "Database password", Password = onlinePassword };
        fields.Children.Add(password);

        async Task Refresh(OnlineLink signed, string status)
        {
            var found = await signed.Documents();
            ShowOnline(signed, found, signed.IsStaff ? await signed.SharedProjects() : null, signed.IsOffice ? await signed.Staff() : null);
            ReportStatus(status);
        }
        connection.Children.Add(Actions(Action("Connect", async () =>
        {
            var next = new OnlineLink(OnlineHttp, url.Text, key.Text, email.Text, password.Password);
            await next.SignIn();
            // Saved only once it works, so a key refused as secret never reaches the disk.
            File.WriteAllText(OnlineFile, JsonSerializer.Serialize(new OnlineConnection(url.Text.Trim(), key.Text.Trim(), email.Text.Trim())));
            onlinePassword = password.Password;
            await Refresh(next, "Connected.");
        }, true)));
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
        if (projects is not null) page.Children.Add(SharedProjectsSection(link, projects, Refresh));
        if (staff is not null) page.Children.Add(StaffSection(link, staff, Refresh));

        var online = WorkspaceSection("Documents online");
        var rows = documents.Select(item => new OnlineRow(item,
            item.FromOffice == link.IsOffice ? link.IsOffice ? $"Sent to {item.Party}" : "Sent by you"
                : link.IsOffice ? $"From {item.Party}" : "From the office",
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
            if (link.IsOffice) buttons.Add(Action("Remove", async () =>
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
        var contractor = link.IsOffice ? AddText(FormFields(send), "Contractor's online email", "") : null;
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
                Title = $"Send {name}?", Content = link.IsOffice ? $"{to} will be able to download it." : "The office will be able to download it.",
                PrimaryButtonText = "Send", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            }) != ContentDialogResult.Primary) return;
            await link.Upload(to, name, await File.ReadAllBytesAsync(picked.Path));
            await Refresh(link, $"{name} sent.");
        }, true)));
        page.Children.Add(send);
    }
}
