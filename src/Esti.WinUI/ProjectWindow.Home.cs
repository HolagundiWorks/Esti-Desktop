using Esti.Application;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>The start page of both editions: where the work stands across the recent projects.</summary>
public sealed partial class ProjectWindow
{
    private void ShowHome()
    {
        var page = Show("home", "Dashboard", showProjectTabs: false);
        page.Children.Add(IsBuilder
            ? Actions(Action("Open tender…", OpenTender, true), Action("New project", CreateProject),
                Action("Open project…", () => ChooseProject(false)))
            : Actions(Action("New project", CreateProject, true), Action("Open project…", () => ChooseProject(false))));

        var projects = new List<ProjectSummary>();
        var unread = 0;
        var remembering = true;
        try
        {
            remembering = history.RememberProjects;
            foreach (var recent in history.ReadRecent())
            {
                try
                {
                    if (!File.Exists(recent.Path)) { unread++; continue; }
                    projects.Add(ProjectOverview.Read(workbook, recent.Path));
                }
                // One damaged or locked workbook must not empty the dashboard.
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                    or System.Data.Common.DbException or System.Text.Json.JsonException or ArgumentException)
                {
                    App.Log.Error("dashboard", error);
                    unread++;
                }
            }
        }
        catch (Exception error) when (error is IOException or System.Data.Common.DbException or UnauthorizedAccessException)
        {
            App.Log.Error("dashboard", error);
            page.Children.Add(Label("Recent projects are unavailable."));
        }

        if (IsBuilder) BuilderHome(page, projects);
        else OfficeHome(page, projects);

        if (!remembering) page.Children.Add(Label("Recent projects are turned off, so project figures are not shown."));
        else if (unread > 0) page.Children.Add(Label($"{unread} recent project(s) could not be read and are not counted."));
    }

    private void OfficeHome(StackPanel page, IReadOnlyList<ProjectSummary> projects)
    {
        var work = WorkspaceSection("Work in hand");
        work.Children.Add(SummaryRow("Projects", Number(projects.Count)));
        work.Children.Add(SummaryRow("Estimates", Number(projects.Sum(item => item.Estimates))));
        work.Children.Add(SummaryRow("Tenders called", Number(projects.Sum(item => item.Tenders))));
        work.Children.Add(SummaryRow("Bids received", Number(projects.Sum(item => item.Bids))));
        var follow = WorkspaceSection("To follow up");
        follow.Children.Add(SummaryRow("Tenders with no bid yet", Number(projects.Sum(item => item.Unanswered))));
        follow.Children.Add(SummaryRow("Draft RA bills", Number(projects.Sum(item => item.DraftBills))));
        follow.Children.Add(SummaryRow("Transmittals not acknowledged", Number(projects.Sum(item => item.Unacknowledged))));
        page.Children.Add(Compose(WorkspaceComposition.Paired, work, follow));
        ProjectTable(page, projects);
    }

    private void ProjectTable(StackPanel page, IReadOnlyList<ProjectSummary> projects)
    {
        page.Children.Add(SectionHeading("Recent projects"));
        if (projects.Count == 0)
        {
            page.Children.Add(EmptyState("folder", "No recent projects."));
            return;
        }
        var list = new ListView { ItemsSource = projects, MaxHeight = 360, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Recent projects");
        AsTable(list, Column<ProjectSummary>("Project code", 1.6, item => item.Code),
            Column<ProjectSummary>("Project", 3, item => item.Name),
            Column<ProjectSummary>("Estimates", 1, item => Number(item.Estimates), true),
            Column<ProjectSummary>("Tenders", 1, item => Number(item.Tenders), true),
            Column<ProjectSummary>("Bids", 1, item => Number(item.Bids), true),
            Column<ProjectSummary>("Bids due", 1.6, item => item.NextDue));
        page.Children.Add(list);
        page.Children.Add(Actions(Action("Open project", async () =>
        {
            if (list.SelectedItem is not ProjectSummary item || !await CanLeave()) return;
            Open(item.Path, false);
            ShowDashboard();
        })));
    }
}
