using System.Text.Json;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace Esti.WinUI;

/// <summary>Documents passed online between the office's DB Manager and its contractors' ESTI-Builder.</summary>
public sealed partial class ProjectWindow
{
    private static readonly HttpClient OnlineHttp = new() { Timeout = TimeSpan.FromMinutes(3) };
    // Kept only while the application runs.
    private string onlinePassword = "";

    private sealed record OnlineConnection(string Url, string Key, string Email);
    private sealed record OnlineRow(OnlineDocument Document, string Who, string Sent);

    private string OnlineFile => Path.Combine(company.Folder, "online-link.json");

    private OnlineConnection SavedOnline()
    {
        var none = new OnlineConnection("", "", "");
        try { return File.Exists(OnlineFile) ? JsonSerializer.Deserialize<OnlineConnection>(File.ReadAllText(OnlineFile)) ?? none : none; }
        catch (JsonException) { return none; }
    }

    private void ShowOnline(OnlineLink? link = null, IReadOnlyList<OnlineDocument>? documents = null)
    {
        var page = Show("online", IsConnector ? "Documents" : "Online link", showProjectTabs: false);
        if (IsServer && (!new CompanyAccounts(company.Folder).Required || signedInUser is not { Administrator: true }))
        {
            page.Children.Add(Label("Set up users first. Only an administrator can use the online link."));
            return;
        }
        page.Children.Add(Label((IsServer ? "Send documents to your contractors and collect theirs" : "Collect documents from the engineer's office and send yours")
            + " through a Supabase database. Only the files you send leave this PC."));
        var saved = SavedOnline();
        var connection = WorkspaceSection("Online database");
        var fields = FormFields(connection);
        var url = AddText(fields, "Project web address", saved.Url);
        var key = AddText(fields, "Publishable key", saved.Key);
        var email = AddText(fields, "Your online email", saved.Email);
        var password = new PasswordBox { Header = "Online password", Password = onlinePassword };
        fields.Children.Add(password);

        async Task Refresh(OnlineLink signed, string status)
        {
            var found = await signed.Documents();
            ShowOnline(signed, found);
            ReportStatus(status);
        }
        connection.Children.Add(Actions(Action("Connect", async () =>
        {
            var next = new OnlineLink(OnlineHttp, url.Text, key.Text, email.Text, password.Password);
            await next.SignIn();
            // Saved only once it works, so a key refused as secret never reaches the disk.
            File.WriteAllText(OnlineFile, JsonSerializer.Serialize(new OnlineConnection(url.Text.Trim(), key.Text.Trim(), email.Text.Trim())));
            onlinePassword = password.Password;
            if (IsServer && !next.IsOffice)
                throw new InvalidOperationException("That user is not marked as the office. Run the setup script, then connect again.");
            await Refresh(next, "Connected.");
        }, true)));
        page.Children.Add(connection);

        if (IsServer)
        {
            var setup = WorkspaceSection("First-time setup");
            setup.Children.Add(Label("Create a Supabase project, turn off new sign-ups and add a user for your office and one for each contractor. "
                + "Enter your office email above, save the script and run it in the project's SQL editor. Give contractors the web address, "
                + "the publishable key and their own password. Never the secret key."));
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
        if (IsServer && link.IsOffice) page.Children.Add(RemoteUsers(link, documents));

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
