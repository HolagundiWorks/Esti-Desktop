using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>
/// Online sync in ARTO Admin: site records go through the office's own Supabase project when the phones are not on the office
/// Wi-Fi. Off until the office connects one, and only for the projects it puts online.
/// </summary>
public sealed partial class ProjectWindow
{
    private OnlineOffice? onlineOffice;
    private DispatcherTimer? onlineWatch;
    private bool onlineRunning;
    private string onlineProblem = "";
    private TextBlock? onlineState;

    /// <summary>Goes on with the company's online sync, if it has one and this PC is signed in to it.</summary>
    private void ResumeOnline()
    {
        onlineOffice?.Dispose();
        onlineOffice = null;
        onlineProblem = "";
        if (!IsAdmin) return;
        try { onlineOffice = OnlineOffice.Resume(company, workbook); }
        catch (Exception error) when (IsOnlineProblem(error)) { OnlineFailed(error); }
    }

    private static bool IsOnlineProblem(Exception error) => error is IOException or UnauthorizedAccessException or InvalidDataException
        or InvalidOperationException or ArgumentException or System.Text.Json.JsonException or System.Data.Common.DbException;

    private void WatchOnline()
    {
        if (!IsAdmin) return;
        onlineWatch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        onlineWatch.Tick += async (_, _) => await RunOnline();
        onlineWatch.Start();
        Closed += (_, _) => onlineWatch.Stop();
        _ = RunOnline();
    }

    /// <summary>One sync. A failure is shown on the page and once in the status bar, and the next tick tries again.</summary>
    private async Task RunOnline()
    {
        if (onlineRunning || onlineOffice is not { } office) return;
        onlineRunning = true;
        try
        {
            await office.Sync();
            if (office != onlineOffice) return;
            if (onlineProblem.Length > 0) ReportStatus("The online sync works again.");
            onlineProblem = "";
        }
        catch (ObjectDisposedException) { }
        catch (Exception error) when (IsOnlineProblem(error))
        {
            if (office != onlineOffice) return;
            OnlineFailed(error);
            // Trying again does not help until someone signs in.
            if (error is OnlineSignInException)
            {
                onlineOffice.Dispose();
                onlineOffice = null;
            }
        }
        finally
        {
            onlineRunning = false;
            ShowOnlineState();
        }
    }

    private void OnlineFailed(Exception error)
    {
        if (onlineProblem != error.Message)
        {
            App.Log.Error("online sync", error);
            ReportStatus($"Online sync: {error.Message}");
        }
        onlineProblem = error.Message;
    }

    private void ShowOnlineState()
    {
        if (onlineState is null || activeSection != "online") return;
        var waiting = new SiteRecords(company.Folder).WaitingCount();
        onlineState.Text = string.Join(" ", new[]
        {
            onlineProblem,
            onlineOffice?.LastSync is { } last ? $"Last sync {last:dd-MM-yyyy HH:mm:ss}." : onlineOffice is null ? "" : "Not synced yet.",
            waiting == 0 ? "" : waiting == 1 ? "1 change waits to be sent." : $"{waiting} changes wait to be sent."
        }.Where(text => text.Length > 0));
    }

    private async void ShowOnline()
    {
        var page = Show("online", "Online sync");
        onlineState = null;
        var link = OnlineOffice.Read(company.Folder);
        if (onlineOffice is not { } office)
        {
            ShowOnlineSignIn(page, link);
            return;
        }
        var status = WorkspaceSection("Online sync is on");
        status.Children.Add(Label("Site records of the projects below go through your Supabase project, so phones sync away from the office. "
            + "It works while ARTO Admin is open; what phones send meanwhile waits online."));
        status.Children.Add(SummaryRow("Supabase project", office.Link.Address));
        status.Children.Add(SummaryRow("Signed in as", office.Link.Email));
        onlineState = Label("");
        status.Children.Add(onlineState);
        status.Children.Add(Actions(Action("Sync now", async () => { await RunOnline(); ShowOnline(); }, true), Action("Stop online sync…", StopOnline)));
        page.Children.Add(status);
        ShowOnlineState();
        ShowOnlineRefused(page);

        // Not through Run: navigation is already inside it, and it takes one action at a time.
        var people = WorkspaceSection("People");
        people.Children.Add(Label("Reading who takes part…"));
        page.Children.Add(people);
        OnlinePerson[] all;
        try { all = await office.People(); }
        catch (Exception error) when (IsOnlineProblem(error) || error is ObjectDisposedException)
        {
            if (people.Children[^1] is TextBlock reading) reading.Text = $"This cannot be read now. {error.Message}";
            return;
        }
        if (activeSection != "online" || office != onlineOffice || people.XamlRoot is null) return;
        people.Children.RemoveAt(people.Children.Count - 1);
        ShowOnlinePeople(people, office, [.. all.Where(person => !person.Office)]);
        ShowOnlineProjects(page, office, [.. all.Where(person => !person.Office)]);
    }

    private void ShowOnlineSignIn(StackPanel page, OnlineLink? link)
    {
        var section = WorkspaceSection(link is null ? "Online sync is off" : "Sign in to go on");
        page.Children.Add(section);
        if (onlineProblem.Length > 0) section.Children.Add(Label(onlineProblem));
        if (OfficeRecords.Link(company.Folder) is { } followed)
        {
            section.Children.Add(Label($"This company takes its records from {followed.Server}, so the online sync is set up there."));
            return;
        }
        if (!new CompanyAccounts(company.Folder).Required)
        {
            section.Children.Add(Label("Turn sign-in on first, under Users and sign-in. Projects are put online for company users."));
            return;
        }
        section.Children.Add(Label(link is null
            ? "Phones can send site records and get replies away from the office through a Supabase account of your own. Set it up "
                + "first with the steps that come with the setup script. Whoever can open that account can read the records, agreed rates "
                + "and bills you put online."
            : "Changes made here wait until you sign in."));
        var fields = FormFields(section);
        var address = AddText(fields, "Project address", link?.Address ?? "");
        var key = AddText(fields, "Publishable key", link?.Key ?? "");
        address.IsEnabled = link is null;
        var email = AddText(fields, "Office user's email", link?.Email ?? "");
        var password = new PasswordBox { Header = "Password" };
        fields.Children.Add(password);
        var connect = Action(link is null ? "Connect" : "Sign in", async () =>
        {
            var office = await OnlineOffice.Connect(company, workbook, address.Text, key.Text, email.Text, password.Password);
            onlineOffice?.Dispose();
            onlineOffice = office;
            onlineProblem = "";
            await RunOnline();
            ShowOnline();
        }, true);
        section.Children.Add(link is null ? Actions(connect) : Actions(connect, Action("Stop online sync…", StopOnline)));
    }

    private async Task StopOnline()
    {
        if (await ShowDialogAsync(new ContentDialog
            {
                Title = "Stop the online sync?", Content = Label("The site records stay on this PC. The projects also stay on Supabase, and phones "
                    + "still reach them there. To end that, take each project offline first."),
                PrimaryButtonText = "Stop", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            }) != ContentDialogResult.Primary) return;
        onlineOffice?.Dispose();
        onlineOffice = null;
        onlineProblem = "";
        OnlineOffice.Stop(company.Folder);
        ShowOnline();
    }

    /// <summary>What Supabase did not take, such as a bill taken here that had changed on site.</summary>
    private void ShowOnlineRefused(StackPanel page)
    {
        var refused = new SiteRecords(company.Folder).Waiting(refused: true);
        if (refused.Count == 0) return;
        var section = WorkspaceSection("Not taken online");
        section.Children.Add(Label("These changes were not taken. From site shows the records as they stand online. If a bill is listed, "
            + "discard its draft RA bill and take it again."));
        var list = new ListView { ItemsSource = refused.ToArray(), MaxHeight = 240 };
        AutomationProperties.SetName(list, "Changes not taken online");
        section.Children.Add(AsTable(list, Column<WaitingChange>("Kind", 1, item => SiteKinds.GetValueOrDefault(item.Record.Kind, item.Record.Kind)),
            Column<WaitingChange>("Title", 3, item => item.Record.Content().Title), Column<WaitingChange>("Changed by", 1, item => item.Record.By),
            Column<WaitingChange>("Reason", 3, item => item.Refused ?? "")));
        section.Children.Add(Actions(Action("Clear list", () =>
        {
            new SiteRecords(company.Folder).DismissRefused();
            ShowOnline();
            return Task.CompletedTask;
        })));
        page.Children.Add(section);
    }

    private void ShowOnlinePeople(StackPanel section, OnlineOffice office, OnlinePerson[] people)
    {
        section.Children.Add(Label("Add each person under Authentication in Supabase first, then here with the same email."));
        var list = new ListView { ItemsSource = people, MaxHeight = 240 };
        AutomationProperties.SetName(list, "People who take part online");
        if (people.Length > 0)
            section.Children.Add(AsTable(list, Column<OnlinePerson>("User", 2, item => item.Name), Column<OnlinePerson>("Email", 3, item => item.Email),
                Column<OnlinePerson>("Projects", 1, item => item.Projects.Length.ToString(), true)));
        var add = Action("Add person…", async () =>
        {
            var users = new CompanyAccounts(company.Folder).Users().Where(user => user.Role >= UserRole.Estimator
                && !people.Any(person => person.Name.Equals(user.Name, StringComparison.OrdinalIgnoreCase))).Select(user => user.Name).ToArray();
            if (users.Length == 0) throw new InvalidOperationException("Every company user with the Estimator role or higher is already here.");
            var form = new StackPanel { Spacing = WorkspaceSpacing.Related };
            var user = AddChoice(form, "Company user", users[0], users);
            var email = AddText(form, "Email in Supabase", "");
            if (await ShowDialogAsync(new ContentDialog
                {
                    Title = "Add a person", Content = form, PrimaryButtonText = "Add", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary
                }) != ContentDialogResult.Primary || user.SelectedItem is not string name) return;
            await office.AddPerson(name, email.Text);
            ShowOnline();
        });
        section.Children.Add(people.Length == 0 ? Actions(add) : Actions(add, Action("Remove person…", async () =>
        {
            var person = list.SelectedItem as OnlinePerson ?? throw new ArgumentException("Select a person.");
            if (await ShowDialogAsync(new ContentDialog
                {
                    Title = $"Remove {person.Name}?", Content = Label("They no longer reach any project online. Their records stay."),
                    PrimaryButtonText = "Remove", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                }) != ContentDialogResult.Primary) return;
            await office.RemovePerson(person.Name);
            ShowOnline();
        })));
    }

    private void ShowOnlineProjects(StackPanel page, OnlineOffice office, OnlinePerson[] people)
    {
        var section = WorkspaceSection("Projects online");
        section.Children.Add(Label("Only projects you put online leave this PC: their site records, agreed items and rates, and billed totals. "
            + "Estimates and drawing files do not."));
        page.Children.Add(section);
        var rows = ReadProjectAccess(section, new SiteRecords(company.Folder).OnlineProjects());
        if (rows.Count == 0)
        {
            section.Children.Add(Label("The company has no projects yet."));
            return;
        }
        var list = new ListView { ItemsSource = rows.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ToArray(), MaxHeight = 320 };
        AutomationProperties.SetName(list, "Projects online");
        section.Children.Add(AsTable(list, Column<AccessRow>("Project", 2, row => row.Name),
            Column<AccessRow>("Online for", 3, row => row.Users switch { null => "Not online", [] => "The office only", var users => string.Join(", ", users) })));
        AccessRow Selected() => list.SelectedItem as AccessRow ?? throw new ArgumentException("Select a project.");
        section.Children.Add(Actions(Action("Put online or change people…", async () =>
        {
            var row = Selected();
            // Someone kept out of the project in the office is not offered it here.
            var access = new ProjectAccess(company.Folder).Read();
            var users = new CompanyAccounts(company.Folder).Users();
            var offered = people.Where(person => users.Any(user => user.Name.Equals(person.Name, StringComparison.OrdinalIgnoreCase)
                && ProjectAccess.Allows(access, row.Id, user))).Select(person => new CheckBox
            {
                Content = new TextBlock { Text = person.Name }, Tag = person.Name,
                IsChecked = row.Users?.Contains(person.Name, StringComparer.OrdinalIgnoreCase) == true
            }).ToArray();
            var choices = new StackPanel { Spacing = WorkspaceSpacing.Micro };
            foreach (var person in offered)
            {
                AutomationProperties.SetName(person, (string)person.Tag);
                choices.Children.Add(person);
            }
            choices.Children.Add(Label(offered.Length == 0 ? "Add people first, or give them the project under Network sharing."
                : "Those ticked get its site records and agreed rates on their phones."));
            if (await ShowDialogAsync(new ContentDialog
                {
                    Title = $"Who gets {row.Name} online?", Content = new ScrollViewer { Content = choices, MaxHeight = 360 },
                    PrimaryButtonText = "Put online", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary
                }) != ContentDialogResult.Primary) return;
            await office.PutOnline(row.Id, [.. offered.Where(person => person.IsChecked == true).Select(person => (string)person.Tag)]);
            await RunOnline();
            ShowOnline();
            ReportStatus($"{row.Name} is online.");
        }), Action("Take offline…", async () =>
        {
            var row = Selected();
            if (row.Users is null) throw new ArgumentException("That project is not online.");
            if (await ShowDialogAsync(new ContentDialog
                {
                    Title = $"Take {row.Name} offline?", Content = Label("Phones no longer reach it online. Its records stay here and on Supabase. "
                        + "Changes not yet synced on a phone stay there."),
                    PrimaryButtonText = "Take offline", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                }) != ContentDialogResult.Primary) return;
            await office.TakeOffline(row.Id);
            ShowOnline();
        })));
    }
}
