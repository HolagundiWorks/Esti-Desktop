using System.Diagnostics;
using System.Text.Json;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>
/// ESTI Connector: the application for people away from the office network. Through the online database it collects and sends
/// documents, and lets office staff check projects out of the office server. It is the same program started as a connector.
/// </summary>
public sealed partial class ProjectWindow
{
    internal static bool IsConnector { get; } = Environment.GetCommandLineArgs().Skip(1).Contains("--connector")
        || File.Exists(Path.Combine(AppContext.BaseDirectory, "connector.mode"));

    /// <summary>The server and the connector open no projects themselves.</summary>
    private static bool IsService => IsServer || IsConnector;

    private DispatcherTimer? remoteTimer;

    private void BuildConnectorMenu(IList<object> items)
    {
        items.Add(Page("Documents", "online"));
        items.Add(Page("Office projects", "remote-projects"));
        items.Add(new NavigationViewItemSeparator());
        items.Add(Page("Settings", "settings", shortcut: "Ctrl+,"));
        items.Add(Command("Exit", "Alt+F4", Close));
    }

    private void StopAnswering()
    {
        remoteTimer?.Stop();
        remoteTimer = null;
    }

    /// <summary>The DB Manager looks for remote requests every few seconds while this is on.</summary>
    private StackPanel RemoteUsers(OnlineLink link, IReadOnlyList<OnlineDocument> documents)
    {
        var section = WorkspaceSection(remoteTimer is null ? "Remote users are not answered" : "Answering remote users");
        section.Children.Add(Label("Office staff away from this network use ESTI Connector. Add each one under Users and sign-in with their "
            + "online email as the user name. This application must stay running."));
        section.Children.Add(Actions(remoteTimer is null
            ? Action("Start answering", () =>
            {
                var server = new OfficeServer(company);
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
                var working = false;
                timer.Tick += async (_, _) =>
                {
                    if (working) return;
                    working = true;
                    try
                    {
                        if (await Task.Run(() => server.AnswerOnline(link)) is > 0 and var count)
                            ReportStatus($"Answered {count} remote {(count == 1 ? "request" : "requests")}.");
                    }
                    catch (Exception error) when (error is InvalidOperationException or ArgumentException or InvalidDataException
                        or IOException or UnauthorizedAccessException or System.Data.Common.DbException)
                    {
                        App.Log.Error("remote requests", error);
                        ReportStatus(error.Message);
                    }
                    finally { working = false; }
                };
                timer.Start();
                remoteTimer = timer;
                ShowOnline(link, documents);
                ReportStatus("Answering remote users.");
                return Task.CompletedTask;
            }, true)
            : Action("Stop answering", () =>
            {
                StopAnswering();
                ShowOnline(link, documents);
                return Task.CompletedTask;
            })));
        return section;
    }

    private void ShowRemoteProjects(OnlineLink? link = null, IReadOnlyList<OfficeProject>? projects = null)
    {
        var page = Show("remote-projects", "Office projects", showProjectTabs: false);
        page.Children.Add(Label("Check a project out of the office server, work on it in ESTI, then check it in. The office server must "
            + "be running and answering remote users."));
        if (link is null || projects is null)
        {
            var start = WorkspaceSection("Connect first");
            var saved = SavedOnline();
            start.Children.Add(Label(saved.Url.Length == 0 || onlinePassword.Length == 0
                ? "Enter the online database details under Documents and choose Connect." : $"Signed in as {saved.Email}."));
            if (saved.Url.Length > 0 && onlinePassword.Length > 0)
                start.Children.Add(Actions(Action("Get projects", async () =>
                {
                    var next = new OnlineLink(OnlineHttp, saved.Url, saved.Key, saved.Email, onlinePassword);
                    await next.SignIn();
                    await RefreshRemote(next, "Projects received.");
                }, true)));
            page.Children.Add(start);
            return;
        }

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
        string Copy() => CheckedOutPath(Selected().Id) is var copy && File.Exists(copy) ? copy
            : throw new InvalidOperationException("This PC has no copy of that project.");

        shared.Children.Add(Actions(
            Action("Check out", async () =>
            {
                var chosen = Selected();
                var copy = CheckedOutPath(chosen.Id);
                if (File.Exists(copy)) throw new InvalidOperationException($"{copy} already holds a copy. Check it in first.");
                ReportStatus("Waiting for the office server…");
                var content = await link.Ask("checkout", chosen.Id) ?? throw new InvalidDataException("The server sent no project.");
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                await File.WriteAllBytesAsync(copy, content);
                await RefreshRemote(link, $"{chosen.Name} is checked out. Choose Open in ESTI.");
            }, true),
            Action("Open in ESTI", () =>
            {
                var copy = Copy();
                try { Process.Start(new ProcessStartInfo(copy) { UseShellExecute = true })?.Dispose(); }
                catch (System.ComponentModel.Win32Exception) { throw new InvalidOperationException($"Open this file in ESTI: {copy}"); }
                ReportStatus($"Copy: {copy}");
                return Task.CompletedTask;
            }),
            Action("Check in", async () =>
            {
                var chosen = Selected();
                var copy = Copy();
                if (await ShowDialogAsync(new ContentDialog
                {
                    Title = $"Check in {chosen.Name}?", Content = "Close the project in ESTI first, so every change is in the file.",
                    PrimaryButtonText = "Check in", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                }) != ContentDialogResult.Primary) return;
                ReportStatus("Waiting for the office server…");
                await link.Ask("checkin", chosen.Id, await File.ReadAllBytesAsync(copy));
                // Kept aside, not deleted: ESTI may still have it open.
                File.Move(copy, $"{copy}.checked-in-{DateTime.Now:yyyyMMdd-HHmmss}");
                await RefreshRemote(link, $"{chosen.Name} is checked in.");
            })));
        page.Children.Add(shared);
    }

    private async Task RefreshRemote(OnlineLink link, string status)
    {
        var reply = await link.Ask("projects", "") ?? [];
        ShowRemoteProjects(link, JsonSerializer.Deserialize<OfficeProject[]>(reply) ?? []);
        ReportStatus(status);
    }
}
