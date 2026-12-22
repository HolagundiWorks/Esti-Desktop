using Esti.Application;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>The company's pages: its dashboard, and every project, tender and document across it.</summary>
public sealed partial class ProjectWindow
{
    private StackPanel CompanyPage(string section, string title)
    {
        var page = Show(section, title, showProjectTabs: false);
        string name;
        try { name = office.Read().Company.Name; }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            App.Log.Error("company", error);
            name = "";
            page.Children.Add(Label(error.Message));
        }
        page.Children.Add(Label(name.Length > 0 ? $"{name} · {company.Folder}" : $"Company folder: {company.Folder}"));
        return page;
    }

    private string OwnCompanyName()
    {
        try { return office.Read().Company.Name; }
        // The page header already reports a profile that cannot be read.
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException) { return "-"; }
    }

    private void ShowHome()
    {
        if (IsServer) { ShowOfficeServer(); return; }
        if (IsConnector) { ShowOnline(); return; }
        var page = CompanyPage("home", "Dashboard");
        page.Children.Add(IsBuilder
            ? Actions(Action("Open tender…", OpenTender, true), Action("New project", CreateProject))
            : Actions(Action("New project", CreateProject, true), Action("Add existing project…", () => ChooseProject(false))));
        // Bids, tenders and reports all carry the company's name, so ask for it before it is missed.
        if (OwnCompanyName().Length == 0)
        {
            var setup = WorkspaceSection("Set up your company");
            setup.Children.Add(Label("Add your company's name and details. They appear on tenders, bids and reports."));
            setup.Children.Add(Actions(Action("Set up company profile", () => { ShowOffice(CompanySection); return Task.CompletedTask; }, true)));
            page.Children.Add(setup);
        }
        var projects = CompanyProjects(page);
        CompanyAttention(page, projects);
        if (IsBuilder) BuilderHome(page, projects);
        else OfficeHome(page, projects);
        ProgressTable(page, projects);
    }

    private sealed record CompanyNotice(string Path, string Project, AttentionItem Item);

    private void CompanyAttention(StackPanel page, IReadOnlyList<ProjectSummary> projects)
    {
        var rows = projects.SelectMany(project => project.Attention.Select(item => new CompanyNotice(project.Path, project.Name, item)))
            .OrderByDescending(row => row.Item.Urgent).ToArray();
        if (rows.Length == 0) return;
        page.Children.Add(SectionHeading("Needs attention"));
        var list = new ListView { ItemsSource = rows, MaxHeight = 280, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Needs attention");
        AsTable(list, Column<CompanyNotice>("Priority", 0.8, row => row.Item.Urgent ? "Urgent" : "Soon"),
            Column<CompanyNotice>("Project", 2, row => row.Project), Column<CompanyNotice>("What", 5, row => row.Item.Text));
        page.Children.Add(list);
        page.Children.Add(Actions(Action("Deal with it", () => list.SelectedItem is CompanyNotice row
            ? OpenFromCompany(row.Path, () => ShowStage(row.Item.Section)) : Task.CompletedTask)));
    }

    private void OfficeHome(StackPanel page, IReadOnlyList<ProjectSummary> projects)
    {
        var work = WorkspaceSection("Work in hand");
        work.Children.Add(SummaryRow("Projects", Number(projects.Count)));
        work.Children.Add(SummaryRow("Estimates", Number(projects.Sum(item => item.Estimates))));
        work.Children.Add(SummaryRow("Tenders called", Number(projects.Sum(item => item.Tenders.Count))));
        work.Children.Add(SummaryRow("Bids received", Number(projects.Sum(item => item.Bids))));
        var follow = WorkspaceSection("To follow up");
        follow.Children.Add(SummaryRow("Tenders with no bid yet", Number(projects.Sum(item => item.Unanswered))));
        follow.Children.Add(SummaryRow("Draft RA bills", Number(projects.Sum(item => item.DraftBills))));
        follow.Children.Add(SummaryRow("Transmittals not acknowledged", Number(projects.Sum(item => item.Unacknowledged))));
        page.Children.Add(Compose(WorkspaceComposition.Paired, work, follow));
    }

    private void ProgressTable(StackPanel page, IReadOnlyList<ProjectSummary> projects)
    {
        page.Children.Add(SectionHeading("Progress"));
        if (projects.Count == 0)
        {
            page.Children.Add(EmptyState("folder", "No projects in this company yet."));
            return;
        }
        var list = new ListView { ItemsSource = projects, MaxHeight = 360, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Project progress");
        var columns = new List<TableColumn>
        {
            Column<ProjectSummary>("Project code", 1.6, item => item.Code), Column<ProjectSummary>("Project", 2.6, item => item.Name),
            Column<ProjectSummary>("Client", 2, item => item.Client),
            Column<ProjectSummary>("Stages done", 1.1, item => $"{item.StagesDone} of {item.Stages}"),
            Column<ProjectSummary>("Next step", 1.8, item => item.NextStep),
            Column<ProjectSummary>("Bids due", 1.3, item => item.NextDue)
        };
        if (IsBuilder) columns.Insert(0, Column<ProjectSummary>("Our code", 1.2, item => item.OwnCode));
        AsTable(list, [.. columns]);
        page.Children.Add(list);
        page.Children.Add(Actions(Action("Continue", () => list.SelectedItem is ProjectSummary item
                ? OpenFromCompany(item.Path, () => ShowStage(item.NextSection)) : Task.CompletedTask),
            Action("Open project", () => list.SelectedItem is ProjectSummary item
                ? OpenFromCompany(item.Path, ShowDashboard) : Task.CompletedTask)));
    }

    private void ShowProjects()
    {
        var page = CompanyPage("projects", "Projects");
        page.Children.Add(Actions(Action("New project", CreateProject, true), Action("Add existing project…", () => ChooseProject(false)),
            Command("Open as read-only…", OpenReadOnly)));
        var projects = CompanyProjects(page);
        if (projects.Count == 0) page.Children.Add(EmptyState("folder", "No projects in this company yet."));
        else
        {
            var list = new ListView { ItemsSource = projects, MaxHeight = 420, SelectedIndex = 0 };
            AutomationProperties.SetName(list, "Company projects");
            var columns = new List<TableColumn>
            {
                Column<ProjectSummary>("Project code", 1.6, item => item.Code), Column<ProjectSummary>("Project", 3, item => item.Name),
                Column<ProjectSummary>("Client", 2, item => item.Client),
                Column<ProjectSummary>("Estimates", 1, item => Number(item.Estimates), true),
                Column<ProjectSummary>("Tenders", 1, item => Number(item.Tenders.Count), true),
                Column<ProjectSummary>("Transmittals", 1.2, item => Number(item.Documents.Count), true)
            };
            // A builder files projects by their own code.
            if (IsBuilder)
            {
                columns.Insert(0, Column<ProjectSummary>("Our code", 1.2, item => item.OwnCode));
                list.ItemsSource = projects.OrderBy(item => item.OwnCode.Length == 0)
                    .ThenBy(item => item.OwnCode, StringComparer.OrdinalIgnoreCase).ToArray();
                list.SelectedIndex = 0;
            }
            AsTable(list, [.. columns]);
            page.Children.Add(list);
            page.Children.Add(Actions(
                Action("Open project", () => list.SelectedItem is ProjectSummary item
                    ? OpenFromCompany(item.Path, ShowDashboard) : Task.CompletedTask),
                Action("Remove from company", () =>
                {
                    if (list.SelectedItem is not ProjectSummary item) return Task.CompletedTask;
                    company.Remove(item.Path);
                    ShowProjects();
                    ReportStatus($"Removed from the company. The file is unchanged: {item.Path}");
                    return Task.CompletedTask;
                })));
        }
        var recovery = WorkspaceSection("Recovery");
        recovery.Children.Add(Actions(Command("Restore backup…", RestoreProject), Command("Restore project package…", RestoreProjectPackage)));
        page.Children.Add(recovery);
    }

    private sealed record CompanyTender(string Path, string Code, string Project, TenderRow Tender);

    private void ShowCompanyTenders()
    {
        var page = CompanyPage("company-tenders", "Tenders");
        var projects = CompanyProjects(page);
        if (IsBuilder)
        {
            page.Children.Add(Actions(Action("Open tender…", OpenTender, true)));
            BuilderTenderList(page, projects);
            return;
        }
        var rows = projects.SelectMany(item => item.Tenders.Select(tender => new CompanyTender(item.Path, item.Code, item.Name, tender)))
            .OrderBy(row => row.Tender.Due.Length == 0).ThenBy(row => row.Tender.Due, StringComparer.Ordinal).ToArray();
        if (rows.Length == 0)
        {
            page.Children.Add(EmptyState("handshake", "No tenders yet. Call for tender from an approved estimate in a project."));
            return;
        }
        var list = new ListView { ItemsSource = rows, MaxHeight = 460, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Company tenders");
        AsTable(list, Column<CompanyTender>("Project code", 1.6, row => row.Code), Column<CompanyTender>("Project", 2.5, row => row.Project),
            Column<CompanyTender>("Tender", 2.5, row => row.Tender.Title), Column<CompanyTender>("Bids due", 1.3, row => row.Tender.Due),
            Column<CompanyTender>("Bids", 0.8, row => Number(row.Tender.Bids), true));
        page.Children.Add(list);
        page.Children.Add(Actions(Action("Open tender", () => list.SelectedItem is CompanyTender row
            ? OpenFromCompany(row.Path, () => ShowTenders(row.Tender.TenderId)) : Task.CompletedTask)));
    }

    private sealed record CompanyDocument(string Path, string Code, string Project, DocumentRow Document);

    private void ShowCompanyDocuments()
    {
        var page = CompanyPage("company-documents", "Transmittals");
        var rows = CompanyProjects(page)
            .SelectMany(item => item.Documents.Select(document => new CompanyDocument(item.Path, item.Code, item.Name, document)))
            .OrderByDescending(row => row.Document.Date, StringComparer.Ordinal).ToArray();
        if (rows.Length == 0)
        {
            page.Children.Add(EmptyState("documentation", "No transmittals yet. Record them under Transmittals in a project."));
            return;
        }
        var list = new ListView { ItemsSource = rows, MaxHeight = 460, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Company transmittals");
        AsTable(list, Column<CompanyDocument>("Project code", 1.5, row => row.Code),
            Column<CompanyDocument>("Number", 1, row => row.Document.Reference), Column<CompanyDocument>("Date", 1.2, row => row.Document.Date),
            Column<CompanyDocument>("Direction", 1, row => row.Document.Direction), Column<CompanyDocument>("Party", 2, row => row.Document.Party),
            Column<CompanyDocument>("Subject", 2.5, row => row.Document.Subject),
            Column<CompanyDocument>("Acknowledged by", 1.6, row => row.Document.Acknowledged));
        page.Children.Add(list);
        page.Children.Add(Actions(Action("Open in project", () => list.SelectedItem is CompanyDocument row
            ? OpenFromCompany(row.Path, ShowTransmittals) : Task.CompletedTask)));
    }
}
